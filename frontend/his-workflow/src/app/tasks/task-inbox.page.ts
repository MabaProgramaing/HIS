import { ChangeDetectionStrategy, Component, inject, signal } from '@angular/core';
import { DatePipe } from '@angular/common';
import { FormsModule } from '@angular/forms';
import { Router } from '@angular/router';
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
    TableModule, TagModule, SelectModule, CheckboxModule, WorkflowNavComponent,
  ],
  template: `
    <gl-app-shell-layout>
      <div gl-sidebar-nav>
        <his-workflow-nav />
      </div>

      <div class="task-inbox">
        <header class="task-inbox__header">
          <h1>My Inbox</h1>
        </header>

        <div class="task-inbox__filters">
          <label class="task-inbox__filter" for="statusFilter">
            <span class="task-inbox__filter-label">Status</span>
            <p-select
              inputId="statusFilter"
              [options]="statusOptions"
              [ngModel]="status()"
              (ngModelChange)="status.set($event); reload(1)"
              [showClear]="true"
              placeholder="All statuses"
            />
          </label>
          <label class="task-inbox__filter" for="typeFilter">
            <span class="task-inbox__filter-label">Type</span>
            <p-select
              inputId="typeFilter"
              [options]="typeOptions"
              [ngModel]="taskType()"
              (ngModelChange)="taskType.set($event); reload(1)"
              [showClear]="true"
              placeholder="All types"
            />
          </label>
          <label class="task-inbox__checkbox" for="overdueFilter">
            <p-checkbox
              inputId="overdueFilter"
              [binary]="true"
              [ngModel]="overdueOnly()"
              (ngModelChange)="overdueOnly.set($event); reload(1)"
            />
            <span>Overdue only</span>
          </label>
        </div>

        <p-table [value]="tasks()" [loading]="loading()" [rowHover]="true">
          <ng-template #header>
            <tr>
              <th>Task</th>
              <th>Workflow</th>
              <th>Module</th>
              <th>Type</th>
              <th>Priority</th>
              <th>Status</th>
              <th>Due</th>
            </tr>
          </ng-template>
          <ng-template #body let-task>
            <tr (click)="openTask(task)" class="task-inbox__row">
              <td>{{ task.title }}</td>
              <td>{{ task.definitionName }}</td>
              <td class="task-inbox__module">{{ task.sourceModule }}</td>
              <td>{{ task.taskType === 'Approval' ? 'Approval' : 'Task' }}</td>
              <td>
                <p-tag
                  [severity]="task.priority === 'Critical' ? 'danger' : task.priority === 'High' ? 'warn' : 'info'"
                  [value]="task.priority"
                />
              </td>
              <td>
                <p-tag [severity]="statusSeverity(task)" [value]="task.status" />
              </td>
              <td [class.task-inbox__overdue]="isOverdue(task)">
                {{ task.dueAt ? (task.dueAt | date: 'MMM d, HH:mm') : '—' }}
              </td>
            </tr>
          </ng-template>
          <ng-template #emptymessage>
            <tr><td colspan="7" class="task-inbox__empty">Your inbox is clear.</td></tr>
          </ng-template>
        </p-table>

        <footer class="task-inbox__pager">
          <gl-button variant="ghost" [disabled]="pageNumber() <= 1" (click)="reload(pageNumber() - 1)">
            Previous
          </gl-button>
          <span>Page {{ pageNumber() }} of {{ totalPages() }}</span>
          <gl-button variant="ghost" [disabled]="pageNumber() >= totalPages()" (click)="reload(pageNumber() + 1)">
            Next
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

  protected readonly tasks = signal<WorkflowTask[]>([]);
  protected readonly loading = signal(true);
  protected readonly pageNumber = signal(1);
  protected readonly totalPages = signal(1);

  protected readonly status = signal<WorkflowTaskStatus | null>('Assigned');
  protected readonly taskType = signal<WorkflowTaskType | null>(null);
  protected readonly overdueOnly = signal(false);

  protected readonly statusOptions: WorkflowTaskStatus[] = ['Assigned', 'Claimed', 'Completed', 'Cancelled'];
  protected readonly typeOptions: WorkflowTaskType[] = ['Approval', 'HumanTask'];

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
          this.toastService.error('Failed to load your inbox.');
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
