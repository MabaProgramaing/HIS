import { ChangeDetectionStrategy, Component, inject, signal } from '@angular/core';
import { ActivatedRoute } from '@angular/router';
import { FormsModule } from '@angular/forms';
import { AppShellLayoutComponent, ButtonComponent, InputComponent, ToastService } from '@greenland/his-shared';
import { Observable } from 'rxjs';
import { HrNavComponent } from '../shared/hr-nav.component';
import { Employee } from '../employees/employee.models';
import { EmployeeService } from '../employees/employee.service';
import { DISCIPLINARY_ACTION_TYPES, DISCIPLINARY_APPEAL_OUTCOMES, DisciplinaryAction, DisciplinaryCase } from './disciplinary-cases.models';
import { DisciplinaryCaseService } from './disciplinary-cases.service';

type ActionRowKind = 'approve' | 'reject' | 'appeal' | 'resolveAppeal';

@Component({
  selector: 'his-hr-disciplinary-case-detail-page',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [AppShellLayoutComponent, ButtonComponent, InputComponent, FormsModule, HrNavComponent],
  template: `
    <gl-app-shell-layout>
      <div gl-sidebar-nav>
        <his-hr-nav />
      </div>

      @if (disciplinaryCase(); as c) {
        <div class="contract-form">
          <h1>{{ c.employeeName }} — Disciplinary Case</h1>

          <div class="contract-form__status-bar">
            <span>Status: <strong>{{ c.status }}</strong></span>
            <div class="contract-form__status-actions">
              @if (c.status === 'Reported') {
                <gl-button [loading]="actionLoading()" [disabled]="!investigatorIdInput" (pressed)="startInvestigation(c)">Start Investigation</gl-button>
              }
              @if (c.status === 'UnderInvestigation') {
                <gl-button [loading]="actionLoading()" [disabled]="!hearingDateInput" (pressed)="scheduleHearing(c)">Schedule Hearing</gl-button>
              }
              @if (c.status === 'HearingScheduled') {
                <gl-button [loading]="actionLoading()" [disabled]="!decisionSummaryInput || !decisionDateInput" (pressed)="recordDecision(c)">Record Decision</gl-button>
              }
              @if (c.status === 'DecisionMade') {
                <gl-button [loading]="actionLoading()" (pressed)="close(c)">Close</gl-button>
              }
            </div>
          </div>

          @if (c.status === 'Reported') {
            <section class="contract-form__card">
              <div class="contract-form__section-title">Start Investigation</div>
              <label class="master-data-page__field">
                Investigator <span aria-hidden="true">*</span>
                <select class="master-data-page__select" [(ngModel)]="investigatorIdInput" [ngModelOptions]="{ standalone: true }">
                  <option [ngValue]="null">Select investigator...</option>
                  @for (e of employees(); track e.id) {
                    <option [ngValue]="e.id">{{ e.fullName }}</option>
                  }
                </select>
              </label>
            </section>
          }

          @if (c.status === 'UnderInvestigation') {
            <section class="contract-form__card">
              <div class="contract-form__section-title">Schedule Hearing</div>
              <div class="contract-form__row">
                <gl-input type="date" label="Hearing Date" [(ngModel)]="hearingDateInput" [ngModelOptions]="{ standalone: true }" placeholder="YYYY-MM-DD" />
                <gl-input label="Hearing Notes" [(ngModel)]="hearingNotesInput" [ngModelOptions]="{ standalone: true }" placeholder="optional" />
              </div>
            </section>
          }

          @if (c.status === 'HearingScheduled') {
            <section class="contract-form__card">
              <div class="contract-form__section-title">Record Decision</div>
              <div class="contract-form__row">
                <gl-input label="Decision Summary" [(ngModel)]="decisionSummaryInput" [ngModelOptions]="{ standalone: true }" />
                <gl-input type="date" label="Decision Date" [(ngModel)]="decisionDateInput" [ngModelOptions]="{ standalone: true }" placeholder="YYYY-MM-DD" />
              </div>
            </section>
          }

          @if (c.status === 'DecisionMade') {
            <section class="contract-form__card">
              <div class="contract-form__section-title">Close Case</div>
              <gl-input label="Closure Notes" [(ngModel)]="closureNotesInput" [ngModelOptions]="{ standalone: true }" placeholder="optional" />
            </section>
          }

          <section class="contract-form__card">
            <div class="contract-form__section-title">Details</div>
            <p>Reported By: {{ c.reportedBy }} &middot; Incident Date: {{ c.incidentDate }}</p>
            <p>{{ c.description }}</p>
            @if (c.investigatorName) { <p>Investigator: {{ c.investigatorName }}</p> }
            @if (c.hearingDate) { <p>Hearing: {{ c.hearingDate }}@if (c.hearingNotes) { — {{ c.hearingNotes }} }</p> }
            @if (c.decisionSummary) { <p>Decision ({{ c.decisionDate }}): {{ c.decisionSummary }}</p> }
            @if (c.closureNotes) { <p>Closure Notes: {{ c.closureNotes }}</p> }
          </section>

          @if (c.status === 'DecisionMade') {
            <section class="contract-form__card">
              <div class="contract-form__section-title">Add Action</div>
              <div class="contract-form__row">
                <label class="master-data-page__field">
                  Action Type
                  <select class="master-data-page__select" [(ngModel)]="newActionTypeInput" [ngModelOptions]="{ standalone: true }">
                    @for (t of actionTypes; track t.value) {
                      <option [ngValue]="t.value">{{ t.label }}</option>
                    }
                  </select>
                </label>
                <gl-input label="Description" [(ngModel)]="newActionDescriptionInput" [ngModelOptions]="{ standalone: true }" [required]="true" />
              </div>
              @if (newActionTypeInput === 3) {
                <div class="contract-form__row">
                  <gl-input type="date" label="Suspension Start" [(ngModel)]="newActionSuspensionStartInput" [ngModelOptions]="{ standalone: true }" placeholder="YYYY-MM-DD" />
                  <gl-input type="date" label="Suspension End" [(ngModel)]="newActionSuspensionEndInput" [ngModelOptions]="{ standalone: true }" placeholder="YYYY-MM-DD" />
                </div>
              }
              <div class="master-data-page__form-actions">
                <gl-button [loading]="addingAction()" [disabled]="!newActionDescriptionInput" (pressed)="addAction(c)">Add Action</gl-button>
              </div>
            </section>
          }

          <section class="contract-form__card">
            <div class="contract-form__section-title">Actions</div>
            @if (actions().length === 0) {
              <p class="privilege-detail__empty">No actions yet.</p>
            } @else {
              <div class="master-data-page__table-wrap">
                <table class="master-data-page__table">
                  <thead>
                    <tr>
                      <th>Type</th>
                      <th>Description</th>
                      <th>Status</th>
                      <th class="master-data-page__actions-col">Actions</th>
                    </tr>
                  </thead>
                  <tbody>
                    @for (a of actions(); track a.id) {
                      <tr>
                        <td>{{ a.actionType }}</td>
                        <td>
                          {{ a.description }}
                          @if (a.suspensionStartDate) { <br />({{ a.suspensionStartDate }} – {{ a.suspensionEndDate }}) }
                          @if (a.hrRejectionReason) { <br />Rejected: {{ a.hrRejectionReason }} }
                          @if (a.appealReason) { <br />Appeal: {{ a.appealReason }} }
                          @if (a.appealOutcome) { <br />Appeal Outcome: {{ a.appealOutcome }}@if (a.appealNotes) { — {{ a.appealNotes }} } }
                        </td>
                        <td>{{ a.status }}</td>
                        <td class="master-data-page__actions-col">
                          @if (activeActionRowId() === a.id && activeActionRowKind() === 'approve') {
                            <div class="contract-form__row">
                              <gl-input label="Approved By" [(ngModel)]="approvedByInput" [ngModelOptions]="{ standalone: true }" />
                              <gl-button [loading]="rowActionLoading()" [disabled]="!approvedByInput" (pressed)="approveAction(a)">Confirm</gl-button>
                              <gl-button variant="secondary" (pressed)="cancelRowAction()">Cancel</gl-button>
                            </div>
                          } @else if (activeActionRowId() === a.id && activeActionRowKind() === 'reject') {
                            <div class="contract-form__row">
                              <gl-input label="Reason" [(ngModel)]="rejectReasonInput" [ngModelOptions]="{ standalone: true }" />
                              <gl-button variant="danger" [loading]="rowActionLoading()" [disabled]="!rejectReasonInput" (pressed)="rejectAction(a)">Confirm</gl-button>
                              <gl-button variant="secondary" (pressed)="cancelRowAction()">Cancel</gl-button>
                            </div>
                          } @else if (activeActionRowId() === a.id && activeActionRowKind() === 'appeal') {
                            <div class="contract-form__row">
                              <gl-input label="Appeal Reason" [(ngModel)]="appealReasonInput" [ngModelOptions]="{ standalone: true }" />
                              <gl-button [loading]="rowActionLoading()" [disabled]="!appealReasonInput" (pressed)="appealAction(a)">Confirm</gl-button>
                              <gl-button variant="secondary" (pressed)="cancelRowAction()">Cancel</gl-button>
                            </div>
                          } @else if (activeActionRowId() === a.id && activeActionRowKind() === 'resolveAppeal') {
                            <div class="contract-form__row">
                              <label class="master-data-page__field">
                                Outcome
                                <select class="master-data-page__select" [(ngModel)]="appealOutcomeInput" [ngModelOptions]="{ standalone: true }">
                                  @for (o of appealOutcomes; track o.value) {
                                    <option [ngValue]="o.value">{{ o.label }}</option>
                                  }
                                </select>
                              </label>
                              <gl-input label="Notes" [(ngModel)]="appealNotesInput" [ngModelOptions]="{ standalone: true }" placeholder="optional" />
                              <gl-button [loading]="rowActionLoading()" (pressed)="resolveAppeal(a)">Confirm</gl-button>
                              <gl-button variant="secondary" (pressed)="cancelRowAction()">Cancel</gl-button>
                            </div>
                          } @else {
                            @if (a.status === 'Proposed') {
                              <gl-button variant="ghost" (pressed)="startRowAction(a, 'approve')">Approve</gl-button>
                              <gl-button variant="ghost" (pressed)="startRowAction(a, 'reject')">Reject</gl-button>
                            }
                            @if (a.status === 'HrApproved') {
                              <gl-button variant="ghost" [loading]="issuingActionId() === a.id" (pressed)="issueAction(a)">Issue</gl-button>
                            }
                            @if (a.status === 'Issued') {
                              <gl-button variant="ghost" (pressed)="startRowAction(a, 'appeal')">Appeal</gl-button>
                            }
                            @if (a.status === 'Appealed') {
                              <gl-button variant="ghost" (pressed)="startRowAction(a, 'resolveAppeal')">Resolve Appeal</gl-button>
                            }
                          }
                        </td>
                      </tr>
                    }
                  </tbody>
                </table>
              </div>
            }
          </section>
        </div>
      }
    </gl-app-shell-layout>
  `,
  styleUrl: '../privileges/privilege-request-detail.page.scss',
})
export class DisciplinaryCaseDetailPage {
  private readonly caseService = inject(DisciplinaryCaseService);
  private readonly employeeService = inject(EmployeeService);
  private readonly toastService = inject(ToastService);
  private readonly route = inject(ActivatedRoute);

  protected readonly actionTypes = DISCIPLINARY_ACTION_TYPES;
  protected readonly appealOutcomes = DISCIPLINARY_APPEAL_OUTCOMES;
  protected readonly disciplinaryCase = signal<DisciplinaryCase | null>(null);
  protected readonly actions = signal<DisciplinaryAction[]>([]);
  protected readonly employees = signal<Employee[]>([]);
  protected readonly actionLoading = signal(false);
  protected readonly addingAction = signal(false);
  protected readonly rowActionLoading = signal(false);
  protected readonly issuingActionId = signal<string | null>(null);
  protected readonly activeActionRowId = signal<string | null>(null);
  protected readonly activeActionRowKind = signal<ActionRowKind | null>(null);

  protected investigatorIdInput: string | null = null;
  protected hearingDateInput = '';
  protected hearingNotesInput = '';
  protected decisionSummaryInput = '';
  protected decisionDateInput = '';
  protected closureNotesInput = '';

  protected newActionTypeInput = 0;
  protected newActionDescriptionInput = '';
  protected newActionSuspensionStartInput = '';
  protected newActionSuspensionEndInput = '';

  protected approvedByInput = '';
  protected rejectReasonInput = '';
  protected appealReasonInput = '';
  protected appealOutcomeInput = 0;
  protected appealNotesInput = '';

  private caseId!: string;

  constructor() {
    this.employeeService.list(null, null, null, false, 1, 200).subscribe((page) => this.employees.set([...page.items]));

    this.route.paramMap.subscribe((params) => {
      const id = params.get('id');

      if (id) {
        this.caseId = id;
        this.load();
      }
    });
  }

  private load(): void {
    this.investigatorIdInput = null;
    this.hearingDateInput = '';
    this.hearingNotesInput = '';
    this.decisionSummaryInput = '';
    this.decisionDateInput = '';
    this.closureNotesInput = '';
    this.newActionTypeInput = 0;
    this.newActionDescriptionInput = '';
    this.newActionSuspensionStartInput = '';
    this.newActionSuspensionEndInput = '';
    this.cancelRowAction();
    this.caseService.getById(this.caseId).subscribe((c) => this.disciplinaryCase.set(c));
    this.caseService.listActions(this.caseId).subscribe((actions) => this.actions.set([...actions]));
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

  protected startInvestigation(c: DisciplinaryCase): void {
    if (!this.investigatorIdInput) {
      return;
    }

    this.runLifecycleAction(this.caseService.startInvestigation(c.id, this.investigatorIdInput), 'Investigation started.');
  }

  protected scheduleHearing(c: DisciplinaryCase): void {
    if (!this.hearingDateInput) {
      return;
    }

    this.runLifecycleAction(this.caseService.scheduleHearing(c.id, this.hearingDateInput, this.hearingNotesInput || null), 'Hearing scheduled.');
  }

  protected recordDecision(c: DisciplinaryCase): void {
    if (!this.decisionSummaryInput || !this.decisionDateInput) {
      return;
    }

    this.runLifecycleAction(this.caseService.recordDecision(c.id, this.decisionSummaryInput, this.decisionDateInput), 'Decision recorded.');
  }

  protected close(c: DisciplinaryCase): void {
    this.runLifecycleAction(this.caseService.close(c.id, this.closureNotesInput || null), 'Case closed.');
  }

  protected addAction(c: DisciplinaryCase): void {
    if (!this.newActionDescriptionInput) {
      return;
    }

    const isSuspension = this.newActionTypeInput === 3;
    this.addingAction.set(true);

    this.caseService
      .addAction(
        c.id,
        this.newActionTypeInput,
        this.newActionDescriptionInput,
        isSuspension ? this.newActionSuspensionStartInput || null : null,
        isSuspension ? this.newActionSuspensionEndInput || null : null,
      )
      .subscribe({
        next: () => {
          this.toastService.success('Action added.');
          this.addingAction.set(false);
          this.newActionDescriptionInput = '';
          this.newActionSuspensionStartInput = '';
          this.newActionSuspensionEndInput = '';
          this.load();
        },
        error: () => {
          this.toastService.error('Failed to add action.');
          this.addingAction.set(false);
        },
      });
  }

  protected startRowAction(action: DisciplinaryAction, kind: ActionRowKind): void {
    this.activeActionRowId.set(action.id);
    this.activeActionRowKind.set(kind);
    this.approvedByInput = '';
    this.rejectReasonInput = '';
    this.appealReasonInput = '';
    this.appealOutcomeInput = 0;
    this.appealNotesInput = '';
  }

  protected cancelRowAction(): void {
    this.activeActionRowId.set(null);
    this.activeActionRowKind.set(null);
  }

  protected approveAction(action: DisciplinaryAction): void {
    if (!this.approvedByInput) {
      return;
    }

    this.rowActionLoading.set(true);

    this.caseService.approveAction(action.id, this.approvedByInput).subscribe({
      next: () => {
        this.toastService.success('Action approved.');
        this.rowActionLoading.set(false);
        this.cancelRowAction();
        this.load();
      },
      error: () => {
        this.toastService.error('Failed to approve action.');
        this.rowActionLoading.set(false);
      },
    });
  }

  protected rejectAction(action: DisciplinaryAction): void {
    if (!this.rejectReasonInput) {
      return;
    }

    this.rowActionLoading.set(true);

    this.caseService.rejectAction(action.id, this.rejectReasonInput).subscribe({
      next: () => {
        this.toastService.success('Action rejected.');
        this.rowActionLoading.set(false);
        this.cancelRowAction();
        this.load();
      },
      error: () => {
        this.toastService.error('Failed to reject action.');
        this.rowActionLoading.set(false);
      },
    });
  }

  protected issueAction(action: DisciplinaryAction): void {
    this.issuingActionId.set(action.id);

    this.caseService.issueAction(action.id).subscribe({
      next: () => {
        this.toastService.success('Action issued.');
        this.issuingActionId.set(null);
        this.load();
      },
      error: () => {
        this.toastService.error('Failed to issue action.');
        this.issuingActionId.set(null);
      },
    });
  }

  protected appealAction(action: DisciplinaryAction): void {
    if (!this.appealReasonInput) {
      return;
    }

    this.rowActionLoading.set(true);

    this.caseService.appealAction(action.id, this.appealReasonInput).subscribe({
      next: () => {
        this.toastService.success('Appeal filed.');
        this.rowActionLoading.set(false);
        this.cancelRowAction();
        this.load();
      },
      error: () => {
        this.toastService.error('Failed to file appeal.');
        this.rowActionLoading.set(false);
      },
    });
  }

  protected resolveAppeal(action: DisciplinaryAction): void {
    this.rowActionLoading.set(true);

    this.caseService.resolveAppeal(action.id, this.appealOutcomeInput, this.appealNotesInput || null).subscribe({
      next: () => {
        this.toastService.success('Appeal resolved.');
        this.rowActionLoading.set(false);
        this.cancelRowAction();
        this.load();
      },
      error: () => {
        this.toastService.error('Failed to resolve appeal.');
        this.rowActionLoading.set(false);
      },
    });
  }
}
