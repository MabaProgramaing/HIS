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
import { CheckboxModule } from 'primeng/checkbox';
import { WorkflowNavComponent } from '../shared/workflow-nav.component';
import { WorkflowApiService } from '../shared/workflow-api.service';
import { WorkflowTask, WorkflowTaskStatus, WorkflowTaskType } from '../shared/workflow.models';

const PAGE_SIZE = 25;

/**
 * The unified cross-module inbox (spec §28): every task and approval assigned to the current
 * user, filterable by status/type/overdue. A row opens the task detail where decisions happen.
 */
@Component({
  selector: 'his-workflow-task-inbox-page',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [
    AppShellLayoutComponent, DatePipe, FormsModule,
    DataTableCellDirective, DataTableComponent, DataTableFiltersDirective, TagModule, SelectModule, CheckboxModule, WorkflowNavComponent, TranslatePipe,
  ],
  template: `
    <gl-app-shell-layout>
      <div gl-sidebar-nav>
        <his-workflow-nav />
      </div>

      <div class="task-inbox">
        <gl-data-table
          [items]="tasks()"
          [columns]="columns()"
          [loading]="loading()"
          [totalCount]="totalCount()"
          [pageSize]="pageSize"
          [pageIndex]="pageNumber() - 1"
          [clickableRows]="true"
          [rowKey]="'id'"
          [title]="'inbox.title' | translate"
          [showFiltersButton]="true"
          [activeFilterSummary]="activeFilterSummary()"
          (clearFilters)="clearFilters()"
          (pageChange)="onPageChange($event)"
          (rowClick)="openTask($event)"
        >
          <ng-template glFilters>
            <label class="task-inbox__filter" for="statusFilter">
              <span class="task-inbox__filter-label">{{ 'common.status' | translate }}</span>
              <p-select
                inputId="statusFilter"
                [options]="statusOptions()"
                optionLabel="label"
                optionValue="value"
                [ngModel]="status()"
                (ngModelChange)="status.set($event); reload(1)"
                [showClear]="true"
                [placeholder]="'common.allStatuses' | translate"
              />
            </label>
            <label class="task-inbox__filter" for="typeFilter">
              <span class="task-inbox__filter-label">{{ 'common.type' | translate }}</span>
              <p-select
                inputId="typeFilter"
                [options]="typeOptions()"
                optionLabel="label"
                optionValue="value"
                [ngModel]="taskType()"
                (ngModelChange)="taskType.set($event); reload(1)"
                [showClear]="true"
                [placeholder]="'common.allTypes' | translate"
              />
            </label>
            <label class="task-inbox__checkbox" for="overdueFilter">
              <p-checkbox
                inputId="overdueFilter"
                [binary]="true"
                [ngModel]="overdueOnly()"
                (ngModelChange)="overdueOnly.set($event); reload(1)"
              />
              <span>{{ 'inbox.overdueOnly' | translate }}</span>
            </label>
          </ng-template>
          <ng-template glCell="priority" let-task>
            <p-tag
              [severity]="task.priority === 'Critical' ? 'danger' : task.priority === 'High' ? 'warn' : 'info'"
              [value]="'enums.priority.' + task.priority | translate"
            />
          </ng-template>
          <ng-template glCell="status" let-task>
            <p-tag [severity]="statusSeverity(task)" [value]="'enums.taskStatus.' + task.status | translate" />
          </ng-template>
          <ng-template glCell="due" let-task>
            <span [class.task-inbox__overdue]="isOverdue(task)">
              {{ task.dueAt ? (task.dueAt | date: 'MMM d, HH:mm') : ('common.none' | translate) }}
            </span>
          </ng-template>
        </gl-data-table>
      </div>
    </gl-app-shell-layout>
  `,
})
export class TaskInboxPage {
  private readonly workflowApi = inject(WorkflowApiService);
  private readonly toastService = inject(ToastService);
  private readonly router = inject(Router);
  private readonly translate = inject(TranslateService);

  protected readonly tasks = signal<WorkflowTask[]>([]);
  protected readonly loading = signal(true);
  protected readonly pageNumber = signal(1);
  protected readonly totalCount = signal(0);
  protected readonly pageSize = PAGE_SIZE;

  protected readonly status = signal<WorkflowTaskStatus | null>('Assigned');
  protected readonly taskType = signal<WorkflowTaskType | null>(null);
  protected readonly overdueOnly = signal(false);

  private readonly statusValues: WorkflowTaskStatus[] = ['Assigned', 'Claimed', 'Completed', 'Cancelled'];
  private readonly typeValues: WorkflowTaskType[] = ['Approval', 'HumanTask'];

  // Reading currentLang() makes the option labels re-translate when the language switches.
  protected readonly statusOptions = computed(() => {
    this.translate.currentLang();
    return this.statusValues.map((value) => ({ label: this.translate.instant('enums.taskStatus.' + value), value }));
  });
  protected readonly typeOptions = computed(() => {
    this.translate.currentLang();
    return this.typeValues.map((value) => ({ label: this.translate.instant('enums.taskType.' + value), value }));
  });

  protected readonly activeFilterSummary = computed(() => {
    const summary: string[] = [];
    const status = this.status();
    const taskType = this.taskType();
    if (status) summary.push(this.translate.instant('enums.taskStatus.' + status));
    if (taskType) summary.push(this.translate.instant('enums.taskType.' + taskType));
    if (this.overdueOnly()) summary.push(this.translate.instant('inbox.overdueOnly'));
    return summary;
  });

  protected readonly columns = computed<DataTableColumn<WorkflowTask>[]>(() => {
    this.translate.currentLang();
    return [
      { key: 'task', header: this.translate.instant('inbox.columns.task'), alwaysVisible: true, cell: (row) => row.title },
      { key: 'workflow', header: this.translate.instant('inbox.columns.workflow'), cell: (row) => row.definitionName },
      { key: 'module', header: this.translate.instant('inbox.columns.module'), cell: (row) => this.translate.instant('enums.module.' + row.sourceModule) },
      { key: 'type', header: this.translate.instant('common.type'), cell: (row) => this.translate.instant('enums.taskType.' + row.taskType) },
      { key: 'priority', header: this.translate.instant('inbox.columns.priority'), exportable: false },
      { key: 'status', header: this.translate.instant('common.status'), exportable: false },
      { key: 'due', header: this.translate.instant('inbox.columns.due'), exportable: false },
    ];
  });

  constructor() {
    this.reload(1);
  }

  protected reload(page: number): void {
    this.loading.set(true);
    this.workflowApi
      .listMyTasks({
        status: this.status() ?? undefined,
        taskType: this.taskType() ?? undefined,
        overdueOnly: this.overdueOnly(),
        pageNumber: page,
        pageSize: this.pageSize,
      })
      .subscribe({
        next: (result) => {
          this.tasks.set([...result.items]);
          this.pageNumber.set(result.pageNumber);
          this.totalCount.set(result.totalCount);
          this.loading.set(false);
        },
        error: () => {
          this.toastService.error(this.translate.instant('inbox.loadFailed'));
          this.loading.set(false);
        },
      });
  }

  protected onPageChange(pageIndex: number): void {
    this.reload(pageIndex + 1);
  }

  protected clearFilters(): void {
    this.status.set(null);
    this.taskType.set(null);
    this.overdueOnly.set(false);
    this.reload(1);
  }

  protected openTask(task: WorkflowTask): void {
    this.router.navigate(['/tasks', task.id]);
  }

  protected statusSeverity(task: WorkflowTask): 'success' | 'info' | 'warn' | 'danger' | 'secondary' {
    switch (task.status) {
      case 'Completed': return 'success';
      case 'Cancelled': case 'Expired': return 'secondary';
      case 'Claimed': return 'warn';
      default: return 'info';
    }
  }

  protected isOverdue(task: WorkflowTask): boolean {
    return !!task.dueAt && task.status !== 'Completed' && task.status !== 'Cancelled'
      && new Date(task.dueAt).getTime() < Date.now();
  }
}
