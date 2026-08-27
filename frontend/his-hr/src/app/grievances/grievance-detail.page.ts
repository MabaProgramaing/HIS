import { ChangeDetectionStrategy, Component, inject, signal } from '@angular/core';
import { ActivatedRoute } from '@angular/router';
import { FormsModule } from '@angular/forms';
import { AppShellLayoutComponent, ButtonComponent, InputComponent, ToastService } from '@greenland/his-shared';
import { Observable } from 'rxjs';
import { SelectModule } from 'primeng/select';
import { HrNavComponent } from '../shared/hr-nav.component';
import { Employee } from '../employees/employee.models';
import { EmployeeService } from '../employees/employee.service';
import { Grievance, GrievanceInvestigationNote } from './grievances.models';
import { GrievanceService } from './grievances.service';

@Component({
  selector: 'his-hr-grievance-detail-page',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [AppShellLayoutComponent, ButtonComponent, InputComponent, FormsModule, SelectModule, HrNavComponent],
  template: `
    <gl-app-shell-layout>
      <div gl-sidebar-nav>
        <his-hr-nav />
      </div>

      @if (grievance(); as g) {
        <div class="contract-form">
          <h1>{{ g.isAnonymous ? 'Anonymous Grievance' : (g.employeeName ?? 'Grievance') }}</h1>

          <div class="contract-form__status-bar">
            <span>Status: <strong>{{ g.status }}</strong></span>
            <div class="contract-form__status-actions">
              @if (g.status === 'Filed') {
                <gl-button [loading]="actionLoading()" [disabled]="!investigatorIdInput" (pressed)="assignInvestigator(g)">Assign Investigator</gl-button>
              }
              @if (g.status === 'UnderReview' || g.status === 'Escalated') {
                <gl-button [loading]="actionLoading()" [disabled]="!resolutionOutcomeInput" (pressed)="resolve(g)">Resolve</gl-button>
                <gl-button variant="danger" [loading]="actionLoading()" [disabled]="!dismissalReasonInput" (pressed)="dismiss(g)">Dismiss</gl-button>
              }
              @if (g.status === 'UnderReview') {
                <gl-button variant="secondary" [loading]="actionLoading()" [disabled]="!escalationReasonInput" (pressed)="escalate(g)">Escalate</gl-button>
              }
              @if ((g.status === 'Resolved' || g.status === 'Dismissed') && !g.isAppealed) {
                <gl-button variant="secondary" [loading]="actionLoading()" [disabled]="!appealReasonInput" (pressed)="fileAppeal(g)">File Appeal</gl-button>
              }
              @if (g.isAppealed && !g.appealResolvedAt) {
                <gl-button [loading]="actionLoading()" [disabled]="!appealOutcomeInput" (pressed)="resolveAppeal(g)">Resolve Appeal</gl-button>
              }
            </div>
          </div>

          @if (g.status === 'Filed') {
            <section class="contract-form__card">
              <div class="contract-form__section-title">Assign Investigator</div>
              <div class="contract-form__row">
                <label class="master-data-page__field" for="grievance-investigator-id-input">
                  Investigator <span aria-hidden="true">*</span>
                  <p-select
                    inputId="grievance-investigator-id-input"
                    [(ngModel)]="investigatorIdInput"
                    [ngModelOptions]="{ standalone: true }"
                    [options]="employees()"
                    optionLabel="fullName"
                    optionValue="id"
                    placeholder="Select investigator..."
                    [filter]="true"
                    fluid
                  />
                </label>
                <gl-input label="SLA Due Date" [(ngModel)]="slaDueDateInput" [ngModelOptions]="{ standalone: true }" placeholder="optional, YYYY-MM-DD" />
              </div>
            </section>
          }

          @if (g.status === 'UnderReview') {
            <section class="contract-form__card">
              <div class="contract-form__section-title">Escalate</div>
              <gl-input label="Reason" [(ngModel)]="escalationReasonInput" [ngModelOptions]="{ standalone: true }" />
            </section>
          }

          @if (g.status === 'UnderReview' || g.status === 'Escalated') {
            <section class="contract-form__card">
              <div class="contract-form__section-title">Resolve</div>
              <div class="contract-form__row">
                <gl-input label="Outcome" [(ngModel)]="resolutionOutcomeInput" [ngModelOptions]="{ standalone: true }" />
                <gl-input label="Notes" [(ngModel)]="resolutionNotesInput" [ngModelOptions]="{ standalone: true }" placeholder="optional" />
              </div>
            </section>

            <section class="contract-form__card">
              <div class="contract-form__section-title">Dismiss</div>
              <gl-input label="Reason" [(ngModel)]="dismissalReasonInput" [ngModelOptions]="{ standalone: true }" />
            </section>
          }

          @if ((g.status === 'Resolved' || g.status === 'Dismissed') && !g.isAppealed) {
            <section class="contract-form__card">
              <div class="contract-form__section-title">File Appeal</div>
              <gl-input label="Reason" [(ngModel)]="appealReasonInput" [ngModelOptions]="{ standalone: true }" />
            </section>
          }

          @if (g.isAppealed && !g.appealResolvedAt) {
            <section class="contract-form__card">
              <div class="contract-form__section-title">Resolve Appeal</div>
              <gl-input label="Outcome" [(ngModel)]="appealOutcomeInput" [ngModelOptions]="{ standalone: true }" />
            </section>
          }

          <section class="contract-form__card">
            <div class="contract-form__section-title">Details</div>
            <p>Category: {{ g.category }} &middot; Confidentiality: {{ g.confidentialityLevel }} &middot; Filed: {{ g.filedDate }}</p>
            <p>{{ g.description }}</p>
            @if (g.againstEmployeeName) { <p>Against: {{ g.againstEmployeeName }}</p> }
            @if (g.investigatorName) { <p>Investigator: {{ g.investigatorName }}@if (g.slaDueDate) { — SLA due {{ g.slaDueDate }} }</p> }
            @if (g.escalationReason) { <p>Escalated: {{ g.escalationReason }}</p> }
            @if (g.resolutionOutcome) { <p>Resolution: {{ g.resolutionOutcome }}@if (g.resolutionNotes) { — {{ g.resolutionNotes }} }</p> }
            @if (g.dismissalReason) { <p>Dismissed: {{ g.dismissalReason }}</p> }
            @if (g.isAppealed) { <p>Appeal: {{ g.appealReason }}@if (g.appealOutcome) { — Outcome: {{ g.appealOutcome }} }</p> }
          </section>

          <section class="contract-form__card">
            <div class="contract-form__section-title">Add Investigation Note</div>
            <form (ngSubmit)="addNote(g)" class="master-data-page__form">
              <div class="contract-form__row">
                <gl-input label="Note" [(ngModel)]="newNoteInput" [ngModelOptions]="{ standalone: true }" name="newNote" />
                <gl-input label="Recorded By" [(ngModel)]="newNoteRecordedByInput" [ngModelOptions]="{ standalone: true }" name="newNoteRecordedBy" />
              </div>
              <div class="master-data-page__form-actions">
                <gl-button [loading]="addingNote()" [disabled]="!newNoteInput || !newNoteRecordedByInput" (pressed)="addNote(g)">Add Note</gl-button>
              </div>
            </form>
          </section>

          <section class="contract-form__card">
            <div class="contract-form__section-title">Investigation Notes</div>
            @if (notes().length === 0) {
              <p class="privilege-detail__empty">No investigation notes yet.</p>
            } @else {
              <div class="privilege-detail__list">
                @for (n of notes(); track n.id) {
                  <div class="privilege-detail__item">
                    <span><strong>{{ n.recordedBy }}</strong> ({{ n.recordedAt.substring(0, 10) }}) — {{ n.note }}</span>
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
export class GrievanceDetailPage {
  private readonly grievanceService = inject(GrievanceService);
  private readonly employeeService = inject(EmployeeService);
  private readonly toastService = inject(ToastService);
  private readonly route = inject(ActivatedRoute);

  protected readonly grievance = signal<Grievance | null>(null);
  protected readonly notes = signal<GrievanceInvestigationNote[]>([]);
  protected readonly employees = signal<Employee[]>([]);
  protected readonly actionLoading = signal(false);
  protected readonly addingNote = signal(false);

  protected investigatorIdInput: string | null = null;
  protected slaDueDateInput = '';
  protected escalationReasonInput = '';
  protected resolutionOutcomeInput = '';
  protected resolutionNotesInput = '';
  protected dismissalReasonInput = '';
  protected appealReasonInput = '';
  protected appealOutcomeInput = '';
  protected newNoteInput = '';
  protected newNoteRecordedByInput = '';

  private grievanceId!: string;

  constructor() {
    this.employeeService.list(null, null, null, false, 1, 200).subscribe((page) => this.employees.set([...page.items]));

    this.route.paramMap.subscribe((params) => {
      const id = params.get('id');

      if (id) {
        this.grievanceId = id;
        this.load();
      }
    });
  }

  private load(): void {
    this.investigatorIdInput = null;
    this.slaDueDateInput = '';
    this.escalationReasonInput = '';
    this.resolutionOutcomeInput = '';
    this.resolutionNotesInput = '';
    this.dismissalReasonInput = '';
    this.appealReasonInput = '';
    this.appealOutcomeInput = '';
    this.grievanceService.getById(this.grievanceId).subscribe((g) => this.grievance.set(g));
    this.grievanceService.listInvestigationNotes(this.grievanceId).subscribe((notes) => this.notes.set([...notes]));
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

  protected assignInvestigator(g: Grievance): void {
    if (!this.investigatorIdInput) {
      return;
    }

    this.runLifecycleAction(this.grievanceService.assignInvestigator(g.id, this.investigatorIdInput, this.slaDueDateInput || null), 'Investigator assigned.');
  }

  protected escalate(g: Grievance): void {
    if (!this.escalationReasonInput) {
      return;
    }

    this.runLifecycleAction(this.grievanceService.escalate(g.id, this.escalationReasonInput), 'Grievance escalated.');
  }

  protected resolve(g: Grievance): void {
    if (!this.resolutionOutcomeInput) {
      return;
    }

    this.runLifecycleAction(this.grievanceService.resolve(g.id, this.resolutionOutcomeInput, this.resolutionNotesInput || null), 'Grievance resolved.');
  }

  protected dismiss(g: Grievance): void {
    if (!this.dismissalReasonInput) {
      return;
    }

    this.runLifecycleAction(this.grievanceService.dismiss(g.id, this.dismissalReasonInput), 'Grievance dismissed.');
  }

  protected fileAppeal(g: Grievance): void {
    if (!this.appealReasonInput) {
      return;
    }

    this.runLifecycleAction(this.grievanceService.appeal(g.id, this.appealReasonInput), 'Appeal filed.');
  }

  protected resolveAppeal(g: Grievance): void {
    if (!this.appealOutcomeInput) {
      return;
    }

    this.runLifecycleAction(this.grievanceService.resolveAppeal(g.id, this.appealOutcomeInput), 'Appeal resolved.');
  }

  protected addNote(g: Grievance): void {
    if (!this.newNoteInput || !this.newNoteRecordedByInput) {
      return;
    }

    this.addingNote.set(true);

    this.grievanceService.addInvestigationNote(g.id, this.newNoteInput, this.newNoteRecordedByInput).subscribe({
      next: () => {
        this.toastService.success('Note added.');
        this.addingNote.set(false);
        this.newNoteInput = '';
        this.newNoteRecordedByInput = '';
        this.load();
      },
      error: () => {
        this.toastService.error('Failed to add note.');
        this.addingNote.set(false);
      },
    });
  }
}
