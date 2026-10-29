import { ChangeDetectionStrategy, Component, computed, inject, signal } from '@angular/core';
import { ActivatedRoute, RouterLink } from '@angular/router';
import { FormsModule } from '@angular/forms';
import { AppShellLayoutComponent, ButtonComponent, InputComponent, SkeletonComponent, ToastService } from '@greenland/his-shared';
import { TranslatePipe, TranslateService } from '@ngx-translate/core';
import { Observable } from 'rxjs';
import { HrNavComponent } from '../shared/hr-nav.component';
import {
  CLEARANCE_AREAS,
  FinalSettlementResult,
  OFFBOARDING_CASE_STATUSES,
  OFFBOARDING_CLEARANCE_STATUSES,
  OffboardingCase,
  OffboardingClearance,
  TERMINATION_REASONS,
} from './offboarding-cases.models';
import { OffboardingCaseService } from './offboarding-cases.service';

type ClearanceRowKind = 'complete' | 'waive';

@Component({
  selector: 'his-hr-offboarding-case-detail-page',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [AppShellLayoutComponent, ButtonComponent, InputComponent, SkeletonComponent, FormsModule, RouterLink, HrNavComponent, TranslatePipe],
  template: `
    <gl-app-shell-layout [showThemeToggle]="true">
      <div gl-sidebar-nav>
        <his-hr-nav />
      </div>

      @if (offboardingCase(); as c) {
        <div class="contract-form">
          <h1>{{ translate.instant('offboardingCases.detail.title', { name: c.employeeName }) }}</h1>

          <div class="contract-form__status-bar">
            <span>
              {{ 'common.status' | translate }}: <strong>{{ ('offboardingCases.statuses.' + statusTranslationKey(c.status)) | translate }}</strong>
              &middot;
              {{ 'offboardingCases.detail.reason' | translate }}:
              {{ ('offboardingCases.reasons.' + reasonTranslationKey(c.terminationReason)) | translate }} &middot;
              {{ 'offboardingCases.detail.lastWorkingDate' | translate }}: {{ c.lastWorkingDate }}
            </span>
            <div class="contract-form__status-actions">
              @if (c.status === 'Initiated') {
                <gl-button [loading]="actionLoading()" (pressed)="acknowledge(c)">{{
                  'offboardingCases.detail.acknowledgeManager' | translate
                }}</gl-button>
              }
              @if (c.status === 'ManagerAcknowledged') {
                <gl-button [loading]="actionLoading()" (pressed)="completeHrReview(c)">{{
                  'offboardingCases.detail.completeHrReview' | translate
                }}</gl-button>
              }
              @if (c.status === 'HrReviewed') {
                <gl-button [loading]="actionLoading()" (pressed)="startClearance(c)">{{
                  'offboardingCases.detail.startClearance' | translate
                }}</gl-button>
              }
              @if (c.status === 'ClearanceInProgress') {
                <gl-button [loading]="actionLoading()" [disabled]="hasPendingClearances()" (pressed)="completeClearanceStage(c)">
                  {{ 'offboardingCases.detail.completeClearanceStage' | translate }}
                </gl-button>
              }
              @if (c.status === 'ClearanceComplete') {
                <gl-button [loading]="calculating()" (pressed)="calculateFinalSettlement(c)">{{
                  'offboardingCases.detail.calculateFinalSettlement' | translate
                }}</gl-button>
              }
              @if (c.status === 'FinalSettlementApproved') {
                <gl-button [loading]="actionLoading()" (pressed)="close(c)">{{ 'offboardingCases.detail.closeCase' | translate }}</gl-button>
              }
            </div>
          </div>

          @if (c.status === 'ClearanceInProgress' && hasPendingClearances()) {
            <p class="privilege-detail__empty">
              {{ 'offboardingCases.detail.pendingClearancesHint' | translate }}
            </p>
          }

          <div class="contract-form__tabs" role="tablist">
            <button
              type="button"
              role="tab"
              class="contract-form__tab"
              [class.contract-form__tab--active]="activeTab() === 'overview'"
              (click)="activeTab.set('overview')"
            >
              <i class="pi pi-info-circle" aria-hidden="true"></i>
              {{ 'offboardingCases.detail.tabs.overview' | translate }}
            </button>
            <button
              type="button"
              role="tab"
              class="contract-form__tab"
              [class.contract-form__tab--active]="activeTab() === 'clearance'"
              (click)="activeTab.set('clearance')"
            >
              <i class="pi pi-check-square" aria-hidden="true"></i>
              {{ 'offboardingCases.detail.tabs.clearance' | translate }}
            </button>
            <button
              type="button"
              role="tab"
              class="contract-form__tab"
              [class.contract-form__tab--active]="activeTab() === 'settlement'"
              (click)="activeTab.set('settlement')"
            >
              <i class="pi pi-wallet" aria-hidden="true"></i>
              {{ 'offboardingCases.detail.tabs.settlement' | translate }}
            </button>
          </div>

          @if (activeTab() === 'overview') {
            @if (c.status === 'FinalSettlementApproved') {
              <section class="contract-form__card">
                <div class="contract-form__section-title">{{ 'offboardingCases.detail.closeCase' | translate }}</div>
                <label class="master-data-page__toggle">
                  <input type="checkbox" [(ngModel)]="rehireEligibleInput" [ngModelOptions]="{ standalone: true }" />
                  {{ 'offboardingCases.detail.rehireEligible' | translate }}
                </label>
                <div class="contract-form__row">
                  <gl-input [multiline]="true"
                    [label]="'offboardingCases.detail.rehireNotes' | translate"
                    [(ngModel)]="rehireNotesInput"
                    [ngModelOptions]="{ standalone: true }"
                    [placeholder]="'offboardingCases.detail.optionalPlaceholder' | translate"
                  />
                  <gl-input [multiline]="true"
                    [label]="'offboardingCases.detail.closureNotes' | translate"
                    [(ngModel)]="closureNotesInput"
                    [ngModelOptions]="{ standalone: true }"
                    [placeholder]="'offboardingCases.detail.optionalPlaceholder' | translate"
                  />
                </div>
              </section>
            }

            <section class="contract-form__card">
              <div class="contract-form__section-title">{{ 'offboardingCases.detail.caseDetailsTitle' | translate }}</div>
              <p>
                {{ 'offboardingCases.detail.initiatedBy' | translate }}: {{ c.initiatedBy }} &middot;
                {{ 'offboardingCases.detail.noticeDate' | translate }}: {{ c.noticeDate }}
              </p>
              @if (c.closedAt) {
                <p>{{ 'offboardingCases.detail.closed' | translate }}: {{ c.closedAt.substring(0, 10) }}</p>
              }
              @if (c.rehireEligible !== null) {
                <p>
                  {{ 'offboardingCases.detail.rehireEligibleLabel' | translate }}:
                  <strong>{{ (c.rehireEligible ? 'offboardingCases.detail.yes' : 'offboardingCases.detail.no') | translate }}</strong>
                  @if (c.rehireNotes) {
                    — {{ c.rehireNotes }}
                  }
                </p>
              }
              @if (c.closureNotes) {
                <p>{{ 'offboardingCases.detail.closureNotes' | translate }}: {{ c.closureNotes }}</p>
              }
            </section>
          }

          @if (activeTab() === 'clearance') {
            @if (clearances().length > 0) {
              <section class="contract-form__card">
                <div class="contract-form__section-title">{{ 'offboardingCases.detail.clearancesTitle' | translate }}</div>
                <div class="master-data-page__table-wrap">
                  <table class="master-data-page__table">
                    <thead>
                      <tr>
                        <th>{{ 'offboardingCases.detail.area' | translate }}</th>
                        <th>{{ 'common.status' | translate }}</th>
                        <th>{{ 'offboardingCases.detail.notes' | translate }}</th>
                        <th class="master-data-page__actions-col">{{ 'common.actions' | translate }}</th>
                      </tr>
                    </thead>
                    <tbody>
                      @for (cl of clearances(); track cl.id) {
                        <tr>
                          <td>{{ ('offboardingCases.clearanceAreas.' + areaTranslationKey(cl.area)) | translate }}</td>
                          <td>{{ ('offboardingCases.clearanceStatuses.' + clearanceStatusTranslationKey(cl.status)) | translate }}</td>
                          <td>
                            {{ cl.notes }}
                            @if (cl.completedBy) {
                              <br />{{ translate.instant('offboardingCases.detail.completedByName', { name: cl.completedBy }) }}
                            }
                          </td>
                          <td class="master-data-page__actions-col">
                            @if (activeClearanceRowId() === cl.id && activeClearanceRowKind() === 'complete') {
                              <div class="contract-form__row">
                                <gl-input
                                  [label]="'offboardingCases.detail.completedBy' | translate"
                                  [(ngModel)]="completedByInput"
                                  [ngModelOptions]="{ standalone: true }"
                                />
                                <gl-input [multiline]="true"
                                  [label]="'offboardingCases.detail.notes' | translate"
                                  [(ngModel)]="completeNotesInput"
                                  [ngModelOptions]="{ standalone: true }"
                                  [placeholder]="'offboardingCases.detail.optionalPlaceholder' | translate"
                                />
                                @if (cl.area === 'LoanSettlement') {
                                  <label class="master-data-page__toggle">
                                    <input
                                      type="checkbox"
                                      [(ngModel)]="acknowledgeOutstandingBalanceInput"
                                      [ngModelOptions]="{ standalone: true }"
                                    />
                                    {{ 'offboardingCases.detail.acknowledgeOutstandingBalance' | translate }}
                                  </label>
                                }
                                <gl-button [loading]="rowActionLoading()" [disabled]="!completedByInput" (pressed)="completeClearance(cl)">
                                  {{ 'offboardingCases.detail.confirm' | translate }}
                                </gl-button>
                                <gl-button variant="secondary" (pressed)="cancelClearanceRowAction()">{{ 'common.cancel' | translate }}</gl-button>
                              </div>
                            } @else if (activeClearanceRowId() === cl.id && activeClearanceRowKind() === 'waive') {
                              <div class="contract-form__row">
                                <gl-input
                                  [label]="'offboardingCases.detail.waivedBy' | translate"
                                  [(ngModel)]="waivedByInput"
                                  [ngModelOptions]="{ standalone: true }"
                                />
                                <gl-input [multiline]="true"
                                  [label]="'offboardingCases.detail.waiveReason' | translate"
                                  [(ngModel)]="waiveReasonInput"
                                  [ngModelOptions]="{ standalone: true }"
                                />
                                <gl-button
                                  variant="danger"
                                  [loading]="rowActionLoading()"
                                  [disabled]="!waivedByInput || !waiveReasonInput"
                                  (pressed)="waiveClearance(cl)"
                                >
                                  {{ 'offboardingCases.detail.confirm' | translate }}
                                </gl-button>
                                <gl-button variant="secondary" (pressed)="cancelClearanceRowAction()">{{ 'common.cancel' | translate }}</gl-button>
                              </div>
                            } @else if (cl.status === 'Pending') {
                              <gl-button variant="ghost" (pressed)="startClearanceRowAction(cl, 'complete')">{{
                                'offboardingCases.detail.complete' | translate
                              }}</gl-button>
                              <gl-button variant="ghost" (pressed)="startClearanceRowAction(cl, 'waive')">{{
                                'offboardingCases.detail.waive' | translate
                              }}</gl-button>
                            }
                          </td>
                        </tr>
                      }
                    </tbody>
                  </table>
                </div>
              </section>
            }

            <section class="contract-form__card">
              <div class="contract-form__section-title">{{ 'offboardingCases.detail.exitInterviewTitle' | translate }}</div>
              <p class="privilege-detail__empty">
                {{ 'offboardingCases.detail.exitInterviewHint' | translate }}
              </p>
              @if (c.exitInterviewCompleted) {
                <p>{{ 'offboardingCases.detail.recorded' | translate }}</p>
              }
              @if (c.status !== 'Closed') {
                <div class="contract-form__row">
                  <gl-input [multiline]="true"
                    [label]="'offboardingCases.detail.notes' | translate"
                    [(ngModel)]="exitInterviewNotesInput"
                    [ngModelOptions]="{ standalone: true }"
                    [placeholder]="'offboardingCases.detail.optionalPlaceholder' | translate"
                  />
                  <gl-button variant="secondary" [loading]="exitInterviewLoading()" (pressed)="recordExitInterview(c)">
                    {{ (c.exitInterviewCompleted ? 'common.update' : 'offboardingCases.detail.record') | translate }}
                  </gl-button>
                </div>
              }
            </section>

            <section class="contract-form__card">
              <div class="contract-form__section-title">{{ 'offboardingCases.detail.knowledgeTransferTitle' | translate }}</div>
              <p class="privilege-detail__empty">{{ 'offboardingCases.detail.knowledgeTransferHint' | translate }}</p>
              @if (c.knowledgeTransferCompleted) {
                <p>{{ 'offboardingCases.detail.recorded' | translate }}</p>
              }
              @if (c.status !== 'Closed') {
                <div class="contract-form__row">
                  <gl-input [multiline]="true"
                    [label]="'offboardingCases.detail.notes' | translate"
                    [(ngModel)]="knowledgeTransferNotesInput"
                    [ngModelOptions]="{ standalone: true }"
                    [placeholder]="'offboardingCases.detail.optionalPlaceholder' | translate"
                  />
                  <gl-button variant="secondary" [loading]="knowledgeTransferLoading()" (pressed)="recordKnowledgeTransfer(c)">
                    {{ (c.knowledgeTransferCompleted ? 'common.update' : 'offboardingCases.detail.record') | translate }}
                  </gl-button>
                </div>
              }
            </section>

            <section class="contract-form__card">
              <div class="contract-form__section-title">{{ 'offboardingCases.detail.experienceCertificateTitle' | translate }}</div>
              <p class="privilege-detail__empty">
                {{ 'offboardingCases.detail.experienceCertificateHintPrefix' | translate }}<a routerLink="/letters">{{
                  'nav.letters' | translate
                }}</a
                >{{ 'offboardingCases.detail.experienceCertificateHintSuffix' | translate }}
              </p>
              @if (c.experienceCertificateIssued) {
                <p>{{ 'offboardingCases.detail.issued' | translate }}</p>
              } @else if (c.status !== 'Closed') {
                <gl-button variant="secondary" [loading]="experienceCertificateLoading()" (pressed)="markExperienceCertificateIssued(c)">
                  {{ 'offboardingCases.detail.markIssued' | translate }}
                </gl-button>
              }
            </section>
          }

          @if (activeTab() === 'settlement') {
            <section class="contract-form__card">
              <div class="contract-form__section-title">{{ 'offboardingCases.detail.finalSettlementTitle' | translate }}</div>

              @if (c.finalSettlementPayrollRunId) {
                <p>
                  {{ 'offboardingCases.detail.payrollRunCreatedPrefix' | translate }}
                  <a [routerLink]="['/payroll-runs', c.finalSettlementPayrollRunId]">{{
                    'offboardingCases.detail.viewPayrollRunLink' | translate
                  }}</a
                  >.
                </p>
              }

              <div class="contract-form__status-actions">
                <gl-button variant="secondary" [loading]="previewLoading()" (pressed)="previewFinalSettlement(c)">{{
                  'offboardingCases.detail.preview' | translate
                }}</gl-button>
                @if (c.status === 'ClearanceComplete') {
                  <gl-button [loading]="calculating()" (pressed)="calculateFinalSettlement(c)">{{
                    'offboardingCases.detail.calculateFinalSettlement' | translate
                  }}</gl-button>
                }
              </div>

              @if (settlementPreview(); as s) {
                <div class="master-data-page__table-wrap">
                  <table class="master-data-page__table">
                    <tbody>
                      <tr><td>{{ 'offboardingCases.detail.baseSalary' | translate }}</td><td>{{ s.baseSalary }}</td></tr>
                      <tr>
                        <td>{{ 'offboardingCases.detail.dailyRate' | translate }}</td>
                        <td>
                          {{ s.dailyRate }}
                          {{ translate.instant('offboardingCases.detail.calendarDaysSuffix', { days: s.calendarDaysInRatePeriod }) }}
                        </td>
                      </tr>
                      <tr><td>{{ 'offboardingCases.detail.paidThrough' | translate }}</td><td>{{ s.paidThroughDate }}</td></tr>
                      <tr><td>{{ 'offboardingCases.detail.outstandingSalary' | translate }}</td><td>{{ s.outstandingSalary }}</td></tr>
                      @for (line of s.leaveEncashmentLines; track line.leaveTypeId) {
                        <tr>
                          <td>{{ translate.instant('offboardingCases.detail.leaveEncashmentLine', { name: line.leaveTypeName }) }}</td>
                          <td>{{ line.amount }} {{ translate.instant('offboardingCases.detail.daysSuffix', { days: line.days }) }}</td>
                        </tr>
                      }
                      <tr><td>{{ 'offboardingCases.detail.overtime' | translate }}</td><td>{{ s.overtime }}</td></tr>
                      <tr><td>{{ 'offboardingCases.detail.bonuses' | translate }}</td><td>{{ s.bonuses }}</td></tr>
                      <tr><td>{{ 'offboardingCases.detail.allowances' | translate }}</td><td>{{ s.allowances }}</td></tr>
                      <tr>
                        <td>{{ translate.instant('offboardingCases.detail.endOfServiceBenefit', { years: s.completedYearsOfService }) }}</td>
                        <td>{{ s.endOfServiceBenefit }}</td>
                      </tr>
                      <tr><td>{{ 'offboardingCases.detail.loans' | translate }}</td><td>-{{ s.loans }}</td></tr>
                      <tr><td>{{ 'offboardingCases.detail.deductions' | translate }}</td><td>-{{ s.deductions }}</td></tr>
                      @if (s.assetLiabilities !== null) {
                        <tr><td>{{ 'offboardingCases.detail.assetLiabilities' | translate }}</td><td>-{{ s.assetLiabilities }}</td></tr>
                      }
                      <tr><td><strong>{{ 'offboardingCases.detail.finalNetPayment' | translate }}</strong></td><td><strong>{{ s.finalNetPayment }}</strong></td></tr>
                    </tbody>
                  </table>
                </div>
                <p class="privilege-detail__empty">{{ s.endOfServiceFormulaNote }}</p>
                <p class="privilege-detail__empty">{{ s.assetLiabilitiesNote }}</p>
              }
            </section>
          }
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
export class OffboardingCaseDetailPage {
  private readonly caseService = inject(OffboardingCaseService);
  private readonly toastService = inject(ToastService);
  private readonly route = inject(ActivatedRoute);
  protected readonly translate = inject(TranslateService);

  protected readonly activeTab = signal<'overview' | 'clearance' | 'settlement'>('overview');
  protected readonly offboardingCase = signal<OffboardingCase | null>(null);
  protected readonly clearances = signal<OffboardingClearance[]>([]);
  protected readonly settlementPreview = signal<FinalSettlementResult | null>(null);

  protected readonly hasPendingClearances = computed(() => this.clearances().some((cl) => cl.status === 'Pending'));

  protected readonly actionLoading = signal(false);
  protected readonly calculating = signal(false);
  protected readonly previewLoading = signal(false);
  protected readonly exitInterviewLoading = signal(false);
  protected readonly knowledgeTransferLoading = signal(false);
  protected readonly experienceCertificateLoading = signal(false);
  protected readonly rowActionLoading = signal(false);
  protected readonly activeClearanceRowId = signal<string | null>(null);
  protected readonly activeClearanceRowKind = signal<ClearanceRowKind | null>(null);

  protected rehireEligibleInput = false;
  protected rehireNotesInput = '';
  protected closureNotesInput = '';
  protected exitInterviewNotesInput = '';
  protected knowledgeTransferNotesInput = '';

  protected completedByInput = '';
  protected completeNotesInput = '';
  protected acknowledgeOutstandingBalanceInput = false;
  protected waivedByInput = '';
  protected waiveReasonInput = '';

  private caseId!: string;

  constructor() {
    this.route.paramMap.subscribe((params) => {
      const id = params.get('id');

      if (id) {
        this.caseId = id;
        this.load();
      }
    });
  }

  protected statusTranslationKey(status: string): string {
    return OFFBOARDING_CASE_STATUSES.find((s) => s.name === status)?.translationKey ?? status;
  }

  protected reasonTranslationKey(reason: string): string {
    return TERMINATION_REASONS.find((r) => r.name === reason)?.translationKey ?? reason;
  }

  protected clearanceStatusTranslationKey(status: string): string {
    return OFFBOARDING_CLEARANCE_STATUSES.find((s) => s.name === status)?.translationKey ?? status;
  }

  protected areaTranslationKey(area: string): string {
    return CLEARANCE_AREAS.find((a) => a.name === area)?.translationKey ?? area;
  }

  private load(): void {
    this.rehireEligibleInput = false;
    this.rehireNotesInput = '';
    this.closureNotesInput = '';
    this.settlementPreview.set(null);
    this.cancelClearanceRowAction();

    this.caseService.getById(this.caseId).subscribe((c) => {
      this.offboardingCase.set(c);
      this.exitInterviewNotesInput = c.exitInterviewNotes ?? '';
      this.knowledgeTransferNotesInput = c.knowledgeTransferNotes ?? '';
    });

    this.caseService.listClearances(this.caseId).subscribe((clearances) => this.clearances.set([...clearances]));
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
        this.toastService.error(this.translate.instant('offboardingCases.toast.actionFailed'));
        this.actionLoading.set(false);
      },
    });
  }

  protected acknowledge(c: OffboardingCase): void {
    this.runLifecycleAction(this.caseService.acknowledge(c.id), 'offboardingCases.toast.acknowledged');
  }

  protected completeHrReview(c: OffboardingCase): void {
    this.runLifecycleAction(this.caseService.completeHrReview(c.id), 'offboardingCases.toast.hrReviewCompleted');
  }

  protected startClearance(c: OffboardingCase): void {
    this.runLifecycleAction(this.caseService.startClearance(c.id), 'offboardingCases.toast.clearanceStarted');
  }

  protected completeClearanceStage(c: OffboardingCase): void {
    this.runLifecycleAction(this.caseService.completeClearanceStage(c.id), 'offboardingCases.toast.clearanceStageCompleted');
  }

  protected close(c: OffboardingCase): void {
    this.runLifecycleAction(
      this.caseService.close(c.id, {
        rehireEligible: this.rehireEligibleInput,
        rehireNotes: this.rehireNotesInput || null,
        closureNotes: this.closureNotesInput || null,
      }),
      'offboardingCases.toast.caseClosed',
    );
  }

  protected recordExitInterview(c: OffboardingCase): void {
    this.exitInterviewLoading.set(true);

    this.caseService.recordExitInterview(c.id, this.exitInterviewNotesInput || null).subscribe({
      next: () => {
        this.toastService.success(this.translate.instant('offboardingCases.toast.exitInterviewRecorded'));
        this.exitInterviewLoading.set(false);
        this.load();
      },
      error: () => {
        this.toastService.error(this.translate.instant('offboardingCases.toast.exitInterviewFailed'));
        this.exitInterviewLoading.set(false);
      },
    });
  }

  protected recordKnowledgeTransfer(c: OffboardingCase): void {
    this.knowledgeTransferLoading.set(true);

    this.caseService.recordKnowledgeTransfer(c.id, this.knowledgeTransferNotesInput || null).subscribe({
      next: () => {
        this.toastService.success(this.translate.instant('offboardingCases.toast.knowledgeTransferRecorded'));
        this.knowledgeTransferLoading.set(false);
        this.load();
      },
      error: () => {
        this.toastService.error(this.translate.instant('offboardingCases.toast.knowledgeTransferFailed'));
        this.knowledgeTransferLoading.set(false);
      },
    });
  }

  protected markExperienceCertificateIssued(c: OffboardingCase): void {
    this.experienceCertificateLoading.set(true);

    this.caseService.markExperienceCertificateIssued(c.id).subscribe({
      next: () => {
        this.toastService.success(this.translate.instant('offboardingCases.toast.experienceCertificateMarked'));
        this.experienceCertificateLoading.set(false);
        this.load();
      },
      error: () => {
        this.toastService.error(this.translate.instant('offboardingCases.toast.experienceCertificateFailed'));
        this.experienceCertificateLoading.set(false);
      },
    });
  }

  protected startClearanceRowAction(clearance: OffboardingClearance, kind: ClearanceRowKind): void {
    this.activeClearanceRowId.set(clearance.id);
    this.activeClearanceRowKind.set(kind);
    this.completedByInput = '';
    this.completeNotesInput = '';
    this.acknowledgeOutstandingBalanceInput = false;
    this.waivedByInput = '';
    this.waiveReasonInput = '';
  }

  protected cancelClearanceRowAction(): void {
    this.activeClearanceRowId.set(null);
    this.activeClearanceRowKind.set(null);
  }

  protected completeClearance(clearance: OffboardingClearance): void {
    if (!this.completedByInput) {
      return;
    }

    this.rowActionLoading.set(true);

    this.caseService
      .completeClearance(clearance.id, this.completedByInput, this.completeNotesInput || null, this.acknowledgeOutstandingBalanceInput)
      .subscribe({
        next: () => {
          this.toastService.success(this.translate.instant('offboardingCases.toast.clearanceCompleted'));
          this.rowActionLoading.set(false);
          this.cancelClearanceRowAction();
          this.load();
        },
        error: (err) => {
          this.toastService.error(err?.error?.detail ?? this.translate.instant('offboardingCases.toast.clearanceCompleteFailed'));
          this.rowActionLoading.set(false);
        },
      });
  }

  protected waiveClearance(clearance: OffboardingClearance): void {
    if (!this.waivedByInput || !this.waiveReasonInput) {
      return;
    }

    this.rowActionLoading.set(true);

    this.caseService.waiveClearance(clearance.id, this.waivedByInput, this.waiveReasonInput).subscribe({
      next: () => {
        this.toastService.success(this.translate.instant('offboardingCases.toast.clearanceWaived'));
        this.rowActionLoading.set(false);
        this.cancelClearanceRowAction();
        this.load();
      },
      error: () => {
        this.toastService.error(this.translate.instant('offboardingCases.toast.clearanceWaiveFailed'));
        this.rowActionLoading.set(false);
      },
    });
  }

  protected previewFinalSettlement(c: OffboardingCase): void {
    this.previewLoading.set(true);

    this.caseService.getFinalSettlementPreview(c.id).subscribe({
      next: (result) => {
        this.settlementPreview.set(result);
        this.previewLoading.set(false);
      },
      error: () => {
        this.toastService.error(this.translate.instant('offboardingCases.toast.previewFailed'));
        this.previewLoading.set(false);
      },
    });
  }

  protected calculateFinalSettlement(c: OffboardingCase): void {
    this.calculating.set(true);

    this.caseService.calculateFinalSettlement(c.id).subscribe({
      next: (result) => {
        this.settlementPreview.set(result);
        this.toastService.success(this.translate.instant('offboardingCases.toast.finalSettlementCalculated'));
        this.calculating.set(false);
        this.load();
      },
      error: () => {
        this.toastService.error(this.translate.instant('offboardingCases.toast.finalSettlementFailed'));
        this.calculating.set(false);
      },
    });
  }
}
