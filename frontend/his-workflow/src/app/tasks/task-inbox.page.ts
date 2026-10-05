import { ChangeDetectionStrategy, Component, computed, inject, signal } from '@angular/core';
import { DatePipe } from '@angular/common';
import { FormsModule } from '@angular/forms';
import { Router } from '@angular/router';
import { TranslatePipe, TranslateService } from '@ngx-translate/core';
import { AppShellLayoutComponent, ButtonComponent, ToastService } from '@greenland/his-shared';
import { TableModule } from 'primeng/table';
import { TagModule } from 'primeng/tag';
import { SelectModule } from 'primeng/select';
import { CheckboxModule } from 'primeng/checkbox';
import { WorkflowNavComponent } from '../shared/workflow-nav.component';
import { WorkflowApiService } from '../shared/workflow-api.service';
import { WorkflowTask, WorkflowTaskStatus, WorkflowTaskType } from '../shared/workflow.models';

/**
 * The unified cross-module inbox (spec §28): every task and approval assigned to the current
 * user, filterable by status/type/overdue. A row opens the task detail where decisions happen.
 */
@Component({
  selector: 'his-workflow-task-inbox-page',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [
    AppShellLayoutComponent, ButtonComponent, DatePipe, FormsModule,
    TableModule, TagModule, SelectModule, CheckboxModule, WorkflowNavComponent, TranslatePipe,
  ],
  template: `
    <gl-app-shell-layout>
      <div gl-sidebar-nav>
        <his-workflow-nav />
      </div>

      <div class="task-inbox">
        <header class="task-inbox__header">
          <h1>{{ 'inbox.title' | translate }}</h1>
        </header>

        <div class="task-inbox__filters">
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
        </div>

        <p-table [value]="tasks()" [loading]="loading()" [rowHover]="true">
          <ng-template #header>
            <tr>
              <th>{{ 'inbox.columns.task' | translate }}</th>
              <th>{{ 'inbox.columns.workflow' | translate }}</th>
              <th>{{ 'inbox.columns.module' | translate }}</th>
              <th>{{ 'common.type' | translate }}</th>
              <th>{{ 'inbox.columns.priority' | translate }}</th>
              <th>{{ 'common.status' | translate }}</th>
              <th>{{ 'inbox.columns.due' | translate }}</th>
            </tr>
          </ng-template>
          <ng-template #body let-task>
            <tr (click)="openTask(task)" class="task-inbox__row">
              <td>{{ task.title }}</td>
              <td>{{ task.definitionName }}</td>
              <td class="task-inbox__module">{{ 'enums.module.' + task.sourceModule | translate }}</td>
              <td>{{ 'enums.taskType.' + task.taskType | translate }}</td>
              <td>
                <p-tag
                  [severity]="task.priority === 'Critical' ? 'danger' : task.priority === 'High' ? 'warn' : 'info'"
                  [value]="'enums.priority.' + task.priority | translate"
                />
              </td>
              <td>
                <p-tag [severity]="statusSeverity(task)" [value]="'enums.taskStatus.' + task.status | translate" />
              </td>
              <td [class.task-inbox__overdue]="isOverdue(task)">
                {{ task.dueAt ? (task.dueAt | date: 'MMM d, HH:mm') : ('common.none' | translate) }}
              </td>
            </tr>
          </ng-template>
          <ng-template #emptymessage>
            <tr><td colspan="7" class="task-inbox__empty">{{ 'inbox.empty' | translate }}</td></tr>
          </ng-template>
        </p-table>

        <footer class="task-inbox__pager">
          <gl-button variant="ghost" [disabled]="pageNumber() <= 1" (click)="reload(pageNumber() - 1)">
            {{ 'common.previous' | translate }}
          </gl-button>
          <span>{{ 'common.page' | translate: { page: pageNumber(), total: totalPages() } }}</span>
          <gl-button variant="ghost" [disabled]="pageNumber() >= totalPages()" (click)="reload(pageNumber() + 1)">
            {{ 'common.next' | translate }}
          </gl-button>
        </footer>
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
  protected readonly totalPages = signal(1);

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
      })
      .subscribe({
        next: (result) => {
          this.tasks.set([...result.items]);
          this.pageNumber.set(result.pageNumber);
          this.totalPages.set(Math.max(result.totalPages, 1));
          this.loading.set(false);
        },
        error: () => {
          this.toastService.error(this.translate.instant('inbox.loadFailed'));
          this.loading.set(false);
        },
      });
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
