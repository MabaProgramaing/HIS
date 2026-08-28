import { ChangeDetectionStrategy, Component, inject, signal } from '@angular/core';
import { ActivatedRoute } from '@angular/router';
import { FormBuilder, ReactiveFormsModule, Validators } from '@angular/forms';
import { AppShellLayoutComponent, ButtonComponent, InputComponent, ToastService } from '@greenland/his-shared';
import { TranslatePipe, TranslateService } from '@ngx-translate/core';
import { Employee } from '../employees/employee.models';
import { EmployeeService } from '../employees/employee.service';
import { HrNavComponent } from '../shared/hr-nav.component';
import { CONDITION_OPERATORS, buildConditionJson } from '../shared/rule-condition.util';
import {
  WORKFLOW_APPROVAL_MODES,
  WORKFLOW_APPROVER_SOURCE_TYPES,
  WORKFLOW_STEP_CONDITION_EFFECTS,
  WorkflowDefinitionDetail,
} from './workflow-definitions.models';
import { WorkflowDefinitionsService } from './workflow-definitions.service';

@Component({
  selector: 'his-hr-workflow-definition-detail-page',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [AppShellLayoutComponent, ButtonComponent, InputComponent, ReactiveFormsModule, HrNavComponent, TranslatePipe],
  template: `
    <gl-app-shell-layout>
      <div gl-sidebar-nav>
        <his-hr-nav />
      </div>

      @if (definition(); as d) {
        <div class="contract-form">
          <h1>{{ d.name }}</h1>

          <div class="contract-form__status-bar">
            <span>
              {{ 'workflowDefinitions.detail.key' | translate }}: <strong>{{ d.key }}</strong> &middot;
              {{ 'workflowDefinitions.detail.entityType' | translate }}: {{ d.entityType }} &middot;
              {{ 'workflowDefinitions.detail.status' | translate }}:
              <strong>{{ (d.isActive ? 'common.active' : 'workflowDefinitions.detail.unpublished') | translate }}</strong>
            </span>
            <div class="contract-form__status-actions">
              @if (!d.isActive) {
                <gl-button [loading]="actionLoading()" [disabled]="d.steps.length === 0" (pressed)="publish(d)">{{
                  'workflowDefinitions.detail.publish' | translate
                }}</gl-button>
              } @else {
                <gl-button variant="danger" [loading]="actionLoading()" (pressed)="deactivate(d)">{{ 'common.deactivate' | translate }}</gl-button>
              }
            </div>
          </div>

          @if (d.description) {
            <section class="contract-form__card">
              <div class="contract-form__section-title">{{ 'workflowDefinitions.detail.description' | translate }}</div>
              <p>{{ d.description }}</p>
            </section>
          }

          <section class="contract-form__card">
            <div class="contract-form__section-title">{{ 'workflowDefinitions.detail.steps' | translate }}</div>

            @if (d.steps.length === 0) {
              <p class="privilege-detail__empty">{{ 'workflowDefinitions.detail.noSteps' | translate }}</p>
            } @else {
              <div class="master-data-page__table-wrap">
                <table class="master-data-page__table">
                  <thead>
                    <tr>
                      <th>{{ 'workflowDefinitions.detail.order' | translate }}</th>
                      <th>{{ 'common.name' | translate }}</th>
                      <th>{{ 'workflowDefinitions.detail.approvalMode' | translate }}</th>
                      <th>{{ 'workflowDefinitions.detail.minApprovals' | translate }}</th>
                      <th>{{ 'workflowDefinitions.detail.approverSource' | translate }}</th>
                      <th>{{ 'workflowDefinitions.detail.slaHours' | translate }}</th>
                      <th>{{ 'workflowDefinitions.detail.conditionEffect' | translate }}</th>
                      @if (!d.isActive) { <th class="master-data-page__actions-col">{{ 'common.actions' | translate }}</th> }
                    </tr>
                  </thead>
                  <tbody>
                    @for (s of d.steps; track s.id) {
                      <tr>
                        <td>{{ s.stepOrder }}</td>
                        <td>{{ s.name }}</td>
                        <td>{{ ('workflowDefinitions.detail.approvalModes.' + approvalModeKey(s.approvalMode)) | translate }}</td>
                        <td>{{ s.minApprovalsRequired }}</td>
                        <td>{{ approverSourceLabel(s) }}</td>
                        <td>{{ s.slaHours ?? '—' }}</td>
                        <td>{{ ('workflowDefinitions.detail.conditionEffects.' + conditionEffectKey(s.conditionEffect)) | translate }}</td>
                        @if (!d.isActive) {
                          <td class="master-data-page__actions-col">
                            <gl-button variant="ghost" [loading]="removingStepId() === s.id" (pressed)="removeStep(d, s.id)">
                              {{ 'workflowDefinitions.detail.remove' | translate }}
                            </gl-button>
                          </td>
                        }
                      </tr>
                    }
                  </tbody>
                </table>
              </div>
            }
          </section>

          @if (!d.isActive) {
            <section class="contract-form__card">
              <div class="contract-form__section-title">{{ 'workflowDefinitions.detail.addStep' | translate }}</div>

              <form [formGroup]="stepForm" (ngSubmit)="addStep(d)" class="master-data-page__form">
                <div class="contract-form__row">
                  <gl-input [label]="'workflowDefinitions.detail.stepOrder' | translate" type="number" formControlName="stepOrder" [required]="true" />
                  <gl-input [label]="'common.name' | translate" formControlName="name" [required]="true" />
                </div>

                <div class="contract-form__row">
                  <label class="contract-form__field">
                    {{ 'workflowDefinitions.detail.approvalMode' | translate }}
                    <select class="contract-form__select" formControlName="approvalMode">
                      @for (m of approvalModes; track m.value) {
                        <option [ngValue]="m.value">{{ ('workflowDefinitions.detail.approvalModes.' + m.translationKey) | translate }}</option>
                      }
                    </select>
                  </label>
                  <gl-input
                    [label]="'workflowDefinitions.detail.minApprovalsRequired' | translate"
                    type="number"
                    formControlName="minApprovalsRequired"
                    [required]="true"
                  />
                </div>

                <label class="contract-form__field">
                  {{ 'workflowDefinitions.detail.approverSource' | translate }}
                  <select class="contract-form__select" formControlName="approverSourceType">
                    @for (s of approverSourceTypes; track s.value) {
                      <option [ngValue]="s.value">{{ ('workflowDefinitions.detail.approverSourceTypes.' + s.translationKey) | translate }}</option>
                    }
                  </select>
                </label>

                @if (stepForm.controls.approverSourceType.value === 1) {
                  <gl-input
                    [label]="'workflowDefinitions.detail.approverRoleCode' | translate"
                    formControlName="approverRoleCode"
                    [required]="true"
                    [placeholder]="'workflowDefinitions.detail.approverRoleCodePlaceholder' | translate"
                  />
                }
                @if (stepForm.controls.approverSourceType.value === 2) {
                  <label class="contract-form__field">
                    {{ 'workflowDefinitions.detail.approverEmployee' | translate }}
                    <select class="contract-form__select" formControlName="approverUserId">
                      <option [ngValue]="null">{{ 'workflowDefinitions.detail.selectEmployee' | translate }}</option>
                      @for (e of employees(); track e.id) {
                        <option [ngValue]="e.id">{{ e.employeeNumber }} — {{ e.fullName }}</option>
                      }
                    </select>
                  </label>
                }
                @if (stepForm.controls.approverSourceType.value === 3) {
                  <gl-input
                    [label]="'workflowDefinitions.detail.managerHierarchyLevel' | translate"
                    type="number"
                    formControlName="managerHierarchyLevel"
                    [required]="true"
                    [placeholder]="'workflowDefinitions.detail.managerHierarchyLevelPlaceholder' | translate"
                  />
                }

                <gl-input
                  [label]="'workflowDefinitions.detail.slaHoursLabel' | translate"
                  type="number"
                  formControlName="slaHours"
                  [placeholder]="'workflowDefinitions.detail.optionalPlaceholder' | translate"
                />

                <label class="contract-form__field">
                  {{ 'workflowDefinitions.detail.conditionEffect' | translate }}
                  <select class="contract-form__select" formControlName="conditionEffect">
                    @for (c of conditionEffects; track c.value) {
                      <option [ngValue]="c.value">{{ ('workflowDefinitions.detail.conditionEffects.' + c.translationKey) | translate }}</option>
                    }
                  </select>
                </label>

                @if (stepForm.controls.conditionEffect.value !== 0) {
                  <div class="contract-form__section-title">{{ 'workflowDefinitions.detail.conditionSectionTitle' | translate }}</div>
                  <div class="contract-form__row">
                    <gl-input
                      [label]="'workflowDefinitions.detail.field' | translate"
                      formControlName="conditionField"
                      [placeholder]="'workflowDefinitions.detail.fieldPlaceholder' | translate"
                    />
                    <label class="contract-form__field">
                      {{ 'workflowDefinitions.detail.operator' | translate }}
                      <select class="contract-form__select" formControlName="conditionOperator">
                        @for (op of conditionOperators; track op) {
                          <option [ngValue]="op">{{ ('workflowDefinitions.detail.operators.' + operatorKey(op)) | translate }}</option>
                        }
                      </select>
                    </label>
                  </div>
                  <gl-input
                    [label]="'workflowDefinitions.detail.value' | translate"
                    formControlName="conditionValue"
                    [placeholder]="'workflowDefinitions.detail.conditionValuePlaceholder' | translate"
                  />
                }

                <div class="master-data-page__form-actions">
                  <gl-button [loading]="addingStep()" [disabled]="stepForm.invalid" (pressed)="addStep(d)">{{
                    'workflowDefinitions.detail.addStep' | translate
                  }}</gl-button>
                </div>
              </form>
            </section>
          } @else {
            <p class="privilege-detail__empty">{{ 'workflowDefinitions.detail.deactivateToEdit' | translate }}</p>
          }
        </div>
      }
    </gl-app-shell-layout>
  `,
  styleUrl: '../privileges/privilege-request-detail.page.scss',
})
export class WorkflowDefinitionDetailPage {
  private readonly definitionsService = inject(WorkflowDefinitionsService);
  private readonly employeeService = inject(EmployeeService);
  private readonly toastService = inject(ToastService);
  private readonly route = inject(ActivatedRoute);
  private readonly formBuilder = inject(FormBuilder);
  private readonly translate = inject(TranslateService);

  protected readonly approvalModes = WORKFLOW_APPROVAL_MODES;
  protected readonly approverSourceTypes = WORKFLOW_APPROVER_SOURCE_TYPES;
  protected readonly conditionEffects = WORKFLOW_STEP_CONDITION_EFFECTS;
  protected readonly conditionOperators = CONDITION_OPERATORS;

  protected readonly definition = signal<WorkflowDefinitionDetail | null>(null);
  protected readonly employees = signal<Employee[]>([]);
  protected readonly actionLoading = signal(false);
  protected readonly addingStep = signal(false);
  protected readonly removingStepId = signal<string | null>(null);

  private definitionId!: string;

  protected readonly stepForm = this.formBuilder.nonNullable.group({
    stepOrder: [1, [Validators.required, Validators.min(1)]],
    name: ['', Validators.required],
    approvalMode: [1],
    minApprovalsRequired: [1, [Validators.required, Validators.min(1)]],
    approverSourceType: [1],
    approverRoleCode: [''],
    approverUserId: [null as string | null],
    managerHierarchyLevel: [1 as number | null],
    slaHours: [null as number | null],
    conditionEffect: [0],
    conditionField: [''],
    conditionOperator: ['Equals'],
    conditionValue: [''],
  });

  constructor() {
    this.employeeService.list(null, null, null, false, 1, 200).subscribe((page) => this.employees.set([...page.items]));

    this.route.paramMap.subscribe((params) => {
      const id = params.get('id');

      if (id) {
        this.definitionId = id;
        this.load();
      }
    });
  }

  protected operatorKey(operator: string): string {
    return operator.charAt(0).toLowerCase() + operator.slice(1);
  }

  protected approvalModeKey(name: string): string {
    return WORKFLOW_APPROVAL_MODES.find((m) => m.name === name)?.translationKey ?? name;
  }

  protected conditionEffectKey(name: string): string {
    return WORKFLOW_STEP_CONDITION_EFFECTS.find((c) => c.name === name)?.translationKey ?? name;
  }

  protected approverSourceLabel(step: {
    approverSourceType: string;
    approverRoleCode: string | null;
    approverUserId: string | null;
    managerHierarchyLevel: number | null;
  }): string {
    switch (step.approverSourceType) {
      case 'Role':
        return this.translate.instant('workflowDefinitions.detail.approverSourceRole', { role: step.approverRoleCode });
      case 'SpecificUser': {
        const employee = this.employees().find((e) => e.id === step.approverUserId);
        return this.translate.instant('workflowDefinitions.detail.approverSourceEmployee', {
          employee: employee ? employee.fullName : step.approverUserId,
        });
      }
      case 'ManagerHierarchy':
        return this.translate.instant('workflowDefinitions.detail.approverSourceManagerLevel', { level: step.managerHierarchyLevel });
      case 'DepartmentHead':
        return this.translate.instant('workflowDefinitions.detail.approverSourceDepartmentHead');
      default:
        return step.approverSourceType;
    }
  }

  private load(): void {
    this.definitionsService.getById(this.definitionId).subscribe({
      next: (definition) => this.definition.set(definition),
      error: (err) => this.toastService.error(err?.title ?? this.translate.instant('workflowDefinitions.toast.loadFailed')),
    });
  }

  protected addStep(d: WorkflowDefinitionDetail): void {
    if (this.stepForm.invalid) {
      return;
    }

    const value = this.stepForm.getRawValue();
    const conditionJson =
      value.conditionEffect !== 0
        ? buildConditionJson({ field: value.conditionField, operator: value.conditionOperator, value: value.conditionValue })
        : null;

    this.addingStep.set(true);

    this.definitionsService
      .addStep(d.id, {
        stepOrder: value.stepOrder,
        name: value.name,
        approvalMode: value.approvalMode,
        minApprovalsRequired: value.minApprovalsRequired,
        approverSourceType: value.approverSourceType,
        approverRoleCode: value.approverSourceType === 1 ? value.approverRoleCode || null : null,
        approverUserId: value.approverSourceType === 2 ? value.approverUserId : null,
        managerHierarchyLevel: value.approverSourceType === 3 ? value.managerHierarchyLevel : null,
        slaHours: value.slaHours,
        conditionJson,
        conditionEffect: value.conditionEffect,
      })
      .subscribe({
        next: () => {
          this.toastService.success(this.translate.instant('workflowDefinitions.toast.stepAdded'));
          this.addingStep.set(false);
          this.stepForm.patchValue({ stepOrder: value.stepOrder + 1, name: '', conditionField: '', conditionValue: '' });
          this.load();
        },
        error: (err) => {
          this.toastService.error(err?.title ?? this.translate.instant('workflowDefinitions.toast.addStepFailed'));
          this.addingStep.set(false);
        },
      });
  }

  protected removeStep(d: WorkflowDefinitionDetail, stepId: string): void {
    this.removingStepId.set(stepId);

    this.definitionsService.removeStep(d.id, stepId).subscribe({
      next: () => {
        this.toastService.success(this.translate.instant('workflowDefinitions.toast.stepRemoved'));
        this.removingStepId.set(null);
        this.load();
      },
      error: (err) => {
        this.toastService.error(err?.title ?? this.translate.instant('workflowDefinitions.toast.removeStepFailed'));
        this.removingStepId.set(null);
      },
    });
  }

  protected publish(d: WorkflowDefinitionDetail): void {
    this.actionLoading.set(true);

    this.definitionsService.activate(d.id).subscribe({
      next: () => {
        this.toastService.success(this.translate.instant('workflowDefinitions.toast.published'));
        this.actionLoading.set(false);
        this.load();
      },
      error: (err) => {
        this.toastService.error(err?.title ?? this.translate.instant('workflowDefinitions.toast.publishFailed'));
        this.actionLoading.set(false);
      },
    });
  }

  protected deactivate(d: WorkflowDefinitionDetail): void {
    this.actionLoading.set(true);

    this.definitionsService.deactivate(d.id).subscribe({
      next: () => {
        this.toastService.success(this.translate.instant('workflowDefinitions.toast.deactivated'));
        this.actionLoading.set(false);
        this.load();
      },
      error: (err) => {
        this.toastService.error(err?.title ?? this.translate.instant('workflowDefinitions.toast.deactivateFailed'));
        this.actionLoading.set(false);
      },
    });
  }
}
