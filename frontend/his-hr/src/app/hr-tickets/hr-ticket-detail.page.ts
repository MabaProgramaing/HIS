import { ChangeDetectionStrategy, Component, inject, signal } from '@angular/core';
import { ActivatedRoute } from '@angular/router';
import { FormsModule } from '@angular/forms';
import { AppShellLayoutComponent, ButtonComponent, InputComponent, SkeletonComponent, statusBadgeTone, ToastService } from '@greenland/his-shared';
import { TranslatePipe, TranslateService } from '@ngx-translate/core';
import { Observable } from 'rxjs';
import { HrNavComponent } from '../shared/hr-nav.component';
import { Employee } from '../employees/employee.models';
import { EmployeeService } from '../employees/employee.service';
import { HrTicket, TicketComment, ticketCategoryTranslationKey, ticketPriorityTranslationKey, ticketStatusTranslationKey } from './hr-tickets.models';
import { HrTicketsService } from './hr-tickets.service';

/** Mirrors HrTicket.cs's guard clauses exactly -- an action is offered only from the states the backend actually accepts it from. */
const CLOSED_STATUSES = ['Resolved', 'Closed'];

@Component({
  selector: 'his-hr-hr-ticket-detail-page',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [AppShellLayoutComponent, ButtonComponent, InputComponent, SkeletonComponent, FormsModule, HrNavComponent, TranslatePipe],
  template: `
    <gl-app-shell-layout [showThemeToggle]="true">
      <div gl-sidebar-nav>
        <his-hr-nav />
      </div>

      @if (ticket(); as t) {
        <div class="contract-form">
          <h1>{{ t.ticketNumber }} — {{ t.subject }}</h1>

          <div class="contract-form__status-bar">
            <span>
              {{ 'common.status' | translate }}:
              <span class="contract-form__badge" [class]="'contract-form__badge--' + badgeTone(t.status)">{{ statusLabel(t.status) }}</span>
              &middot;
              {{ 'hrTickets.detail.dueBy' | translate }} {{ t.dueBy }}
            </span>
            <div class="contract-form__status-actions">
              @if (!isClosedOrResolved(t)) {
                <gl-button [loading]="actionLoading()" [disabled]="!assignAgentIdInput" (pressed)="assign(t)">
                  {{ 'hrTickets.detail.assign' | translate }}
                </gl-button>
              }
              @if (t.status === 'Assigned') {
                <gl-button [loading]="actionLoading()" (pressed)="startProgress(t)">{{ 'hrTickets.detail.startProgress' | translate }}</gl-button>
              }
              @if (!isClosedOrResolved(t)) {
                <gl-button variant="secondary" [loading]="actionLoading()" [disabled]="!escalationReasonInput" (pressed)="escalate(t)">
                  {{ 'hrTickets.detail.escalate' | translate }}
                </gl-button>
              }
              @if (t.status === 'Assigned' || t.status === 'InProgress' || t.status === 'Escalated') {
                <gl-button [loading]="actionLoading()" [disabled]="!resolutionNotesInput" (pressed)="resolve(t)">
                  {{ 'hrTickets.detail.resolve' | translate }}
                </gl-button>
              }
              @if (t.status === 'Resolved') {
                <gl-button variant="danger" [loading]="actionLoading()" (pressed)="close(t)">{{ 'hrTickets.detail.close' | translate }}</gl-button>
              }
            </div>
          </div>

          @if (!isClosedOrResolved(t)) {
            <section class="contract-form__card">
              <div class="contract-form__section-title">{{ 'hrTickets.detail.assignAgentSection' | translate }}</div>
              <label class="master-data-page__field">
                {{ 'hrTickets.detail.agent' | translate }} <span aria-hidden="true">*</span>
                <select class="master-data-page__select" [(ngModel)]="assignAgentIdInput" [ngModelOptions]="{ standalone: true }">
                  <option [ngValue]="null">{{ 'hrTickets.detail.selectAgent' | translate }}</option>
                  @for (e of employees(); track e.id) {
                    <option [ngValue]="e.id">{{ e.fullName }}</option>
                  }
                </select>
              </label>
            </section>

            <section class="contract-form__card">
              <div class="contract-form__section-title">{{ 'hrTickets.detail.escalate' | translate }}</div>
              <gl-input [multiline]="true" [label]="'hrTickets.detail.reason' | translate" [(ngModel)]="escalationReasonInput" [ngModelOptions]="{ standalone: true }" />
            </section>
          }

          @if (t.status === 'Assigned' || t.status === 'InProgress' || t.status === 'Escalated') {
            <section class="contract-form__card">
              <div class="contract-form__section-title">{{ 'hrTickets.detail.resolve' | translate }}</div>
              <gl-input [multiline]="true"
                [label]="'hrTickets.detail.resolutionNotes' | translate"
                [(ngModel)]="resolutionNotesInput"
                [ngModelOptions]="{ standalone: true }"
              />
            </section>
          }

          <section class="contract-form__card">
            <div class="contract-form__section-title">{{ 'hrTickets.detail.detailsSection' | translate }}</div>
            <p>
              {{ t.employeeNumber }} — {{ t.employeeName }} &middot; {{ categoryLabel(t.category) }} &middot;
              {{ 'hrTickets.detail.priorityPrefix' | translate }} {{ priorityLabel(t.priority) }}
            </p>
            <p>{{ t.description }}</p>
            @if (t.assignedAgentName) { <p>{{ 'hrTickets.detail.assignedToPrefix' | translate }} {{ t.assignedAgentName }}</p> }
            @if (t.escalationReason) { <p>{{ 'hrTickets.detail.escalatedPrefix' | translate }} {{ t.escalationReason }}</p> }
            @if (t.resolutionNotes) {
              <p>
                {{ 'hrTickets.detail.resolutionPrefix' | translate }} {{ t.resolutionNotes }}
                @if (t.resolvedAt) { ({{ t.resolvedAt.substring(0, 10) }}) }
              </p>
            }
            @if (t.closedAt) { <p>{{ 'hrTickets.detail.closedPrefix' | translate }} {{ t.closedAt.substring(0, 10) }}</p> }
          </section>

          <section class="contract-form__card">
            <div class="contract-form__section-title">{{ 'hrTickets.detail.addComment' | translate }}</div>
            <form (ngSubmit)="addComment(t)" class="master-data-page__form">
              <gl-input [multiline]="true"
                [label]="'hrTickets.detail.comment' | translate"
                [(ngModel)]="newCommentInput"
                [ngModelOptions]="{ standalone: true }"
                name="newComment"
              />
              <div class="master-data-page__form-actions">
                <gl-button [loading]="addingComment()" [disabled]="!newCommentInput" (pressed)="addComment(t)">
                  {{ 'hrTickets.detail.addComment' | translate }}
                </gl-button>
              </div>
            </form>
          </section>

          <section class="contract-form__card">
            <div class="contract-form__section-title">{{ 'hrTickets.detail.commentsSection' | translate }}</div>
            @if (comments().length === 0) {
              <p class="privilege-detail__empty">{{ 'hrTickets.detail.noComments' | translate }}</p>
            } @else {
              <div class="privilege-detail__list">
                @for (c of comments(); track c.id) {
                  <div class="privilege-detail__item">
                    <span><strong>{{ c.authorName }}</strong> ({{ c.createdAt.substring(0, 10) }}) — {{ c.body }}</span>
                  </div>
                }
              </div>
            }
          </section>
        </div>
      } @else {
        <div class="contract-form">
          <div class="contract-form__card">
            <gl-skeleton height="1.75rem" width="14rem" />
            <gl-skeleton height="1rem" width="20rem" />
          </div>
          <div class="contract-form__card">
            <gl-skeleton height="1.25rem" width="10rem" />
            <gl-skeleton height="1rem" />
            <gl-skeleton height="1rem" />
            <gl-skeleton height="1rem" width="60%" />
          </div>
        </div>
      }
    </gl-app-shell-layout>
  `,
  styleUrl: '../privileges/privilege-request-detail.page.scss',
})
export class HrTicketDetailPage {
  private readonly ticketsService = inject(HrTicketsService);
  private readonly employeeService = inject(EmployeeService);
  private readonly toastService = inject(ToastService);
  private readonly route = inject(ActivatedRoute);
  private readonly translate = inject(TranslateService);

  protected readonly ticket = signal<HrTicket | null>(null);
  protected readonly comments = signal<TicketComment[]>([]);
  protected readonly employees = signal<Employee[]>([]);
  protected readonly actionLoading = signal(false);
  protected readonly addingComment = signal(false);
  protected readonly badgeTone = statusBadgeTone;

  protected assignAgentIdInput: string | null = null;
  protected escalationReasonInput = '';
  protected resolutionNotesInput = '';
  protected newCommentInput = '';

  private ticketId!: string;

  constructor() {
    this.employeeService.list(null, null, null, false, 1, 200).subscribe((page) => this.employees.set([...page.items]));

    this.route.paramMap.subscribe((params) => {
      const id = params.get('id');

      if (id) {
        this.ticketId = id;
        this.load();
      }
    });
  }

  protected isClosedOrResolved(t: HrTicket): boolean {
    return CLOSED_STATUSES.includes(t.status);
  }

  protected categoryLabel(name: string): string {
    return this.translate.instant(`hrTickets.categories.${ticketCategoryTranslationKey(name)}`);
  }

  protected priorityLabel(name: string): string {
    return this.translate.instant(`hrTickets.priorities.${ticketPriorityTranslationKey(name)}`);
  }

  protected statusLabel(name: string): string {
    return this.translate.instant(`hrTickets.statuses.${ticketStatusTranslationKey(name)}`);
  }

  private load(): void {
    this.assignAgentIdInput = null;
    this.escalationReasonInput = '';
    this.resolutionNotesInput = '';
    this.ticketsService.getById(this.ticketId).subscribe((t) => this.ticket.set(t));
    this.ticketsService.listComments(this.ticketId).subscribe((comments) => this.comments.set([...comments]));
  }

  private runLifecycleAction(request$: Observable<void>, successMessage: string): void {
    this.actionLoading.set(true);

    request$.subscribe({
      next: () => {
        this.toastService.success(successMessage);
        this.actionLoading.set(false);
        this.load();
      },
      error: () => {
        this.toastService.error(this.translate.instant('hrTickets.toast.actionInvalid'));
        this.actionLoading.set(false);
      },
    });
  }

  protected assign(t: HrTicket): void {
    if (!this.assignAgentIdInput) {
      return;
    }

    this.runLifecycleAction(this.ticketsService.assign(t.id, this.assignAgentIdInput), this.translate.instant('hrTickets.toast.assigned'));
  }

  protected startProgress(t: HrTicket): void {
    this.runLifecycleAction(this.ticketsService.startProgress(t.id), this.translate.instant('hrTickets.toast.inProgress'));
  }

  protected escalate(t: HrTicket): void {
    if (!this.escalationReasonInput) {
      return;
    }

    this.runLifecycleAction(this.ticketsService.escalate(t.id, this.escalationReasonInput), this.translate.instant('hrTickets.toast.escalated'));
  }

  protected resolve(t: HrTicket): void {
    if (!this.resolutionNotesInput) {
      return;
    }

    this.runLifecycleAction(this.ticketsService.resolve(t.id, this.resolutionNotesInput), this.translate.instant('hrTickets.toast.resolved'));
  }

  protected close(t: HrTicket): void {
    this.runLifecycleAction(this.ticketsService.close(t.id), this.translate.instant('hrTickets.toast.closed'));
  }

  protected addComment(t: HrTicket): void {
    if (!this.newCommentInput) {
      return;
    }

    this.addingComment.set(true);

    this.ticketsService.addComment(t.id, this.newCommentInput).subscribe({
      next: () => {
        this.toastService.success(this.translate.instant('hrTickets.toast.commentAdded'));
        this.addingComment.set(false);
        this.newCommentInput = '';
        this.load();
      },
      error: () => {
        this.toastService.error(this.translate.instant('hrTickets.toast.addCommentFailed'));
        this.addingComment.set(false);
      },
    });
  }
}
