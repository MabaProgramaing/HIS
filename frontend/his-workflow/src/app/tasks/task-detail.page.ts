import { ChangeDetectionStrategy, Component, computed, inject, signal } from '@angular/core';
import { DatePipe } from '@angular/common';
import { FormsModule } from '@angular/forms';
import { ActivatedRoute, Router, RouterLink } from '@angular/router';
import { AppShellLayoutComponent, AuthService, ButtonComponent, PermissionService, ToastService } from '@greenland/his-shared';
import { SelectModule } from 'primeng/select';
import { TagModule } from 'primeng/tag';
import { TextareaModule } from 'primeng/textarea';
import { WorkflowNavComponent } from '../shared/workflow-nav.component';
import { WorkflowApiService } from '../shared/workflow-api.service';
import { WorkflowTask, WorkflowTaskComment } from '../shared/workflow.models';

/**
 * One inbox task: metadata, SLA, the decision actions (approve / reject / complete — a comment is
 * mandatory to reject, spec §16) and the collaboration comment thread (spec §31).
 */
@Component({
  selector: 'his-workflow-task-detail-page',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [
    AppShellLayoutComponent, ButtonComponent, DatePipe, FormsModule,
    RouterLink, SelectModule, TagModule, TextareaModule, WorkflowNavComponent,
  ],
  template: `
    <gl-app-shell-layout>
      <div gl-sidebar-nav>
        <his-workflow-nav />
      </div>

      <div class="task-detail">
        @if (task(); as task) {
          <header class="task-detail__header">
            <h1>{{ task.title }}</h1>
            <p-tag [severity]="task.status === 'Completed' ? 'success' : 'info'" [value]="task.status" />
          </header>

          <section class="task-detail__meta">
            <div class="task-detail__meta-item">
              <span class="task-detail__meta-label">Workflow</span>
              <span>{{ task.definitionName }}</span>
            </div>
            <div class="task-detail__meta-item">
              <span class="task-detail__meta-label">Source</span>
              <span>{{ task.sourceModule }} / {{ task.sourceEntityType }} / {{ task.sourceEntityId }}</span>
            </div>
            <div class="task-detail__meta-item">
              <span class="task-detail__meta-label">Step</span>
              <span>{{ task.stepKey }}</span>
            </div>
            <div class="task-detail__meta-item">
              <span class="task-detail__meta-label">Priority</span>
              <span>{{ task.priority }}</span>
            </div>
            <div class="task-detail__meta-item">
              <span class="task-detail__meta-label">Created</span>
              <span>{{ task.createdAt | date: 'MMM d, y HH:mm' }}</span>
            </div>
            <div class="task-detail__meta-item">
              <span class="task-detail__meta-label">Due</span>
              <span>{{ task.dueAt ? (task.dueAt | date: 'MMM d, y HH:mm') : '—' }}</span>
            </div>
            <div class="task-detail__meta-item">
              <span class="task-detail__meta-label">Instance</span>
              <a [routerLink]="['/instances', task.workflowInstanceId]">View workflow timeline</a>
            </div>
            @if (task.decision) {
              <div class="task-detail__meta-item">
                <span class="task-detail__meta-label">Decision</span>
                <span>{{ task.decision }} — {{ task.completionComment || 'no comment' }}</span>
              </div>
            }
          </section>

          @if (task.status === 'Assigned' || task.status === 'Claimed') {
            <section class="task-detail__actions">
              <h2 class="task-detail__section-title">
                {{ task.taskType === 'Approval' ? 'Your decision' : 'Complete this task' }}
              </h2>
              <textarea
                pTextarea
                class="task-detail__comment-input"
                rows="3"
                [ngModel]="decisionComment()"
                (ngModelChange)="decisionComment.set($event)"
                placeholder="Comment (mandatory when rejecting)"
              ></textarea>
              <div class="task-detail__buttons">
                @if (task.taskType === 'Approval') {
                  <gl-button [loading]="acting()" (click)="approve()">Approve</gl-button>
                  <gl-button variant="danger" [loading]="acting()" (click)="reject()">Reject</gl-button>
                } @else {
                  <gl-button [loading]="acting()" (click)="complete()">Mark complete</gl-button>
                }
                @if (task.status === 'Assigned') {
                  <gl-button variant="ghost" [loading]="acting()" (click)="claim()">Claim</gl-button>
                }
                @if (canReassign() && !reassignOpen()) {
                  <gl-button variant="secondary" (click)="openReassign()">Reassign</gl-button>
                }
              </div>
            </section>

            @if (reassignOpen()) {
              <section class="task-detail__actions" aria-label="Reassign this task">
                <h2 class="task-detail__section-title">Reassign to a colleague</h2>
                <label class="task-detail__meta-label" for="reassignTo">New assignee</label>
                <p-select
                  inputId="reassignTo"
                  [options]="assigneeOptions()"
                  optionLabel="label"
                  optionValue="value"
                  [filter]="true"
                  [ngModel]="newAssigneeId()"
                  (ngModelChange)="newAssigneeId.set($event)"
                  placeholder="Choose a colleague"
                />
                <textarea
                  pTextarea
                  class="task-detail__comment-input"
                  rows="2"
                  [ngModel]="reassignReason()"
                  (ngModelChange)="reassignReason.set($event)"
                  placeholder="Reason (required — it is recorded on the workflow's audit trail)"
                ></textarea>
                <div class="task-detail__buttons">
                  <gl-button
                    [loading]="acting()"
                    [disabled]="!newAssigneeId() || !reassignReason().trim() || acting()"
                    (click)="reassign()"
                  >Reassign</gl-button>
                  <gl-button variant="ghost" (click)="reassignOpen.set(false)">Cancel</gl-button>
                </div>
              </section>
            }
          }

          <section class="task-detail__comments">
            <h2 class="task-detail__section-title">Comments</h2>
            @if (comments().length === 0) {
              <p class="task-detail__empty">No comments yet.</p>
            }
            <ul class="task-detail__comment-list">
              @for (comment of comments(); track comment.id) {
                <li class="task-detail__comment">
                  <div class="task-detail__comment-meta">
                    <strong>{{ comment.authorUsername }}</strong>
                    <span>{{ comment.createdAt | date: 'MMM d, HH:mm' }}</span>
                  </div>
                  <p>{{ comment.text }}</p>
                </li>
              }
            </ul>
            <div class="task-detail__add-comment">
              <textarea
                pTextarea
                rows="2"
                [ngModel]="newComment()"
                (ngModelChange)="newComment.set($event)"
                placeholder="Add a comment"
              ></textarea>
              <gl-button variant="secondary" [disabled]="!newComment().trim()" (click)="addComment()">
                Add comment
              </gl-button>
            </div>
          </section>
        } @else if (!loading()) {
          <p class="task-detail__empty">This task is not in your inbox.</p>
        }
      </div>
    </gl-app-shell-layout>
  `,
})
export class TaskDetailPage {
  private readonly workflowApi = inject(WorkflowApiService);
  private readonly toastService = inject(ToastService);
  private readonly route = inject(ActivatedRoute);
  private readonly router = inject(Router);

  protected readonly task = signal<WorkflowTask | null>(null);
  protected readonly comments = signal<WorkflowTaskComment[]>([]);
  protected readonly loading = signal(true);
  protected readonly acting = signal(false);
  protected readonly decisionComment = signal('');
  protected readonly newComment = signal('');

  private readonly permissionService = inject(PermissionService);
  private readonly authService = inject(AuthService);
  protected readonly canReassign = computed(() => this.permissionService.hasPermission('workflow:tasks:reassign'));
  protected readonly reassignOpen = signal(false);
  protected readonly assigneeOptions = signal<{ label: string; value: string }[]>([]);
  protected readonly newAssigneeId = signal<string | null>(null);
  protected readonly reassignReason = signal('');

  private readonly taskId: string = this.route.snapshot.paramMap.get('id')!;

  constructor() {
    this.load();
  }

  private load(): void {
    this.workflowApi.getTask(this.taskId).subscribe({
      next: (task) => {
        this.task.set(task);
        this.loading.set(false);
      },
      error: () => {
        this.toastService.error('Failed to load the task.');
        this.loading.set(false);
      },
    });
    this.workflowApi.listTaskComments(this.taskId).subscribe({
      next: (comments) => this.comments.set(comments),
      error: () => undefined,
    });
  }

  protected approve(): void {
    this.act(this.workflowApi.approveTask(this.taskId, this.decisionComment().trim() || null), 'Approved.');
  }

  protected reject(): void {
    if (!this.decisionComment().trim()) {
      this.toastService.warning('A comment is mandatory when rejecting.');
      return;
    }
    this.act(this.workflowApi.rejectTask(this.taskId, this.decisionComment().trim()), 'Rejected.');
  }

  protected complete(): void {
    this.act(this.workflowApi.completeTask(this.taskId, this.decisionComment().trim() || null), 'Task completed.');
  }

  protected claim(): void {
    this.acting.set(true);
    this.workflowApi.claimTask(this.taskId).subscribe({
      next: () => {
        this.acting.set(false);
        this.load();
      },
      error: () => {
        this.toastService.error('Failed to claim the task.');
        this.acting.set(false);
      },
    });
  }

  private act(action: ReturnType<WorkflowApiService['approveTask']>, successMessage: string): void {
    this.acting.set(true);
    action.subscribe({
      next: () => {
        this.toastService.success(successMessage);
        this.router.navigate(['/inbox']);
      },
      error: () => {
        this.toastService.error('The action failed — the task may have changed. Reload and try again.');
        this.acting.set(false);
      },
    });
  }

  protected openReassign(): void {
    this.newAssigneeId.set(null);
    this.reassignReason.set('');
    this.reassignOpen.set(true);
    const me = this.authService.currentUser()?.userId;
    this.workflowApi.listAssignableUsers().subscribe({
      // Handing a task to yourself is not a reassignment; the server refuses the requester.
      next: (users) => this.assigneeOptions.set(users.filter((u) => u.id !== me).map((u) => ({ label: u.username, value: u.id }))),
      error: () => this.toastService.error('Failed to load colleagues.'),
    });
  }

  /** Leaves the inbox on success: the task is no longer this user's. */
  protected reassign(): void {
    const assigneeId = this.newAssigneeId();
    const reason = this.reassignReason().trim();
    if (!assigneeId || !reason || this.acting()) return;
    const name = this.assigneeOptions().find((o) => o.value === assigneeId)?.label ?? 'the new assignee';
    this.acting.set(true);
    this.workflowApi.reassignTask(this.taskId, assigneeId, reason).subscribe({
      next: () => {
        this.toastService.success(`Task reassigned to ${name}.`);
        this.router.navigate(['/inbox']);
      },
      error: (error: { message?: string }) => {
        this.toastService.error(error?.message || 'The task could not be reassigned.');
        this.acting.set(false);
      },
    });
  }

  protected addComment(): void {
    const text = this.newComment().trim();
    if (!text) return;
    this.workflowApi.addTaskComment(this.taskId, text).subscribe({
      next: () => {
        this.newComment.set('');
        this.workflowApi.listTaskComments(this.taskId).subscribe({
          next: (comments) => this.comments.set(comments),
        });
      },
      error: () => this.toastService.error('Failed to add the comment.'),
    });
  }
}
