import { ChangeDetectionStrategy, Component, computed, inject, signal } from '@angular/core';
import { DatePipe } from '@angular/common';
import { FormsModule } from '@angular/forms';
import { ActivatedRoute } from '@angular/router';
import { TranslatePipe, TranslateService } from '@ngx-translate/core';
import {
  AppShellLayoutComponent, ButtonComponent, DataTableComponent, PermissionService, ToastService, type DataTableColumn,
} from '@greenland/his-shared';
import { TagModule } from 'primeng/tag';
import { TextareaModule } from 'primeng/textarea';
import { WorkflowNavComponent } from '../shared/workflow-nav.component';
import { WorkflowSourceComponent } from '../shared/workflow-source.component';
import { WorkflowApiService } from '../shared/workflow-api.service';
import { WorkflowInstanceDetail, WorkflowInstanceTask, WorkflowTimelineEntry } from '../shared/workflow.models';

/** Audit event types (WorkflowAuditEventTypes on the server) that have a label under instanceDetail.events. */
const LABELLED_EVENT_TYPES = new Set<string>([
  'WorkflowStarted', 'StepActivated', 'ApproverResolved', 'TaskCreated', 'TaskCancelled', 'TaskClaimed',
  'TaskReassigned', 'CommentAdded', 'DecisionRecorded', 'StepCompleted', 'NotificationCreated',
  'TimerScheduled', 'TimerFired', 'SlaReminderSent', 'EscalationTriggered', 'DelegationApplied',
  'WorkflowCompleted', 'WorkflowRejected', 'WorkflowCancelled', 'WorkflowFailed',
]);

/**
 * One workflow instance end to end: steps, tasks, the human-readable timeline projected from the
 * append-only audit trail (spec §52), and administrative cancellation with a mandatory reason.
 */
@Component({
  selector: 'his-workflow-instance-detail-page',
  changeDetection: ChangeDetectionStrategy.OnPush,
  // DatePipe is also injected directly for the tasks table's `columns()` cell callback.
  providers: [DatePipe],
  imports: [
    AppShellLayoutComponent, ButtonComponent, DataTableComponent, DatePipe, FormsModule,
    TagModule, TextareaModule, TranslatePipe, WorkflowNavComponent, WorkflowSourceComponent,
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
              [value]="'enums.instanceStatus.' + instance.status | translate"
            />
          </header>

          <section class="instance-detail__meta">
            <div><span class="instance-detail__meta-label">{{ 'instanceDetail.meta.definition' | translate }}</span>
              {{ instance.definitionCode }} ({{ 'instanceDetail.meta.version' | translate: { version: instance.definitionVersionNumber } }})</div>
            <div><span class="instance-detail__meta-label">{{ 'instanceDetail.meta.source' | translate }}</span>
              <his-workflow-source [module]="instance.sourceModule" [entityType]="instance.sourceEntityType" [entityId]="instance.sourceEntityId" /></div>
            <div><span class="instance-detail__meta-label">{{ 'instanceDetail.meta.requester' | translate }}</span> {{ instance.initiatorUsername }}</div>
            <div><span class="instance-detail__meta-label">{{ 'instanceDetail.meta.started' | translate }}</span>
              {{ instance.startedAt | date: 'MMM d, y HH:mm' }}</div>
            @if (instance.completedAt) {
              <div><span class="instance-detail__meta-label">{{ 'instanceDetail.meta.finished' | translate }}</span>
                {{ instance.completedAt | date: 'MMM d, y HH:mm' }}</div>
            }
            @if (instance.terminalReason) {
              <div><span class="instance-detail__meta-label">{{ 'common.reason' | translate }}</span> {{ instance.terminalReason }}</div>
            }
          </section>

          <section class="instance-detail__section">
            <gl-data-table
              [items]="instance.tasks"
              [columns]="taskColumns()"
              [lazy]="false"
              [rowKey]="'id'"
              [title]="'instanceDetail.tasks.title' | translate"
            />
          </section>

          <section class="instance-detail__section">
            <h2 class="instance-detail__section-title">{{ 'instanceDetail.timeline.title' | translate }}</h2>
            <ol class="instance-detail__timeline">
              @for (entry of timeline(); track $index) {
                <li class="instance-detail__timeline-entry">
                  <span class="instance-detail__timeline-time">{{ entry.occurredAt | date: 'MMM d, HH:mm:ss' }}</span>
                  <div>
                    <strong>{{ describe(entry) | translate: { step: entry.stepKey } }}</strong>
                    @if (entry.actorUsername) { <span> — {{ entry.actorUsername }}</span> }
                    @if (entry.details) { <p class="instance-detail__timeline-details">{{ entry.details }}</p> }
                  </div>
                </li>
              }
            </ol>
          </section>

          @if ((instance.status === 'Running' || instance.status === 'Waiting') && canCancel) {
            <section class="instance-detail__section">
              <h2 class="instance-detail__section-title">{{ 'instanceDetail.cancellation.title' | translate }}</h2>
              <textarea
                pTextarea
                rows="2"
                [ngModel]="cancelReason()"
                (ngModelChange)="cancelReason.set($event)"
                [placeholder]="'instanceDetail.cancellation.reasonPlaceholder' | translate"
              ></textarea>
              <div class="instance-detail__cancel-actions">
                <gl-button variant="danger" [disabled]="!cancelReason().trim()" [loading]="cancelling()" (click)="cancel()">
                  {{ 'instanceDetail.cancellation.submit' | translate }}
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
  private readonly translate = inject(TranslateService);
  private readonly datePipe = inject(DatePipe);

  protected readonly instance = signal<WorkflowInstanceDetail | null>(null);
  protected readonly timeline = signal<WorkflowTimelineEntry[]>([]);
  protected readonly cancelReason = signal('');
  protected readonly cancelling = signal(false);

  protected readonly taskColumns = computed<DataTableColumn<WorkflowInstanceTask>[]>(() => {
    this.translate.currentLang();
    return [
      { key: 'step', header: this.translate.instant('instanceDetail.tasks.columns.step'), alwaysVisible: true, cell: (row) => row.stepKey },
      { key: 'task', header: this.translate.instant('instanceDetail.tasks.columns.task'), cell: (row) => row.title },
      { key: 'assignee', header: this.translate.instant('instanceDetail.tasks.columns.assignee'), cell: (row) => row.assigneeUsername },
      { key: 'status', header: this.translate.instant('common.status'), cell: (row) => this.translate.instant('enums.taskStatus.' + row.status) },
      {
        key: 'decision',
        header: this.translate.instant('instanceDetail.tasks.columns.decision'),
        cell: (row) => (row.decision ? this.translate.instant('enums.decision.' + row.decision) : this.translate.instant('common.none')),
      },
      {
        key: 'completed',
        header: this.translate.instant('instanceDetail.tasks.columns.completed'),
        cell: (row) => (row.completedAt ? (this.datePipe.transform(row.completedAt, 'MMM d, HH:mm') ?? '') : this.translate.instant('common.none')),
      },
    ];
  });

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
      error: () => this.toastService.error(this.translate.instant('instanceDetail.loadFailed')),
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
        this.toastService.success(this.translate.instant('instanceDetail.cancellation.success'));
        this.cancelling.set(false);
        this.cancelReason.set('');
        this.load();
      },
      error: () => {
        this.toastService.error(this.translate.instant('instanceDetail.cancellation.failed'));
        this.cancelling.set(false);
      },
    });
  }

  /**
   * Translation key for a timeline event's human label (interpolated with the step key in the
   * template); an event type without a label falls back to its raw value, which the pipe returns as-is.
   */
  protected describe(entry: WorkflowTimelineEntry): string {
    return LABELLED_EVENT_TYPES.has(entry.eventType)
      ? `instanceDetail.events.${entry.eventType}`
      : entry.eventType;
  }
}
