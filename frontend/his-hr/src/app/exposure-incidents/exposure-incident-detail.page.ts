import { ChangeDetectionStrategy, Component, inject, signal } from '@angular/core';
import { ActivatedRoute } from '@angular/router';
import { FormsModule } from '@angular/forms';
import { AppShellLayoutComponent, ButtonComponent, InputComponent, SkeletonComponent, statusBadgeTone, ToastService } from '@greenland/his-shared';
import { TranslatePipe, TranslateService } from '@ngx-translate/core';
import { Observable } from 'rxjs';
import { TableModule } from 'primeng/table';
import { CheckboxModule } from 'primeng/checkbox';
import { HrNavComponent } from '../shared/hr-nav.component';
import { EXPOSURE_INCIDENT_STATUSES, EXPOSURE_TYPES, ExposureFollowUpTest, ExposureIncident } from './exposure-incidents.models';
import { ExposureIncidentService } from './exposure-incidents.service';

@Component({
  selector: 'his-hr-exposure-incident-detail-page',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [
    AppShellLayoutComponent,
    ButtonComponent,
    InputComponent,
    SkeletonComponent,
    FormsModule,
    TableModule,
    CheckboxModule,
    HrNavComponent,
    TranslatePipe,
  ],
  template: `
    <gl-app-shell-layout [showThemeToggle]="true">
      <div gl-sidebar-nav>
        <his-hr-nav />
      </div>

      @if (incident(); as i) {
        <div class="contract-form">
          <h1>{{ i.employeeName }} — {{ 'exposureIncidents.detail.titleSuffix' | translate }}</h1>

          <div class="contract-form__status-bar">
            <span>
              {{ 'common.status' | translate }}:
              <span class="contract-form__badge" [class]="'contract-form__badge--' + badgeTone(i.status)">{{ statusLabel(i.status) }}</span>
            </span>
            <div class="contract-form__status-actions">
              @if (i.status === 'Reported') {
                <gl-button [loading]="actionLoading()" (pressed)="assess(i)">{{ 'exposureIncidents.detail.assess' | translate }}</gl-button>
              }
              @if (i.status === 'UnderManagement') {
                @if (!i.workRestrictionApplied) {
                  <gl-button [loading]="actionLoading()" [disabled]="!restrictionDetailsInput || !restrictionStartDateInput" (pressed)="applyWorkRestriction(i)">
                    {{ 'exposureIncidents.detail.applyWorkRestriction' | translate }}
                  </gl-button>
                } @else {
                  <gl-button variant="secondary" [loading]="actionLoading()" (pressed)="liftWorkRestriction(i)">
                    {{ 'exposureIncidents.detail.liftWorkRestriction' | translate }}
                  </gl-button>
                }
                @if (!i.clearedAt) {
                  <gl-button [loading]="actionLoading()" [disabled]="!clearedByInput" (pressed)="clear(i)">{{ 'exposureIncidents.detail.clearForDuty' | translate }}</gl-button>
                } @else {
                  <gl-button [loading]="actionLoading()" (pressed)="close(i)">{{ 'exposureIncidents.detail.close' | translate }}</gl-button>
                }
              }
            </div>
          </div>

          @if (i.status === 'Reported') {
            <section class="contract-form__card">
              <div class="contract-form__section-title">{{ 'exposureIncidents.detail.assess' | translate }}</div>
              <gl-input
                [label]="'exposureIncidents.detail.assessmentNotes' | translate"
                [(ngModel)]="assessmentNotesInput"
                [ngModelOptions]="{ standalone: true }"
                [placeholder]="'exposureIncidents.optionalPlaceholder' | translate"
              />
              <label class="master-data-page__toggle" for="exposure-prophylaxis-given-input">
                <p-checkbox
                  inputId="exposure-prophylaxis-given-input"
                  [binary]="true"
                  [(ngModel)]="prophylaxisGivenInput"
                  [ngModelOptions]="{ standalone: true }"
                />
                {{ 'exposureIncidents.detail.prophylaxisGiven' | translate }}
              </label>
              @if (prophylaxisGivenInput) {
                <gl-input
                  [label]="'exposureIncidents.detail.prophylaxisDetails' | translate"
                  [(ngModel)]="prophylaxisDetailsInput"
                  [ngModelOptions]="{ standalone: true }"
                />
              }
            </section>
          }

          @if (i.status === 'UnderManagement' && !i.workRestrictionApplied) {
            <section class="contract-form__card">
              <div class="contract-form__section-title">{{ 'exposureIncidents.detail.applyWorkRestriction' | translate }}</div>
              <div class="contract-form__row">
                <gl-input [label]="'exposureIncidents.detail.details' | translate" [(ngModel)]="restrictionDetailsInput" [ngModelOptions]="{ standalone: true }" />
                <gl-input
                  type="date"
                  [label]="'exposureIncidents.detail.startDate' | translate"
                  [(ngModel)]="restrictionStartDateInput"
                  [ngModelOptions]="{ standalone: true }"
                  placeholder="YYYY-MM-DD"
                />
                <gl-input
                  [label]="'exposureIncidents.detail.endDate' | translate"
                  [(ngModel)]="restrictionEndDateInput"
                  [ngModelOptions]="{ standalone: true }"
                  [placeholder]="'exposureIncidents.optionalPlaceholder' | translate"
                />
              </div>
            </section>
          }

          @if (i.status === 'UnderManagement' && !i.clearedAt) {
            <section class="contract-form__card">
              <div class="contract-form__section-title">{{ 'exposureIncidents.detail.clearForDuty' | translate }}</div>
              <gl-input [label]="'exposureIncidents.detail.clearedBy' | translate" [(ngModel)]="clearedByInput" [ngModelOptions]="{ standalone: true }" />
            </section>
          }

          @if (i.status === 'UnderManagement' && i.clearedAt) {
            <section class="contract-form__card">
              <div class="contract-form__section-title">{{ 'exposureIncidents.detail.closeIncident' | translate }}</div>
              <gl-input
                [label]="'exposureIncidents.detail.closureNotes' | translate"
                [(ngModel)]="closureNotesInput"
                [ngModelOptions]="{ standalone: true }"
                [placeholder]="'exposureIncidents.optionalPlaceholder' | translate"
              />
            </section>
          }

          <section class="contract-form__card">
            <div class="contract-form__section-title">{{ 'exposureIncidents.detail.details' | translate }}</div>
            <p>{{ 'common.type' | translate }}: {{ exposureTypeLabel(i.exposureType) }} &middot; {{ 'exposureIncidents.detail.dateTime' | translate }}: {{ i.incidentDateTime }}</p>
            <p>{{ i.description }}</p>
            @if (i.sourceDetails) { <p>{{ 'exposureIncidents.detail.source' | translate }}: {{ i.sourceDetails }}</p> }
            <p>{{ 'exposureIncidents.detail.immediateAction' | translate }}: {{ i.immediateActionTaken }}</p>
            @if (i.assessmentNotes) { <p>{{ 'exposureIncidents.detail.assessment' | translate }}: {{ i.assessmentNotes }}</p> }
            @if (i.prophylaxisGiven) { <p>{{ 'exposureIncidents.detail.prophylaxis' | translate }}: {{ i.prophylaxisDetails }}</p> }
            @if (i.workRestrictionApplied) {
              <p>
                {{ 'exposureIncidents.detail.workRestriction' | translate }}: {{ i.workRestrictionDetails }}
                ({{ i.workRestrictionStartDate }} – {{ i.workRestrictionEndDate ?? ('exposureIncidents.detail.ongoing' | translate) }})
              </p>
            }
            @if (i.clearedAt) {
              <p>
                {{ 'exposureIncidents.detail.clearedByLabel' | translate }} {{ i.clearedBy }} {{ 'exposureIncidents.detail.onLabel' | translate }}
                {{ i.clearedAt.substring(0, 10) }}
              </p>
            }
            @if (i.closureNotes) { <p>{{ 'exposureIncidents.detail.closureNotes' | translate }}: {{ i.closureNotes }}</p> }
          </section>

          <section class="contract-form__card">
            <div class="contract-form__section-title">{{ 'exposureIncidents.detail.addFollowUpTest' | translate }}</div>
            <div class="contract-form__row">
              <gl-input [label]="'exposureIncidents.detail.testType' | translate" [(ngModel)]="newTestTypeInput" [ngModelOptions]="{ standalone: true }" />
              <gl-input
                type="date"
                [label]="'exposureIncidents.detail.testDate' | translate"
                [(ngModel)]="newTestDateInput"
                [ngModelOptions]="{ standalone: true }"
                placeholder="YYYY-MM-DD"
              />
              <gl-input
                [label]="'exposureIncidents.detail.notes' | translate"
                [(ngModel)]="newTestNotesInput"
                [ngModelOptions]="{ standalone: true }"
                [placeholder]="'exposureIncidents.optionalPlaceholder' | translate"
              />
            </div>
            <div class="master-data-page__form-actions">
              <gl-button [loading]="addingTest()" [disabled]="!newTestTypeInput || !newTestDateInput" (pressed)="addFollowUpTest(i)">
                {{ 'exposureIncidents.detail.addTest' | translate }}
              </gl-button>
            </div>
          </section>

          <section class="contract-form__card">
            <div class="contract-form__section-title">{{ 'exposureIncidents.detail.followUpTests' | translate }}</div>
            <p-table [value]="followUpTests()" [rowHover]="true">
              <ng-template #header>
                <tr>
                  <th>{{ 'exposureIncidents.detail.columnType' | translate }}</th>
                  <th>{{ 'exposureIncidents.detail.columnDate' | translate }}</th>
                  <th>{{ 'exposureIncidents.detail.columnResult' | translate }}</th>
                  <th class="master-data-page__actions-col">{{ 'common.actions' | translate }}</th>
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
                        <gl-input [label]="'exposureIncidents.detail.result' | translate" [(ngModel)]="resultInput" [ngModelOptions]="{ standalone: true }" />
                        <gl-button [loading]="savingResult()" [disabled]="!resultInput" (pressed)="recordResult(t)">{{ 'common.save' | translate }}</gl-button>
                        <gl-button variant="secondary" (pressed)="cancelRecordResult()">{{ 'common.cancel' | translate }}</gl-button>
                      </div>
                    } @else if (!t.result) {
                      <gl-button variant="ghost" (pressed)="startRecordResult(t)">{{ 'exposureIncidents.detail.recordResult' | translate }}</gl-button>
                    }
                  </td>
                </tr>
              </ng-template>
              <ng-template #emptymessage>
                <tr><td colspan="4" class="privilege-detail__empty">{{ 'exposureIncidents.detail.noFollowUpTests' | translate }}</td></tr>
              </ng-template>
            </p-table>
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
export class ExposureIncidentDetailPage {
  private readonly incidentService = inject(ExposureIncidentService);
  private readonly toastService = inject(ToastService);
  private readonly route = inject(ActivatedRoute);
  private readonly translate = inject(TranslateService);

  protected readonly incident = signal<ExposureIncident | null>(null);
  protected readonly followUpTests = signal<ExposureFollowUpTest[]>([]);
  protected readonly actionLoading = signal(false);
  protected readonly addingTest = signal(false);
  protected readonly recordingResultId = signal<string | null>(null);
  protected readonly savingResult = signal(false);
  protected readonly badgeTone = statusBadgeTone;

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

  protected exposureTypeLabel(typeName: string): string {
    const match = EXPOSURE_TYPES.find((t) => t.name === typeName);
    return match ? this.translate.instant(`exposureIncidents.types.${match.translationKey}`) : typeName;
  }

  protected statusLabel(status: string): string {
    const match = EXPOSURE_INCIDENT_STATUSES.find((s) => s.name === status);
    return match ? this.translate.instant(`exposureIncidents.statuses.${match.translationKey}`) : status;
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

  private runLifecycleAction(request$: Observable<void>, successMessageKey: string): void {
    this.actionLoading.set(true);

    request$.subscribe({
      next: () => {
        this.toastService.success(this.translate.instant(successMessageKey));
        this.actionLoading.set(false);
        this.load();
      },
      error: () => {
        this.toastService.error(this.translate.instant('exposureIncidents.toast.actionInvalid'));
        this.actionLoading.set(false);
      },
    });
  }

  protected assess(i: ExposureIncident): void {
    this.runLifecycleAction(
      this.incidentService.assess(i.id, this.assessmentNotesInput || null, this.prophylaxisGivenInput, this.prophylaxisGivenInput ? this.prophylaxisDetailsInput || null : null),
      'exposureIncidents.toast.assessed',
    );
  }

  protected applyWorkRestriction(i: ExposureIncident): void {
    if (!this.restrictionDetailsInput || !this.restrictionStartDateInput) {
      return;
    }

    this.runLifecycleAction(
      this.incidentService.applyWorkRestriction(i.id, this.restrictionDetailsInput, this.restrictionStartDateInput, this.restrictionEndDateInput || null),
      'exposureIncidents.toast.workRestrictionApplied',
    );
  }

  protected liftWorkRestriction(i: ExposureIncident): void {
    this.runLifecycleAction(this.incidentService.liftWorkRestriction(i.id), 'exposureIncidents.toast.workRestrictionLifted');
  }

  protected clear(i: ExposureIncident): void {
    if (!this.clearedByInput) {
      return;
    }

    this.runLifecycleAction(this.incidentService.clear(i.id, this.clearedByInput), 'exposureIncidents.toast.clearedForDuty');
  }

  protected close(i: ExposureIncident): void {
    this.runLifecycleAction(this.incidentService.close(i.id, this.closureNotesInput || null), 'exposureIncidents.toast.closed');
  }

  protected addFollowUpTest(i: ExposureIncident): void {
    if (!this.newTestTypeInput || !this.newTestDateInput) {
      return;
    }

    this.addingTest.set(true);

    this.incidentService.addFollowUpTest(i.id, this.newTestTypeInput, this.newTestDateInput, this.newTestNotesInput || null).subscribe({
      next: () => {
        this.toastService.success(this.translate.instant('exposureIncidents.toast.testAdded'));
        this.addingTest.set(false);
        this.newTestTypeInput = '';
        this.newTestDateInput = '';
        this.newTestNotesInput = '';
        this.load();
      },
      error: () => {
        this.toastService.error(this.translate.instant('exposureIncidents.toast.testAddFailed'));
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
        this.toastService.success(this.translate.instant('exposureIncidents.toast.resultRecorded'));
        this.savingResult.set(false);
        this.recordingResultId.set(null);
        this.load();
      },
      error: () => {
        this.toastService.error(this.translate.instant('exposureIncidents.toast.resultRecordFailed'));
        this.savingResult.set(false);
      },
    });
  }
}
