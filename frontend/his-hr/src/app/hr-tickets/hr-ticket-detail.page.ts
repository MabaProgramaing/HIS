import { ChangeDetectionStrategy, Component, inject, signal } from '@angular/core';
import { ActivatedRoute } from '@angular/router';
import { FormsModule } from '@angular/forms';
import { AppShellLayoutComponent, ButtonComponent, InputComponent, ToastService } from '@greenland/his-shared';
import { Observable } from 'rxjs';
import { HrNavComponent } from '../shared/hr-nav.component';
import { Employee } from '../employees/employee.models';
import { EmployeeService } from '../employees/employee.service';
import { HrTicket, TicketComment } from './hr-tickets.models';
import { HrTicketsService } from './hr-tickets.service';

/** Mirrors HrTicket.cs's guard clauses exactly -- an action is offered only from the states the backend actually accepts it from. */
const CLOSED_STATUSES = ['Resolved', 'Closed'];

@Component({
  selector: 'his-hr-hr-ticket-detail-page',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [AppShellLayoutComponent, ButtonComponent, InputComponent, FormsModule, HrNavComponent],
  template: `
    <gl-app-shell-layout>
      <div gl-sidebar-nav>
        <his-hr-nav />
      </div>

      @if (ticket(); as t) {
        <div class="contract-form">
          <h1>{{ t.ticketNumber }} — {{ t.subject }}</h1>

          <div class="contract-form__status-bar">
            <span>Status: <strong>{{ t.status }}</strong> &middot; Due by {{ t.dueBy }}</span>
            <div class="contract-form__status-actions">
              @if (!isClosedOrResolved(t)) {
                <gl-button [loading]="actionLoading()" [disabled]="!assignAgentIdInput" (pressed)="assign(t)">Assign</gl-button>
              }
              @if (t.status === 'Assigned') {
                <gl-button [loading]="actionLoading()" (pressed)="startProgress(t)">Start Progress</gl-button>
              }
              @if (!isClosedOrResolved(t)) {
                <gl-button variant="secondary" [loading]="actionLoading()" [disabled]="!escalationReasonInput" (pressed)="escalate(t)">
                  Escalate
                </gl-button>
              }
              @if (t.status === 'Assigned' || t.status === 'InProgress' || t.status === 'Escalated') {
                <gl-button [loading]="actionLoading()" [disabled]="!resolutionNotesInput" (pressed)="resolve(t)">Resolve</gl-button>
              }
              @if (t.status === 'Resolved') {
                <gl-button variant="danger" [loading]="actionLoading()" (pressed)="close(t)">Close</gl-button>
              }
            </div>
          </div>

          @if (!isClosedOrResolved(t)) {
            <section class="contract-form__card">
              <div class="contract-form__section-title">Assign Agent</div>
              <label class="master-data-page__field">
                Agent <span aria-hidden="true">*</span>
                <select class="master-data-page__select" [(ngModel)]="assignAgentIdInput" [ngModelOptions]="{ standalone: true }">
                  <option [ngValue]="null">Select agent...</option>
                  @for (e of employees(); track e.id) {
                    <option [ngValue]="e.id">{{ e.fullName }}</option>
                  }
                </select>
              </label>
            </section>

            <section class="contract-form__card">
              <div class="contract-form__section-title">Escalate</div>
              <gl-input label="Reason" [(ngModel)]="escalationReasonInput" [ngModelOptions]="{ standalone: true }" />
            </section>
          }

          @if (t.status === 'Assigned' || t.status === 'InProgress' || t.status === 'Escalated') {
            <section class="contract-form__card">
              <div class="contract-form__section-title">Resolve</div>
              <gl-input label="Resolution Notes" [(ngModel)]="resolutionNotesInput" [ngModelOptions]="{ standalone: true }" />
            </section>
          }

          <section class="contract-form__card">
            <div class="contract-form__section-title">Details</div>
            <p>{{ t.employeeNumber }} — {{ t.employeeName }} &middot; {{ t.category }} &middot; Priority: {{ t.priority }}</p>
            <p>{{ t.description }}</p>
            @if (t.assignedAgentName) { <p>Assigned to: {{ t.assignedAgentName }}</p> }
            @if (t.escalationReason) { <p>Escalated: {{ t.escalationReason }}</p> }
            @if (t.resolutionNotes) { <p>Resolution: {{ t.resolutionNotes }} @if (t.resolvedAt) { ({{ t.resolvedAt.substring(0, 10) }}) }</p> }
            @if (t.closedAt) { <p>Closed: {{ t.closedAt.substring(0, 10) }}</p> }
          </section>

          <section class="contract-form__card">
            <div class="contract-form__section-title">Add Comment</div>
            <form (ngSubmit)="addComment(t)" class="master-data-page__form">
              <gl-input label="Comment" [(ngModel)]="newCommentInput" [ngModelOptions]="{ standalone: true }" name="newComment" />
              <div class="master-data-page__form-actions">
                <gl-button [loading]="addingComment()" [disabled]="!newCommentInput" (pressed)="addComment(t)">Add Comment</gl-button>
              </div>
            </form>
          </section>

          <section class="contract-form__card">
            <div class="contract-form__section-title">Comments</div>
            @if (comments().length === 0) {
              <p class="privilege-detail__empty">No comments yet.</p>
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

  protected readonly ticket = signal<HrTicket | null>(null);
  protected readonly comments = signal<TicketComment[]>([]);
  protected readonly employees = signal<Employee[]>([]);
  protected readonly actionLoading = signal(false);
  protected readonly addingComment = signal(false);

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
        this.toastService.error('That action is not valid right now.');
        this.actionLoading.set(false);
      },
    });
  }

  protected assign(t: HrTicket): void {
    if (!this.assignAgentIdInput) {
      return;
    }

    this.runLifecycleAction(this.ticketsService.assign(t.id, this.assignAgentIdInput), 'Ticket assigned.');
  }

  protected startProgress(t: HrTicket): void {
    this.runLifecycleAction(this.ticketsService.startProgress(t.id), 'Ticket moved to in progress.');
  }

  protected escalate(t: HrTicket): void {
    if (!this.escalationReasonInput) {
      return;
    }

    this.runLifecycleAction(this.ticketsService.escalate(t.id, this.escalationReasonInput), 'Ticket escalated.');
  }

  protected resolve(t: HrTicket): void {
    if (!this.resolutionNotesInput) {
      return;
    }

    this.runLifecycleAction(this.ticketsService.resolve(t.id, this.resolutionNotesInput), 'Ticket resolved.');
  }

  protected close(t: HrTicket): void {
    this.runLifecycleAction(this.ticketsService.close(t.id), 'Ticket closed.');
  }

  protected addComment(t: HrTicket): void {
    if (!this.newCommentInput) {
      return;
    }

    this.addingComment.set(true);

    this.ticketsService.addComment(t.id, this.newCommentInput).subscribe({
      next: () => {
        this.toastService.success('Comment added.');
        this.addingComment.set(false);
        this.newCommentInput = '';
        this.load();
      },
      error: () => {
        this.toastService.error('Failed to add comment.');
        this.addingComment.set(false);
      },
    });
  }
}
