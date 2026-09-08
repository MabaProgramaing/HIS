import { ChangeDetectionStrategy, Component, computed, inject, signal } from '@angular/core';
import { Router, RouterLink } from '@angular/router';
import { AppShellLayoutComponent, ButtonComponent, statusBadgeTone, ToastService } from '@greenland/his-shared';
import { TranslatePipe, TranslateService } from '@ngx-translate/core';
import { SelectModule } from 'primeng/select';
import { TableModule } from 'primeng/table';
import { FormsModule } from '@angular/forms';
import { HrNavComponent } from '../shared/hr-nav.component';
import { CONTRACT_STATUSES, CONTRACT_TYPES, Contract } from './contract.models';
import { ContractService } from './contract.service';

const PAGE_SIZE = 20;

@Component({
  selector: 'his-hr-contract-list-page',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [AppShellLayoutComponent, ButtonComponent, FormsModule, RouterLink, SelectModule, TableModule, HrNavComponent, TranslatePipe],
  template: `
    <gl-app-shell-layout [showThemeToggle]="true">
      <div gl-sidebar-nav>
        <his-hr-nav />
      </div>

      <div class="contract-list">
        <header class="contract-list__header">
          <h1>{{ 'contracts.list.title' | translate }}</h1>
          <gl-button routerLink="/contracts/new">{{ 'contracts.list.new' | translate }}</gl-button>
        </header>

        <div class="contract-list__filters">
          <label class="contract-list__field" for="contract-status-filter">
            {{ 'common.status' | translate }}
            <p-select
              inputId="contract-status-filter"
              [options]="statusOptions()"
              optionLabel="label"
              optionValue="value"
              [ngModel]="status()"
              (ngModelChange)="onStatusChange($event)"
              [placeholder]="'contracts.list.allStatuses' | translate"
              [showClear]="true"
              fluid
            />
          </label>

          <gl-button variant="secondary" (pressed)="loadExpiring()">{{ 'contracts.list.showExpiring' | translate }}</gl-button>
          @if (showingExpiring()) {
            <gl-button variant="secondary" (pressed)="clearExpiring()">{{ 'contracts.list.clear' | translate }}</gl-button>
          }
        </div>

        <p-table [value]="contractRows()" [loading]="loading()" [rowHover]="true">
          <ng-template #header>
            <tr>
              <th>{{ 'contracts.list.columnNumber' | translate }}</th>
              <th>{{ 'contracts.list.columnEmployee' | translate }}</th>
              <th>{{ 'common.type' | translate }}</th>
              <th>{{ 'contracts.list.columnVersion' | translate }}</th>
              <th>{{ 'contracts.list.columnStart' | translate }}</th>
              <th>{{ 'contracts.list.columnEnd' | translate }}</th>
              <th>{{ 'common.status' | translate }}</th>
            </tr>
          </ng-template>
          <ng-template #body let-contract>
            <tr (click)="edit(contract)" class="contract-list__row">
              <td class="contract-list__code">{{ contract.contractNumber }}</td>
              <td>{{ contract.employeeName }} ({{ contract.employeeNumber }})</td>
              <td>{{ contract.contractTypeLabel }}</td>
              <td>{{ translate.instant('contracts.list.versionLabel', { version: contract.version }) }}</td>
              <td>{{ contract.startDate }}</td>
              <td>{{ contract.endDate ?? '—' }}</td>
              <td>
                <span class="contract-list__badge" [class]="'contract-list__badge--' + badgeTone(contract.status)">{{ contract.statusLabel }}</span>
              </td>
            </tr>
          </ng-template>
          <ng-template #emptymessage>
            <tr><td colspan="7" class="contract-list__loading">{{ 'contracts.list.noResults' | translate }}</td></tr>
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
  styleUrl: './contract-list.page.scss',
})
export class ContractListPage {
  private readonly contractService = inject(ContractService);
  private readonly toastService = inject(ToastService);
  private readonly router = inject(Router);
  protected readonly translate = inject(TranslateService);

  protected readonly badgeTone = statusBadgeTone;

  protected readonly statusOptions = computed(() => {
    this.translate.currentLang();
    return CONTRACT_STATUSES.map((s) => ({ label: this.translate.instant(`contracts.statuses.${s.translationKey}`), value: s.name }));
  });
  protected readonly contracts = signal<Contract[]>([]);
  protected readonly contractRows = computed(() => {
    this.translate.currentLang();
    return this.contracts().map((c) => ({
      ...c,
      statusLabel: this.lookupLabel(CONTRACT_STATUSES, c.status, 'contracts.statuses'),
      contractTypeLabel: this.lookupLabel(CONTRACT_TYPES, c.contractType, 'contracts.types'),
    }));
  });
  protected readonly status = signal<string | null>(null);
  protected readonly loading = signal(false);
  protected readonly pageNumber = signal(1);
  protected readonly totalCount = signal(0);
  protected readonly totalPages = signal(1);
  protected readonly showingExpiring = signal(false);

  constructor() {
    this.load();
  }

  protected onStatusChange(value: string | null | undefined): void {
    this.status.set(value ?? null);
    this.pageNumber.set(1);
    this.showingExpiring.set(false);
    this.load();
  }

  protected loadExpiring(): void {
    this.showingExpiring.set(true);
    this.pageNumber.set(1);
    this.loading.set(true);

    this.contractService.expiring(90, this.pageNumber(), PAGE_SIZE).subscribe({
      next: (page) => {
        this.contracts.set([...page.items]);
        this.totalCount.set(page.totalCount);
        this.totalPages.set(Math.max(page.totalPages, 1));
        this.loading.set(false);
      },
      error: () => {
        this.toastService.error(this.translate.instant('contracts.toast.loadExpiringFailed'));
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

  protected edit(contract: Contract): void {
    this.router.navigate(['/contracts', contract.id]);
  }

  private load(): void {
    this.loading.set(true);

    this.contractService.list(null, this.status(), null, this.pageNumber(), PAGE_SIZE).subscribe({
      next: (page) => {
        this.contracts.set([...page.items]);
        this.totalCount.set(page.totalCount);
        this.totalPages.set(Math.max(page.totalPages, 1));
        this.loading.set(false);
      },
      error: () => {
        this.toastService.error(this.translate.instant('contracts.toast.loadFailed'));
        this.loading.set(false);
      },
    });
  }

  private lookupLabel(entries: ReadonlyArray<{ name: string; translationKey: string }>, name: string, namespace: string): string {
    const match = entries.find((e) => e.name === name);
    return match ? this.translate.instant(`${namespace}.${match.translationKey}`) : name;
  }
}
