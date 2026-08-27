import { ChangeDetectionStrategy, Component, inject, signal } from '@angular/core';
import { DecimalPipe } from '@angular/common';
import { ActivatedRoute } from '@angular/router';
import { FormBuilder, FormsModule, ReactiveFormsModule, Validators } from '@angular/forms';
import { AppShellLayoutComponent, ButtonComponent, InputComponent, ToastService } from '@greenland/his-shared';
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
import { INTERVIEW_RECOMMENDATIONS, INTERVIEW_TYPES, Interview, PanelMemberInput } from './interview.models';
import { InterviewService } from './interview.service';
import { CONTRACT_TYPES, Offer } from './offer.models';
import { OfferService } from './offer.service';
import { PRE_EMPLOYMENT_CHECK_STATUSES, PreEmploymentCheck } from './preemployment.models';
import { PreEmploymentService } from './preemployment.service';

type DetailTab = 'overview' | 'interviews' | 'offers' | 'preemployment';

@Component({
  selector: 'his-hr-application-detail-page',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [
    AppShellLayoutComponent,
    ButtonComponent,
    InputComponent,
    ReactiveFormsModule,
    FormsModule,
    CheckboxModule,
    SelectModule,
    TabsModule,
    HrNavComponent,
    DecimalPipe,
  ],
  template: `
    <gl-app-shell-layout>
      <div gl-sidebar-nav>
        <his-hr-nav />
      </div>

      @if (detail(); as d) {
        <div class="app-detail">
          <h1>{{ d.application.candidateName }} — {{ d.application.requisitionNumber }}</h1>

          <div class="app-detail__status-bar">
            <span>{{ d.application.applicationNumber }} &middot; Applied {{ d.application.appliedAt.substring(0, 10) }} &middot; Stage: <strong>{{ d.application.stage }}</strong></span>
          </div>

          <p-tabs [value]="activeTab()" (valueChange)="onTabChange($event)" class="app-detail__tabs">
            <p-tablist>
              <p-tab value="overview">Overview</p-tab>
              <p-tab value="interviews">Interviews</p-tab>
              <p-tab value="offers">Offers</p-tab>
              <p-tab value="preemployment">Pre-Employment</p-tab>
            </p-tablist>
          </p-tabs>

          @if (activeTab() === 'overview') {
            <section class="app-detail__card">
              <div class="app-detail__section-title">AI Candidate Match</div>
              <p class="app-detail__empty">Compares the candidate's stated skills/licenses/certifications against the job's requirements. Not a hire/reject recommendation.</p>
              <div class="app-detail__actions">
                <gl-button variant="secondary" [loading]="generatingMatch()" (pressed)="generateCandidateMatch()">Generate AI Match Summary</gl-button>
              </div>
              @if (candidateMatch(); as match) {
                <p class="app-detail__ai-summary">{{ match }}</p>
              }
            </section>

            <section class="app-detail__card">
              <div class="app-detail__section-title">Stage History</div>
              @if (d.stageHistory.length === 0) {
                <p class="app-detail__empty">No stage history yet.</p>
              } @else {
                <div class="app-detail__list">
                  @for (h of d.stageHistory; track h.id) {
                    <div class="app-detail__item">
                      <span>{{ h.fromStage ?? '—' }} → <strong>{{ h.toStage }}</strong> ({{ h.changedAt.substring(0, 10) }}) @if (h.notes) { — {{ h.notes }} }</span>
                    </div>
                  }
                </div>
              }

              @if (d.application.isActive) {
                <div class="app-detail__section-title">Move Stage</div>
                <div class="app-detail__row">
                  <label class="app-detail__field" for="app-move-stage">
                    New Stage
                    <p-select
                      inputId="app-move-stage"
                      [(ngModel)]="moveStageValue"
                      [ngModelOptions]="{ standalone: true }"
                      [options]="stages"
                      optionLabel="label"
                      optionValue="value"
                      fluid
                    />
                  </label>
                  <gl-input label="Notes" [(ngModel)]="moveStageNotes" [ngModelOptions]="{ standalone: true }" />
                </div>
                <div class="app-detail__actions">
                  <gl-button [loading]="actionLoading()" (pressed)="moveStage()">Move Stage</gl-button>
                </div>

                <div class="app-detail__section-title">Reject</div>
                <div class="app-detail__row">
                  <gl-input label="Reason" [(ngModel)]="rejectReasonInput" [ngModelOptions]="{ standalone: true }" />
                </div>
                <div class="app-detail__actions">
                  <gl-button variant="danger" [loading]="actionLoading()" (pressed)="reject()">Reject Application</gl-button>
                </div>

                <div class="app-detail__section-title">Hire (requires an accepted offer)</div>
                <form [formGroup]="hireForm" (ngSubmit)="hire()" class="app-detail__sub-form">
                  <div class="app-detail__row">
                    <gl-input label="Employee Number" formControlName="employeeNumber" [required]="true" />
                    <label class="app-detail__field" for="app-hire-employee-type">
                      Employee Type <span aria-hidden="true">*</span>
                      <p-select
                        inputId="app-hire-employee-type"
                        formControlName="employeeType"
                        [options]="employeeTypes"
                        optionLabel="label"
                        optionValue="value"
                        fluid
                      />
                    </label>
                  </div>
                  <div class="app-detail__row">
                    <gl-input label="Hire Date" type="date" placeholder="YYYY-MM-DD" formControlName="hireDate" [required]="true" />
                    <gl-input label="FTE" type="number" formControlName="fte" [required]="true" />
                  </div>
                  <label class="app-detail__field" for="app-hire-manager">
                    Manager
                    <p-select
                      inputId="app-hire-manager"
                      formControlName="managerId"
                      [options]="employees()"
                      optionLabel="fullName"
                      optionValue="id"
                      placeholder="— (none)"
                      [showClear]="true"
                      [filter]="true"
                      fluid
                    />
                  </label>
                  <div class="app-detail__actions">
                    <gl-button [loading]="actionLoading()" [disabled]="hireForm.invalid" (pressed)="hire()">Hire Candidate</gl-button>
                  </div>
                </form>
              }
            </section>
          }

          @if (activeTab() === 'interviews') {
            <section class="app-detail__card">
              <div class="app-detail__section-title">Interviews</div>
              @if (interviews().length === 0) {
                <p class="app-detail__empty">No interviews scheduled yet.</p>
              } @else {
                <div class="app-detail__list">
                  @for (interview of interviews(); track interview.id) {
                    <div class="app-detail__item">
                      <div class="app-detail__item-header">
                        <span><strong>{{ interview.interviewType }}</strong> — {{ interview.scheduledAt.substring(0, 16).replace('T', ' ') }} ({{ interview.durationMinutes }}m)</span>
                        <span class="app-detail__status-badge">{{ interview.status }}</span>
                      </div>
                      <span>Panel: {{ interview.panelMembers.length === 0 ? '—' : '' }}
                        @for (p of interview.panelMembers; track p.id) {
                          {{ p.employeeName }}{{ p.isLead ? ' (lead)' : '' }}{{ !$last ? ', ' : '' }}
                        }
                      </span>
                      @if (interview.scorecards.length > 0) {
                        <span>Scorecards: {{ interview.scorecards.length }} submitted</span>
                      }
                      <div class="app-detail__item-actions">
                        @if (interview.status === 'Scheduled' || interview.status === 'Rescheduled') {
                          <gl-button variant="ghost" (pressed)="completeInterview(interview)">Complete</gl-button>
                          <gl-button variant="ghost" (pressed)="cancelInterview(interview)">Cancel</gl-button>
                          <gl-button variant="ghost" (pressed)="markNoShow(interview)">No-Show</gl-button>
                        }
                        <gl-button variant="ghost" (pressed)="toggleScoring(interview.id)">Score</gl-button>
                      </div>

                      @if (scoringInterviewId() === interview.id) {
                        <div class="app-detail__sub-form">
                          <label class="app-detail__field" for="app-scorecard-panelist">
                            Panelist
                            <p-select
                              inputId="app-scorecard-panelist"
                              [(ngModel)]="scorecardEmployeeId"
                              [ngModelOptions]="{ standalone: true }"
                              [options]="interview.panelMembers"
                              optionLabel="employeeName"
                              optionValue="employeeId"
                              placeholder="Select panelist..."
                              fluid
                            />
                          </label>
                          <div class="app-detail__row">
                            <gl-input label="Technical Score" type="number" [(ngModel)]="scorecardTechnical" [ngModelOptions]="{ standalone: true }" />
                            <gl-input label="Behavioral Score" type="number" [(ngModel)]="scorecardBehavioral" [ngModelOptions]="{ standalone: true }" />
                          </div>
                          <div class="app-detail__row">
                            <gl-input label="Clinical Score" type="number" [(ngModel)]="scorecardClinical" [ngModelOptions]="{ standalone: true }" />
                            <gl-input label="Overall Score" type="number" [(ngModel)]="scorecardOverall" [ngModelOptions]="{ standalone: true }" />
                          </div>
                          <gl-input label="Comments" [(ngModel)]="scorecardComments" [ngModelOptions]="{ standalone: true }" />
                          <label class="app-detail__field" for="app-scorecard-recommendation">
                            Recommendation
                            <p-select
                              inputId="app-scorecard-recommendation"
                              [(ngModel)]="scorecardRecommendation"
                              [ngModelOptions]="{ standalone: true }"
                              [options]="recommendations"
                              optionLabel="label"
                              optionValue="value"
                              fluid
                            />
                          </label>
                          <div class="app-detail__actions">
                            <gl-button [disabled]="!scorecardEmployeeId" [loading]="actionLoading()" (pressed)="submitScorecard(interview)">Submit Scorecard</gl-button>
                          </div>
                        </div>
                      }
                    </div>
                  }
                </div>
              }

              <div class="app-detail__section-title">Schedule Interview</div>
              <form [formGroup]="scheduleForm" (ngSubmit)="scheduleInterview()" class="app-detail__sub-form">
                <div class="app-detail__row">
                  <label class="app-detail__field" for="app-interview-type">
                    Type <span aria-hidden="true">*</span>
                    <p-select
                      inputId="app-interview-type"
                      formControlName="interviewType"
                      [options]="interviewTypes"
                      optionLabel="label"
                      optionValue="value"
                      fluid
                    />
                  </label>
                  <gl-input label="Scheduled At" type="text" placeholder="YYYY-MM-DD HH:mm" formControlName="scheduledAt" [required]="true" />
                </div>
                <div class="app-detail__row">
                  <gl-input label="Duration (minutes)" type="number" formControlName="durationMinutes" [required]="true" />
                  <gl-input label="Location" formControlName="location" />
                </div>
                <gl-input label="Video Link" formControlName="videoLink" />
                <gl-input label="Notes" formControlName="notes" />

                <div class="app-detail__section-title">Panel</div>
                @for (member of panelMembers.controls; track member; let i = $index) {
                  <div [formGroup]="member" class="app-detail__panel-member">
                    <label class="app-detail__field" for="app-panel-employee-{{ i }}">
                      Employee
                      <p-select
                        inputId="app-panel-employee-{{ i }}"
                        formControlName="employeeId"
                        [options]="employees()"
                        optionLabel="fullName"
                        optionValue="id"
                        placeholder="Select employee..."
                        [filter]="true"
                        fluid
                      />
                    </label>
                    <label class="app-detail__field" for="app-panel-lead-{{ i }}">
                      <p-checkbox inputId="app-panel-lead-{{ i }}" [binary]="true" formControlName="isLead" />
                      Lead
                    </label>
                    <gl-button type="button" variant="ghost" (pressed)="removePanelMember(i)">Remove</gl-button>
                  </div>
                }
                <gl-button type="button" variant="secondary" (pressed)="addPanelMember()">+ Add Panel Member</gl-button>

                <div class="app-detail__actions">
                  <gl-button [loading]="actionLoading()" [disabled]="scheduleForm.invalid" (pressed)="scheduleInterview()">Schedule Interview</gl-button>
                </div>
              </form>
            </section>
          }

          @if (activeTab() === 'offers') {
            <section class="app-detail__card">
              <div class="app-detail__section-title">Offers</div>
              @if (offers().length === 0) {
                <p class="app-detail__empty">No offers yet.</p>
              } @else {
                <div class="app-detail__list">
                  @for (offer of offers(); track offer.id) {
                    <div class="app-detail__item">
                      <div class="app-detail__item-header">
                        <span><strong>{{ offer.offerNumber }}</strong> v{{ offer.version }} — {{ offer.salary | number }} ({{ offer.contractType }})</span>
                        <span class="app-detail__status-badge">{{ offer.status }}</span>
                      </div>
                      <span>Joining {{ offer.joiningDate }} &middot; Position {{ offer.positionCode }}</span>
                      <div class="app-detail__item-actions">
                        @if (offer.status === 'Draft') {
                          <gl-button variant="ghost" (pressed)="submitOffer(offer)">Submit for Approval</gl-button>
                        }
                        @if (offer.status === 'PendingApproval') {
                          <p-select
                            [(ngModel)]="approverIdInput"
                            [ngModelOptions]="{ standalone: true }"
                            [options]="employees()"
                            optionLabel="fullName"
                            optionValue="id"
                            placeholder="Select approver..."
                            [filter]="true"
                          />
                          <gl-button variant="ghost" [disabled]="!approverIdInput" (pressed)="approveOffer(offer)">Approve</gl-button>
                        }
                        @if (offer.status === 'Approved') {
                          <gl-button variant="ghost" (pressed)="sendOffer(offer)">Send</gl-button>
                        }
                        @if (offer.status === 'Sent') {
                          <gl-button variant="ghost" (pressed)="acceptOffer(offer)">Accept</gl-button>
                          <gl-button variant="ghost" (pressed)="declineOffer(offer)">Decline</gl-button>
                        }
                        @if (offer.status === 'Draft' || offer.status === 'PendingApproval' || offer.status === 'Approved' || offer.status === 'Sent') {
                          <gl-button variant="ghost" (pressed)="withdrawOffer(offer)">Withdraw</gl-button>
                          <gl-button variant="ghost" (pressed)="reviseOffer(offer)">Revise</gl-button>
                        }
                      </div>
                    </div>
                  }
                </div>
              }

              <div class="app-detail__section-title">New Offer</div>
              <form [formGroup]="offerForm" (ngSubmit)="createOffer()" class="app-detail__sub-form">
                <div class="app-detail__row">
                  <label class="app-detail__field" for="app-offer-position">
                    Position <span aria-hidden="true">*</span>
                    <p-select
                      inputId="app-offer-position"
                      formControlName="positionId"
                      [options]="positions()"
                      optionLabel="code"
                      optionValue="id"
                      placeholder="Select position..."
                      [filter]="true"
                      fluid
                    />
                  </label>
                  <label class="app-detail__field" for="app-offer-contract-type">
                    Contract Type <span aria-hidden="true">*</span>
                    <p-select
                      inputId="app-offer-contract-type"
                      formControlName="contractType"
                      [options]="contractTypes"
                      optionLabel="label"
                      optionValue="value"
                      fluid
                    />
                  </label>
                </div>
                <div class="app-detail__row">
                  <gl-input label="Salary" type="number" formControlName="salary" [required]="true" />
                  <gl-input label="Allowances Total" type="number" formControlName="allowancesTotal" />
                </div>
                <div class="app-detail__row">
                  <gl-input label="Joining Date" type="date" placeholder="YYYY-MM-DD" formControlName="joiningDate" [required]="true" />
                  <gl-input label="Probation (months)" type="number" formControlName="probationMonths" />
                </div>
                <gl-input label="Benefits Summary" formControlName="benefitsSummary" />
                <gl-input label="Conditions" formControlName="conditions" />
                <gl-input label="Expiry Date" type="date" placeholder="YYYY-MM-DD (optional)" formControlName="expiryDate" />

                <div class="app-detail__actions">
                  <gl-button [loading]="actionLoading()" [disabled]="offerForm.invalid" (pressed)="createOffer()">Create Offer</gl-button>
                </div>
              </form>
            </section>
          }

          @if (activeTab() === 'preemployment') {
            <section class="app-detail__card">
              <div class="app-detail__section-title">Pre-Employment Checks</div>

              @if (checks().length === 0) {
                <p class="app-detail__empty">Checks have not been initiated for this application yet.</p>
                <div class="app-detail__actions">
                  <gl-button [loading]="actionLoading()" (pressed)="initiateChecks()">Initiate Checks</gl-button>
                </div>
              } @else {
                <div class="app-detail__list">
                  @for (check of checks(); track check.id) {
                    <div class="app-detail__item">
                      <div class="app-detail__item-header">
                        <span>{{ check.checkType }}</span>
                        <span class="app-detail__status-badge">{{ check.status }}</span>
                      </div>
                      @if (check.verifiedByEmployeeName) {
                        <span>Verified by {{ check.verifiedByEmployeeName }} on {{ check.verifiedAt?.substring(0, 10) }}</span>
                      }
                      <div class="app-detail__item-actions">
                        <gl-button variant="ghost" (pressed)="toggleRecording(check.id)">Record Result</gl-button>
                      </div>

                      @if (recordingCheckId() === check.id) {
                        <div class="app-detail__sub-form">
                          <label class="app-detail__field" for="app-check-status">
                            Status
                            <p-select
                              inputId="app-check-status"
                              [(ngModel)]="checkStatusInput"
                              [ngModelOptions]="{ standalone: true }"
                              [options]="checkStatuses"
                              optionLabel="label"
                              optionValue="value"
                              fluid
                            />
                          </label>
                          <label class="app-detail__field" for="app-check-verified-by">
                            Verified By
                            <p-select
                              inputId="app-check-verified-by"
                              [(ngModel)]="checkVerifiedByInput"
                              [ngModelOptions]="{ standalone: true }"
                              [options]="employees()"
                              optionLabel="fullName"
                              optionValue="id"
                              placeholder="— (unspecified)"
                              [showClear]="true"
                              [filter]="true"
                              fluid
                            />
                          </label>
                          <gl-input label="Notes" [(ngModel)]="checkNotesInput" [ngModelOptions]="{ standalone: true }" />
                          <div class="app-detail__actions">
                            <gl-button [loading]="actionLoading()" (pressed)="recordCheckResult(check)">Save Result</gl-button>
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

  protected readonly stages = [...APPLICATION_STAGES];
  protected readonly employeeTypes = [...EMPLOYEE_TYPES];
  protected readonly interviewTypes = [...INTERVIEW_TYPES];
  protected readonly recommendations = [...INTERVIEW_RECOMMENDATIONS];
  protected readonly contractTypes = [...CONTRACT_TYPES];
  protected readonly checkStatuses = [...PRE_EMPLOYMENT_CHECK_STATUSES];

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

  protected readonly hireForm = this.formBuilder.nonNullable.group({
    employeeNumber: ['', Validators.required],
    employeeType: [1, Validators.required],
    hireDate: ['', Validators.required],
    fte: [1.0, Validators.required],
    managerId: [null as string | null],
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

  protected readonly offerForm = this.formBuilder.nonNullable.group({
    positionId: [null as string | null, Validators.required],
    contractType: [0, Validators.required],
    salary: [null as number | null, Validators.required],
    allowancesTotal: [null as number | null],
    benefitsSummary: [null as string | null],
    joiningDate: ['', Validators.required],
    probationMonths: [null as number | null],
    conditions: [null as string | null],
    expiryDate: [null as string | null],
  });

  constructor() {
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
        if (!this.offerForm.controls.positionId.value) {
          this.offerForm.controls.positionId.setValue(req.positionId);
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
        this.toastService.error('Failed to generate AI candidate match summary.');
        this.generatingMatch.set(false);
      },
    });
  }

  protected moveStage(): void {
    this.actionLoading.set(true);

    this.applicationService.moveStage(this.applicationId, this.moveStageValue, this.moveStageNotes || null).subscribe({
      next: () => {
        this.toastService.success('Stage updated.');
        this.actionLoading.set(false);
        this.moveStageNotes = '';
        this.load();
      },
      error: () => {
        this.toastService.error('Failed to move stage.');
        this.actionLoading.set(false);
      },
    });
  }

  protected reject(): void {
    this.actionLoading.set(true);

    this.applicationService.reject(this.applicationId, this.rejectReasonInput || null).subscribe({
      next: () => {
        this.toastService.success('Application rejected.');
        this.actionLoading.set(false);
        this.load();
      },
      error: () => {
        this.toastService.error('Failed to reject application.');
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
          employeeType: value.employeeType,
          hireDate: value.hireDate,
          fte: value.fte,
          managerId: value.managerId,
        },
        crypto.randomUUID(),
      )
      .subscribe({
        next: () => {
          this.toastService.success('Candidate hired.');
          this.actionLoading.set(false);
          this.load();
        },
        error: () => {
          this.toastService.error(
            'Failed to hire candidate. Ensure there is an accepted offer, all pre-employment checks are cleared, and the candidate profile has a gender and date of birth on file.',
          );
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
          this.toastService.success('Interview scheduled.');
          this.actionLoading.set(false);
          this.scheduleForm.reset({ interviewType: 1, durationMinutes: 45 });
          this.panelMembers.clear();
          this.addPanelMember();
          this.loadInterviews();
        },
        error: () => {
          this.toastService.error('Failed to schedule interview.');
          this.actionLoading.set(false);
        },
      });
  }

  protected completeInterview(interview: Interview): void {
    this.interviewService.complete(interview.id).subscribe({
      next: () => {
        this.toastService.success('Interview completed.');
        this.loadInterviews();
      },
      error: () => this.toastService.error('Failed to complete interview.'),
    });
  }

  protected cancelInterview(interview: Interview): void {
    this.interviewService.cancel(interview.id).subscribe({
      next: () => {
        this.toastService.success('Interview cancelled.');
        this.loadInterviews();
      },
      error: () => this.toastService.error('Failed to cancel interview.'),
    });
  }

  protected markNoShow(interview: Interview): void {
    this.interviewService.markNoShow(interview.id).subscribe({
      next: () => {
        this.toastService.success('Marked as no-show.');
        this.loadInterviews();
      },
      error: () => this.toastService.error('Failed to update interview.'),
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
          this.toastService.success('Scorecard submitted.');
          this.actionLoading.set(false);
          this.scoringInterviewId.set(null);
          this.loadInterviews();
        },
        error: () => {
          this.toastService.error('Failed to submit scorecard.');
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
          contractType: value.contractType,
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
          this.toastService.success('Offer created.');
          this.actionLoading.set(false);
          this.loadOffers();
        },
        error: () => {
          this.toastService.error('Failed to create offer.');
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
          contractType: this.contractTypes.find((t) => t.name === offer.contractType)?.value ?? 0,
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
          this.toastService.success('Offer revision created as a new draft. Edit the terms via a new offer if needed.');
          this.actionLoading.set(false);
          this.loadOffers();
        },
        error: () => {
          this.toastService.error('Failed to revise offer.');
          this.actionLoading.set(false);
        },
      });
  }

  protected submitOffer(offer: Offer): void {
    this.offerService.submit(offer.id).subscribe({
      next: () => {
        this.toastService.success('Offer submitted for approval.');
        this.loadOffers();
      },
      error: () => this.toastService.error('Failed to submit offer.'),
    });
  }

  protected approveOffer(offer: Offer): void {
    if (!this.approverIdInput) {
      return;
    }

    this.offerService.approve(offer.id, this.approverIdInput).subscribe({
      next: () => {
        this.toastService.success('Offer approved.');
        this.approverIdInput = null;
        this.loadOffers();
      },
      error: () => this.toastService.error('Failed to approve offer.'),
    });
  }

  protected sendOffer(offer: Offer): void {
    this.offerService.send(offer.id).subscribe({
      next: () => {
        this.toastService.success('Offer sent.');
        this.loadOffers();
      },
      error: () => this.toastService.error('Failed to send offer.'),
    });
  }

  protected acceptOffer(offer: Offer): void {
    this.offerService.accept(offer.id).subscribe({
      next: () => {
        this.toastService.success('Offer accepted.');
        this.loadOffers();
        this.load();
      },
      error: () => this.toastService.error('Failed to accept offer.'),
    });
  }

  protected declineOffer(offer: Offer): void {
    this.offerService.decline(offer.id, null).subscribe({
      next: () => {
        this.toastService.success('Offer declined.');
        this.loadOffers();
      },
      error: () => this.toastService.error('Failed to decline offer.'),
    });
  }

  protected withdrawOffer(offer: Offer): void {
    this.offerService.withdraw(offer.id, null).subscribe({
      next: () => {
        this.toastService.success('Offer withdrawn.');
        this.loadOffers();
      },
      error: () => this.toastService.error('Failed to withdraw offer.'),
    });
  }

  protected initiateChecks(): void {
    this.actionLoading.set(true);

    this.preEmploymentService.initiate(this.applicationId, crypto.randomUUID()).subscribe({
      next: () => {
        this.toastService.success('Pre-employment checks initiated.');
        this.actionLoading.set(false);
        this.loadChecks();
      },
      error: () => {
        this.toastService.error('Failed to initiate pre-employment checks.');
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
        this.toastService.success('Result recorded.');
        this.actionLoading.set(false);
        this.recordingCheckId.set(null);
        this.loadChecks();
      },
      error: () => {
        this.toastService.error('Failed to record result.');
        this.actionLoading.set(false);
      },
    });
  }
}
