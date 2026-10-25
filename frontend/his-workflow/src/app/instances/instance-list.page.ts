import { ChangeDetectionStrategy, Component, computed, inject, signal } from '@angular/core';
import { DatePipe } from '@angular/common';
import { FormsModule } from '@angular/forms';
import { Router } from '@angular/router';
import { TranslatePipe, TranslateService } from '@ngx-translate/core';
import {
  AppShellLayoutComponent, DataTableCellDirective, DataTableComponent, DataTableFiltersDirective,
  ToastService, type DataTableColumn,
} from '@greenland/his-shared';
import { TagModule } from 'primeng/tag';
import { SelectModule } from 'primeng/select';
import { WorkflowNavComponent } from '../shared/workflow-nav.component';
import { WorkflowApiService } from '../shared/workflow-api.service';
import { WorkflowInstanceStatus, WorkflowInstanceSummary } from '../shared/workflow.models';

const PAGE_SIZE = 25;

/** Cross-module list of workflow instances; a row opens the instance's steps, tasks and timeline. */
@Component({
  selector: 'his-workflow-instance-list-page',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [
    AppShellLayoutComponent, FormsModule,
    DataTableCellDirective, DataTableComponent, DataTableFiltersDirective, TagModule, SelectModule, TranslatePipe, WorkflowNavComponent,
  ],
  // DatePipe is used from a `columns()` cell callback now (not the template), so it needs its own
  // provider rather than riding along as a standalone-component template import.
  providers: [DatePipe],
  template: `
    <gl-app-shell-layout>
      <div gl-sidebar-nav>
        <his-workflow-nav />
      </div>

      <div class="instance-list">
        <gl-data-table
          [items]="instances()"
          [columns]="columns()"
          [loading]="loading()"
          [totalCount]="totalCount()"
          [pageSize]="pageSize"
          [pageIndex]="pageNumber() - 1"
          [clickableRows]="true"
          [rowKey]="'id'"
          [title]="'instances.title' | translate"
          [showFiltersButton]="true"
          [activeFilterSummary]="activeFilterSummary()"
          (clearFilters)="status.set(null); reload(1)"
          (pageChange)="onPageChange($event)"
          (rowClick)="openInstance($event)"
        >
          <ng-template glFilters>
            <label class="instance-list__filter" for="instanceStatusFilter">
              <span class="instance-list__filter-label">{{ 'common.status' | translate }}</span>
              <p-select
                inputId="instanceStatusFilter"
                [options]="statusOptions()"
                optionLabel="label"
                optionValue="value"
                [ngModel]="status()"
                (ngModelChange)="status.set($event); reload(1)"
                [showClear]="true"
                [placeholder]="'common.allStatuses' | translate"
              />
            </label>
          </ng-template>
          <ng-template glCell="source" let-instance>
            {{ 'enums.module.' + instance.sourceModule | translate }}/{{ instance.sourceEntityType }}/{{ instance.sourceEntityId }}
          </ng-template>
          <ng-template glCell="status" let-instance>
            <p-tag [severity]="statusSeverity(instance.status)" [value]="'enums.instanceStatus.' + instance.status | translate" />
          </ng-template>
        </gl-data-table>
      </div>
    </gl-app-shell-layout>
  `,
})
export class InstanceListPage {
  private readonly workflowApi = inject(WorkflowApiService);
  private readonly toastService = inject(ToastService);
  private readonly router = inject(Router);
  private readonly translate = inject(TranslateService);
  private readonly datePipe = inject(DatePipe);

  protected readonly instances = signal<WorkflowInstanceSummary[]>([]);
  protected readonly loading = signal(true);
  protected readonly pageNumber = signal(1);
  protected readonly totalCount = signal(0);
  protected readonly status = signal<WorkflowInstanceStatus | null>(null);
  protected readonly pageSize = PAGE_SIZE;

  private readonly statuses: WorkflowInstanceStatus[] =
    ['Running', 'Waiting', 'Completed', 'Rejected', 'Cancelled', 'Failed'];

  /** Status filter options with labels in the UI language; reading currentLang() re-renders on a switch. */
  protected readonly statusOptions = computed(() => {
    this.translate.currentLang();
    return this.statuses.map((value) => ({ value, label: this.translate.instant(`enums.instanceStatus.${value}`) }));
  });

  protected readonly activeFilterSummary = computed(() => {
    const status = this.status();
    return status ? [this.translate.instant('enums.instanceStatus.' + status)] : [];
  });

  protected readonly columns = computed<DataTableColumn<WorkflowInstanceSummary>[]>(() => {
    this.translate.currentLang();
    return [
      { key: 'workflow', header: this.translate.instant('instances.columns.workflow'), alwaysVisible: true, cell: (row) => row.definitionName },
      { key: 'source', header: this.translate.instant('instances.columns.source') },
      { key: 'requester', header: this.translate.instant('instances.columns.requester'), cell: (row) => row.initiatorUsername },
      { key: 'status', header: this.translate.instant('common.status') },
      { key: 'currentStep', header: this.translate.instant('instances.columns.currentStep'), cell: (row) => row.currentStepKey ?? this.translate.instant('common.none') },
      {
        key: 'started',
        header: this.translate.instant('instances.columns.started'),
        cell: (row) => this.datePipe.transform(row.startedAt, 'MMM d, HH:mm') ?? '',
      },
      {
        key: 'finished',
        header: this.translate.instant('instances.columns.finished'),
        cell: (row) => (row.completedAt ? (this.datePipe.transform(row.completedAt, 'MMM d, HH:mm') ?? '') : this.translate.instant('common.none')),
      },
    ];
  });

  constructor() {
    this.reload(1);
  }

  protected reload(page: number): void {
    this.loading.set(true);
    this.workflowApi
      .listInstances({ status: this.status() ?? undefined, pageNumber: page, pageSize: this.pageSize })
      .subscribe({
        next: (result) => {
          this.instances.set([...result.items]);
          this.pageNumber.set(result.pageNumber);
          this.totalCount.set(result.totalCount);
          this.loading.set(false);
        },
        error: () => {
          this.toastService.error(this.translate.instant('instances.loadFailed'));
          this.loading.set(false);
        },
      });
  }

  protected onPageChange(pageIndex: number): void {
    this.reload(pageIndex + 1);
  }

  protected openInstance(instance: WorkflowInstanceSummary): void {
    this.router.navigate(['/instances', instance.id]);
  }

  protected statusSeverity(status: WorkflowInstanceStatus): 'success' | 'info' | 'warn' | 'danger' | 'secondary' {
    switch (status) {
      case 'Completed': return 'success';
      case 'Rejected': case 'Failed': return 'danger';
      case 'Cancelled': return 'secondary';
      case 'Waiting': return 'warn';
      default: return 'info';
    }
  }
}
