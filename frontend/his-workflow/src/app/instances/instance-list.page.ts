import { ChangeDetectionStrategy, Component, computed, inject, signal } from '@angular/core';
import { DatePipe } from '@angular/common';
import { FormsModule } from '@angular/forms';
import { Router } from '@angular/router';
import { TranslatePipe, TranslateService } from '@ngx-translate/core';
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
    TableModule, TagModule, SelectModule, TranslatePipe, WorkflowNavComponent,
  ],
  template: `
    <gl-app-shell-layout>
      <div gl-sidebar-nav>
        <his-workflow-nav />
      </div>

      <div class="instance-list">
        <header class="instance-list__header">
          <h1>{{ 'instances.title' | translate }}</h1>
        </header>

        <div class="instance-list__filters">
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
        </div>

        <p-table [value]="instances()" [loading]="loading()" [rowHover]="true">
          <ng-template #header>
            <tr>
              <th>{{ 'instances.columns.workflow' | translate }}</th>
              <th>{{ 'instances.columns.source' | translate }}</th>
              <th>{{ 'instances.columns.requester' | translate }}</th>
              <th>{{ 'common.status' | translate }}</th>
              <th>{{ 'instances.columns.currentStep' | translate }}</th>
              <th>{{ 'instances.columns.started' | translate }}</th>
              <th>{{ 'instances.columns.finished' | translate }}</th>
            </tr>
          </ng-template>
          <ng-template #body let-instance>
            <tr (click)="openInstance(instance)" class="instance-list__row">
              <td>{{ instance.definitionName }}</td>
              <td class="instance-list__module">
                {{ 'enums.module.' + instance.sourceModule | translate }}/{{ instance.sourceEntityType }}/{{ instance.sourceEntityId }}
              </td>
              <td>{{ instance.initiatorUsername }}</td>
              <td><p-tag [severity]="statusSeverity(instance.status)" [value]="'enums.instanceStatus.' + instance.status | translate" /></td>
              <td>{{ instance.currentStepKey ?? ('common.none' | translate) }}</td>
              <td>{{ instance.startedAt | date: 'MMM d, HH:mm' }}</td>
              <td>{{ instance.completedAt ? (instance.completedAt | date: 'MMM d, HH:mm') : ('common.none' | translate) }}</td>
            </tr>
          </ng-template>
          <ng-template #emptymessage>
            <tr><td colspan="7" class="instance-list__empty">{{ 'instances.empty' | translate }}</td></tr>
          </ng-template>
        </p-table>

        <footer class="instance-list__pager">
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
export class InstanceListPage {
  private readonly workflowApi = inject(WorkflowApiService);
  private readonly toastService = inject(ToastService);
  private readonly router = inject(Router);
  private readonly translate = inject(TranslateService);

  protected readonly instances = signal<WorkflowInstanceSummary[]>([]);
  protected readonly loading = signal(true);
  protected readonly pageNumber = signal(1);
  protected readonly totalPages = signal(1);
  protected readonly status = signal<WorkflowInstanceStatus | null>(null);

  private readonly statuses: WorkflowInstanceStatus[] =
    ['Running', 'Waiting', 'Completed', 'Rejected', 'Cancelled', 'Failed'];

  /** Status filter options with labels in the UI language; reading currentLang() re-renders on a switch. */
  protected readonly statusOptions = computed(() => {
    this.translate.currentLang();
    return this.statuses.map((value) => ({ value, label: this.translate.instant(`enums.instanceStatus.${value}`) }));
  });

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
          this.toastService.error(this.translate.instant('instances.loadFailed'));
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
