import { ChangeDetectionStrategy, Component, computed, inject, signal } from '@angular/core';
import { ActivatedRoute } from '@angular/router';
import { FormsModule } from '@angular/forms';
import {
  AppShellLayoutComponent, ButtonComponent, DataTableCellDirective, DataTableComponent, InputComponent, SelectComponent,
  SkeletonComponent, ToastService, type DataTableColumn,
  statusBadgeTone,
} from '@greenland/his-shared';
import { TranslatePipe, TranslateService } from '@ngx-translate/core';
import { Observable } from 'rxjs';
import { HrNavComponent } from '../shared/hr-nav.component';
import { Employee } from '../employees/employee.models';
import { EmployeeService } from '../employees/employee.service';
import {
  DISCIPLINARY_ACTION_STATUSES,
  DISCIPLINARY_ACTION_TYPES,
  DISCIPLINARY_APPEAL_OUTCOMES,
  DISCIPLINARY_CASE_STATUSES,
  DisciplinaryAction,
  DisciplinaryCase,
} from './disciplinary-cases.models';
import { DisciplinaryCaseService } from './disciplinary-cases.service';

type ActionRowKind = 'approve' | 'reject' | 'appeal' | 'resolveAppeal';

@Component({
  selector: 'his-hr-disciplinary-case-detail-page',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [
    AppShellLayoutComponent,
    ButtonComponent,
    DataTableCellDirective,
    DataTableComponent,
    InputComponent,
    SelectComponent,
    SkeletonComponent,
    FormsModule,
    HrNavComponent,
    TranslatePipe,
  ],
  template: `
    <gl-app-shell-layout [showThemeToggle]="true">
      <div gl-sidebar-nav>
        <his-hr-nav />
      </div>

      @if (disciplinaryCase(); as c) {
        <div class="contract-form">
          <h1>{{ c.employeeName }} — {{ 'disciplinaryCases.detail.caseTitle' | translate }}</h1>

          <div class="contract-form__status-bar">
            <span>{{ 'common.status' | translate }}: <strong>{{ statusKey(c.status) | translate }}</strong></span>
            <div class="contract-form__status-actions">
              @if (c.status === 'Reported') {
                <gl-button [loading]="actionLoading()" [disabled]="!investigatorIdInput" (pressed)="startInvestigation(c)">
                  {{ 'disciplinaryCases.detail.startInvestigation' | translate }}
                </gl-button>
              }
              @if (c.status === 'UnderInvestigation') {
                <gl-button [loading]="actionLoading()" [disabled]="!hearingDateInput" (pressed)="scheduleHearing(c)">
                  {{ 'disciplinaryCases.detail.scheduleHearing' | translate }}
                </gl-button>
              }
              @if (c.status === 'HearingScheduled') {
                <gl-button [loading]="actionLoading()" [disabled]="!decisionSummaryInput || !decisionDateInput" (pressed)="recordDecision(c)">
                  {{ 'disciplinaryCases.detail.recordDecision' | translate }}
                </gl-button>
              }
              @if (c.status === 'DecisionMade') {
                <gl-button [loading]="actionLoading()" (pressed)="close(c)">{{ 'disciplinaryCases.detail.close' | translate }}</gl-button>
              }
            </div>
          </div>

          <div class="contract-form__tabs" role="tablist">
            <button
              type="button"
              role="tab"
              class="contract-form__tab"
              [class.contract-form__tab--active]="activeTab() === 'overview'"
              (click)="activeTab.set('overview')"
            >
              <i class="pi pi-info-circle" aria-hidden="true"></i>
              {{ 'disciplinaryCases.detail.tabs.overview' | translate }}
            </button>
            <button
              type="button"
              role="tab"
              class="contract-form__tab"
              [class.contract-form__tab--active]="activeTab() === 'actions'"
              (click)="activeTab.set('actions')"
            >
              <i class="pi pi-list-check" aria-hidden="true"></i>
              {{ 'disciplinaryCases.detail.tabs.actions' | translate }}
            </button>
          </div>

          @if (activeTab() === 'overview') {
            @if (c.status === 'Reported') {
              <section class="contract-form__card">
                <div class="contract-form__section-title">{{ 'disciplinaryCases.detail.startInvestigation' | translate }}</div>
                <gl-select
                  [label]="'disciplinaryCases.detail.investigator' | translate"
                  [(ngModel)]="investigatorIdInput"
                  [ngModelOptions]="{ standalone: true }"
                  [required]="true"
                  [options]="employees()"
                  optionLabel="fullName"
                  optionValue="id"
                  [placeholder]="'disciplinaryCases.detail.selectInvestigator' | translate"
                  [filter]="true"
                />
              </section>
            }

            @if (c.status === 'UnderInvestigation') {
              <section class="contract-form__card">
                <div class="contract-form__section-title">{{ 'disciplinaryCases.detail.scheduleHearing' | translate }}</div>
                <div class="contract-form__row">
                  <gl-input
                    type="date"
                    [label]="'disciplinaryCases.detail.hearingDate' | translate"
                    [(ngModel)]="hearingDateInput"
                    [ngModelOptions]="{ standalone: true }"
                    [placeholder]="'disciplinaryCases.detail.datePlaceholder' | translate"
                  />
                  <gl-input [multiline]="true"
                    [label]="'disciplinaryCases.detail.hearingNotes' | translate"
                    [(ngModel)]="hearingNotesInput"
                    [ngModelOptions]="{ standalone: true }"
                    [placeholder]="'disciplinaryCases.detail.optionalPlaceholder' | translate"
                  />
                </div>
              </section>
            }

            @if (c.status === 'HearingScheduled') {
              <section class="contract-form__card">
                <div class="contract-form__section-title">{{ 'disciplinaryCases.detail.recordDecision' | translate }}</div>
                <div class="contract-form__row">
                  <gl-input [multiline]="true"
                    [label]="'disciplinaryCases.detail.decisionSummary' | translate"
                    [(ngModel)]="decisionSummaryInput"
                    [ngModelOptions]="{ standalone: true }"
                  />
                  <gl-input
                    type="date"
                    [label]="'disciplinaryCases.detail.decisionDate' | translate"
                    [(ngModel)]="decisionDateInput"
                    [ngModelOptions]="{ standalone: true }"
                    [placeholder]="'disciplinaryCases.detail.datePlaceholder' | translate"
                  />
                </div>
              </section>
            }

            @if (c.status === 'DecisionMade') {
              <section class="contract-form__card">
                <div class="contract-form__section-title">{{ 'disciplinaryCases.detail.closeCase' | translate }}</div>
                <gl-input [multiline]="true"
                  [label]="'disciplinaryCases.detail.closureNotes' | translate"
                  [(ngModel)]="closureNotesInput"
                  [ngModelOptions]="{ standalone: true }"
                  [placeholder]="'disciplinaryCases.detail.optionalPlaceholder' | translate"
                />
              </section>
            }

            <section class="contract-form__card">
              <div class="contract-form__section-title">{{ 'disciplinaryCases.detail.details' | translate }}</div>
              <p>
                {{ 'disciplinaryCases.detail.reportedBy' | translate }}: {{ c.reportedBy }} &middot;
                {{ 'disciplinaryCases.detail.incidentDate' | translate }}: {{ c.incidentDate }}
              </p>
              <p>{{ c.description }}</p>
              @if (c.investigatorName) {
                <p>{{ 'disciplinaryCases.detail.investigator' | translate }}: {{ c.investigatorName }}</p>
              }
              @if (c.hearingDate) {
                <p>{{ 'disciplinaryCases.detail.hearing' | translate }}: {{ c.hearingDate }}@if (c.hearingNotes) { — {{ c.hearingNotes }} }</p>
              }
              @if (c.decisionSummary) {
                <p>{{ 'disciplinaryCases.detail.decision' | translate }} ({{ c.decisionDate }}): {{ c.decisionSummary }}</p>
              }
              @if (c.closureNotes) {
                <p>{{ 'disciplinaryCases.detail.closureNotes' | translate }}: {{ c.closureNotes }}</p>
              }
            </section>
          }

          @if (activeTab() === 'actions') {
            @if (c.status === 'DecisionMade') {
              <section class="contract-form__card">
                <div class="contract-form__section-title">{{ 'disciplinaryCases.detail.addAction' | translate }}</div>
                <div class="contract-form__row">
                  <gl-select
                    [label]="'disciplinaryCases.detail.actionType' | translate"
                    [(ngModel)]="newActionTypeInput"
                    [ngModelOptions]="{ standalone: true }"
                    [options]="actionTypes()"
                    optionLabel="label"
                    optionValue="value"
                  />
                  <gl-input [multiline]="true"
                    [label]="'disciplinaryCases.detail.description' | translate"
                    [(ngModel)]="newActionDescriptionInput"
                    [ngModelOptions]="{ standalone: true }"
                    [required]="true"
                  />
                </div>
                @if (newActionTypeInput === 3) {
                  <div class="contract-form__row">
                    <gl-input
                      type="date"
                      [label]="'disciplinaryCases.detail.suspensionStart' | translate"
                      [(ngModel)]="newActionSuspensionStartInput"
                      [ngModelOptions]="{ standalone: true }"
                      [placeholder]="'disciplinaryCases.detail.datePlaceholder' | translate"
                    />
                    <gl-input
                      type="date"
                      [label]="'disciplinaryCases.detail.suspensionEnd' | translate"
                      [(ngModel)]="newActionSuspensionEndInput"
                      [ngModelOptions]="{ standalone: true }"
                      [placeholder]="'disciplinaryCases.detail.datePlaceholder' | translate"
                    />
                  </div>
                }
                <div class="master-data-page__form-actions">
                  <gl-button [loading]="addingAction()" [disabled]="!newActionDescriptionInput" (pressed)="addAction(c)">
                    {{ 'disciplinaryCases.detail.addAction' | translate }}
                  </gl-button>
                </div>
              </section>
            }

            <section class="contract-form__card">
              <gl-data-table
                [items]="actions()"
                [columns]="actionColumns()"
                [lazy]="false"
                [rowKey]="'id'"
                [title]="'common.actions' | translate"
              >
                <ng-template glCell="description" let-a>
                  {{ a.description }}
                  @if (a.suspensionStartDate) { <br />({{ a.suspensionStartDate }} – {{ a.suspensionEndDate }}) }
                  @if (a.hrRejectionReason) { <br />{{ 'disciplinaryCases.detail.rejected' | translate }}: {{ a.hrRejectionReason }} }
                  @if (a.appealReason) { <br />{{ 'disciplinaryCases.detail.appeal' | translate }}: {{ a.appealReason }} }
                  @if (a.appealOutcome) {
                    <br />{{ 'disciplinaryCases.detail.appealOutcome' | translate }}: {{ appealOutcomeKey(a.appealOutcome) | translate }}
                    @if (a.appealNotes) { — {{ a.appealNotes }} }
                  }
                </ng-template>
                <ng-template glCell="actions" let-a>
                  @if (activeActionRowId() === a.id && activeActionRowKind() === 'approve') {
                        <div class="contract-form__row">
                          <!--
                            No approver field (HIS-179). This used to be a free-text box whose contents the
                            server stored as the HR approver, so whoever clicked could name somebody else.
                            The confirm step stays: a disciplinary sign-off should not be one stray click.
                          -->
                          <span>{{ 'disciplinaryCases.detail.approveAsSignedIn' | translate }}</span>
                          <gl-button [loading]="rowActionLoading()" (pressed)="approveAction(a)">
                            {{ 'disciplinaryCases.detail.confirm' | translate }}
                          </gl-button>
                          <gl-button variant="secondary" (pressed)="cancelRowAction()">{{ 'common.cancel' | translate }}</gl-button>
                        </div>
                      } @else if (activeActionRowId() === a.id && activeActionRowKind() === 'reject') {
                        <div class="contract-form__row">
                          <gl-input [multiline]="true" [label]="'disciplinaryCases.detail.reason' | translate" [(ngModel)]="rejectReasonInput" [ngModelOptions]="{ standalone: true }" />
                          <gl-button variant="danger" [loading]="rowActionLoading()" [disabled]="!rejectReasonInput" (pressed)="rejectAction(a)">
                            {{ 'disciplinaryCases.detail.confirm' | translate }}
                          </gl-button>
                          <gl-button variant="secondary" (pressed)="cancelRowAction()">{{ 'common.cancel' | translate }}</gl-button>
                        </div>
                      } @else if (activeActionRowId() === a.id && activeActionRowKind() === 'appeal') {
                        <div class="contract-form__row">
                          <gl-input [multiline]="true"
                            [label]="'disciplinaryCases.detail.appealReason' | translate"
                            [(ngModel)]="appealReasonInput"
                            [ngModelOptions]="{ standalone: true }"
                          />
                          <gl-button [loading]="rowActionLoading()" [disabled]="!appealReasonInput" (pressed)="appealAction(a)">
                            {{ 'disciplinaryCases.detail.confirm' | translate }}
                          </gl-button>
                          <gl-button variant="secondary" (pressed)="cancelRowAction()">{{ 'common.cancel' | translate }}</gl-button>
                        </div>
                      } @else if (activeActionRowId() === a.id && activeActionRowKind() === 'resolveAppeal') {
                        <div class="contract-form__row">
                          <gl-select
                            [label]="'disciplinaryCases.detail.outcome' | translate"
                            [(ngModel)]="appealOutcomeInput"
                            [ngModelOptions]="{ standalone: true }"
                            [options]="appealOutcomes()"
                            optionLabel="label"
                            optionValue="value"
                          />
                          <gl-input [multiline]="true"
                            [label]="'disciplinaryCases.detail.notes' | translate"
                            [(ngModel)]="appealNotesInput"
                            [ngModelOptions]="{ standalone: true }"
                            [placeholder]="'disciplinaryCases.detail.optionalPlaceholder' | translate"
                          />
                          <gl-button [loading]="rowActionLoading()" (pressed)="resolveAppeal(a)">{{ 'disciplinaryCases.detail.confirm' | translate }}</gl-button>
                          <gl-button variant="secondary" (pressed)="cancelRowAction()">{{ 'common.cancel' | translate }}</gl-button>
                        </div>
                      } @else {
                        @if (a.status === 'Proposed') {
                          <gl-button variant="ghost" (pressed)="startRowAction(a, 'approve')">{{ 'disciplinaryCases.detail.approve' | translate }}</gl-button>
                          <gl-button variant="ghost" (pressed)="startRowAction(a, 'reject')">{{ 'disciplinaryCases.detail.reject' | translate }}</gl-button>
                        }
                        @if (a.status === 'HrApproved') {
                          <gl-button variant="ghost" [loading]="issuingActionId() === a.id" (pressed)="issueAction(a)">
                            {{ 'disciplinaryCases.detail.issue' | translate }}
                          </gl-button>
                        }
                        @if (a.status === 'Issued') {
                          <gl-button variant="ghost" (pressed)="startRowAction(a, 'appeal')">{{ 'disciplinaryCases.detail.appeal' | translate }}</gl-button>
                        }
                        @if (a.status === 'Appealed') {
                          <gl-button variant="ghost" (pressed)="startRowAction(a, 'resolveAppeal')">
                            {{ 'disciplinaryCases.detail.resolveAppeal' | translate }}
                          </gl-button>
                        }
                      }
                </ng-template>
              </gl-data-table>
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
export class DisciplinaryCaseDetailPage {
  private readonly caseService = inject(DisciplinaryCaseService);
  private readonly employeeService = inject(EmployeeService);
  private readonly toastService = inject(ToastService);
  private readonly route = inject(ActivatedRoute);
  protected readonly translate = inject(TranslateService);

  protected readonly actionTypes = computed(() => {
    this.translate.currentLang();
    return DISCIPLINARY_ACTION_TYPES.map((t) => ({ value: t.value, label: this.translate.instant(`disciplinaryCases.actionTypes.${t.translationKey}`) }));
  });
  protected readonly appealOutcomes = computed(() => {
    this.translate.currentLang();
    return DISCIPLINARY_APPEAL_OUTCOMES.map((o) => ({
      value: o.value,
      label: this.translate.instant(`disciplinaryCases.appealOutcomes.${o.translationKey}`),
    }));
  });
  protected readonly activeTab = signal<'overview' | 'actions'>('overview');
  protected readonly actionColumns = computed<DataTableColumn<DisciplinaryAction>[]>(() => {
    this.translate.currentLang();
    return [
      { key: 'type', header: this.translate.instant('common.type'), alwaysVisible: true, cell: (row) => this.translate.instant(this.actionTypeKey(row.actionType)) },
      { key: 'description', header: this.translate.instant('disciplinaryCases.detail.description'), exportable: false },
      { key: 'status', header: this.translate.instant('common.status'), cell: (row) => this.translate.instant(this.actionStatusKey(row.status)), tone: (row) => statusBadgeTone(row.status) },
      { key: 'actions', header: this.translate.instant('common.actions'), exportable: false },
    ];
  });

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

  protected statusKey(status: string): string {
    const match = DISCIPLINARY_CASE_STATUSES.find((s) => s.name === status);
    return match ? `disciplinaryCases.statuses.${match.translationKey}` : status;
  }

  protected actionTypeKey(actionType: string): string {
    const match = DISCIPLINARY_ACTION_TYPES.find((t) => t.name === actionType);
    return match ? `disciplinaryCases.actionTypes.${match.translationKey}` : actionType;
  }

  protected actionStatusKey(status: string): string {
    const match = DISCIPLINARY_ACTION_STATUSES.find((s) => s.name === status);
    return match ? `disciplinaryCases.actionStatuses.${match.translationKey}` : status;
  }

  protected appealOutcomeKey(outcome: string): string {
    const match = DISCIPLINARY_APPEAL_OUTCOMES.find((o) => o.name === outcome);
    return match ? `disciplinaryCases.appealOutcomes.${match.translationKey}` : outcome;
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
        this.toastService.error(this.translate.instant('disciplinaryCases.toast.invalidAction'));
        this.actionLoading.set(false);
      },
    });
  }

  protected startInvestigation(c: DisciplinaryCase): void {
    if (!this.investigatorIdInput) {
      return;
    }

    this.runLifecycleAction(
      this.caseService.startInvestigation(c.id, this.investigatorIdInput),
      this.translate.instant('disciplinaryCases.toast.investigationStarted'),
    );
  }

  protected scheduleHearing(c: DisciplinaryCase): void {
    if (!this.hearingDateInput) {
      return;
    }

    this.runLifecycleAction(
      this.caseService.scheduleHearing(c.id, this.hearingDateInput, this.hearingNotesInput || null),
      this.translate.instant('disciplinaryCases.toast.hearingScheduled'),
    );
  }

  protected recordDecision(c: DisciplinaryCase): void {
    if (!this.decisionSummaryInput || !this.decisionDateInput) {
      return;
    }

    this.runLifecycleAction(
      this.caseService.recordDecision(c.id, this.decisionSummaryInput, this.decisionDateInput),
      this.translate.instant('disciplinaryCases.toast.decisionRecorded'),
    );
  }

  protected close(c: DisciplinaryCase): void {
    this.runLifecycleAction(this.caseService.close(c.id, this.closureNotesInput || null), this.translate.instant('disciplinaryCases.toast.caseClosed'));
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
          this.toastService.success(this.translate.instant('disciplinaryCases.toast.actionAdded'));
          this.addingAction.set(false);
          this.newActionDescriptionInput = '';
          this.newActionSuspensionStartInput = '';
          this.newActionSuspensionEndInput = '';
          this.load();
        },
        error: () => {
          this.toastService.error(this.translate.instant('disciplinaryCases.toast.addActionFailed'));
          this.addingAction.set(false);
        },
      });
  }

  protected startRowAction(action: DisciplinaryAction, kind: ActionRowKind): void {
    this.activeActionRowId.set(action.id);
    this.activeActionRowKind.set(kind);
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
    this.rowActionLoading.set(true);

    this.caseService.approveAction(action.id).subscribe({
      next: () => {
        this.toastService.success(this.translate.instant('disciplinaryCases.toast.actionApproved'));
        this.rowActionLoading.set(false);
        this.cancelRowAction();
        this.load();
      },
      error: () => {
        this.toastService.error(this.translate.instant('disciplinaryCases.toast.approveActionFailed'));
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
        this.toastService.success(this.translate.instant('disciplinaryCases.toast.actionRejected'));
        this.rowActionLoading.set(false);
        this.cancelRowAction();
        this.load();
      },
      error: () => {
        this.toastService.error(this.translate.instant('disciplinaryCases.toast.rejectActionFailed'));
        this.rowActionLoading.set(false);
      },
    });
  }

  protected issueAction(action: DisciplinaryAction): void {
    this.issuingActionId.set(action.id);

    this.caseService.issueAction(action.id).subscribe({
      next: () => {
        this.toastService.success(this.translate.instant('disciplinaryCases.toast.actionIssued'));
        this.issuingActionId.set(null);
        this.load();
      },
      error: () => {
        this.toastService.error(this.translate.instant('disciplinaryCases.toast.issueActionFailed'));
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
        this.toastService.success(this.translate.instant('disciplinaryCases.toast.appealFiled'));
        this.rowActionLoading.set(false);
        this.cancelRowAction();
        this.load();
      },
      error: () => {
        this.toastService.error(this.translate.instant('disciplinaryCases.toast.fileAppealFailed'));
        this.rowActionLoading.set(false);
      },
    });
  }

  protected resolveAppeal(action: DisciplinaryAction): void {
    this.rowActionLoading.set(true);

    this.caseService.resolveAppeal(action.id, this.appealOutcomeInput, this.appealNotesInput || null).subscribe({
      next: () => {
        this.toastService.success(this.translate.instant('disciplinaryCases.toast.appealResolved'));
        this.rowActionLoading.set(false);
        this.cancelRowAction();
        this.load();
      },
      error: () => {
        this.toastService.error(this.translate.instant('disciplinaryCases.toast.resolveAppealFailed'));
        this.rowActionLoading.set(false);
      },
    });
  }
}
