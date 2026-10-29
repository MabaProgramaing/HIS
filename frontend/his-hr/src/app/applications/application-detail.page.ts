import { ChangeDetectionStrategy, Component, computed, inject, signal } from '@angular/core';
import { DecimalPipe, DatePipe } from '@angular/common';
import { ActivatedRoute } from '@angular/router';
import { FormBuilder, FormsModule, ReactiveFormsModule, Validators } from '@angular/forms';
import { AppShellLayoutComponent, ButtonComponent, InputComponent, SkeletonComponent, statusBadgeTone, ToastService } from '@greenland/his-shared';
import type { FieldDefinition, FieldOption, FormDefinition } from '@greenland/forms';
import { DynamicFormComponent, FieldRegistryService, buildFormGroup, registerDefaultFields, trackFormInstanceState } from '@greenland/forms';
import { TranslatePipe, TranslateService } from '@ngx-translate/core';
import { CheckboxModule } from 'primeng/checkbox';
import { SelectModule } from 'primeng/select';
import { TabsModule } from 'primeng/tabs';
import { HrNavComponent } from '../shared/hr-nav.component';
import { Employee, EMPLOYEE_TYPES } from '../employees/employee.models';
import { EmployeeService } from '../employees/employee.service';
import { Position } from '../positions/position.models';
import { PositionService } from '../positions/position.service';
import { Requisition } from '../requisitions/requisition.models';
import { RequisitionService } from '../requisitions/requisition.service';
import { APPLICATION_STAGES, ApplicationDetail } from './application.models';
import { ApplicationService } from './application.service';
import { INTERVIEW_RECOMMENDATIONS, INTERVIEW_STATUSES, INTERVIEW_TYPES, Interview, PanelMemberInput } from './interview.models';
import { InterviewService } from './interview.service';
import { CONTRACT_TYPE_TRANSLATION_KEYS, CONTRACT_TYPES, Offer, OFFER_STATUSES } from './offer.models';
import { OfferService } from './offer.service';
import { PRE_EMPLOYMENT_CHECK_STATUSES, PRE_EMPLOYMENT_CHECK_TYPES, PreEmploymentCheck } from './preemployment.models';
import { PreEmploymentService } from './preemployment.service';

type DetailTab = 'overview' | 'interviews' | 'offers' | 'preemployment';

/** `EMPLOYEE_TYPES` (from the employees feature) has no `translationKey` -- it's owned by that module and
 * shared with pages outside this directory. This local map lets the Hire Candidate form translate employee
 * type labels without modifying that shared model. Maps to `applications.employeeTypes.*` in the i18n catalogs. */
const EMPLOYEE_TYPE_TRANSLATION_KEYS: Record<string, string> = {
  FullTime: 'fullTime',
  PartTime: 'partTime',
  Permanent: 'permanent',
  Temporary: 'temporary',
  FixedTerm: 'fixedTerm',
  Contractor: 'contractor',
  Consultant: 'consultant',
  Physician: 'physician',
  LocumPhysician: 'locumPhysician',
  Resident: 'resident',
  Fellow: 'fellow',
  Intern: 'intern',
  Trainee: 'trainee',
  Student: 'student',
  Volunteer: 'volunteer',
  AgencyStaff: 'agencyStaff',
  AgencyNurse: 'agencyNurse',
  OutsourcedWorker: 'outsourcedWorker',
  SeasonalWorker: 'seasonalWorker',
};

@Component({
  selector: 'his-hr-application-detail-page',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [
    DatePipe,
    AppShellLayoutComponent,
    ButtonComponent,
    InputComponent,
    SkeletonComponent,
    DynamicFormComponent,
    ReactiveFormsModule,
    FormsModule,
    CheckboxModule,
    SelectModule,
    TabsModule,
    HrNavComponent,
    DecimalPipe,
    TranslatePipe,
  ],
  template: `
    <gl-app-shell-layout [showThemeToggle]="true">
      <div gl-sidebar-nav>
        <his-hr-nav />
      </div>

      @if (detail(); as d) {
        <div class="app-detail">
          <h1>{{ d.application.candidateName }} — {{ d.application.requisitionNumber }}</h1>

          <div class="app-detail__status-bar">
            <span>
              {{ d.application.applicationNumber }} &middot;
              {{ 'applications.detail.header.applied' | translate }} {{ d.application.appliedAt.substring(0, 10) }} &middot;
              {{ 'applications.detail.header.stage' | translate }}: <strong>{{ stageLabel(d.application.stage) }}</strong>
            </span>
          </div>

          <p-tabs [value]="activeTab()" (valueChange)="onTabChange($event)" class="app-detail__tabs">
            <p-tablist>
              <p-tab value="overview">{{ 'applications.detail.tabs.overview' | translate }}</p-tab>
              <p-tab value="interviews">{{ 'applications.detail.tabs.interviews' | translate }}</p-tab>
              <p-tab value="offers">{{ 'applications.detail.tabs.offers' | translate }}</p-tab>
              <p-tab value="preemployment">{{ 'applications.detail.tabs.preemployment' | translate }}</p-tab>
            </p-tablist>
          </p-tabs>

          @if (activeTab() === 'overview') {
            <section class="app-detail__card">
              <div class="app-detail__section-title">{{ 'applications.detail.overview.aiMatchTitle' | translate }}</div>
              <p class="app-detail__empty">{{ 'applications.detail.overview.aiMatchDescription' | translate }}</p>
              <div class="app-detail__actions">
                <gl-button variant="secondary" [loading]="generatingMatch()" (pressed)="generateCandidateMatch()">
                  {{ 'applications.detail.overview.generateMatchButton' | translate }}
                </gl-button>
              </div>
              @if (candidateMatch(); as match) {
                <p class="app-detail__ai-summary">{{ match }}</p>
              }
            </section>

            <section class="app-detail__card">
              <div class="app-detail__section-title">{{ 'applications.detail.overview.stageHistoryTitle' | translate }}</div>
              @if (d.stageHistory.length === 0) {
                <p class="app-detail__empty">{{ 'applications.detail.overview.noStageHistory' | translate }}</p>
              } @else {
                <div class="app-detail__list">
                  @for (h of d.stageHistory; track h.id) {
                    <div class="app-detail__item">
                      <span>{{ h.fromStage ? stageLabel(h.fromStage) : '—' }} → <strong>{{ stageLabel(h.toStage) }}</strong> ({{ h.changedAt.substring(0, 10) }}) @if (h.notes) { — {{ h.notes }} }</span>
                    </div>
                  }
                </div>
              }

              @if (d.application.isActive) {
                <div class="app-detail__section-title">{{ 'applications.detail.overview.moveStageTitle' | translate }}</div>
                <div class="app-detail__row">
                  <label class="app-detail__field" for="app-move-stage">
                    {{ 'applications.detail.overview.newStageLabel' | translate }}
                    <p-select
                      inputId="app-move-stage"
                      [(ngModel)]="moveStageValue"
                      [ngModelOptions]="{ standalone: true }"
                      [options]="stageOptions()"
                      optionLabel="label"
                      optionValue="value"
                      fluid
                    />
                  </label>
                  <gl-input [multiline]="true" [label]="'applications.detail.overview.notesLabel' | translate" [(ngModel)]="moveStageNotes" [ngModelOptions]="{ standalone: true }" />
                </div>
                <div class="app-detail__actions">
                  <gl-button [loading]="actionLoading()" (pressed)="moveStage()">{{ 'applications.detail.overview.moveStageButton' | translate }}</gl-button>
                </div>

                <div class="app-detail__section-title">{{ 'applications.detail.overview.rejectTitle' | translate }}</div>
                <div class="app-detail__row">
                  <gl-input [multiline]="true" [label]="'applications.detail.overview.reasonLabel' | translate" [(ngModel)]="rejectReasonInput" [ngModelOptions]="{ standalone: true }" />
                </div>
                <div class="app-detail__actions">
                  <gl-button variant="danger" [loading]="actionLoading()" (pressed)="reject()">{{ 'applications.detail.overview.rejectButton' | translate }}</gl-button>
                </div>

                <div class="app-detail__section-title">{{ 'applications.detail.overview.hireTitle' | translate }}</div>
                <form (ngSubmit)="hire()" class="app-detail__sub-form">
                  <pf-dynamic-form [definition]="hireFormDefinition()" [form]="hireForm" />
                  <div class="app-detail__actions">
                    <gl-button [loading]="actionLoading()" [disabled]="!hireFormState.valid()" (pressed)="hire()">{{ 'applications.detail.overview.hireButton' | translate }}</gl-button>
                  </div>
                </form>
              }
            </section>
          }

          @if (activeTab() === 'interviews') {
            <section class="app-detail__card">
              <div class="app-detail__section-title">{{ 'applications.detail.interviews.title' | translate }}</div>
              @if (interviews().length === 0) {
                <p class="app-detail__empty">{{ 'applications.detail.interviews.noResults' | translate }}</p>
              } @else {
                <div class="app-detail__list">
                  @for (interview of interviews(); track interview.id) {
                    <div class="app-detail__item">
                      <div class="app-detail__item-header">
                        <span>
                          <strong>{{ interviewTypeLabel(interview.interviewType) }}</strong> — <bdi>{{ interview.scheduledAt | date: 'yyyy-MM-dd HH:mm' }}</bdi>
                          ({{ interview.durationMinutes }}{{ 'applications.detail.interviews.minutesUnit' | translate }})
                        </span>
                        <span class="app-detail__status-badge" [class]="'app-detail__status-badge--' + badgeTone(interview.status)">{{ interviewStatusLabel(interview.status) }}</span>
                      </div>
                      <span>{{ 'applications.detail.interviews.panelLabel' | translate }} {{ interview.panelMembers.length === 0 ? '—' : '' }}
                        @for (p of interview.panelMembers; track p.id) {
                          {{ p.employeeName }}{{ p.isLead ? (' ' + translate.instant('applications.detail.interviews.leadSuffix')) : '' }}{{ !$last ? ', ' : '' }}
                        }
                      </span>
                      @if (interview.scorecards.length > 0) {
                        <span>{{ translate.instant('applications.detail.interviews.scorecardsSubmitted', { count: interview.scorecards.length }) }}</span>
                      }
                      <div class="app-detail__item-actions">
                        @if (interview.status === 'Scheduled' || interview.status === 'Rescheduled') {
                          <gl-button variant="ghost" (pressed)="completeInterview(interview)">{{ 'applications.detail.interviews.completeButton' | translate }}</gl-button>
                          <gl-button variant="ghost" (pressed)="cancelInterview(interview)">{{ 'applications.detail.interviews.cancelButton' | translate }}</gl-button>
                          <gl-button variant="ghost" (pressed)="markNoShow(interview)">{{ 'applications.detail.interviews.noShowButton' | translate }}</gl-button>
                        }
                        <gl-button variant="ghost" (pressed)="toggleScoring(interview.id)">{{ 'applications.detail.interviews.scoreButton' | translate }}</gl-button>
                      </div>

                      @if (scoringInterviewId() === interview.id) {
                        <div class="app-detail__sub-form">
                          <label class="app-detail__field" for="app-scorecard-panelist">
                            {{ 'applications.detail.interviews.panelistLabel' | translate }}
                            <p-select
                              inputId="app-scorecard-panelist"
                              [(ngModel)]="scorecardEmployeeId"
                              [ngModelOptions]="{ standalone: true }"
                              [options]="interview.panelMembers"
                              optionLabel="employeeName"
                              optionValue="employeeId"
                              [placeholder]="'applications.detail.interviews.selectPanelistPlaceholder' | translate"
                              fluid
                            />
                          </label>
                          <div class="app-detail__row">
                            <gl-input [label]="'applications.detail.interviews.technicalScoreLabel' | translate" type="number" [(ngModel)]="scorecardTechnical" [ngModelOptions]="{ standalone: true }" />
                            <gl-input [label]="'applications.detail.interviews.behavioralScoreLabel' | translate" type="number" [(ngModel)]="scorecardBehavioral" [ngModelOptions]="{ standalone: true }" />
                          </div>
                          <div class="app-detail__row">
                            <gl-input [label]="'applications.detail.interviews.clinicalScoreLabel' | translate" type="number" [(ngModel)]="scorecardClinical" [ngModelOptions]="{ standalone: true }" />
                            <gl-input [label]="'applications.detail.interviews.overallScoreLabel' | translate" type="number" [(ngModel)]="scorecardOverall" [ngModelOptions]="{ standalone: true }" />
                          </div>
                          <gl-input [multiline]="true" [label]="'applications.detail.interviews.commentsLabel' | translate" [(ngModel)]="scorecardComments" [ngModelOptions]="{ standalone: true }" />
                          <label class="app-detail__field" for="app-scorecard-recommendation">
                            {{ 'applications.detail.interviews.recommendationLabel' | translate }}
                            <p-select
                              inputId="app-scorecard-recommendation"
                              [(ngModel)]="scorecardRecommendation"
                              [ngModelOptions]="{ standalone: true }"
                              [options]="recommendationOptions()"
                              optionLabel="label"
                              optionValue="value"
                              fluid
                            />
                          </label>
                          <div class="app-detail__actions">
                            <gl-button [disabled]="!scorecardEmployeeId" [loading]="actionLoading()" (pressed)="submitScorecard(interview)">
                              {{ 'applications.detail.interviews.submitScorecardButton' | translate }}
                            </gl-button>
                          </div>
                        </div>
                      }
                    </div>
                  }
                </div>
              }

              <div class="app-detail__section-title">{{ 'applications.detail.interviews.schedule' | translate }}</div>
              <form [formGroup]="scheduleForm" (ngSubmit)="scheduleInterview()" class="app-detail__sub-form">
                <div class="app-detail__row">
                  <label class="app-detail__field" for="app-interview-type">
                    {{ 'applications.detail.interviews.typeLabel' | translate }} <span aria-hidden="true">*</span>
                    <p-select
                      inputId="app-interview-type"
                      formControlName="interviewType"
                      [options]="interviewTypeOptions()"
                      optionLabel="label"
                      optionValue="value"
                      fluid
                    />
                  </label>
                  <gl-input [label]="'applications.detail.interviews.scheduledAtLabel' | translate" type="text" placeholder="YYYY-MM-DD HH:mm" formControlName="scheduledAt" [required]="true" />
                </div>
                <div class="app-detail__row">
                  <gl-input [label]="'applications.detail.interviews.durationLabel' | translate" type="number" formControlName="durationMinutes" [required]="true" />
                  <gl-input [label]="'applications.detail.interviews.locationLabel' | translate" formControlName="location" />
                </div>
                <gl-input [label]="'applications.detail.interviews.videoLinkLabel' | translate" formControlName="videoLink" />
                <gl-input [multiline]="true" [label]="'applications.detail.interviews.notesLabel' | translate" formControlName="notes" />

                <div class="app-detail__section-title">{{ 'applications.detail.interviews.panelSectionTitle' | translate }}</div>
                @for (member of panelMembers.controls; track member; let i = $index) {
                  <div [formGroup]="member" class="app-detail__panel-member">
                    <label class="app-detail__field" for="app-panel-employee-{{ i }}">
                      {{ 'applications.detail.interviews.employeeLabel' | translate }}
                      <p-select
                        inputId="app-panel-employee-{{ i }}"
                        formControlName="employeeId"
                        [options]="employees()"
                        optionLabel="fullName"
                        optionValue="id"
                        [placeholder]="'applications.detail.interviews.selectEmployeePlaceholder' | translate"
                        [filter]="true"
                        fluid
                      />
                    </label>
                    <label class="app-detail__field" for="app-panel-lead-{{ i }}">
                      <p-checkbox inputId="app-panel-lead-{{ i }}" [binary]="true" formControlName="isLead" />
                      {{ 'applications.detail.interviews.leadLabel' | translate }}
                    </label>
                    <gl-button type="button" variant="ghost" (pressed)="removePanelMember(i)">{{ 'applications.detail.interviews.removeButton' | translate }}</gl-button>
                  </div>
                }
                <gl-button type="button" variant="secondary" (pressed)="addPanelMember()">{{ 'applications.detail.interviews.addPanelMemberButton' | translate }}</gl-button>

                <div class="app-detail__actions">
                  <gl-button [loading]="actionLoading()" [disabled]="scheduleForm.invalid" (pressed)="scheduleInterview()">
                    {{ 'applications.detail.interviews.schedule' | translate }}
                  </gl-button>
                </div>
              </form>
            </section>
          }

          @if (activeTab() === 'offers') {
            <section class="app-detail__card">
              <div class="app-detail__section-title">{{ 'applications.detail.offers.title' | translate }}</div>
              @if (offers().length === 0) {
                <p class="app-detail__empty">{{ 'applications.detail.offers.noResults' | translate }}</p>
              } @else {
                <div class="app-detail__list">
                  @for (offer of offers(); track offer.id) {
                    <div class="app-detail__item">
                      <div class="app-detail__item-header">
                        <span>
                          <strong>{{ offer.offerNumber }}</strong> {{ 'applications.detail.offers.versionPrefix' | translate }}{{ offer.version }} —
                          {{ offer.salary | number }} ({{ contractTypeLabel(offer.contractType) }})
                        </span>
                        <span class="app-detail__status-badge" [class]="'app-detail__status-badge--' + badgeTone(offer.status)">{{ offerStatusLabel(offer.status) }}</span>
                      </div>
                      <span>
                        {{ 'applications.detail.offers.joiningLabel' | translate }} {{ offer.joiningDate }} &middot;
                        {{ 'applications.detail.offers.positionLabel' | translate }} {{ offer.positionCode }}
                      </span>
                      <div class="app-detail__item-actions">
                        @if (offer.status === 'Draft') {
                          <gl-button variant="ghost" (pressed)="submitOffer(offer)">{{ 'applications.detail.offers.submitForApprovalButton' | translate }}</gl-button>
                        }
                        @if (offer.status === 'PendingApproval') {
                          <p-select
                            [(ngModel)]="approverIdInput"
                            [ngModelOptions]="{ standalone: true }"
                            [options]="employees()"
                            optionLabel="fullName"
                            optionValue="id"
                            [placeholder]="'applications.detail.offers.selectApproverPlaceholder' | translate"
                            [filter]="true"
                          />
                          <gl-button variant="ghost" [disabled]="!approverIdInput" (pressed)="approveOffer(offer)">{{ 'applications.detail.offers.approveButton' | translate }}</gl-button>
                        }
                        @if (offer.status === 'Approved') {
                          <gl-button variant="ghost" (pressed)="sendOffer(offer)">{{ 'applications.detail.offers.sendButton' | translate }}</gl-button>
                        }
                        @if (offer.status === 'Sent') {
                          <gl-button variant="ghost" (pressed)="acceptOffer(offer)">{{ 'applications.detail.offers.acceptButton' | translate }}</gl-button>
                          <gl-button variant="ghost" (pressed)="declineOffer(offer)">{{ 'applications.detail.offers.declineButton' | translate }}</gl-button>
                        }
                        @if (offer.status === 'Draft' || offer.status === 'PendingApproval' || offer.status === 'Approved' || offer.status === 'Sent') {
                          <gl-button variant="ghost" (pressed)="withdrawOffer(offer)">{{ 'applications.detail.offers.withdrawButton' | translate }}</gl-button>
                          <gl-button variant="ghost" (pressed)="reviseOffer(offer)">{{ 'applications.detail.offers.reviseButton' | translate }}</gl-button>
                        }
                      </div>
                    </div>
                  }
                </div>
              }

              <div class="app-detail__section-title">{{ 'applications.detail.offers.newOfferTitle' | translate }}</div>
              <form (ngSubmit)="createOffer()" class="app-detail__sub-form">
                <pf-dynamic-form [definition]="offerFormDefinition()" [form]="offerForm" />
                <div class="app-detail__actions">
                  <gl-button [loading]="actionLoading()" [disabled]="!offerFormState.valid()" (pressed)="createOffer()">{{ 'applications.detail.offers.createButton' | translate }}</gl-button>
                </div>
              </form>
            </section>
          }

          @if (activeTab() === 'preemployment') {
            <section class="app-detail__card">
              <div class="app-detail__section-title">{{ 'applications.detail.preemployment.title' | translate }}</div>

              @if (checks().length === 0) {
                <p class="app-detail__empty">{{ 'applications.detail.preemployment.notInitiated' | translate }}</p>
                <div class="app-detail__actions">
                  <gl-button [loading]="actionLoading()" (pressed)="initiateChecks()">{{ 'applications.detail.preemployment.initiateButton' | translate }}</gl-button>
                </div>
              } @else {
                <div class="app-detail__list">
                  @for (check of checks(); track check.id) {
                    <div class="app-detail__item">
                      <div class="app-detail__item-header">
                        <span>{{ checkTypeLabel(check.checkType) }}</span>
                        <span class="app-detail__status-badge" [class]="'app-detail__status-badge--' + badgeTone(check.status)">{{ checkStatusLabel(check.status) }}</span>
                      </div>
                      @if (check.verifiedByEmployeeName) {
                        <span>{{ translate.instant('applications.detail.preemployment.verifiedBy', { name: check.verifiedByEmployeeName, date: check.verifiedAt?.substring(0, 10) }) }}</span>
                      }
                      <div class="app-detail__item-actions">
                        <gl-button variant="ghost" (pressed)="toggleRecording(check.id)">{{ 'applications.detail.preemployment.recordResultButton' | translate }}</gl-button>
                      </div>

                      @if (recordingCheckId() === check.id) {
                        <div class="app-detail__sub-form">
                          <label class="app-detail__field" for="app-check-status">
                            {{ 'common.status' | translate }}
                            <p-select
                              inputId="app-check-status"
                              [(ngModel)]="checkStatusInput"
                              [ngModelOptions]="{ standalone: true }"
                              [options]="checkStatusOptions()"
                              optionLabel="label"
                              optionValue="value"
                              fluid
                            />
                          </label>
                          <label class="app-detail__field" for="app-check-verified-by">
                            {{ 'applications.detail.preemployment.verifiedByLabel' | translate }}
                            <p-select
                              inputId="app-check-verified-by"
                              [(ngModel)]="checkVerifiedByInput"
                              [ngModelOptions]="{ standalone: true }"
                              [options]="employees()"
                              optionLabel="fullName"
                              optionValue="id"
                              [placeholder]="'applications.detail.preemployment.verifiedByPlaceholder' | translate"
                              [showClear]="true"
                              [filter]="true"
                              fluid
                            />
                          </label>
                          <gl-input [multiline]="true" [label]="'applications.detail.preemployment.notesLabel' | translate" [(ngModel)]="checkNotesInput" [ngModelOptions]="{ standalone: true }" />
                          <div class="app-detail__actions">
                            <gl-button [loading]="actionLoading()" (pressed)="recordCheckResult(check)">{{ 'applications.detail.preemployment.saveResultButton' | translate }}</gl-button>
                          </div>
                        </div>
                      }
                    </div>
                  }
                </div>
              }
            </section>
          }
        </div>
      } @else {
        <div class="app-detail">
          <div class="app-detail__card">
            <gl-skeleton height="1.75rem" width="14rem" />
            <gl-skeleton height="1rem" width="20rem" />
          </div>
          <div class="app-detail__card">
            <gl-skeleton height="1.25rem" width="10rem" />
            <gl-skeleton height="1rem" />
            <gl-skeleton height="1rem" />
            <gl-skeleton height="1rem" width="60%" />
          </div>
        </div>
      }
    </gl-app-shell-layout>
  `,
  styleUrl: './application-detail.page.scss',
})
export class ApplicationDetailPage {
  private readonly applicationService = inject(ApplicationService);
  private readonly interviewService = inject(InterviewService);
  private readonly offerService = inject(OfferService);
  private readonly preEmploymentService = inject(PreEmploymentService);
  private readonly employeeService = inject(EmployeeService);
  private readonly positionService = inject(PositionService);
  private readonly requisitionService = inject(RequisitionService);
  private readonly toastService = inject(ToastService);
  private readonly route = inject(ActivatedRoute);
  private readonly formBuilder = inject(FormBuilder);
  protected readonly translate = inject(TranslateService);
  protected readonly badgeTone = statusBadgeTone;

  protected readonly stageOptions = computed(() => {
    this.translate.currentLang();
    return APPLICATION_STAGES.map((s) => ({ value: s.value, label: this.translate.instant(`applications.stages.${s.translationKey}`) }));
  });
  protected readonly employeeTypeOptions = computed(() => {
    this.translate.currentLang();
    return EMPLOYEE_TYPES.map((t) => ({
      value: t.value,
      label: this.translate.instant(`applications.employeeTypes.${EMPLOYEE_TYPE_TRANSLATION_KEYS[t.name] ?? t.name}`),
    }));
  });
  protected readonly interviewTypeOptions = computed(() => {
    this.translate.currentLang();
    return INTERVIEW_TYPES.map((t) => ({ value: t.value, label: this.translate.instant(`applications.interviewTypes.${t.translationKey}`) }));
  });
  protected readonly recommendationOptions = computed(() => {
    this.translate.currentLang();
    return INTERVIEW_RECOMMENDATIONS.map((r) => ({ value: r.value, label: this.translate.instant(`applications.interviewRecommendations.${r.translationKey}`) }));
  });
  protected readonly contractTypeOptions = computed(() => {
    this.translate.currentLang();
    return CONTRACT_TYPES.map((t) => ({
      value: t.value,
      label: this.translate.instant(`applications.contractTypes.${CONTRACT_TYPE_TRANSLATION_KEYS[t.name] ?? t.name}`),
    }));
  });
  protected readonly checkStatusOptions = computed(() => {
    this.translate.currentLang();
    return PRE_EMPLOYMENT_CHECK_STATUSES.map((s) => ({ value: s.value, label: this.translate.instant(`applications.checkStatuses.${s.translationKey}`) }));
  });

  protected readonly activeTab = signal<DetailTab>('overview');
  protected readonly detail = signal<ApplicationDetail | null>(null);
  protected readonly interviews = signal<Interview[]>([]);
  protected readonly offers = signal<Offer[]>([]);
  protected readonly checks = signal<PreEmploymentCheck[]>([]);
  protected readonly employees = signal<Employee[]>([]);
  protected readonly positions = signal<Position[]>([]);
  protected readonly actionLoading = signal(false);
  protected readonly scoringInterviewId = signal<string | null>(null);
  protected readonly recordingCheckId = signal<string | null>(null);
  protected readonly generatingMatch = signal(false);
  protected readonly candidateMatch = signal<string | null>(null);

  protected moveStageValue = 2;
  protected moveStageNotes = '';
  protected rejectReasonInput = '';
  protected approverIdInput: string | null = null;
  protected scorecardEmployeeId: string | null = null;
  protected scorecardTechnical: number | null = null;
  protected scorecardBehavioral: number | null = null;
  protected scorecardClinical: number | null = null;
  protected scorecardOverall: number | null = null;
  protected scorecardComments: string | null = null;
  protected scorecardRecommendation = 2;
  protected checkStatusInput = 3;
  protected checkVerifiedByInput: string | null = null;
  protected checkNotesInput: string | null = null;

  private applicationId: string;

  protected readonly employeeFieldOptions = computed<readonly FieldOption[]>(() => this.employees().map((e) => ({ id: e.id, label: e.fullName })));
  protected readonly employeeTypeFieldOptions = computed<readonly FieldOption[]>(() => this.employeeTypeOptions().map((t) => ({ id: String(t.value), label: t.label })));

  private static readonly HIRE_FORM_FIELDS: readonly FieldDefinition[] = [
    { key: 'employeeNumber', fieldType: 'text', required: true },
    { key: 'employeeType', fieldType: 'select', required: true },
    { key: 'hireDate', fieldType: 'date', required: true },
    { key: 'fte', fieldType: 'number', required: true },
    { key: 'managerId', fieldType: 'select' },
  ];

  protected readonly hireForm = buildFormGroup({ id: 'application-hire', fields: ApplicationDetailPage.HIRE_FORM_FIELDS }, { employeeType: '1', fte: 1.0 });
  protected readonly hireFormState = trackFormInstanceState(this.hireForm);

  protected readonly hireFormDefinition = computed<FormDefinition>(() => {
    this.translate.currentLang();
    return {
      id: 'application-hire',
      fields: [
        { ...ApplicationDetailPage.HIRE_FORM_FIELDS[0], label: this.translate.instant('applications.detail.overview.employeeNumberLabel') },
        { ...ApplicationDetailPage.HIRE_FORM_FIELDS[1], label: this.translate.instant('applications.detail.overview.employeeTypeLabel'), props: { options: this.employeeTypeFieldOptions() } },
        { ...ApplicationDetailPage.HIRE_FORM_FIELDS[2], label: this.translate.instant('applications.detail.overview.hireDateLabel') },
        { ...ApplicationDetailPage.HIRE_FORM_FIELDS[3], label: this.translate.instant('applications.detail.overview.fteLabel') },
        { ...ApplicationDetailPage.HIRE_FORM_FIELDS[4], label: this.translate.instant('applications.detail.overview.managerLabel'), props: { options: this.employeeFieldOptions(), filter: true, showClear: true, placeholder: this.translate.instant('applications.detail.overview.managerPlaceholder') } },
      ],
    };
  });

  protected readonly scheduleForm = this.formBuilder.nonNullable.group({
    interviewType: [1, Validators.required],
    scheduledAt: ['', Validators.required],
    durationMinutes: [45, Validators.required],
    location: [null as string | null],
    videoLink: [null as string | null],
    notes: [null as string | null],
    panelMembers: this.formBuilder.array<ReturnType<typeof this.buildPanelMemberGroup>>([]),
  });

  protected get panelMembers() {
    return this.scheduleForm.controls.panelMembers;
  }

  protected onTabChange(value: string | number | undefined): void {
    if (value !== undefined) {
      this.activeTab.set(value as DetailTab);
    }
  }

  protected stageLabel(name: string | null): string {
    const stage = APPLICATION_STAGES.find((s) => s.name === name);
    return stage ? this.translate.instant(`applications.stages.${stage.translationKey}`) : (name ?? '');
  }

  protected interviewTypeLabel(name: string): string {
    const type = INTERVIEW_TYPES.find((t) => t.name === name);
    return type ? this.translate.instant(`applications.interviewTypes.${type.translationKey}`) : name;
  }

  protected interviewStatusLabel(name: string): string {
    const status = INTERVIEW_STATUSES.find((s) => s.name === name);
    return status ? this.translate.instant(`applications.interviewStatuses.${status.translationKey}`) : name;
  }

  protected offerStatusLabel(name: string): string {
    const status = OFFER_STATUSES.find((s) => s.name === name);
    return status ? this.translate.instant(`applications.offerStatuses.${status.translationKey}`) : name;
  }

  protected contractTypeLabel(name: string): string {
    const translationKey = CONTRACT_TYPE_TRANSLATION_KEYS[name];
    return translationKey ? this.translate.instant(`applications.contractTypes.${translationKey}`) : name;
  }

  protected checkTypeLabel(name: string): string {
    const type = PRE_EMPLOYMENT_CHECK_TYPES.find((t) => t.name === name);
    return type ? this.translate.instant(`applications.checkTypes.${type.translationKey}`) : name;
  }

  protected checkStatusLabel(name: string): string {
    const status = PRE_EMPLOYMENT_CHECK_STATUSES.find((s) => s.name === name);
    return status ? this.translate.instant(`applications.checkStatuses.${status.translationKey}`) : name;
  }

  protected readonly positionFieldOptions = computed<readonly FieldOption[]>(() => this.positions().map((p) => ({ id: p.id, label: p.code })));
  protected readonly contractTypeFieldOptions = computed<readonly FieldOption[]>(() => this.contractTypeOptions().map((t) => ({ id: String(t.value), label: t.label })));

  private static readonly OFFER_FORM_FIELDS: readonly FieldDefinition[] = [
    { key: 'positionId', fieldType: 'select', required: true },
    { key: 'contractType', fieldType: 'select', required: true },
    { key: 'salary', fieldType: 'number', required: true },
    { key: 'allowancesTotal', fieldType: 'number' },
    { key: 'joiningDate', fieldType: 'date', required: true },
    { key: 'probationMonths', fieldType: 'number' },
    { key: 'benefitsSummary', fieldType: 'textarea' },
    { key: 'conditions', fieldType: 'textarea' },
    { key: 'expiryDate', fieldType: 'date' },
  ];

  protected readonly offerForm = buildFormGroup({ id: 'offer', fields: ApplicationDetailPage.OFFER_FORM_FIELDS }, { contractType: '0' });
  protected readonly offerFormState = trackFormInstanceState(this.offerForm);

  protected readonly offerFormDefinition = computed<FormDefinition>(() => {
    this.translate.currentLang();
    return {
      id: 'offer',
      fields: [
        { ...ApplicationDetailPage.OFFER_FORM_FIELDS[0], label: this.translate.instant('applications.detail.offers.positionLabel'), props: { options: this.positionFieldOptions(), filter: true, placeholder: this.translate.instant('applications.detail.offers.selectPositionPlaceholder') } },
        { ...ApplicationDetailPage.OFFER_FORM_FIELDS[1], label: this.translate.instant('applications.detail.offers.contractTypeLabel'), props: { options: this.contractTypeFieldOptions() } },
        { ...ApplicationDetailPage.OFFER_FORM_FIELDS[2], label: this.translate.instant('applications.detail.offers.salaryLabel') },
        { ...ApplicationDetailPage.OFFER_FORM_FIELDS[3], label: this.translate.instant('applications.detail.offers.allowancesTotalLabel') },
        { ...ApplicationDetailPage.OFFER_FORM_FIELDS[4], label: this.translate.instant('applications.detail.offers.joiningDateLabel') },
        { ...ApplicationDetailPage.OFFER_FORM_FIELDS[5], label: this.translate.instant('applications.detail.offers.probationMonthsLabel') },
        { ...ApplicationDetailPage.OFFER_FORM_FIELDS[6], label: this.translate.instant('applications.detail.offers.benefitsSummaryLabel') },
        { ...ApplicationDetailPage.OFFER_FORM_FIELDS[7], label: this.translate.instant('applications.detail.offers.conditionsLabel') },
        { ...ApplicationDetailPage.OFFER_FORM_FIELDS[8], label: this.translate.instant('applications.detail.offers.expiryDateLabel'), props: { placeholder: this.translate.instant('applications.detail.offers.expiryDatePlaceholder') } },
      ],
    };
  });

  constructor() {
    registerDefaultFields(inject(FieldRegistryService));
    this.applicationId = this.route.snapshot.paramMap.get('id') as string;
    this.employeeService.list(null, null, null, false, 1, 200).subscribe((page) => this.employees.set([...page.items]));
    this.positionService.list(null, null, null, null, false, 1, 200).subscribe((page) => this.positions.set([...page.items]));
    this.addPanelMember();
    this.load();
    this.loadInterviews();
    this.loadOffers();
    this.loadChecks();
  }

  private load(): void {
    this.applicationService.getById(this.applicationId).subscribe((detail) => {
      this.detail.set(detail);

      this.requisitionService.getById(detail.application.requisitionId).subscribe((req: Requisition) => {
        if (!this.offerForm.controls['positionId'].value) {
          this.offerForm.controls['positionId'].setValue(req.positionId);
        }
      });
    });
  }

  private loadInterviews(): void {
    this.interviewService.listByApplication(this.applicationId).subscribe((interviews) => this.interviews.set([...interviews]));
  }

  private loadOffers(): void {
    this.offerService.listByApplication(this.applicationId).subscribe((offers) => this.offers.set([...offers]));
  }

  private loadChecks(): void {
    this.preEmploymentService.listByApplication(this.applicationId).subscribe((checks) => this.checks.set([...checks]));
  }

  protected generateCandidateMatch(): void {
    this.generatingMatch.set(true);

    this.applicationService.generateCandidateMatch(this.applicationId).subscribe({
      next: (result) => {
        this.candidateMatch.set(result.summary);
        this.generatingMatch.set(false);
      },
      error: () => {
        this.toastService.error(this.translate.instant('applications.toast.generateMatchFailed'));
        this.generatingMatch.set(false);
      },
    });
  }

  protected moveStage(): void {
    this.actionLoading.set(true);

    this.applicationService.moveStage(this.applicationId, this.moveStageValue, this.moveStageNotes || null).subscribe({
      next: () => {
        this.toastService.success(this.translate.instant('applications.toast.stageUpdated'));
        this.actionLoading.set(false);
        this.moveStageNotes = '';
        this.load();
      },
      error: () => {
        this.toastService.error(this.translate.instant('applications.toast.moveStageFailed'));
        this.actionLoading.set(false);
      },
    });
  }

  protected reject(): void {
    this.actionLoading.set(true);

    this.applicationService.reject(this.applicationId, this.rejectReasonInput || null).subscribe({
      next: () => {
        this.toastService.success(this.translate.instant('applications.toast.applicationRejected'));
        this.actionLoading.set(false);
        this.load();
      },
      error: () => {
        this.toastService.error(this.translate.instant('applications.toast.rejectFailed'));
        this.actionLoading.set(false);
      },
    });
  }

  protected hire(): void {
    if (this.hireForm.invalid) {
      return;
    }

    const value = this.hireForm.getRawValue();
    this.actionLoading.set(true);

    this.applicationService
      .hire(
        {
          applicationId: this.applicationId,
          employeeNumber: value.employeeNumber,
          employeeType: Number(value.employeeType),
          hireDate: value.hireDate,
          fte: value.fte,
          managerId: value.managerId,
        },
        crypto.randomUUID(),
      )
      .subscribe({
        next: () => {
          this.toastService.success(this.translate.instant('applications.toast.candidateHired'));
          this.actionLoading.set(false);
          this.load();
        },
        error: () => {
          this.toastService.error(this.translate.instant('applications.toast.hireFailed'));
          this.actionLoading.set(false);
        },
      });
  }

  private buildPanelMemberGroup() {
    return this.formBuilder.nonNullable.group({
      employeeId: [null as string | null, Validators.required],
      isLead: [false],
      conflictOfInterestDeclared: [false],
      conflictOfInterestNotes: [null as string | null],
    });
  }

  protected addPanelMember(): void {
    this.panelMembers.push(this.buildPanelMemberGroup());
  }

  protected removePanelMember(index: number): void {
    this.panelMembers.removeAt(index);
  }

  protected scheduleInterview(): void {
    if (this.scheduleForm.invalid) {
      return;
    }

    const value = this.scheduleForm.getRawValue();
    const scheduledAt = new Date(value.scheduledAt.replace(' ', 'T')).toISOString();
    this.actionLoading.set(true);

    this.interviewService
      .schedule(
        {
          applicationId: this.applicationId,
          interviewType: value.interviewType,
          scheduledAt,
          durationMinutes: value.durationMinutes,
          location: value.location,
          videoLink: value.videoLink,
          notes: value.notes,
          panelMembers: value.panelMembers.filter((p): p is PanelMemberInput => p.employeeId !== null) as PanelMemberInput[],
        },
        crypto.randomUUID(),
      )
      .subscribe({
        next: () => {
          this.toastService.success(this.translate.instant('applications.toast.interviewScheduled'));
          this.actionLoading.set(false);
          this.scheduleForm.reset({ interviewType: 1, durationMinutes: 45 });
          this.panelMembers.clear();
          this.addPanelMember();
          this.loadInterviews();
        },
        error: () => {
          this.toastService.error(this.translate.instant('applications.toast.scheduleFailed'));
          this.actionLoading.set(false);
        },
      });
  }

  protected completeInterview(interview: Interview): void {
    this.interviewService.complete(interview.id).subscribe({
      next: () => {
        this.toastService.success(this.translate.instant('applications.toast.interviewCompleted'));
        this.loadInterviews();
      },
      error: () => this.toastService.error(this.translate.instant('applications.toast.completeFailed')),
    });
  }

  protected cancelInterview(interview: Interview): void {
    this.interviewService.cancel(interview.id).subscribe({
      next: () => {
        this.toastService.success(this.translate.instant('applications.toast.interviewCancelled'));
        this.loadInterviews();
      },
      error: () => this.toastService.error(this.translate.instant('applications.toast.cancelFailed')),
    });
  }

  protected markNoShow(interview: Interview): void {
    this.interviewService.markNoShow(interview.id).subscribe({
      next: () => {
        this.toastService.success(this.translate.instant('applications.toast.markedNoShow'));
        this.loadInterviews();
      },
      error: () => this.toastService.error(this.translate.instant('applications.toast.updateInterviewFailed')),
    });
  }

  protected toggleScoring(interviewId: string): void {
    this.scoringInterviewId.set(this.scoringInterviewId() === interviewId ? null : interviewId);
    this.scorecardEmployeeId = null;
    this.scorecardTechnical = null;
    this.scorecardBehavioral = null;
    this.scorecardClinical = null;
    this.scorecardOverall = null;
    this.scorecardComments = null;
    this.scorecardRecommendation = 2;
  }

  protected submitScorecard(interview: Interview): void {
    if (!this.scorecardEmployeeId) {
      return;
    }

    this.actionLoading.set(true);

    this.interviewService
      .submitScorecard(
        {
          interviewId: interview.id,
          employeeId: this.scorecardEmployeeId,
          technicalScore: this.scorecardTechnical,
          behavioralScore: this.scorecardBehavioral,
          clinicalScore: this.scorecardClinical,
          overallScore: this.scorecardOverall,
          comments: this.scorecardComments,
          recommendation: this.scorecardRecommendation,
        },
        crypto.randomUUID(),
      )
      .subscribe({
        next: () => {
          this.toastService.success(this.translate.instant('applications.toast.scorecardSubmitted'));
          this.actionLoading.set(false);
          this.scoringInterviewId.set(null);
          this.loadInterviews();
        },
        error: () => {
          this.toastService.error(this.translate.instant('applications.toast.submitScorecardFailed'));
          this.actionLoading.set(false);
        },
      });
  }

  protected createOffer(): void {
    if (this.offerForm.invalid) {
      return;
    }

    const value = this.offerForm.getRawValue();

    if (!value.positionId) {
      return;
    }

    this.actionLoading.set(true);

    this.offerService
      .create(
        {
          applicationId: this.applicationId,
          positionId: value.positionId,
          contractType: Number(value.contractType),
          salary: value.salary as number,
          allowancesTotal: value.allowancesTotal,
          benefitsSummary: value.benefitsSummary,
          joiningDate: value.joiningDate,
          probationMonths: value.probationMonths,
          conditions: value.conditions,
          expiryDate: value.expiryDate,
        },
        crypto.randomUUID(),
      )
      .subscribe({
        next: () => {
          this.toastService.success(this.translate.instant('applications.toast.offerCreated'));
          this.actionLoading.set(false);
          this.loadOffers();
        },
        error: () => {
          this.toastService.error(this.translate.instant('applications.toast.createOfferFailed'));
          this.actionLoading.set(false);
        },
      });
  }

  protected reviseOffer(offer: Offer): void {
    this.actionLoading.set(true);

    this.offerService
      .revise(
        {
          offerId: offer.id,
          positionId: offer.positionId,
          contractType: CONTRACT_TYPES.find((t) => t.name === offer.contractType)?.value ?? 0,
          salary: offer.salary,
          allowancesTotal: offer.allowancesTotal,
          benefitsSummary: offer.benefitsSummary,
          joiningDate: offer.joiningDate,
          probationMonths: offer.probationMonths,
          conditions: offer.conditions,
          expiryDate: offer.expiryDate,
        },
        crypto.randomUUID(),
      )
      .subscribe({
        next: () => {
          this.toastService.success(this.translate.instant('applications.toast.offerRevised'));
          this.actionLoading.set(false);
          this.loadOffers();
        },
        error: () => {
          this.toastService.error(this.translate.instant('applications.toast.reviseOfferFailed'));
          this.actionLoading.set(false);
        },
      });
  }

  protected submitOffer(offer: Offer): void {
    this.offerService.submit(offer.id).subscribe({
      next: () => {
        this.toastService.success(this.translate.instant('applications.toast.offerSubmitted'));
        this.loadOffers();
      },
      error: () => this.toastService.error(this.translate.instant('applications.toast.submitOfferFailed')),
    });
  }

  protected approveOffer(offer: Offer): void {
    if (!this.approverIdInput) {
      return;
    }

    this.offerService.approve(offer.id, this.approverIdInput).subscribe({
      next: () => {
        this.toastService.success(this.translate.instant('applications.toast.offerApproved'));
        this.approverIdInput = null;
        this.loadOffers();
      },
      error: () => this.toastService.error(this.translate.instant('applications.toast.approveOfferFailed')),
    });
  }

  protected sendOffer(offer: Offer): void {
    this.offerService.send(offer.id).subscribe({
      next: () => {
        this.toastService.success(this.translate.instant('applications.toast.offerSent'));
        this.loadOffers();
      },
      error: () => this.toastService.error(this.translate.instant('applications.toast.sendOfferFailed')),
    });
  }

  protected acceptOffer(offer: Offer): void {
    this.offerService.accept(offer.id).subscribe({
      next: () => {
        this.toastService.success(this.translate.instant('applications.toast.offerAccepted'));
        this.loadOffers();
        this.load();
      },
      error: () => this.toastService.error(this.translate.instant('applications.toast.acceptOfferFailed')),
    });
  }

  protected declineOffer(offer: Offer): void {
    this.offerService.decline(offer.id, null).subscribe({
      next: () => {
        this.toastService.success(this.translate.instant('applications.toast.offerDeclined'));
        this.loadOffers();
      },
      error: () => this.toastService.error(this.translate.instant('applications.toast.declineOfferFailed')),
    });
  }

  protected withdrawOffer(offer: Offer): void {
    this.offerService.withdraw(offer.id, null).subscribe({
      next: () => {
        this.toastService.success(this.translate.instant('applications.toast.offerWithdrawn'));
        this.loadOffers();
      },
      error: () => this.toastService.error(this.translate.instant('applications.toast.withdrawOfferFailed')),
    });
  }

  protected initiateChecks(): void {
    this.actionLoading.set(true);

    this.preEmploymentService.initiate(this.applicationId, crypto.randomUUID()).subscribe({
      next: () => {
        this.toastService.success(this.translate.instant('applications.toast.checksInitiated'));
        this.actionLoading.set(false);
        this.loadChecks();
      },
      error: () => {
        this.toastService.error(this.translate.instant('applications.toast.initiateChecksFailed'));
        this.actionLoading.set(false);
      },
    });
  }

  protected toggleRecording(checkId: string): void {
    this.recordingCheckId.set(this.recordingCheckId() === checkId ? null : checkId);
    this.checkStatusInput = 3;
    this.checkVerifiedByInput = null;
    this.checkNotesInput = null;
  }

  protected recordCheckResult(check: PreEmploymentCheck): void {
    this.actionLoading.set(true);

    this.preEmploymentService.recordResult(check.id, this.checkStatusInput, this.checkVerifiedByInput, this.checkNotesInput).subscribe({
      next: () => {
        this.toastService.success(this.translate.instant('applications.toast.resultRecorded'));
        this.actionLoading.set(false);
        this.recordingCheckId.set(null);
        this.loadChecks();
      },
      error: () => {
        this.toastService.error(this.translate.instant('applications.toast.recordResultFailed'));
        this.actionLoading.set(false);
      },
    });
  }
}
