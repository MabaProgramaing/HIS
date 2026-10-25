import { ChangeDetectionStrategy, Component, computed, inject, signal } from '@angular/core';
import { Router, RouterLink } from '@angular/router';
import {
  AppShellLayoutComponent, ButtonComponent, DataTableCellDirective, DataTableComponent, DataTableFiltersDirective,
  InputComponent, statusBadgeTone, ToastService, type DataTableColumn,
} from '@greenland/his-shared';
import { FormsModule } from '@angular/forms';
import { TranslatePipe, TranslateService } from '@ngx-translate/core';
import { SelectModule } from 'primeng/select';
import { HrNavComponent } from '../shared/hr-nav.component';
import { Employee, EmployeeCredentialCompliance } from '../employees/employee.models';
import { EmployeeService } from '../employees/employee.service';
import { CREDENTIAL_CATEGORIES, CREDENTIAL_STATUSES, Credential } from './credential.models';
import { CredentialService } from './credential.service';

const PAGE_SIZE = 20;

@Component({
  selector: 'his-hr-credential-list-page',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [
    AppShellLayoutComponent, ButtonComponent, InputComponent, FormsModule, RouterLink, SelectModule,
    DataTableCellDirective, DataTableComponent, DataTableFiltersDirective, HrNavComponent, TranslatePipe,
  ],
  template: `
    <gl-app-shell-layout [showThemeToggle]="true">
      <div gl-sidebar-nav>
        <his-hr-nav />
      </div>

      <div class="contract-list">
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

        <gl-data-table
          [items]="credentials()"
          [columns]="columns()"
          [loading]="loading()"
          [totalCount]="totalCount()"
          [pageSize]="pageSize"
          [pageIndex]="pageNumber() - 1"
          [clickableRows]="true"
          [rowKey]="'id'"
          [title]="'credentials.list.title' | translate"
          [showFiltersButton]="true"
          [activeFilterSummary]="filterSummary()"
          (clearFilters)="status.set(null); clearExpiring()"
          (pageChange)="onPageChange($event)"
          (rowClick)="edit($event)"
        >
          <gl-button toolbar-actions routerLink="/credentials/new">{{ 'credentials.list.new' | translate }}</gl-button>
          <ng-template glFilters>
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
          </ng-template>
          <ng-template glCell="employee" let-cred>{{ cred.employeeName }} ({{ cred.employeeNumber }})</ng-template>
          <ng-template glCell="status" let-cred>
            <span class="contract-list__badge" [class]="'contract-list__badge--' + badgeTone(cred.status)">{{ statusLabel(cred.status) }}</span>
          </ng-template>
        </gl-data-table>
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
  protected readonly showingExpiring = signal(false);
  protected expiringWithinDaysInput = 90;
  protected readonly pageSize = PAGE_SIZE;

  protected readonly filterSummary = computed(() => {
    const summary: string[] = [];
    const statusValue = this.status();
    if (statusValue) summary.push(this.statusLabel(statusValue));
    if (this.showingExpiring()) summary.push(this.translate.instant('credentials.list.showExpiring') + ` (${this.expiringWithinDaysInput}d)`);
    return summary;
  });

  protected readonly columns = computed<DataTableColumn<Credential>[]>(() => {
    this.translate.currentLang();
    return [
      { key: 'employee', header: this.translate.instant('credentials.list.employee'), alwaysVisible: true },
      { key: 'category', header: this.translate.instant('credentials.list.category'), cell: (row) => this.categoryLabel(row.category) },
      { key: 'number', header: this.translate.instant('credentials.list.number'), cell: (row) => row.credentialNumber },
      { key: 'issuer', header: this.translate.instant('credentials.list.issuer'), cell: (row) => row.issuingAuthority },
      { key: 'expiry', header: this.translate.instant('credentials.list.expiry'), cell: (row) => row.expiryDate ?? '—' },
      { key: 'version', header: this.translate.instant('credentials.list.version'), cell: (row) => this.translate.instant('credentials.list.versionLabel', { version: row.version }) },
      { key: 'status', header: this.translate.instant('common.status'), exportable: false },
    ];
  });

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

  protected onPageChange(pageIndex: number): void {
    this.pageNumber.set(pageIndex + 1);

    if (this.showingExpiring()) {
      this.loadExpiring();
    } else {
      this.load();
    }
  }

  protected edit(cred: Credential): void {
    this.router.navigate(['/credentials', cred.id]);
  }

  protected load(): void {
    this.loading.set(true);

    this.credentialService.list(null, null, this.status(), true, this.pageNumber(), PAGE_SIZE).subscribe({
      next: (page) => {
        this.credentials.set([...page.items]);
        this.totalCount.set(page.totalCount);
        this.loading.set(false);
      },
      error: () => {
        this.toastService.error(this.translate.instant('credentials.toast.loadFailed'));
        this.loading.set(false);
      },
    });
  }
}
