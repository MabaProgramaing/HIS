import { ChangeDetectionStrategy, Component, inject, signal } from '@angular/core';
import { ActivatedRoute } from '@angular/router';
import { FormsModule } from '@angular/forms';
import { AppShellLayoutComponent, ButtonComponent, InputComponent, ToastService } from '@greenland/his-shared';
import { Observable } from 'rxjs';
import { SelectModule } from 'primeng/select';
import { HrNavComponent } from '../shared/hr-nav.component';
import { Employee } from '../employees/employee.models';
import { EmployeeService } from '../employees/employee.service';
import { SafetyIncident } from './safety-incidents.models';
import { SafetyIncidentService } from './safety-incidents.service';

@Component({
  selector: 'his-hr-safety-incident-detail-page',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [AppShellLayoutComponent, ButtonComponent, InputComponent, FormsModule, SelectModule, HrNavComponent],
  template: `
    <gl-app-shell-layout>
      <div gl-sidebar-nav>
        <his-hr-nav />
      </div>

      @if (incident(); as i) {
        <div class="contract-form">
          <h1>{{ i.facilityName }} — Safety Incident</h1>

          <div class="contract-form__status-bar">
            <span>Status: <strong>{{ i.status }}</strong></span>
            <div class="contract-form__status-actions">
              @if (i.status === 'Reported') {
                <gl-button [loading]="actionLoading()" [disabled]="!investigatorIdInput" (pressed)="startInvestigation(i)">Start Investigation</gl-button>
              }
              @if (i.status === 'UnderInvestigation') {
                <gl-button [loading]="actionLoading()" [disabled]="!rootCauseInput || !correctiveActionsInput" (pressed)="recordActions(i)">Record Actions</gl-button>
              }
              @if (i.status === 'ActionTaken') {
                @if (i.injuredEmployeeId) {
                  <gl-button [loading]="actionLoading()" [disabled]="!returnToWorkDateInput" (pressed)="recordReturnToWork(i)">Record Return-to-Work</gl-button>
                }
                <gl-button [loading]="actionLoading()" (pressed)="close(i)">Close</gl-button>
              }
            </div>
          </div>

          @if (i.status === 'Reported') {
            <section class="contract-form__card">
              <div class="contract-form__section-title">Start Investigation</div>
              <label class="master-data-page__field" for="safety-investigator-id-input">
                Investigator <span aria-hidden="true">*</span>
                <p-select
                  inputId="safety-investigator-id-input"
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
            </section>
          }

          @if (i.status === 'UnderInvestigation') {
            <section class="contract-form__card">
              <div class="contract-form__section-title">Record Actions</div>
              <gl-input label="Root Cause" [(ngModel)]="rootCauseInput" [ngModelOptions]="{ standalone: true }" />
              <gl-input label="Corrective Actions" [(ngModel)]="correctiveActionsInput" [ngModelOptions]="{ standalone: true }" />
              <gl-input label="Preventive Actions" [(ngModel)]="preventiveActionsInput" [ngModelOptions]="{ standalone: true }" placeholder="optional" />
            </section>
          }

          @if (i.status === 'ActionTaken' && i.injuredEmployeeId) {
            <section class="contract-form__card">
              <div class="contract-form__section-title">Record Return-to-Work</div>
              <gl-input type="date" label="Return-to-Work Date" [(ngModel)]="returnToWorkDateInput" [ngModelOptions]="{ standalone: true }" placeholder="YYYY-MM-DD" />
            </section>
          }

          @if (i.status === 'ActionTaken') {
            <section class="contract-form__card">
              <div class="contract-form__section-title">Close Incident</div>
              <gl-input label="Closure Notes" [(ngModel)]="closureNotesInput" [ngModelOptions]="{ standalone: true }" placeholder="optional" />
            </section>
          }

          <section class="contract-form__card">
            <div class="contract-form__section-title">Details</div>
            <p>Type: {{ i.incidentType }} &middot; Severity: {{ i.severity }} &middot; Date/Time: {{ i.incidentDateTime }}</p>
            @if (i.orgUnitName) { <p>Org Unit: {{ i.orgUnitName }}</p> }
            @if (i.location) { <p>Location: {{ i.location }}</p> }
            <p>Reported By: {{ i.reportedByEmployeeName }}</p>
            @if (i.injuredEmployeeName) { <p>Injured Employee: {{ i.injuredEmployeeName }}</p> }
            <p>{{ i.description }}</p>
            @if (i.linkedExposureIncidentId) { <p>Linked Exposure Incident: {{ i.linkedExposureIncidentId }}</p> }
            @if (i.investigatorName) { <p>Investigator: {{ i.investigatorName }}</p> }
            @if (i.rootCause) { <p>Root Cause: {{ i.rootCause }}</p> }
            @if (i.correctiveActions) { <p>Corrective Actions: {{ i.correctiveActions }}</p> }
            @if (i.preventiveActions) { <p>Preventive Actions: {{ i.preventiveActions }}</p> }
            @if (i.returnToWorkDate) { <p>Return-to-Work: {{ i.returnToWorkDate }}</p> }
            @if (i.closureNotes) { <p>Closure Notes: {{ i.closureNotes }}</p> }
          </section>
        </div>
      }
    </gl-app-shell-layout>
  `,
  styleUrl: '../privileges/privilege-request-detail.page.scss',
})
export class SafetyIncidentDetailPage {
  private readonly incidentService = inject(SafetyIncidentService);
  private readonly employeeService = inject(EmployeeService);
  private readonly toastService = inject(ToastService);
  private readonly route = inject(ActivatedRoute);

  protected readonly incident = signal<SafetyIncident | null>(null);
  protected readonly employees = signal<Employee[]>([]);
  protected readonly actionLoading = signal(false);

  protected investigatorIdInput: string | null = null;
  protected rootCauseInput = '';
  protected correctiveActionsInput = '';
  protected preventiveActionsInput = '';
  protected returnToWorkDateInput = '';
  protected closureNotesInput = '';

  private incidentId!: string;

  constructor() {
    this.employeeService.list(null, null, null, false, 1, 200).subscribe((page) => this.employees.set([...page.items]));

    this.route.paramMap.subscribe((params) => {
      const id = params.get('id');

      if (id) {
        this.incidentId = id;
        this.load();
      }
    });
  }

  private load(): void {
    this.investigatorIdInput = null;
    this.rootCauseInput = '';
    this.correctiveActionsInput = '';
    this.preventiveActionsInput = '';
    this.returnToWorkDateInput = '';
    this.closureNotesInput = '';
    this.incidentService.getById(this.incidentId).subscribe((i) => this.incident.set(i));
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

  protected startInvestigation(i: SafetyIncident): void {
    if (!this.investigatorIdInput) {
      return;
    }

    this.runLifecycleAction(this.incidentService.startInvestigation(i.id, this.investigatorIdInput), 'Investigation started.');
  }

  protected recordActions(i: SafetyIncident): void {
    if (!this.rootCauseInput || !this.correctiveActionsInput) {
      return;
    }

    this.runLifecycleAction(
      this.incidentService.recordActions(i.id, this.rootCauseInput, this.correctiveActionsInput, this.preventiveActionsInput || null),
      'Actions recorded.',
    );
  }

  protected recordReturnToWork(i: SafetyIncident): void {
    if (!this.returnToWorkDateInput) {
      return;
    }

    this.runLifecycleAction(this.incidentService.recordReturnToWork(i.id, this.returnToWorkDateInput), 'Return-to-work recorded.');
  }

  protected close(i: SafetyIncident): void {
    this.runLifecycleAction(this.incidentService.close(i.id, this.closureNotesInput || null), 'Incident closed.');
  }
}
