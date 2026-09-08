import { ChangeDetectionStrategy, Component, computed, inject, signal } from '@angular/core';
import { Router, RouterLink } from '@angular/router';
import { AppShellLayoutComponent, ButtonComponent, InputComponent, statusBadgeTone, ToastService } from '@greenland/his-shared';
import { FormsModule } from '@angular/forms';
import { TranslatePipe, TranslateService } from '@ngx-translate/core';
import { SelectModule } from 'primeng/select';
import { TableModule } from 'primeng/table';
import { HrNavComponent } from '../shared/hr-nav.component';
import { Employee, EmployeeCredentialCompliance } from '../employees/employee.models';
import { EmployeeService } from '../employees/employee.service';
import { CREDENTIAL_CATEGORIES, CREDENTIAL_STATUSES, Credential } from './credential.models';
import { CredentialService } from './credential.service';

const PAGE_SIZE = 20;

@Component({
  selector: 'his-hr-credential-list-page',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [AppShellLayoutComponent, ButtonComponent, InputComponent, FormsModule, RouterLink, SelectModule, TableModule, HrNavComponent, TranslatePipe],
  template: `
    <gl-app-shell-layout [showThemeToggle]="true">
      <div gl-sidebar-nav>
        <his-hr-nav />
      </div>

      <div class="contract-list">
        <header class="contract-list__header">
          <h1>{{ 'credentials.list.title' | translate }}</h1>
          <gl-button routerLink="/credentials/new">{{ 'credentials.list.new' | translate }}</gl-button>
        </header>

        <div class="contract-list__filters">
          <label class="contract-list__field" for="credential-status-filter">
            {{ 'common.status' | translate }}
            <p-select
              inputId="credential-status-filter"
              [options]="statusOptions()"
              optionLabel="label"
              optionValue="value"
              [ngModel]="status()"
              (ngModelChange)="onStatusChange($event)"
              [placeholder]="'credentials.list.allStatuses' | translate"
              [showClear]="true"
              fluid
            />
          </label>

          <gl-input
            [label]="'credentials.list.expiringWithinDays' | translate"
            type="number"
            [(ngModel)]="expiringWithinDaysInput"
            [ngModelOptions]="{ standalone: true }"
          />
          <gl-button variant="secondary" [disabled]="!expiringWithinDaysInput" (pressed)="loadExpiring()">{{ 'credentials.list.showExpiring' | translate }}</gl-button>
          @if (showingExpiring()) {
            <gl-button variant="secondary" (pressed)="clearExpiring()">{{ 'credentials.list.clear' | translate }}</gl-button>
          }
        </div>

        <section style="display: flex; flex-direction: column; align-items: stretch; gap: var(--gl-space-3);">
          <h2 style="margin: 0; font-size: var(--gl-font-size-lg); font-weight: 700;">{{ 'credentials.list.complianceTitle' | translate }}</h2>
          <p style="margin: 0; color: var(--gl-color-text-muted); font-size: var(--gl-font-size-sm);">
            {{ 'credentials.list.complianceDescription' | translate }}
          </p>

          <div class="contract-list__filters">
            <label class="contract-list__field">
              {{ 'credentials.list.employee' | translate }}
              <select class="contract-list__select" [ngModel]="complianceEmployeeId()" (ngModelChange)="complianceEmployeeId.set($event)">
                <option [ngValue]="null">{{ 'credentials.list.selectEmployee' | translate }}</option>
                @for (e of employees(); track e.id) {
                  <option [ngValue]="e.id">{{ e.employeeNumber }} — {{ e.fullName }}</option>
                }
              </select>
            </label>
            <gl-button [loading]="complianceLoading()" [disabled]="!complianceEmployeeId()" (pressed)="checkCompliance()">
              {{ 'credentials.list.checkCompliance' | translate }}
            </gl-button>
          </div>

          @if (compliance(); as c) {
            @if (c.requiredCredentials.length === 0) {
              <p style="margin: 0; color: var(--gl-color-text-muted); font-size: var(--gl-font-size-sm);">
                {{ translate.instant('credentials.list.complianceEmpty', { employeeName: c.employeeName, jobCode: c.jobCode }) }}
              </p>
            } @else {
              <div class="contract-list__table-wrap">
                <table class="contract-list__table">
                  <thead>
                    <tr>
                      <th>{{ 'credentials.list.colRequiredCredential' | translate }}</th>
                      <th>{{ 'credentials.list.colCompliant' | translate }}</th>
                      <th>{{ 'credentials.list.colGapReason' | translate }}</th>
                      <th>{{ 'credentials.list.colHeldExpiry' | translate }}</th>
                    </tr>
                  </thead>
                  <tbody>
                    @for (item of c.requiredCredentials; track item.credentialCategory) {
                      <tr>
                        <td>{{ categoryLabel(item.credentialCategory) }}</td>
                        <td>{{ (item.isCompliant ? 'credentials.list.yes' : 'credentials.list.no') | translate }}</td>
                        <td>{{ gapReasonLabel(item.gapReason) || '—' }}</td>
                        <td>{{ item.heldCredentialExpiryDate ?? '—' }}</td>
                      </tr>
                    }
                  </tbody>
                </table>
              </div>
            }
          }
        </section>

        <p-table [value]="credentials()" [loading]="loading()" [rowHover]="true">
          <ng-template #header>
            <tr>
              <th>{{ 'credentials.list.employee' | translate }}</th>
              <th>{{ 'credentials.list.category' | translate }}</th>
              <th>{{ 'credentials.list.number' | translate }}</th>
              <th>{{ 'credentials.list.issuer' | translate }}</th>
              <th>{{ 'credentials.list.expiry' | translate }}</th>
              <th>{{ 'credentials.list.version' | translate }}</th>
              <th>{{ 'common.status' | translate }}</th>
            </tr>
          </ng-template>
          <ng-template #body let-cred>
            <tr (click)="edit(cred)" class="contract-list__row">
              <td>{{ cred.employeeName }} ({{ cred.employeeNumber }})</td>
              <td>{{ categoryLabel(cred.category) }}</td>
              <td class="contract-list__code">{{ cred.credentialNumber }}</td>
              <td>{{ cred.issuingAuthority }}</td>
              <td>{{ cred.expiryDate ?? '—' }}</td>
              <td>{{ translate.instant('credentials.list.versionLabel', { version: cred.version }) }}</td>
              <td>
                <span class="contract-list__badge" [class]="'contract-list__badge--' + badgeTone(cred.status)">{{ statusLabel(cred.status) }}</span>
              </td>
            </tr>
          </ng-template>
          <ng-template #emptymessage>
            <tr><td colspan="7" class="contract-list__loading">{{ 'credentials.list.noResults' | translate }}</td></tr>
          </ng-template>
        </p-table>

        @if (totalCount() > 0) {
          <div class="contract-list__pager">
            <gl-button variant="secondary" [disabled]="pageNumber() === 1" (pressed)="previousPage()">{{ 'common.previous' | translate }}</gl-button>
            <span class="contract-list__pager-label">{{ translate.instant('common.pageOf', { page: pageNumber(), total: totalPages() }) }}</span>
            <gl-button variant="secondary" [disabled]="pageNumber() >= totalPages()" (pressed)="nextPage()">{{ 'common.next' | translate }}</gl-button>
          </div>
        }
      </div>
    </gl-app-shell-layout>
  `,
  styleUrl: '../requisitions/requisition-list.page.scss',
})
export class CredentialListPage {
  private readonly credentialService = inject(CredentialService);
  private readonly employeeService = inject(EmployeeService);
  private readonly toastService = inject(ToastService);
  private readonly router = inject(Router);
  protected readonly translate = inject(TranslateService);
  protected readonly badgeTone = statusBadgeTone;

  protected readonly statusOptions = computed(() => {
    this.translate.currentLang();
    return CREDENTIAL_STATUSES.map((s) => ({ value: s.name, label: this.translate.instant(`credentials.verificationStatuses.${s.translationKey}`) }));
  });
  protected readonly credentials = signal<Credential[]>([]);
  protected readonly status = signal<string | null>(null);
  protected readonly loading = signal(false);
  protected readonly pageNumber = signal(1);
  protected readonly totalCount = signal(0);
  protected readonly totalPages = signal(1);
  protected readonly showingExpiring = signal(false);
  protected expiringWithinDaysInput = 90;

  protected readonly employees = signal<Employee[]>([]);
  protected readonly complianceEmployeeId = signal<string | null>(null);
  protected readonly compliance = signal<EmployeeCredentialCompliance | null>(null);
  protected readonly complianceLoading = signal(false);

  constructor() {
    this.employeeService.list(null, null, null, false, 1, 200).subscribe((page) => this.employees.set([...page.items]));
    this.load();
  }

  protected categoryLabel(category: string): string {
    const match = CREDENTIAL_CATEGORIES.find((c) => c.name === category);
    return match ? this.translate.instant(`privileges.credentialCategories.${match.translationKey}`) : category;
  }

  protected statusLabel(status: string): string {
    const match = CREDENTIAL_STATUSES.find((s) => s.name === status);
    return match ? this.translate.instant(`credentials.verificationStatuses.${match.translationKey}`) : status;
  }

  protected gapReasonLabel(reason: string | null): string {
    if (!reason) {
      return '';
    }

    if (reason === 'Missing') {
      return this.translate.instant('credentials.list.gapMissing');
    }

    if (reason === 'Expired') {
      return this.translate.instant('credentials.list.gapExpired');
    }

    return reason;
  }

  protected checkCompliance(): void {
    const employeeId = this.complianceEmployeeId();

    if (!employeeId) {
      return;
    }

    this.complianceLoading.set(true);

    this.employeeService.getCredentialCompliance(employeeId).subscribe({
      next: (result) => {
        this.compliance.set(result);
        this.complianceLoading.set(false);
      },
      error: (err) => {
        this.toastService.error(err?.title ?? this.translate.instant('credentials.toast.complianceFailed'));
        this.complianceLoading.set(false);
      },
    });
  }

  protected onStatusChange(value: string | null | undefined): void {
    this.status.set(value ?? null);
    this.pageNumber.set(1);
    this.showingExpiring.set(false);
    this.load();
  }

  protected loadExpiring(): void {
    if (!this.expiringWithinDaysInput) {
      return;
    }

    this.showingExpiring.set(true);
    this.pageNumber.set(1);
    this.loading.set(true);

    this.credentialService.expiring(this.expiringWithinDaysInput, this.pageNumber(), PAGE_SIZE).subscribe({
      next: (page) => {
        this.credentials.set([...page.items]);
        this.totalCount.set(page.totalCount);
        this.totalPages.set(Math.max(page.totalPages, 1));
        this.loading.set(false);
      },
      error: () => {
        this.toastService.error(this.translate.instant('credentials.toast.loadExpiringFailed'));
        this.loading.set(false);
      },
    });
  }

  protected clearExpiring(): void {
    this.showingExpiring.set(false);
    this.pageNumber.set(1);
    this.load();
  }

  protected previousPage(): void {
    if (this.pageNumber() > 1) {
      this.pageNumber.update((page) => page - 1);

      if (this.showingExpiring()) {
        this.loadExpiring();
      } else {
        this.load();
      }
    }
  }

  protected nextPage(): void {
    if (this.pageNumber() < this.totalPages()) {
      this.pageNumber.update((page) => page + 1);

      if (this.showingExpiring()) {
        this.loadExpiring();
      } else {
        this.load();
      }
    }
  }

  protected edit(cred: Credential): void {
    this.router.navigate(['/credentials', cred.id]);
  }

  private load(): void {
    this.loading.set(true);

    this.credentialService.list(null, null, this.status(), true, this.pageNumber(), PAGE_SIZE).subscribe({
      next: (page) => {
        this.credentials.set([...page.items]);
        this.totalCount.set(page.totalCount);
        this.totalPages.set(Math.max(page.totalPages, 1));
        this.loading.set(false);
      },
      error: () => {
        this.toastService.error(this.translate.instant('credentials.toast.loadFailed'));
        this.loading.set(false);
      },
    });
  }
}
