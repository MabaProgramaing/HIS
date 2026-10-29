import { ChangeDetectionStrategy, Component, computed, inject, signal } from '@angular/core';
import { ActivatedRoute, Router } from '@angular/router';
import { FormsModule } from '@angular/forms';
import { AppShellLayoutComponent, ButtonComponent, InputComponent, statusBadgeTone, ToastService } from '@greenland/his-shared';
import type { FieldDefinition, FieldOption, FormDefinition } from '@greenland/forms';
import { DynamicFormComponent, FieldRegistryService, buildFormGroup, registerDefaultFields, trackFormInstanceState } from '@greenland/forms';
import { TranslatePipe, TranslateService } from '@ngx-translate/core';
import { HrNavComponent } from '../shared/hr-nav.component';
import { Employee } from '../employees/employee.models';
import { EmployeeService } from '../employees/employee.service';
import { EssService } from '../ess/ess.service';
import { Position } from '../positions/position.models';
import { PositionService } from '../positions/position.service';
import {
  APPROVAL_DECISION_TRANSLATION_KEYS,
  RECRUITMENT_CHANNELS,
  REQUISITION_APPROVAL_STAGE_TRANSLATION_KEYS,
  REQUISITION_PRIORITIES,
  REQUISITION_STATUS_TRANSLATION_KEYS,
  REQUISITION_TYPES,
  Requisition,
  RequisitionApproval,
} from './requisition.models';
import { RequisitionService } from './requisition.service';

@Component({
  selector: 'his-hr-requisition-form-page',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [AppShellLayoutComponent, ButtonComponent, InputComponent, DynamicFormComponent, FormsModule, HrNavComponent, TranslatePipe],
  template: `
    <gl-app-shell-layout [showThemeToggle]="true">
      <div gl-sidebar-nav>
        <his-hr-nav />
      </div>

      <div class="contract-form">
        <h1>{{ translate.instant(isEditMode() ? 'requisitions.form.editTitle' : 'requisitions.form.newTitle', { number: requisitionNumber() }) }}</h1>

        @if (isEditMode() && status()) {
          <div class="contract-form__status-bar">
            <span>
              {{ 'requisitions.form.statusLabel' | translate }} <span class="contract-form__badge" [class]="'contract-form__badge--' + badgeTone(status())">{{ statusLabel(status()) }}</span>
              @if (currentApprovalStage()) {
                &middot; {{ 'requisitions.form.awaitingLabel' | translate }} {{ approvalStageLabel(currentApprovalStage()) }}
              }
            </span>
            <div class="contract-form__status-actions">
              @if (status() === 'Draft') {
                <gl-button [loading]="actionLoading()" (pressed)="submit()">{{ 'requisitions.form.submitForApproval' | translate }}</gl-button>
                <gl-button variant="danger" [loading]="actionLoading()" (pressed)="cancelRequisition()">
                  {{ 'requisitions.form.cancelRequisitionButton' | translate }}
                </gl-button>
              }
              @if (status() === 'Approved') {
                <gl-button [loading]="actionLoading()" (pressed)="publish()">{{ 'requisitions.form.publish' | translate }}</gl-button>
              }
              @if (status() === 'Published') {
                <gl-button variant="secondary" [loading]="actionLoading()" (pressed)="hold()">{{ 'requisitions.form.putOnHold' | translate }}</gl-button>
              }
              @if (status() === 'OnHold') {
                <gl-button [loading]="actionLoading()" (pressed)="resume()">{{ 'requisitions.form.resume' | translate }}</gl-button>
              }
              @if (status() === 'Published' || status() === 'OnHold' || status() === 'Closed') {
                <gl-button variant="secondary" (pressed)="viewComparison()">{{ 'requisitions.form.compareCandidates' | translate }}</gl-button>
              }
            </div>
          </div>
        }

        @if (isEditMode() && status() === 'PendingApproval') {
          <div class="contract-form__card contract-form__actions-card">
            <div class="contract-form__section-title">
              {{ translate.instant('requisitions.form.approvalDecisionTitle', { stage: approvalStageLabel(currentApprovalStage()) }) }}
            </div>
            <p>{{ 'requisitions.form.approver' | translate }} <strong>{{ myEmployeeName() ?? '—' }}</strong></p>
            @if (!myEmployeeId()) {
              <p>{{ 'requisitions.form.approverNotLinked' | translate }}</p>
            }
            <div class="contract-form__row">
              <gl-input [multiline]="true" [label]="'requisitions.form.comments' | translate" [(ngModel)]="approvalCommentsInput" [ngModelOptions]="{ standalone: true }" />
            </div>
            <div class="contract-form__status-actions">
              <gl-button [disabled]="!myEmployeeId()" [loading]="actionLoading()" (pressed)="approve()">
                {{ 'requisitions.form.approveStage' | translate }}
              </gl-button>
              <gl-button variant="danger" [disabled]="!myEmployeeId()" [loading]="actionLoading()" (pressed)="reject()">
                {{ 'requisitions.form.reject' | translate }}
              </gl-button>
            </div>
          </div>
        }

        @if (isEditMode() && approvals().length > 0) {
          <section class="contract-form__card">
            <div class="contract-form__section-title">{{ 'requisitions.form.approvalHistoryTitle' | translate }}</div>
            <div class="requisition-form__approvals">
              @for (approval of approvals(); track approval.id) {
                <div class="requisition-form__approval">
                  <span>
                    <strong>{{ approvalStageLabel(approval.stage) }}</strong> &mdash;
                    {{
                      translate.instant('requisitions.form.approvalEntry', {
                        decision: approvalDecisionLabel(approval.decision),
                        approver: approval.approverName,
                      })
                    }}
                  </span>
                  <span>{{ approval.decidedAt.substring(0, 10) }}</span>
                </div>
              }
            </div>
          </section>
        }

        @if (!isEditMode() || status() === 'Draft') {
          <form (ngSubmit)="save()" class="contract-form__card">
            <div class="contract-form__section-title">{{ 'requisitions.form.sectionPosition' | translate }}</div>
            <pf-dynamic-form [definition]="positionDefinition()" [form]="form" />
            @if (replacementRequired()) {
              <pf-dynamic-form [definition]="replacementDefinition()" [form]="form" />
            }

            <div class="contract-form__section-title">{{ 'requisitions.form.sectionJustification' | translate }}</div>
            <pf-dynamic-form [definition]="justificationDefinition()" [form]="form" />

            <div class="contract-form__section-title">{{ 'requisitions.form.sectionPlanning' | translate }}</div>
            <pf-dynamic-form [definition]="planningDefinition()" [form]="form" />

            <div class="contract-form__section-title">{{ 'requisitions.form.sectionBudget' | translate }}</div>
            <pf-dynamic-form [definition]="budgetDefinition()" [form]="form" />

            <div class="contract-form__actions">
              <gl-button variant="secondary" (pressed)="cancel()">{{ 'common.cancel' | translate }}</gl-button>
              <gl-button [loading]="saving()" [disabled]="!formState.valid()" (pressed)="save()">{{ 'common.save' | translate }}</gl-button>
            </div>
          </form>
        }
      </div>
    </gl-app-shell-layout>
  `,
  styleUrl: './requisition-form.page.scss',
})
export class RequisitionFormPage {
  private readonly requisitionService = inject(RequisitionService);
  private readonly employeeService = inject(EmployeeService);
  private readonly essService = inject(EssService);
  private readonly positionService = inject(PositionService);
  private readonly toastService = inject(ToastService);
  private readonly router = inject(Router);
  private readonly route = inject(ActivatedRoute);
  protected readonly translate = inject(TranslateService);

  protected readonly badgeTone = statusBadgeTone;

  protected readonly requisitionTypeOptions = computed(() => {
    this.translate.currentLang();
    return REQUISITION_TYPES.map((t) => ({ value: t.value, label: this.translate.instant(`requisitions.types.${t.translationKey}`) }));
  });
  protected readonly priorityOptions = computed(() => {
    this.translate.currentLang();
    return REQUISITION_PRIORITIES.map((p) => ({ value: p.value, label: this.translate.instant(`requisitions.priorities.${p.translationKey}`) }));
  });
  protected readonly channelOptions = computed(() => {
    this.translate.currentLang();
    return RECRUITMENT_CHANNELS.map((c) => ({ value: c.value, label: this.translate.instant(`requisitions.channels.${c.translationKey}`) }));
  });
  protected readonly employees = signal<Employee[]>([]);
  protected readonly employeeOptions = computed<readonly FieldOption[]>(() => this.employees().map((e) => ({ id: e.id, label: e.fullName })));
  protected readonly positions = signal<Position[]>([]);
  protected readonly positionOptions = computed<readonly FieldOption[]>(() => this.positions().map((p) => ({ id: p.id, label: `${p.code} (${p.jobName})` })));
  protected readonly requisitionTypeFieldOptions = computed<readonly FieldOption[]>(() => this.requisitionTypeOptions().map((t) => ({ id: String(t.value), label: t.label })));
  protected readonly priorityFieldOptions = computed<readonly FieldOption[]>(() => this.priorityOptions().map((p) => ({ id: String(p.value), label: p.label })));
  protected readonly channelFieldOptions = computed<readonly FieldOption[]>(() => this.channelOptions().map((c) => ({ id: String(c.value), label: c.label })));
  protected readonly approvals = signal<RequisitionApproval[]>([]);
  protected readonly saving = signal(false);
  protected readonly actionLoading = signal(false);
  protected readonly isEditMode = signal(false);
  protected readonly status = signal<string | null>(null);
  protected readonly currentApprovalStage = signal<string | null>(null);
  protected readonly requisitionNumber = signal('');

  protected readonly myEmployeeId = signal<string | null>(null);
  protected readonly myEmployeeName = signal<string | null>(null);
  protected approvalCommentsInput = '';

  private requisitionId: string | null = null;

  private static readonly POSITION_FIELDS: readonly FieldDefinition[] = [
    { key: 'positionId', fieldType: 'select', required: true },
    { key: 'requisitionNumber', fieldType: 'text', required: true },
    { key: 'requisitionType', fieldType: 'select', required: true },
  ];
  private static readonly REPLACEMENT_FIELD: FieldDefinition = { key: 'replacementEmployeeId', fieldType: 'select', required: true };
  private static readonly JUSTIFICATION_FIELDS: readonly FieldDefinition[] = [
    { key: 'justification', fieldType: 'textarea', required: true },
    { key: 'hiringManagerId', fieldType: 'select', required: true },
    { key: 'recruiterId', fieldType: 'select' },
  ];
  private static readonly PLANNING_FIELDS: readonly FieldDefinition[] = [
    { key: 'vacancyCount', fieldType: 'number', required: true },
    { key: 'priority', fieldType: 'select', required: true },
    { key: 'recruitmentChannel', fieldType: 'select', required: true },
    { key: 'requiredHireDate', fieldType: 'date' },
  ];
  private static readonly BUDGET_FIELDS: readonly FieldDefinition[] = [
    { key: 'budget', fieldType: 'number' },
    { key: 'expectedSalaryMin', fieldType: 'number' },
    { key: 'expectedSalaryMax', fieldType: 'number' },
  ];

  protected readonly form = buildFormGroup(
    {
      id: 'requisition-form',
      fields: [
        ...RequisitionFormPage.POSITION_FIELDS,
        RequisitionFormPage.REPLACEMENT_FIELD,
        ...RequisitionFormPage.JUSTIFICATION_FIELDS,
        ...RequisitionFormPage.PLANNING_FIELDS,
        ...RequisitionFormPage.BUDGET_FIELDS,
      ],
    },
    { requisitionType: '1', vacancyCount: 1, priority: '2', recruitmentChannel: '2' },
  );
  protected readonly formState = trackFormInstanceState(this.form);

  /** Mirrors the requisitionType control since FormControl.value isn't itself a signal. */
  protected readonly requisitionType = signal<string | null>('1');
  protected readonly replacementRequired = computed(() => this.requisitionType() === '2');

  protected readonly positionDefinition = computed<FormDefinition>(() => {
    this.translate.currentLang();
    return {
      id: 'requisition-position',
      fields: [
        { ...RequisitionFormPage.POSITION_FIELDS[0], label: this.translate.instant('requisitions.form.vacantPosition'), props: { options: this.positionOptions(), filter: true, placeholder: this.translate.instant('requisitions.form.selectPosition') } },
        { ...RequisitionFormPage.POSITION_FIELDS[1], label: this.translate.instant('requisitions.form.requisitionNumber') },
        { ...RequisitionFormPage.POSITION_FIELDS[2], label: this.translate.instant('common.type'), props: { options: this.requisitionTypeFieldOptions() } },
      ],
    };
  });

  protected readonly replacementDefinition = computed<FormDefinition>(() => {
    this.translate.currentLang();
    return {
      id: 'requisition-replacement',
      fields: [{ ...RequisitionFormPage.REPLACEMENT_FIELD, label: this.translate.instant('requisitions.form.replacementEmployee'), props: { options: this.employeeOptions(), filter: true, placeholder: this.translate.instant('requisitions.form.selectEmployee') } }],
    };
  });

  protected readonly justificationDefinition = computed<FormDefinition>(() => {
    this.translate.currentLang();
    return {
      id: 'requisition-justification',
      fields: [
        { ...RequisitionFormPage.JUSTIFICATION_FIELDS[0], label: this.translate.instant('requisitions.form.justification') },
        { ...RequisitionFormPage.JUSTIFICATION_FIELDS[1], label: this.translate.instant('requisitions.form.hiringManager'), props: { options: this.employeeOptions(), filter: true, placeholder: this.translate.instant('requisitions.form.selectHiringManager') } },
        { ...RequisitionFormPage.JUSTIFICATION_FIELDS[2], label: this.translate.instant('requisitions.form.recruiter'), props: { options: this.employeeOptions(), filter: true, showClear: true, placeholder: this.translate.instant('requisitions.form.unassignedPlaceholder') } },
      ],
    };
  });

  protected readonly planningDefinition = computed<FormDefinition>(() => {
    this.translate.currentLang();
    return {
      id: 'requisition-planning',
      fields: [
        { ...RequisitionFormPage.PLANNING_FIELDS[0], label: this.translate.instant('requisitions.form.vacancyCount') },
        { ...RequisitionFormPage.PLANNING_FIELDS[1], label: this.translate.instant('requisitions.form.priority'), props: { options: this.priorityFieldOptions() } },
        { ...RequisitionFormPage.PLANNING_FIELDS[2], label: this.translate.instant('requisitions.form.recruitmentChannel'), props: { options: this.channelFieldOptions() } },
        { ...RequisitionFormPage.PLANNING_FIELDS[3], label: this.translate.instant('requisitions.form.requiredHireDate'), props: { placeholder: this.translate.instant('requisitions.form.hireDatePlaceholder') } },
      ],
    };
  });

  protected readonly budgetDefinition = computed<FormDefinition>(() => {
    this.translate.currentLang();
    return {
      id: 'requisition-budget',
      fields: [
        { ...RequisitionFormPage.BUDGET_FIELDS[0], label: this.translate.instant('requisitions.form.budget') },
        { ...RequisitionFormPage.BUDGET_FIELDS[1], label: this.translate.instant('requisitions.form.expectedSalaryMin') },
        { ...RequisitionFormPage.BUDGET_FIELDS[2], label: this.translate.instant('requisitions.form.expectedSalaryMax') },
      ],
    };
  });

  constructor() {
    registerDefaultFields(inject(FieldRegistryService));
    this.form.controls['requisitionType'].valueChanges.subscribe((value) => {
      this.requisitionType.set(value as string);
      this.syncReplacementRequirement(value as string);
    });
    this.syncReplacementRequirement(this.form.controls['requisitionType'].value as string);
    this.employeeService.list(null, null, null, false, 1, 200).subscribe((page) => this.employees.set([...page.items]));

    this.essService.getProfile().subscribe({
      next: (me) => {
        this.myEmployeeId.set(me.id);
        this.myEmployeeName.set(me.fullName);
      },
      error: () => {
        this.myEmployeeId.set(null);
        this.myEmployeeName.set(null);
      },
    });

    const id = this.route.snapshot.paramMap.get('id');

    if (id) {
      this.requisitionId = id;
      this.isEditMode.set(true);
      this.form.controls['positionId'].disable();
      this.form.controls['requisitionNumber'].disable();
      this.load();
    } else {
      this.positionService.list(null, null, 'Vacant', null, false, 1, 200).subscribe((page) => this.positions.set([...page.items]));
    }
  }

  /** Keeps replacementEmployeeId's required validator from sticking once it's hidden: a disabled control is excluded from the parent FormGroup's validity regardless of rendering. */
  private syncReplacementRequirement(requisitionType: string): void {
    const control = this.form.controls['replacementEmployeeId'];

    if (requisitionType === '2') {
      control.enable();
    } else {
      control.disable();
      control.setValue(null);
    }
  }

  protected statusLabel(name: string | null): string {
    if (!name) {
      return '';
    }

    const key = REQUISITION_STATUS_TRANSLATION_KEYS[name];
    return key ? this.translate.instant(`requisitions.statuses.${key}`) : name;
  }

  protected approvalStageLabel(name: string | null): string {
    if (!name) {
      return '';
    }

    const key = REQUISITION_APPROVAL_STAGE_TRANSLATION_KEYS[name];
    return key ? this.translate.instant(`requisitions.approvalStages.${key}`) : name;
  }

  protected approvalDecisionLabel(name: string): string {
    const key = APPROVAL_DECISION_TRANSLATION_KEYS[name];
    return key ? this.translate.instant(`requisitions.decisions.${key}`) : name;
  }

  private load(): void {
    if (!this.requisitionId) {
      return;
    }

    this.requisitionService.getById(this.requisitionId).subscribe((req) => this.applyRequisition(req));
    this.requisitionService.approvals(this.requisitionId).subscribe((approvals) => this.approvals.set([...approvals]));
  }

  private applyRequisition(req: Requisition): void {
    this.status.set(req.status);
    this.currentApprovalStage.set(req.currentApprovalStage);
    this.requisitionNumber.set(req.requisitionNumber);

    this.positions.set([{ id: req.positionId, code: req.positionCode, jobName: req.jobName } as Position]);

    this.form.patchValue({
      positionId: req.positionId,
      requisitionNumber: req.requisitionNumber,
      requisitionType: String(REQUISITION_TYPES.find((t) => t.name === req.requisitionType)?.value ?? 1),
      replacementEmployeeId: req.replacementEmployeeId,
      justification: req.justification,
      hiringManagerId: req.hiringManagerId,
      recruiterId: req.recruiterId,
      vacancyCount: req.vacancyCount,
      priority: String(REQUISITION_PRIORITIES.find((p) => p.name === req.priority)?.value ?? 2),
      recruitmentChannel: String(RECRUITMENT_CHANNELS.find((c) => c.name === req.recruitmentChannel)?.value ?? 2),
      requiredHireDate: req.requiredHireDate,
      budget: req.budget,
      expectedSalaryMin: req.expectedSalaryMin,
      expectedSalaryMax: req.expectedSalaryMax,
    });
  }

  protected cancel(): void {
    this.router.navigate(['/requisitions']);
  }

  protected viewComparison(): void {
    this.router.navigate(['/applications/comparison'], { queryParams: { requisitionId: this.requisitionId } });
  }

  protected save(): void {
    if (this.form.invalid) {
      return;
    }

    const value = this.form.getRawValue();

    if (this.isEditMode() && this.requisitionId) {
      this.saving.set(true);

      this.requisitionService
        .update({
          id: this.requisitionId,
          requisitionType: Number(value.requisitionType),
          replacementEmployeeId: value.replacementEmployeeId,
          vacancyCount: value.vacancyCount,
          justification: value.justification,
          budget: value.budget,
          expectedSalaryMin: value.expectedSalaryMin,
          expectedSalaryMax: value.expectedSalaryMax,
          hiringManagerId: value.hiringManagerId as string,
          recruiterId: value.recruiterId,
          priority: Number(value.priority),
          requiredHireDate: value.requiredHireDate,
          recruitmentChannel: Number(value.recruitmentChannel),
        })
        .subscribe({
          next: () => {
            this.toastService.success(this.translate.instant('requisitions.toast.updated'));
            this.load();
            this.saving.set(false);
          },
          error: () => {
            this.toastService.error(this.translate.instant('requisitions.toast.saveFailed'));
            this.saving.set(false);
          },
        });
      return;
    }

    if (value.positionId === null || value.hiringManagerId === null) {
      return;
    }

    this.saving.set(true);

    this.requisitionService
      .create(
        {
          requisitionNumber: value.requisitionNumber,
          positionId: value.positionId,
          requisitionType: Number(value.requisitionType),
          replacementEmployeeId: value.replacementEmployeeId,
          vacancyCount: value.vacancyCount,
          justification: value.justification,
          budget: value.budget,
          expectedSalaryMin: value.expectedSalaryMin,
          expectedSalaryMax: value.expectedSalaryMax,
          hiringManagerId: value.hiringManagerId,
          recruiterId: value.recruiterId,
          priority: Number(value.priority),
          requiredHireDate: value.requiredHireDate,
          recruitmentChannel: Number(value.recruitmentChannel),
        },
        crypto.randomUUID(),
      )
      .subscribe({
        next: (result) => {
          this.toastService.success(this.translate.instant('requisitions.toast.created'));
          this.router.navigate(['/requisitions', result.id]);
        },
        error: () => {
          this.toastService.error(this.translate.instant('requisitions.toast.saveFailed'));
          this.saving.set(false);
        },
      });
  }

  protected submit(): void {
    this.runAction(this.requisitionService.submit(this.requisitionId as string), this.translate.instant('requisitions.toast.submitted'));
  }

  protected approve(): void {
    const approverId = this.myEmployeeId();

    if (!approverId) {
      return;
    }

    this.runAction(
      this.requisitionService.approve(this.requisitionId as string, approverId, this.approvalCommentsInput || null),
      this.translate.instant('requisitions.toast.approvalRecorded'),
    );
  }

  protected reject(): void {
    const approverId = this.myEmployeeId();

    if (!approverId) {
      return;
    }

    this.runAction(
      this.requisitionService.reject(this.requisitionId as string, approverId, this.approvalCommentsInput || null),
      this.translate.instant('requisitions.toast.rejected'),
    );
  }

  protected publish(): void {
    this.runAction(this.requisitionService.publish(this.requisitionId as string), this.translate.instant('requisitions.toast.published'));
  }

  protected hold(): void {
    this.runAction(this.requisitionService.hold(this.requisitionId as string), this.translate.instant('requisitions.toast.onHold'));
  }

  protected resume(): void {
    this.runAction(this.requisitionService.resume(this.requisitionId as string), this.translate.instant('requisitions.toast.resumed'));
  }

  protected cancelRequisition(): void {
    this.runAction(this.requisitionService.cancel(this.requisitionId as string), this.translate.instant('requisitions.toast.cancelled'));
  }

  private runAction(request$: import('rxjs').Observable<void>, successMessage: string): void {
    if (!this.requisitionId) {
      return;
    }

    this.actionLoading.set(true);

    request$.subscribe({
      next: () => {
        this.toastService.success(successMessage);
        this.actionLoading.set(false);
        this.approvalCommentsInput = '';
        this.load();
      },
      error: () => {
        this.toastService.error(this.translate.instant('requisitions.toast.actionInvalid'));
        this.actionLoading.set(false);
      },
    });
  }
}
