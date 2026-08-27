import { ChangeDetectionStrategy, Component, computed, inject, signal } from '@angular/core';
import { ActivatedRoute, RouterLink } from '@angular/router';
import { FormsModule } from '@angular/forms';
import { AppShellLayoutComponent, ButtonComponent, InputComponent, ToastService } from '@greenland/his-shared';
import { Observable } from 'rxjs';
import { HrNavComponent } from '../shared/hr-nav.component';
import { CLEARANCE_AREA_LABELS, FinalSettlementResult, OffboardingCase, OffboardingClearance } from './offboarding-cases.models';
import { OffboardingCaseService } from './offboarding-cases.service';

type ClearanceRowKind = 'complete' | 'waive';

@Component({
  selector: 'his-hr-offboarding-case-detail-page',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [AppShellLayoutComponent, ButtonComponent, InputComponent, FormsModule, RouterLink, HrNavComponent],
  template: `
    <gl-app-shell-layout>
      <div gl-sidebar-nav>
        <his-hr-nav />
      </div>

      @if (offboardingCase(); as c) {
        <div class="contract-form">
          <h1>{{ c.employeeName }} — Offboarding Case</h1>

          <div class="contract-form__status-bar">
            <span>
              Status: <strong>{{ c.status }}</strong> &middot; Reason: {{ c.terminationReason }} &middot;
              Last Working Date: {{ c.lastWorkingDate }}
            </span>
            <div class="contract-form__status-actions">
              @if (c.status === 'Initiated') {
                <gl-button [loading]="actionLoading()" (pressed)="acknowledge(c)">Acknowledge (Manager)</gl-button>
              }
              @if (c.status === 'ManagerAcknowledged') {
                <gl-button [loading]="actionLoading()" (pressed)="completeHrReview(c)">Complete HR Review</gl-button>
              }
              @if (c.status === 'HrReviewed') {
                <gl-button [loading]="actionLoading()" (pressed)="startClearance(c)">Start Clearance</gl-button>
              }
              @if (c.status === 'ClearanceInProgress') {
                <gl-button [loading]="actionLoading()" [disabled]="hasPendingClearances()" (pressed)="completeClearanceStage(c)">
                  Complete Clearance Stage
                </gl-button>
              }
              @if (c.status === 'ClearanceComplete') {
                <gl-button [loading]="calculating()" (pressed)="calculateFinalSettlement(c)">Calculate Final Settlement</gl-button>
              }
              @if (c.status === 'FinalSettlementApproved') {
                <gl-button [loading]="actionLoading()" (pressed)="close(c)">Close Case</gl-button>
              }
            </div>
          </div>

          @if (c.status === 'ClearanceInProgress' && hasPendingClearances()) {
            <p class="privilege-detail__empty">
              All clearance areas below must be Complete or Waived before the clearance stage can finish.
            </p>
          }

          @if (c.status === 'FinalSettlementApproved') {
            <section class="contract-form__card">
              <div class="contract-form__section-title">Close Case</div>
              <label class="master-data-page__toggle">
                <input type="checkbox" [(ngModel)]="rehireEligibleInput" [ngModelOptions]="{ standalone: true }" />
                Rehire eligible
              </label>
              <div class="contract-form__row">
                <gl-input label="Rehire Notes" [(ngModel)]="rehireNotesInput" [ngModelOptions]="{ standalone: true }" placeholder="optional" />
                <gl-input label="Closure Notes" [(ngModel)]="closureNotesInput" [ngModelOptions]="{ standalone: true }" placeholder="optional" />
              </div>
            </section>
          }

          <section class="contract-form__card">
            <div class="contract-form__section-title">Case Details</div>
            <p>Initiated By: {{ c.initiatedBy }} &middot; Notice Date: {{ c.noticeDate }}</p>
            @if (c.closedAt) { <p>Closed: {{ c.closedAt.substring(0, 10) }}</p> }
            @if (c.rehireEligible !== null) {
              <p>
                Rehire Eligible: <strong>{{ c.rehireEligible ? 'Yes' : 'No' }}</strong>
                @if (c.rehireNotes) { — {{ c.rehireNotes }} }
              </p>
            }
            @if (c.closureNotes) { <p>Closure Notes: {{ c.closureNotes }}</p> }
          </section>

          <section class="contract-form__card">
            <div class="contract-form__section-title">Exit Interview</div>
            <p class="privilege-detail__empty">
              Recordable any time before the case is closed &mdash; a missing exit interview never blocks separation.
            </p>
            @if (c.exitInterviewCompleted) { <p>Recorded.</p> }
            @if (c.status !== 'Closed') {
              <div class="contract-form__row">
                <gl-input label="Notes" [(ngModel)]="exitInterviewNotesInput" [ngModelOptions]="{ standalone: true }" placeholder="optional" />
                <gl-button variant="secondary" [loading]="exitInterviewLoading()" (pressed)="recordExitInterview(c)">
                  {{ c.exitInterviewCompleted ? 'Update' : 'Record' }}
                </gl-button>
              </div>
            }
          </section>

          <section class="contract-form__card">
            <div class="contract-form__section-title">Knowledge Transfer</div>
            <p class="privilege-detail__empty">Recordable any time before the case is closed.</p>
            @if (c.knowledgeTransferCompleted) { <p>Recorded.</p> }
            @if (c.status !== 'Closed') {
              <div class="contract-form__row">
                <gl-input label="Notes" [(ngModel)]="knowledgeTransferNotesInput" [ngModelOptions]="{ standalone: true }" placeholder="optional" />
                <gl-button variant="secondary" [loading]="knowledgeTransferLoading()" (pressed)="recordKnowledgeTransfer(c)">
                  {{ c.knowledgeTransferCompleted ? 'Update' : 'Record' }}
                </gl-button>
              </div>
            }
          </section>

          <section class="contract-form__card">
            <div class="contract-form__section-title">Experience Certificate</div>
            <p class="privilege-detail__empty">
              Generate the actual document via <a routerLink="/letters">Letters</a>; this only records that it was issued.
            </p>
            @if (c.experienceCertificateIssued) {
              <p>Issued.</p>
            } @else if (c.status !== 'Closed') {
              <gl-button variant="secondary" [loading]="experienceCertificateLoading()" (pressed)="markExperienceCertificateIssued(c)">
                Mark Issued
              </gl-button>
            }
          </section>

          @if (clearances().length > 0) {
            <section class="contract-form__card">
              <div class="contract-form__section-title">Clearances</div>
              <div class="master-data-page__table-wrap">
                <table class="master-data-page__table">
                  <thead>
                    <tr>
                      <th>Area</th>
                      <th>Status</th>
                      <th>Notes</th>
                      <th class="master-data-page__actions-col">Actions</th>
                    </tr>
                  </thead>
                  <tbody>
                    @for (cl of clearances(); track cl.id) {
                      <tr>
                        <td>{{ areaLabel(cl.area) }}</td>
                        <td>{{ cl.status }}</td>
                        <td>
                          {{ cl.notes }}
                          @if (cl.completedBy) { <br />By {{ cl.completedBy }} }
                        </td>
                        <td class="master-data-page__actions-col">
                          @if (activeClearanceRowId() === cl.id && activeClearanceRowKind() === 'complete') {
                            <div class="contract-form__row">
                              <gl-input label="Completed By" [(ngModel)]="completedByInput" [ngModelOptions]="{ standalone: true }" />
                              <gl-input label="Notes" [(ngModel)]="completeNotesInput" [ngModelOptions]="{ standalone: true }" placeholder="optional" />
                              @if (cl.area === 'LoanSettlement') {
                                <label class="master-data-page__toggle">
                                  <input
                                    type="checkbox"
                                    [(ngModel)]="acknowledgeOutstandingBalanceInput"
                                    [ngModelOptions]="{ standalone: true }"
                                  />
                                  Acknowledge outstanding balance (deduct from Final Settlement)
                                </label>
                              }
                              <gl-button [loading]="rowActionLoading()" [disabled]="!completedByInput" (pressed)="completeClearance(cl)">
                                Confirm
                              </gl-button>
                              <gl-button variant="secondary" (pressed)="cancelClearanceRowAction()">Cancel</gl-button>
                            </div>
                          } @else if (activeClearanceRowId() === cl.id && activeClearanceRowKind() === 'waive') {
                            <div class="contract-form__row">
                              <gl-input label="Waived By" [(ngModel)]="waivedByInput" [ngModelOptions]="{ standalone: true }" />
                              <gl-input label="Reason" [(ngModel)]="waiveReasonInput" [ngModelOptions]="{ standalone: true }" />
                              <gl-button
                                variant="danger"
                                [loading]="rowActionLoading()"
                                [disabled]="!waivedByInput || !waiveReasonInput"
                                (pressed)="waiveClearance(cl)"
                              >
                                Confirm
                              </gl-button>
                              <gl-button variant="secondary" (pressed)="cancelClearanceRowAction()">Cancel</gl-button>
                            </div>
                          } @else if (cl.status === 'Pending') {
                            <gl-button variant="ghost" (pressed)="startClearanceRowAction(cl, 'complete')">Complete</gl-button>
                            <gl-button variant="ghost" (pressed)="startClearanceRowAction(cl, 'waive')">Waive</gl-button>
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
            <div class="contract-form__section-title">Final Settlement</div>

            @if (c.finalSettlementPayrollRunId) {
              <p>
                Payroll run created —
                <a [routerLink]="['/payroll-runs', c.finalSettlementPayrollRunId]">view Final Settlement payroll run</a>.
              </p>
            }

            <div class="contract-form__status-actions">
              <gl-button variant="secondary" [loading]="previewLoading()" (pressed)="previewFinalSettlement(c)">Preview</gl-button>
              @if (c.status === 'ClearanceComplete') {
                <gl-button [loading]="calculating()" (pressed)="calculateFinalSettlement(c)">Calculate Final Settlement</gl-button>
              }
            </div>

            @if (settlementPreview(); as s) {
              <div class="master-data-page__table-wrap">
                <table class="master-data-page__table">
                  <tbody>
                    <tr><td>Base Salary</td><td>{{ s.baseSalary }}</td></tr>
                    <tr><td>Daily Rate</td><td>{{ s.dailyRate }} ({{ s.calendarDaysInRatePeriod }} calendar days)</td></tr>
                    <tr><td>Paid Through</td><td>{{ s.paidThroughDate }}</td></tr>
                    <tr><td>Outstanding Salary</td><td>{{ s.outstandingSalary }}</td></tr>
                    @for (line of s.leaveEncashmentLines; track line.leaveTypeId) {
                      <tr><td>Leave Encashment — {{ line.leaveTypeName }}</td><td>{{ line.amount }} ({{ line.days }} days)</td></tr>
                    }
                    <tr><td>Overtime</td><td>{{ s.overtime }}</td></tr>
                    <tr><td>Bonuses</td><td>{{ s.bonuses }}</td></tr>
                    <tr><td>Allowances</td><td>{{ s.allowances }}</td></tr>
                    <tr>
                      <td>End-of-Service Benefit ({{ s.completedYearsOfService }} completed years)</td>
                      <td>{{ s.endOfServiceBenefit }}</td>
                    </tr>
                    <tr><td>Loans</td><td>-{{ s.loans }}</td></tr>
                    <tr><td>Deductions</td><td>-{{ s.deductions }}</td></tr>
                    @if (s.assetLiabilities !== null) {
                      <tr><td>Asset Liabilities</td><td>-{{ s.assetLiabilities }}</td></tr>
                    }
                    <tr><td><strong>Final Net Payment</strong></td><td><strong>{{ s.finalNetPayment }}</strong></td></tr>
                  </tbody>
                </table>
              </div>
              <p class="privilege-detail__empty">{{ s.endOfServiceFormulaNote }}</p>
              <p class="privilege-detail__empty">{{ s.assetLiabilitiesNote }}</p>
            }
          </section>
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

  protected areaLabel(area: string): string {
    return CLEARANCE_AREA_LABELS[area] ?? area;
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

  protected acknowledge(c: OffboardingCase): void {
    this.runLifecycleAction(this.caseService.acknowledge(c.id), 'Case acknowledged by manager.');
  }

  protected completeHrReview(c: OffboardingCase): void {
    this.runLifecycleAction(this.caseService.completeHrReview(c.id), 'HR review completed.');
  }

  protected startClearance(c: OffboardingCase): void {
    this.runLifecycleAction(this.caseService.startClearance(c.id), 'Clearance started.');
  }

  protected completeClearanceStage(c: OffboardingCase): void {
    this.runLifecycleAction(this.caseService.completeClearanceStage(c.id), 'Clearance stage completed.');
  }

  protected close(c: OffboardingCase): void {
    this.runLifecycleAction(
      this.caseService.close(c.id, {
        rehireEligible: this.rehireEligibleInput,
        rehireNotes: this.rehireNotesInput || null,
        closureNotes: this.closureNotesInput || null,
      }),
      'Case closed.',
    );
  }

  protected recordExitInterview(c: OffboardingCase): void {
    this.exitInterviewLoading.set(true);

    this.caseService.recordExitInterview(c.id, this.exitInterviewNotesInput || null).subscribe({
      next: () => {
        this.toastService.success('Exit interview recorded.');
        this.exitInterviewLoading.set(false);
        this.load();
      },
      error: () => {
        this.toastService.error('Failed to record exit interview.');
        this.exitInterviewLoading.set(false);
      },
    });
  }

  protected recordKnowledgeTransfer(c: OffboardingCase): void {
    this.knowledgeTransferLoading.set(true);

    this.caseService.recordKnowledgeTransfer(c.id, this.knowledgeTransferNotesInput || null).subscribe({
      next: () => {
        this.toastService.success('Knowledge transfer recorded.');
        this.knowledgeTransferLoading.set(false);
        this.load();
      },
      error: () => {
        this.toastService.error('Failed to record knowledge transfer.');
        this.knowledgeTransferLoading.set(false);
      },
    });
  }

  protected markExperienceCertificateIssued(c: OffboardingCase): void {
    this.experienceCertificateLoading.set(true);

    this.caseService.markExperienceCertificateIssued(c.id).subscribe({
      next: () => {
        this.toastService.success('Experience certificate marked issued.');
        this.experienceCertificateLoading.set(false);
        this.load();
      },
      error: () => {
        this.toastService.error('Failed to mark experience certificate issued.');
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
          this.toastService.success('Clearance completed.');
          this.rowActionLoading.set(false);
          this.cancelClearanceRowAction();
          this.load();
        },
        error: (err) => {
          this.toastService.error(err?.error?.detail ?? 'Failed to complete clearance.');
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
        this.toastService.success('Clearance waived.');
        this.rowActionLoading.set(false);
        this.cancelClearanceRowAction();
        this.load();
      },
      error: () => {
        this.toastService.error('Failed to waive clearance.');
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
        this.toastService.error('Failed to preview final settlement.');
        this.previewLoading.set(false);
      },
    });
  }

  protected calculateFinalSettlement(c: OffboardingCase): void {
    this.calculating.set(true);

    this.caseService.calculateFinalSettlement(c.id).subscribe({
      next: (result) => {
        this.settlementPreview.set(result);
        this.toastService.success('Final settlement calculated. Payroll run created.');
        this.calculating.set(false);
        this.load();
      },
      error: () => {
        this.toastService.error('Failed to calculate final settlement.');
        this.calculating.set(false);
      },
    });
  }
}
