import { ChangeDetectionStrategy, Component, computed, inject, signal } from '@angular/core';
import { Router, RouterLink } from '@angular/router';
import {
  AppShellLayoutComponent, ButtonComponent, DataTableCellDirective, DataTableComponent, DataTableFiltersDirective,
  statusBadgeTone, ToastService, type DataTableColumn,
} from '@greenland/his-shared';
import { TranslatePipe, TranslateService } from '@ngx-translate/core';
import { SelectModule } from 'primeng/select';
import { FormsModule } from '@angular/forms';
import { HrNavComponent } from '../shared/hr-nav.component';
import { CONTRACT_STATUSES, CONTRACT_TYPES, Contract } from './contract.models';
import { ContractService } from './contract.service';

const PAGE_SIZE = 20;

type ContractRow = Contract & { statusLabel: string; contractTypeLabel: string };

@Component({
  selector: 'his-hr-contract-list-page',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [
    AppShellLayoutComponent, ButtonComponent, FormsModule, RouterLink, SelectModule,
    DataTableCellDirective, DataTableComponent, DataTableFiltersDirective, HrNavComponent, TranslatePipe,
  ],
  template: `
    <gl-app-shell-layout [showThemeToggle]="true">
      <div gl-sidebar-nav>
        <his-hr-nav />
      </div>

      <div class="contract-list">
        <gl-data-table
          [items]="contractRows()"
          [columns]="columns()"
          [loading]="loading()"
          [totalCount]="totalCount()"
          [pageSize]="pageSize"
          [pageIndex]="pageNumber() - 1"
          [clickableRows]="true"
          [rowKey]="'id'"
          [title]="'contracts.list.title' | translate"
          [showFiltersButton]="true"
          [activeFilterSummary]="activeFilterSummary()"
          (clearFilters)="clearAllFilters()"
          (pageChange)="onPageChange($event)"
          (rowClick)="edit($event)"
        >
          <gl-button toolbar-actions routerLink="/contracts/new">{{ 'contracts.list.new' | translate }}</gl-button>
          <ng-template glFilters>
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
          </ng-template>
          <ng-template glCell="status" let-contract>
            <span class="contract-list__badge" [class]="'contract-list__badge--' + badgeTone(contract.status)">{{ contract.statusLabel }}</span>
          </ng-template>
        </gl-data-table>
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
  protected readonly showingExpiring = signal(false);
  protected readonly pageSize = PAGE_SIZE;

  protected readonly activeFilterSummary = computed(() => {
    const summary: string[] = [];
    const status = this.status();
    if (status) {
      const option = this.statusOptions().find((o) => o.value === status);
      if (option) summary.push(option.label);
    }
    if (this.showingExpiring()) summary.push(this.translate.instant('contracts.list.showExpiring'));
    return summary;
  });

  protected readonly columns = computed<DataTableColumn<ContractRow>[]>(() => {
    this.translate.currentLang();
    return [
      { key: 'number', header: this.translate.instant('contracts.list.columnNumber'), alwaysVisible: true, cell: (row) => row.contractNumber },
      { key: 'employee', header: this.translate.instant('contracts.list.columnEmployee'), cell: (row) => `${row.employeeName} (${row.employeeNumber})` },
      { key: 'type', header: this.translate.instant('common.type'), cell: (row) => row.contractTypeLabel },
      {
        key: 'version',
        header: this.translate.instant('contracts.list.columnVersion'),
        cell: (row) => this.translate.instant('contracts.list.versionLabel', { version: row.version }),
      },
      { key: 'start', header: this.translate.instant('contracts.list.columnStart'), cell: (row) => row.startDate },
      { key: 'end', header: this.translate.instant('contracts.list.columnEnd'), cell: (row) => row.endDate ?? '—' },
      { key: 'status', header: this.translate.instant('common.status'), exportable: false },
    ];
  });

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

  protected clearAllFilters(): void {
    this.status.set(null);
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

  protected edit(contract: Contract): void {
    this.router.navigate(['/contracts', contract.id]);
  }

  private load(): void {
    this.loading.set(true);

    this.contractService.list(null, this.status(), null, this.pageNumber(), PAGE_SIZE).subscribe({
      next: (page) => {
        this.contracts.set([...page.items]);
        this.totalCount.set(page.totalCount);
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
