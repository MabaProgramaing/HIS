import { ChangeDetectionStrategy, Component, inject, signal } from '@angular/core';
import { ActivatedRoute } from '@angular/router';
import { FormsModule } from '@angular/forms';
import { AppShellLayoutComponent, ButtonComponent, InputComponent, ToastService } from '@greenland/his-shared';
import { Observable } from 'rxjs';
import { TableModule } from 'primeng/table';
import { CheckboxModule } from 'primeng/checkbox';
import { HrNavComponent } from '../shared/hr-nav.component';
import { ExposureFollowUpTest, ExposureIncident } from './exposure-incidents.models';
import { ExposureIncidentService } from './exposure-incidents.service';

@Component({
  selector: 'his-hr-exposure-incident-detail-page',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [AppShellLayoutComponent, ButtonComponent, InputComponent, FormsModule, TableModule, CheckboxModule, HrNavComponent],
  template: `
    <gl-app-shell-layout>
      <div gl-sidebar-nav>
        <his-hr-nav />
      </div>

      @if (incident(); as i) {
        <div class="contract-form">
          <h1>{{ i.employeeName }} — Exposure Incident</h1>

          <div class="contract-form__status-bar">
            <span>Status: <strong>{{ i.status }}</strong></span>
            <div class="contract-form__status-actions">
              @if (i.status === 'Reported') {
                <gl-button [loading]="actionLoading()" (pressed)="assess(i)">Assess</gl-button>
              }
              @if (i.status === 'UnderManagement') {
                @if (!i.workRestrictionApplied) {
                  <gl-button [loading]="actionLoading()" [disabled]="!restrictionDetailsInput || !restrictionStartDateInput" (pressed)="applyWorkRestriction(i)">
                    Apply Work Restriction
                  </gl-button>
                } @else {
                  <gl-button variant="secondary" [loading]="actionLoading()" (pressed)="liftWorkRestriction(i)">Lift Work Restriction</gl-button>
                }
                @if (!i.clearedAt) {
                  <gl-button [loading]="actionLoading()" [disabled]="!clearedByInput" (pressed)="clear(i)">Clear For Duty</gl-button>
                } @else {
                  <gl-button [loading]="actionLoading()" (pressed)="close(i)">Close</gl-button>
                }
              }
            </div>
          </div>

          @if (i.status === 'Reported') {
            <section class="contract-form__card">
              <div class="contract-form__section-title">Assess</div>
              <gl-input label="Assessment Notes" [(ngModel)]="assessmentNotesInput" [ngModelOptions]="{ standalone: true }" placeholder="optional" />
              <label class="master-data-page__toggle" for="exposure-prophylaxis-given-input">
                <p-checkbox
                  inputId="exposure-prophylaxis-given-input"
                  [binary]="true"
                  [(ngModel)]="prophylaxisGivenInput"
                  [ngModelOptions]="{ standalone: true }"
                />
                Prophylaxis given
              </label>
              @if (prophylaxisGivenInput) {
                <gl-input label="Prophylaxis Details" [(ngModel)]="prophylaxisDetailsInput" [ngModelOptions]="{ standalone: true }" />
              }
            </section>
          }

          @if (i.status === 'UnderManagement' && !i.workRestrictionApplied) {
            <section class="contract-form__card">
              <div class="contract-form__section-title">Apply Work Restriction</div>
              <div class="contract-form__row">
                <gl-input label="Details" [(ngModel)]="restrictionDetailsInput" [ngModelOptions]="{ standalone: true }" />
                <gl-input type="date" label="Start Date" [(ngModel)]="restrictionStartDateInput" [ngModelOptions]="{ standalone: true }" placeholder="YYYY-MM-DD" />
                <gl-input label="End Date" [(ngModel)]="restrictionEndDateInput" [ngModelOptions]="{ standalone: true }" placeholder="optional" />
              </div>
            </section>
          }

          @if (i.status === 'UnderManagement' && !i.clearedAt) {
            <section class="contract-form__card">
              <div class="contract-form__section-title">Clear For Duty</div>
              <gl-input label="Cleared By" [(ngModel)]="clearedByInput" [ngModelOptions]="{ standalone: true }" />
            </section>
          }

          @if (i.status === 'UnderManagement' && i.clearedAt) {
            <section class="contract-form__card">
              <div class="contract-form__section-title">Close Incident</div>
              <gl-input label="Closure Notes" [(ngModel)]="closureNotesInput" [ngModelOptions]="{ standalone: true }" placeholder="optional" />
            </section>
          }

          <section class="contract-form__card">
            <div class="contract-form__section-title">Details</div>
            <p>Type: {{ i.exposureType }} &middot; Date/Time: {{ i.incidentDateTime }}</p>
            <p>{{ i.description }}</p>
            @if (i.sourceDetails) { <p>Source: {{ i.sourceDetails }}</p> }
            <p>Immediate Action: {{ i.immediateActionTaken }}</p>
            @if (i.assessmentNotes) { <p>Assessment: {{ i.assessmentNotes }}</p> }
            @if (i.prophylaxisGiven) { <p>Prophylaxis: {{ i.prophylaxisDetails }}</p> }
            @if (i.workRestrictionApplied) {
              <p>Work Restriction: {{ i.workRestrictionDetails }} ({{ i.workRestrictionStartDate }} – {{ i.workRestrictionEndDate ?? 'ongoing' }})</p>
            }
            @if (i.clearedAt) { <p>Cleared by {{ i.clearedBy }} on {{ i.clearedAt.substring(0, 10) }}</p> }
            @if (i.closureNotes) { <p>Closure Notes: {{ i.closureNotes }}</p> }
          </section>

          <section class="contract-form__card">
            <div class="contract-form__section-title">Add Follow-up Test</div>
            <div class="contract-form__row">
              <gl-input label="Test Type" [(ngModel)]="newTestTypeInput" [ngModelOptions]="{ standalone: true }" />
              <gl-input type="date" label="Test Date" [(ngModel)]="newTestDateInput" [ngModelOptions]="{ standalone: true }" placeholder="YYYY-MM-DD" />
              <gl-input label="Notes" [(ngModel)]="newTestNotesInput" [ngModelOptions]="{ standalone: true }" placeholder="optional" />
            </div>
            <div class="master-data-page__form-actions">
              <gl-button [loading]="addingTest()" [disabled]="!newTestTypeInput || !newTestDateInput" (pressed)="addFollowUpTest(i)">Add Test</gl-button>
            </div>
          </section>

          <section class="contract-form__card">
            <div class="contract-form__section-title">Follow-up Tests</div>
            <p-table [value]="followUpTests()" [rowHover]="true">
              <ng-template #header>
                <tr>
                  <th>Type</th>
                  <th>Date</th>
                  <th>Result</th>
                  <th class="master-data-page__actions-col">Actions</th>
                </tr>
              </ng-template>
              <ng-template #body let-t>
                <tr>
                  <td>{{ t.testType }}</td>
                  <td>{{ t.testDate }}</td>
                  <td>{{ t.result ?? '—' }}</td>
                  <td class="master-data-page__actions-col">
                    @if (recordingResultId() === t.id) {
                      <div class="contract-form__row">
                        <gl-input label="Result" [(ngModel)]="resultInput" [ngModelOptions]="{ standalone: true }" />
                        <gl-button [loading]="savingResult()" [disabled]="!resultInput" (pressed)="recordResult(t)">Save</gl-button>
                        <gl-button variant="secondary" (pressed)="cancelRecordResult()">Cancel</gl-button>
                      </div>
                    } @else if (!t.result) {
                      <gl-button variant="ghost" (pressed)="startRecordResult(t)">Record Result</gl-button>
                    }
                  </td>
                </tr>
              </ng-template>
              <ng-template #emptymessage>
                <tr><td colspan="4" class="privilege-detail__empty">No follow-up tests yet.</td></tr>
              </ng-template>
            </p-table>
          </section>
        </div>
      }
    </gl-app-shell-layout>
  `,
  styleUrl: '../privileges/privilege-request-detail.page.scss',
})
export class ExposureIncidentDetailPage {
  private readonly incidentService = inject(ExposureIncidentService);
  private readonly toastService = inject(ToastService);
  private readonly route = inject(ActivatedRoute);

  protected readonly incident = signal<ExposureIncident | null>(null);
  protected readonly followUpTests = signal<ExposureFollowUpTest[]>([]);
  protected readonly actionLoading = signal(false);
  protected readonly addingTest = signal(false);
  protected readonly recordingResultId = signal<string | null>(null);
  protected readonly savingResult = signal(false);

  protected assessmentNotesInput = '';
  protected prophylaxisGivenInput = false;
  protected prophylaxisDetailsInput = '';
  protected restrictionDetailsInput = '';
  protected restrictionStartDateInput = '';
  protected restrictionEndDateInput = '';
  protected clearedByInput = '';
  protected closureNotesInput = '';
  protected newTestTypeInput = '';
  protected newTestDateInput = '';
  protected newTestNotesInput = '';
  protected resultInput = '';

  private incidentId!: string;

  constructor() {
    this.route.paramMap.subscribe((params) => {
      const id = params.get('id');

      if (id) {
        this.incidentId = id;
        this.load();
      }
    });
  }

  private load(): void {
    this.assessmentNotesInput = '';
    this.prophylaxisGivenInput = false;
    this.prophylaxisDetailsInput = '';
    this.restrictionDetailsInput = '';
    this.restrictionStartDateInput = '';
    this.restrictionEndDateInput = '';
    this.clearedByInput = '';
    this.closureNotesInput = '';
    this.recordingResultId.set(null);
    this.incidentService.getById(this.incidentId).subscribe((i) => this.incident.set(i));
    this.incidentService.listFollowUpTests(this.incidentId).subscribe((tests) => this.followUpTests.set([...tests]));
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

  protected assess(i: ExposureIncident): void {
    this.runLifecycleAction(
      this.incidentService.assess(i.id, this.assessmentNotesInput || null, this.prophylaxisGivenInput, this.prophylaxisGivenInput ? this.prophylaxisDetailsInput || null : null),
      'Assessment recorded.',
    );
  }

  protected applyWorkRestriction(i: ExposureIncident): void {
    if (!this.restrictionDetailsInput || !this.restrictionStartDateInput) {
      return;
    }

    this.runLifecycleAction(
      this.incidentService.applyWorkRestriction(i.id, this.restrictionDetailsInput, this.restrictionStartDateInput, this.restrictionEndDateInput || null),
      'Work restriction applied.',
    );
  }

  protected liftWorkRestriction(i: ExposureIncident): void {
    this.runLifecycleAction(this.incidentService.liftWorkRestriction(i.id), 'Work restriction lifted.');
  }

  protected clear(i: ExposureIncident): void {
    if (!this.clearedByInput) {
      return;
    }

    this.runLifecycleAction(this.incidentService.clear(i.id, this.clearedByInput), 'Cleared for duty.');
  }

  protected close(i: ExposureIncident): void {
    this.runLifecycleAction(this.incidentService.close(i.id, this.closureNotesInput || null), 'Incident closed.');
  }

  protected addFollowUpTest(i: ExposureIncident): void {
    if (!this.newTestTypeInput || !this.newTestDateInput) {
      return;
    }

    this.addingTest.set(true);

    this.incidentService.addFollowUpTest(i.id, this.newTestTypeInput, this.newTestDateInput, this.newTestNotesInput || null).subscribe({
      next: () => {
        this.toastService.success('Follow-up test added.');
        this.addingTest.set(false);
        this.newTestTypeInput = '';
        this.newTestDateInput = '';
        this.newTestNotesInput = '';
        this.load();
      },
      error: () => {
        this.toastService.error('Failed to add follow-up test.');
        this.addingTest.set(false);
      },
    });
  }

  protected startRecordResult(test: ExposureFollowUpTest): void {
    this.recordingResultId.set(test.id);
    this.resultInput = '';
  }

  protected cancelRecordResult(): void {
    this.recordingResultId.set(null);
  }

  protected recordResult(test: ExposureFollowUpTest): void {
    if (!this.resultInput) {
      return;
    }

    this.savingResult.set(true);

    this.incidentService.recordFollowUpTestResult(test.id, this.resultInput).subscribe({
      next: () => {
        this.toastService.success('Result recorded.');
        this.savingResult.set(false);
        this.recordingResultId.set(null);
        this.load();
      },
      error: () => {
        this.toastService.error('Failed to record result.');
        this.savingResult.set(false);
      },
    });
  }
}
