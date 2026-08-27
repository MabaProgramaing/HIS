import { ChangeDetectionStrategy, Component, inject, signal } from '@angular/core';
import { DatePipe } from '@angular/common';
import { FormsModule } from '@angular/forms';
import { ActivatedRoute } from '@angular/router';
import { AppShellLayoutComponent, ButtonComponent, PermissionService, ToastService } from '@greenland/his-shared';
import { TableModule } from 'primeng/table';
import { TagModule } from 'primeng/tag';
import { TextareaModule } from 'primeng/textarea';
import { WorkflowNavComponent } from '../shared/workflow-nav.component';
import { WorkflowApiService } from '../shared/workflow-api.service';
import { WorkflowInstanceDetail, WorkflowTimelineEntry } from '../shared/workflow.models';

/**
 * One workflow instance end to end: steps, tasks, the human-readable timeline projected from the
 * append-only audit trail (spec §52), and administrative cancellation with a mandatory reason.
 */
@Component({
  selector: 'his-workflow-instance-detail-page',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [
    AppShellLayoutComponent, ButtonComponent, DatePipe, FormsModule,
    TableModule, TagModule, TextareaModule, WorkflowNavComponent,
  ],
  template: `
    <gl-app-shell-layout>
      <div gl-sidebar-nav>
        <his-workflow-nav />
      </div>

      <div class="instance-detail">
        @if (instance(); as instance) {
          <header class="instance-detail__header">
            <h1>{{ instance.definitionName }}</h1>
            <p-tag
              [severity]="instance.status === 'Completed' ? 'success'
                : instance.status === 'Rejected' || instance.status === 'Failed' ? 'danger'
                : instance.status === 'Cancelled' ? 'secondary' : 'info'"
              [value]="instance.status"
            />
          </header>

          <section class="instance-detail__meta">
            <div><span class="instance-detail__meta-label">Definition</span>
              {{ instance.definitionCode }} (v{{ instance.definitionVersionNumber }})</div>
            <div><span class="instance-detail__meta-label">Source</span>
              {{ instance.sourceModule }}/{{ instance.sourceEntityType }}/{{ instance.sourceEntityId }}</div>
            <div><span class="instance-detail__meta-label">Requester</span> {{ instance.initiatorUsername }}</div>
            <div><span class="instance-detail__meta-label">Started</span>
              {{ instance.startedAt | date: 'MMM d, y HH:mm' }}</div>
            @if (instance.completedAt) {
              <div><span class="instance-detail__meta-label">Finished</span>
                {{ instance.completedAt | date: 'MMM d, y HH:mm' }}</div>
            }
            @if (instance.terminalReason) {
              <div><span class="instance-detail__meta-label">Reason</span> {{ instance.terminalReason }}</div>
            }
          </section>

          <section class="instance-detail__section">
            <h2 class="instance-detail__section-title">Tasks</h2>
            <p-table [value]="instance.tasks">
              <ng-template #header>
                <tr>
                  <th>Step</th><th>Task</th><th>Assignee</th><th>Status</th><th>Decision</th><th>Completed</th>
                </tr>
              </ng-template>
              <ng-template #body let-task>
                <tr>
                  <td>{{ task.stepKey }}</td>
                  <td>{{ task.title }}</td>
                  <td>{{ task.assigneeUsername }}</td>
                  <td>{{ task.status }}</td>
                  <td>{{ task.decision ?? '—' }}</td>
                  <td>{{ task.completedAt ? (task.completedAt | date: 'MMM d, HH:mm') : '—' }}</td>
                </tr>
              </ng-template>
              <ng-template #emptymessage>
                <tr><td colspan="6" class="instance-detail__empty">No tasks were created.</td></tr>
              </ng-template>
            </p-table>
          </section>

          <section class="instance-detail__section">
            <h2 class="instance-detail__section-title">Timeline</h2>
            <ol class="instance-detail__timeline">
              @for (entry of timeline(); track $index) {
                <li class="instance-detail__timeline-entry">
                  <span class="instance-detail__timeline-time">{{ entry.occurredAt | date: 'MMM d, HH:mm:ss' }}</span>
                  <div>
                    <strong>{{ describe(entry) }}</strong>
                    @if (entry.actorUsername) { <span> — {{ entry.actorUsername }}</span> }
                    @if (entry.details) { <p class="instance-detail__timeline-details">{{ entry.details }}</p> }
                  </div>
                </li>
              }
            </ol>
          </section>

          @if ((instance.status === 'Running' || instance.status === 'Waiting') && canCancel) {
            <section class="instance-detail__section">
              <h2 class="instance-detail__section-title">Administrative cancellation</h2>
              <textarea
                pTextarea
                rows="2"
                [ngModel]="cancelReason()"
                (ngModelChange)="cancelReason.set($event)"
                placeholder="Reason (mandatory)"
              ></textarea>
              <div class="instance-detail__cancel-actions">
                <gl-button variant="danger" [disabled]="!cancelReason().trim()" [loading]="cancelling()" (click)="cancel()">
                  Cancel workflow
                </gl-button>
              </div>
            </section>
          }
        }
      </div>
    </gl-app-shell-layout>
  `,
})
export class InstanceDetailPage {
  private readonly workflowApi = inject(WorkflowApiService);
  private readonly toastService = inject(ToastService);
  private readonly route = inject(ActivatedRoute);
  private readonly permissionService = inject(PermissionService);

  protected readonly instance = signal<WorkflowInstanceDetail | null>(null);
  protected readonly timeline = signal<WorkflowTimelineEntry[]>([]);
  protected readonly cancelReason = signal('');
  protected readonly cancelling = signal(false);

  protected get canCancel(): boolean {
    return this.permissionService.hasPermission('workflow:instances:cancel');
  }

  private readonly instanceId: string = this.route.snapshot.paramMap.get('id')!;

  constructor() {
    this.load();
  }

  private load(): void {
    this.workflowApi.getInstance(this.instanceId).subscribe({
      next: (instance) => this.instance.set(instance),
      error: () => this.toastService.error('Failed to load the workflow instance.'),
    });
    this.workflowApi.getTimeline(this.instanceId).subscribe({
      next: (timeline) => this.timeline.set(timeline),
      error: () => undefined,
    });
  }

  protected cancel(): void {
    this.cancelling.set(true);
    this.workflowApi.cancelInstance(this.instanceId, this.cancelReason().trim()).subscribe({
      next: () => {
        this.toastService.success('Workflow cancelled.');
        this.cancelling.set(false);
        this.cancelReason.set('');
        this.load();
      },
      error: () => {
        this.toastService.error('Failed to cancel the workflow.');
        this.cancelling.set(false);
      },
    });
  }

  protected describe(entry: WorkflowTimelineEntry): string {
    const labels: Record<string, string> = {
      WorkflowStarted: 'Workflow started',
      StepActivated: `Step "${entry.stepKey}" activated`,
      ApproverResolved: 'Approvers resolved',
      TaskCreated: 'Task created',
      TaskCancelled: 'Task closed',
      TaskClaimed: 'Task claimed',
      TaskReassigned: 'Task reassigned',
      CommentAdded: 'Comment added',
      DecisionRecorded: 'Decision recorded',
      StepCompleted: `Step "${entry.stepKey}" completed`,
      NotificationCreated: 'Notification sent',
      TimerScheduled: 'Timer scheduled',
      TimerFired: 'Timer fired',
      SlaReminderSent: 'SLA reminder sent',
      EscalationTriggered: 'Escalated',
      DelegationApplied: 'Delegation applied',
      WorkflowCompleted: 'Workflow completed',
      WorkflowRejected: 'Workflow rejected',
      WorkflowCancelled: 'Workflow cancelled',
      WorkflowFailed: 'Workflow failed',
    };
    return labels[entry.eventType] ?? entry.eventType;
  }
}
