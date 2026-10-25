import { ChangeDetectionStrategy, Component, computed, inject, signal } from '@angular/core';
import { Router, RouterLink } from '@angular/router';
import {
  AppShellLayoutComponent, ButtonComponent, DataTableCellDirective, DataTableComponent, DataTableFiltersDirective,
  statusBadgeTone, ToastService, type DataTableColumn,
} from '@greenland/his-shared';
import { TranslatePipe, TranslateService } from '@ngx-translate/core';
import { FormsModule } from '@angular/forms';
import { SelectModule } from 'primeng/select';
import { HrNavComponent } from '../shared/hr-nav.component';
import { REQUISITION_PRIORITIES, REQUISITION_STATUS_TRANSLATION_KEYS, REQUISITION_STATUSES, REQUISITION_TYPES, Requisition } from './requisition.models';
import { RequisitionService } from './requisition.service';

const PAGE_SIZE = 20;

@Component({
  selector: 'his-hr-requisition-list-page',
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
          [items]="requisitions()"
          [columns]="columns()"
          [loading]="loading()"
          [totalCount]="totalCount()"
          [pageSize]="pageSize"
          [pageIndex]="pageNumber() - 1"
          [clickableRows]="true"
          [rowKey]="'id'"
          [title]="'requisitions.list.title' | translate"
          [showFiltersButton]="true"
          [activeFilterSummary]="activeFilterSummary()"
          (clearFilters)="clearFilters()"
          (pageChange)="onPageChange($event)"
          (rowClick)="edit($event)"
        >
          <gl-button toolbar-actions routerLink="/requisitions/new">{{ 'requisitions.list.new' | translate }}</gl-button>
          <ng-template glFilters>
            <label class="contract-list__field" for="requisition-status-filter">
              {{ 'common.status' | translate }}
              <p-select
                inputId="requisition-status-filter"
                [options]="statusOptions()"
                optionLabel="label"
                optionValue="value"
                [ngModel]="status()"
                (ngModelChange)="onStatusChange($event)"
                [placeholder]="'requisitions.list.allStatuses' | translate"
                [showClear]="true"
                fluid
              />
            </label>
          </ng-template>
          <ng-template glCell="status" let-req>
            <span class="contract-list__badge" [class]="'contract-list__badge--' + badgeTone(req.status)">{{ statusLabel(req.status) }}</span>
          </ng-template>
        </gl-data-table>
      </div>
    </gl-app-shell-layout>
  `,
  styleUrl: './requisition-list.page.scss',
})
export class RequisitionListPage {
  private readonly requisitionService = inject(RequisitionService);
  private readonly toastService = inject(ToastService);
  private readonly router = inject(Router);
  protected readonly translate = inject(TranslateService);
  protected readonly badgeTone = statusBadgeTone;

  protected readonly statusOptions = computed(() => {
    this.translate.currentLang();
    return REQUISITION_STATUSES.map((s) => ({
      value: s,
      label: this.translate.instant(`requisitions.statuses.${REQUISITION_STATUS_TRANSLATION_KEYS[s] ?? s}`),
    }));
  });
  protected readonly requisitions = signal<Requisition[]>([]);
  protected readonly status = signal<string | null>(null);
  protected readonly loading = signal(false);
  protected readonly pageNumber = signal(1);
  protected readonly totalCount = signal(0);
  protected readonly pageSize = PAGE_SIZE;

  protected readonly activeFilterSummary = computed(() => {
    const status = this.status();
    return status ? [this.statusLabel(status)] : [];
  });

  protected readonly columns = computed<DataTableColumn<Requisition>[]>(() => {
    this.translate.currentLang();
    return [
      { key: 'number', header: this.translate.instant('requisitions.list.columnNumber'), alwaysVisible: true, cell: (row) => row.requisitionNumber },
      { key: 'position', header: this.translate.instant('requisitions.list.columnPosition'), cell: (row) => `${row.positionCode} (${row.jobName})` },
      { key: 'type', header: this.translate.instant('common.type'), cell: (row) => this.requisitionTypeLabel(row.requisitionType) },
      { key: 'hiringManager', header: this.translate.instant('requisitions.list.columnHiringManager'), cell: (row) => row.hiringManagerName },
      { key: 'priority', header: this.translate.instant('requisitions.list.columnPriority'), cell: (row) => this.priorityLabel(row.priority) },
      { key: 'vacancies', header: this.translate.instant('requisitions.list.columnVacancies'), cell: (row) => `${row.filledCount} / ${row.vacancyCount}` },
      { key: 'status', header: this.translate.instant('common.status'), exportable: false },
    ];
  });

  constructor() {
    this.load();
  }

  protected requisitionTypeLabel(name: string): string {
    const type = REQUISITION_TYPES.find((t) => t.name === name);
    return type ? this.translate.instant(`requisitions.types.${type.translationKey}`) : name;
  }

  protected priorityLabel(name: string): string {
    const priority = REQUISITION_PRIORITIES.find((p) => p.name === name);
    return priority ? this.translate.instant(`requisitions.priorities.${priority.translationKey}`) : name;
  }

  protected statusLabel(name: string): string {
    const key = REQUISITION_STATUS_TRANSLATION_KEYS[name];
    return key ? this.translate.instant(`requisitions.statuses.${key}`) : name;
  }

  protected onStatusChange(value: string | null | undefined): void {
    this.status.set(value ?? null);
    this.pageNumber.set(1);
    this.load();
  }

  protected clearFilters(): void {
    this.status.set(null);
    this.pageNumber.set(1);
    this.load();
  }

  protected onPageChange(pageIndex: number): void {
    this.pageNumber.set(pageIndex + 1);
    this.load();
  }

  protected edit(req: Requisition): void {
    this.router.navigate(['/requisitions', req.id]);
  }

  private load(): void {
    this.loading.set(true);

    this.requisitionService.list(this.status(), null, this.pageNumber(), PAGE_SIZE).subscribe({
      next: (page) => {
        this.requisitions.set([...page.items]);
        this.totalCount.set(page.totalCount);
        this.loading.set(false);
      },
      error: () => {
        this.toastService.error(this.translate.instant('requisitions.toast.loadFailed'));
        this.loading.set(false);
      },
    });
  }
}
