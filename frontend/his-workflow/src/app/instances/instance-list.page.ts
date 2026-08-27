import { ChangeDetectionStrategy, Component, inject, signal } from '@angular/core';
import { DatePipe } from '@angular/common';
import { FormsModule } from '@angular/forms';
import { Router } from '@angular/router';
import { AppShellLayoutComponent, ButtonComponent, ToastService } from '@greenland/his-shared';
import { TableModule } from 'primeng/table';
import { TagModule } from 'primeng/tag';
import { SelectModule } from 'primeng/select';
import { WorkflowNavComponent } from '../shared/workflow-nav.component';
import { WorkflowApiService } from '../shared/workflow-api.service';
import { WorkflowInstanceStatus, WorkflowInstanceSummary } from '../shared/workflow.models';

/** Cross-module list of workflow instances; a row opens the instance's steps, tasks and timeline. */
@Component({
  selector: 'his-workflow-instance-list-page',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [
    AppShellLayoutComponent, ButtonComponent, DatePipe, FormsModule,
    TableModule, TagModule, SelectModule, WorkflowNavComponent,
  ],
  template: `
    <gl-app-shell-layout>
      <div gl-sidebar-nav>
        <his-workflow-nav />
      </div>

      <div class="instance-list">
        <header class="instance-list__header">
          <h1>Workflow Instances</h1>
        </header>

        <div class="instance-list__filters">
          <label class="instance-list__filter" for="instanceStatusFilter">
            <span class="instance-list__filter-label">Status</span>
            <p-select
              inputId="instanceStatusFilter"
              [options]="statusOptions"
              [ngModel]="status()"
              (ngModelChange)="status.set($event); reload(1)"
              [showClear]="true"
              placeholder="All statuses"
            />
          </label>
        </div>

        <p-table [value]="instances()" [loading]="loading()" [rowHover]="true">
          <ng-template #header>
            <tr>
              <th>Workflow</th>
              <th>Source</th>
              <th>Requester</th>
              <th>Status</th>
              <th>Current Step</th>
              <th>Started</th>
              <th>Finished</th>
            </tr>
          </ng-template>
          <ng-template #body let-instance>
            <tr (click)="openInstance(instance)" class="instance-list__row">
              <td>{{ instance.definitionName }}</td>
              <td class="instance-list__module">
                {{ instance.sourceModule }}/{{ instance.sourceEntityType }}/{{ instance.sourceEntityId }}
              </td>
              <td>{{ instance.initiatorUsername }}</td>
              <td><p-tag [severity]="statusSeverity(instance.status)" [value]="instance.status" /></td>
              <td>{{ instance.currentStepKey ?? '—' }}</td>
              <td>{{ instance.startedAt | date: 'MMM d, HH:mm' }}</td>
              <td>{{ instance.completedAt ? (instance.completedAt | date: 'MMM d, HH:mm') : '—' }}</td>
            </tr>
          </ng-template>
          <ng-template #emptymessage>
            <tr><td colspan="7" class="instance-list__empty">No workflow instances yet.</td></tr>
          </ng-template>
        </p-table>

        <footer class="instance-list__pager">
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
export class InstanceListPage {
  private readonly workflowApi = inject(WorkflowApiService);
  private readonly toastService = inject(ToastService);
  private readonly router = inject(Router);

  protected readonly instances = signal<WorkflowInstanceSummary[]>([]);
  protected readonly loading = signal(true);
  protected readonly pageNumber = signal(1);
  protected readonly totalPages = signal(1);
  protected readonly status = signal<WorkflowInstanceStatus | null>(null);

  protected readonly statusOptions: WorkflowInstanceStatus[] =
    ['Running', 'Waiting', 'Completed', 'Rejected', 'Cancelled', 'Failed'];

  constructor() {
    this.reload(1);
  }

  protected reload(page: number): void {
    this.loading.set(true);
    this.workflowApi
      .listInstances({ status: this.status() ?? undefined, pageNumber: page })
      .subscribe({
        next: (result) => {
          this.instances.set([...result.items]);
          this.pageNumber.set(result.pageNumber);
          this.totalPages.set(Math.max(result.totalPages, 1));
          this.loading.set(false);
        },
        error: () => {
          this.toastService.error('Failed to load workflow instances.');
          this.loading.set(false);
        },
      });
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
