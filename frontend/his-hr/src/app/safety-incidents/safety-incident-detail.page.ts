import { ChangeDetectionStrategy, Component, inject, signal } from '@angular/core';
import { ActivatedRoute } from '@angular/router';
import { FormsModule } from '@angular/forms';
import { AppShellLayoutComponent, ButtonComponent, InputComponent, SkeletonComponent, statusBadgeTone, ToastService } from '@greenland/his-shared';
import { TranslatePipe, TranslateService } from '@ngx-translate/core';
import { Observable } from 'rxjs';
import { SelectModule } from 'primeng/select';
import { HrNavComponent } from '../shared/hr-nav.component';
import { Employee } from '../employees/employee.models';
import { EmployeeService } from '../employees/employee.service';
import { SAFETY_INCIDENT_SEVERITIES, SAFETY_INCIDENT_STATUSES, SAFETY_INCIDENT_TYPES, SafetyIncident } from './safety-incidents.models';
import { SafetyIncidentService } from './safety-incidents.service';

@Component({
  selector: 'his-hr-safety-incident-detail-page',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [AppShellLayoutComponent, ButtonComponent, InputComponent, SkeletonComponent, FormsModule, SelectModule, HrNavComponent, TranslatePipe],
  template: `
    <gl-app-shell-layout [showThemeToggle]="true">
      <div gl-sidebar-nav>
        <his-hr-nav />
      </div>

      @if (incident(); as i) {
        <div class="contract-form">
          <h1>{{ i.facilityName }} — {{ 'safetyIncidents.detail.titleSuffix' | translate }}</h1>

          <div class="contract-form__status-bar">
            <span>
              {{ 'common.status' | translate }}:
              <span class="contract-form__badge" [class]="'contract-form__badge--' + badgeTone(i.status)">{{ statusLabel(i.status) }}</span>
            </span>
            <div class="contract-form__status-actions">
              @if (i.status === 'Reported') {
                <gl-button [loading]="actionLoading()" [disabled]="!investigatorIdInput" (pressed)="startInvestigation(i)">
                  {{ 'safetyIncidents.detail.startInvestigation' | translate }}
                </gl-button>
              }
              @if (i.status === 'UnderInvestigation') {
                <gl-button [loading]="actionLoading()" [disabled]="!rootCauseInput || !correctiveActionsInput" (pressed)="recordActions(i)">
                  {{ 'safetyIncidents.detail.recordActions' | translate }}
                </gl-button>
              }
              @if (i.status === 'ActionTaken') {
                @if (i.injuredEmployeeId) {
                  <gl-button [loading]="actionLoading()" [disabled]="!returnToWorkDateInput" (pressed)="recordReturnToWork(i)">
                    {{ 'safetyIncidents.detail.recordReturnToWork' | translate }}
                  </gl-button>
                }
                <gl-button [loading]="actionLoading()" (pressed)="close(i)">{{ 'safetyIncidents.detail.close' | translate }}</gl-button>
              }
            </div>
          </div>

          @if (i.status === 'Reported') {
            <section class="contract-form__card">
              <div class="contract-form__section-title">{{ 'safetyIncidents.detail.startInvestigation' | translate }}</div>
              <label class="master-data-page__field" for="safety-investigator-id-input">
                {{ 'safetyIncidents.detail.investigator' | translate }} <span aria-hidden="true">*</span>
                <p-select
                  inputId="safety-investigator-id-input"
                  [(ngModel)]="investigatorIdInput"
                  [ngModelOptions]="{ standalone: true }"
                  [options]="employees()"
                  optionLabel="fullName"
                  optionValue="id"
                  [placeholder]="'safetyIncidents.detail.selectInvestigator' | translate"
                  [filter]="true"
                  fluid
                />
              </label>
            </section>
          }

          @if (i.status === 'UnderInvestigation') {
            <section class="contract-form__card">
              <div class="contract-form__section-title">{{ 'safetyIncidents.detail.recordActions' | translate }}</div>
              <gl-input [multiline]="true" [label]="'safetyIncidents.detail.rootCause' | translate" [(ngModel)]="rootCauseInput" [ngModelOptions]="{ standalone: true }" />
              <gl-input [multiline]="true" [label]="'safetyIncidents.detail.correctiveActions' | translate" [(ngModel)]="correctiveActionsInput" [ngModelOptions]="{ standalone: true }" />
              <gl-input [multiline]="true"
                [label]="'safetyIncidents.detail.preventiveActions' | translate"
                [(ngModel)]="preventiveActionsInput"
                [ngModelOptions]="{ standalone: true }"
                [placeholder]="'safetyIncidents.optionalPlaceholder' | translate"
              />
            </section>
          }

          @if (i.status === 'ActionTaken' && i.injuredEmployeeId) {
            <section class="contract-form__card">
              <div class="contract-form__section-title">{{ 'safetyIncidents.detail.recordReturnToWork' | translate }}</div>
              <gl-input
                type="date"
                [label]="'safetyIncidents.detail.returnToWorkDate' | translate"
                [(ngModel)]="returnToWorkDateInput"
                [ngModelOptions]="{ standalone: true }"
                placeholder="YYYY-MM-DD"
              />
            </section>
          }

          @if (i.status === 'ActionTaken') {
            <section class="contract-form__card">
              <div class="contract-form__section-title">{{ 'safetyIncidents.detail.closeIncident' | translate }}</div>
              <gl-input [multiline]="true"
                [label]="'safetyIncidents.detail.closureNotes' | translate"
                [(ngModel)]="closureNotesInput"
                [ngModelOptions]="{ standalone: true }"
                [placeholder]="'safetyIncidents.optionalPlaceholder' | translate"
              />
            </section>
          }

          <section class="contract-form__card">
            <div class="contract-form__section-title">{{ 'safetyIncidents.detail.details' | translate }}</div>
            <p>
              {{ 'common.type' | translate }}: {{ incidentTypeLabel(i.incidentType) }} &middot; {{ 'safetyIncidents.detail.severity' | translate }}: {{ severityLabel(i.severity) }}
              &middot; {{ 'safetyIncidents.detail.dateTime' | translate }}: {{ i.incidentDateTime }}
            </p>
            @if (i.orgUnitName) { <p>{{ 'safetyIncidents.detail.orgUnit' | translate }}: {{ i.orgUnitName }}</p> }
            @if (i.location) { <p>{{ 'safetyIncidents.detail.location' | translate }}: {{ i.location }}</p> }
            <p>{{ 'safetyIncidents.detail.reportedBy' | translate }}: {{ i.reportedByEmployeeName }}</p>
            @if (i.injuredEmployeeName) { <p>{{ 'safetyIncidents.detail.injuredEmployee' | translate }}: {{ i.injuredEmployeeName }}</p> }
            <p>{{ i.description }}</p>
            @if (i.linkedExposureIncidentId) { <p>{{ 'safetyIncidents.detail.linkedExposureIncident' | translate }}: {{ i.linkedExposureIncidentId }}</p> }
            @if (i.investigatorName) { <p>{{ 'safetyIncidents.detail.investigator' | translate }}: {{ i.investigatorName }}</p> }
            @if (i.rootCause) { <p>{{ 'safetyIncidents.detail.rootCause' | translate }}: {{ i.rootCause }}</p> }
            @if (i.correctiveActions) { <p>{{ 'safetyIncidents.detail.correctiveActions' | translate }}: {{ i.correctiveActions }}</p> }
            @if (i.preventiveActions) { <p>{{ 'safetyIncidents.detail.preventiveActions' | translate }}: {{ i.preventiveActions }}</p> }
            @if (i.returnToWorkDate) { <p>{{ 'safetyIncidents.detail.returnToWork' | translate }}: {{ i.returnToWorkDate }}</p> }
            @if (i.closureNotes) { <p>{{ 'safetyIncidents.detail.closureNotes' | translate }}: {{ i.closureNotes }}</p> }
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
export class SafetyIncidentDetailPage {
  private readonly incidentService = inject(SafetyIncidentService);
  private readonly employeeService = inject(EmployeeService);
  private readonly toastService = inject(ToastService);
  private readonly route = inject(ActivatedRoute);
  private readonly translate = inject(TranslateService);

  protected readonly incident = signal<SafetyIncident | null>(null);
  protected readonly employees = signal<Employee[]>([]);
  protected readonly actionLoading = signal(false);

  protected readonly badgeTone = statusBadgeTone;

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

  protected incidentTypeLabel(typeName: string): string {
    const match = SAFETY_INCIDENT_TYPES.find((t) => t.name === typeName);
    return match ? this.translate.instant(`safetyIncidents.types.${match.translationKey}`) : typeName;
  }

  protected severityLabel(severityName: string): string {
    const match = SAFETY_INCIDENT_SEVERITIES.find((s) => s.name === severityName);
    return match ? this.translate.instant(`safetyIncidents.severities.${match.translationKey}`) : severityName;
  }

  protected statusLabel(status: string): string {
    const match = SAFETY_INCIDENT_STATUSES.find((s) => s.name === status);
    return match ? this.translate.instant(`safetyIncidents.statuses.${match.translationKey}`) : status;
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

  private runLifecycleAction(request$: Observable<void>, successMessageKey: string): void {
    this.actionLoading.set(true);

    request$.subscribe({
      next: () => {
        this.toastService.success(this.translate.instant(successMessageKey));
        this.actionLoading.set(false);
        this.load();
      },
      error: () => {
        this.toastService.error(this.translate.instant('safetyIncidents.toast.actionInvalid'));
        this.actionLoading.set(false);
      },
    });
  }

  protected startInvestigation(i: SafetyIncident): void {
    if (!this.investigatorIdInput) {
      return;
    }

    this.runLifecycleAction(this.incidentService.startInvestigation(i.id, this.investigatorIdInput), 'safetyIncidents.toast.investigationStarted');
  }

  protected recordActions(i: SafetyIncident): void {
    if (!this.rootCauseInput || !this.correctiveActionsInput) {
      return;
    }

    this.runLifecycleAction(
      this.incidentService.recordActions(i.id, this.rootCauseInput, this.correctiveActionsInput, this.preventiveActionsInput || null),
      'safetyIncidents.toast.actionsRecorded',
    );
  }

  protected recordReturnToWork(i: SafetyIncident): void {
    if (!this.returnToWorkDateInput) {
      return;
    }

    this.runLifecycleAction(this.incidentService.recordReturnToWork(i.id, this.returnToWorkDateInput), 'safetyIncidents.toast.returnToWorkRecorded');
  }

  protected close(i: SafetyIncident): void {
    this.runLifecycleAction(this.incidentService.close(i.id, this.closureNotesInput || null), 'safetyIncidents.toast.closed');
  }
}
