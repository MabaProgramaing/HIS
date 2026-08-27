import { ChangeDetectionStrategy, Component, inject, signal } from '@angular/core';
import { ActivatedRoute } from '@angular/router';
import { FormBuilder, ReactiveFormsModule, Validators } from '@angular/forms';
import { AppShellLayoutComponent, ButtonComponent, InputComponent, ToastService } from '@greenland/his-shared';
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
  imports: [AppShellLayoutComponent, ButtonComponent, InputComponent, ReactiveFormsModule, HrNavComponent],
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
              Key: <strong>{{ d.key }}</strong> &middot; Entity Type: {{ d.entityType }} &middot;
              Status: <strong>{{ d.isActive ? 'Active' : 'Unpublished' }}</strong>
            </span>
            <div class="contract-form__status-actions">
              @if (!d.isActive) {
                <gl-button [loading]="actionLoading()" [disabled]="d.steps.length === 0" (pressed)="publish(d)">Publish</gl-button>
              } @else {
                <gl-button variant="danger" [loading]="actionLoading()" (pressed)="deactivate(d)">Deactivate</gl-button>
              }
            </div>
          </div>

          @if (d.description) {
            <section class="contract-form__card">
              <div class="contract-form__section-title">Description</div>
              <p>{{ d.description }}</p>
            </section>
          }

          <section class="contract-form__card">
            <div class="contract-form__section-title">Steps</div>

            @if (d.steps.length === 0) {
              <p class="privilege-detail__empty">No steps configured yet.</p>
            } @else {
              <div class="master-data-page__table-wrap">
                <table class="master-data-page__table">
                  <thead>
                    <tr>
                      <th>Order</th>
                      <th>Name</th>
                      <th>Approval Mode</th>
                      <th>Min Approvals</th>
                      <th>Approver Source</th>
                      <th>SLA (hrs)</th>
                      <th>Condition Effect</th>
                      @if (!d.isActive) { <th class="master-data-page__actions-col">Actions</th> }
                    </tr>
                  </thead>
                  <tbody>
                    @for (s of d.steps; track s.id) {
                      <tr>
                        <td>{{ s.stepOrder }}</td>
                        <td>{{ s.name }}</td>
                        <td>{{ s.approvalMode }}</td>
                        <td>{{ s.minApprovalsRequired }}</td>
                        <td>{{ approverSourceLabel(s) }}</td>
                        <td>{{ s.slaHours ?? '—' }}</td>
                        <td>{{ s.conditionEffect }}</td>
                        @if (!d.isActive) {
                          <td class="master-data-page__actions-col">
                            <gl-button variant="ghost" [loading]="removingStepId() === s.id" (pressed)="removeStep(d, s.id)">
                              Remove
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
              <div class="contract-form__section-title">Add Step</div>

              <form [formGroup]="stepForm" (ngSubmit)="addStep(d)" class="master-data-page__form">
                <div class="contract-form__row">
                  <gl-input label="Step Order" type="number" formControlName="stepOrder" [required]="true" />
                  <gl-input label="Name" formControlName="name" [required]="true" />
                </div>

                <div class="contract-form__row">
                  <label class="contract-form__field">
                    Approval Mode
                    <select class="contract-form__select" formControlName="approvalMode">
                      @for (m of approvalModes; track m.value) {
                        <option [ngValue]="m.value">{{ m.label }}</option>
                      }
                    </select>
                  </label>
                  <gl-input label="Min Approvals Required" type="number" formControlName="minApprovalsRequired" [required]="true" />
                </div>

                <label class="contract-form__field">
                  Approver Source
                  <select class="contract-form__select" formControlName="approverSourceType">
                    @for (s of approverSourceTypes; track s.value) {
                      <option [ngValue]="s.value">{{ s.label }}</option>
                    }
                  </select>
                </label>

                @if (stepForm.controls.approverSourceType.value === 1) {
                  <gl-input label="Approver Role Code" formControlName="approverRoleCode" [required]="true" placeholder="e.g. HrManager" />
                }
                @if (stepForm.controls.approverSourceType.value === 2) {
                  <label class="contract-form__field">
                    Approver Employee
                    <select class="contract-form__select" formControlName="approverUserId">
                      <option [ngValue]="null">Select employee...</option>
                      @for (e of employees(); track e.id) {
                        <option [ngValue]="e.id">{{ e.employeeNumber }} — {{ e.fullName }}</option>
                      }
                    </select>
                  </label>
                }
                @if (stepForm.controls.approverSourceType.value === 3) {
                  <gl-input
                    label="Manager Hierarchy Level"
                    type="number"
                    formControlName="managerHierarchyLevel"
                    [required]="true"
                    placeholder="1 = direct manager"
                  />
                }

                <gl-input label="SLA Hours" type="number" formControlName="slaHours" placeholder="optional" />

                <label class="contract-form__field">
                  Condition Effect
                  <select class="contract-form__select" formControlName="conditionEffect">
                    @for (c of conditionEffects; track c.value) {
                      <option [ngValue]="c.value">{{ c.label }}</option>
                    }
                  </select>
                </label>

                @if (stepForm.controls.conditionEffect.value !== 0) {
                  <div class="contract-form__section-title">Condition (optional)</div>
                  <div class="contract-form__row">
                    <gl-input label="Field" formControlName="conditionField" placeholder="e.g. ProposedSalary" />
                    <label class="contract-form__field">
                      Operator
                      <select class="contract-form__select" formControlName="conditionOperator">
                        @for (op of conditionOperators; track op) {
                          <option [ngValue]="op">{{ op }}</option>
                        }
                      </select>
                    </label>
                  </div>
                  <gl-input label="Value" formControlName="conditionValue" placeholder="e.g. 5000" />
                }

                <div class="master-data-page__form-actions">
                  <gl-button [loading]="addingStep()" [disabled]="stepForm.invalid" (pressed)="addStep(d)">Add Step</gl-button>
                </div>
              </form>
            </section>
          } @else {
            <p class="privilege-detail__empty">Deactivate this definition to edit its steps.</p>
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

  protected approverSourceLabel(step: { approverSourceType: string; approverRoleCode: string | null; approverUserId: string | null; managerHierarchyLevel: number | null }): string {
    switch (step.approverSourceType) {
      case 'Role':
        return `Role: ${step.approverRoleCode}`;
      case 'SpecificUser': {
        const employee = this.employees().find((e) => e.id === step.approverUserId);
        return `Employee: ${employee ? employee.fullName : step.approverUserId}`;
      }
      case 'ManagerHierarchy':
        return `Manager level ${step.managerHierarchyLevel}`;
      case 'DepartmentHead':
        return 'Department Head';
      default:
        return step.approverSourceType;
    }
  }

  private load(): void {
    this.definitionsService.getById(this.definitionId).subscribe({
      next: (definition) => this.definition.set(definition),
      error: (err) => this.toastService.error(err?.title ?? 'Failed to load workflow definition.'),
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
          this.toastService.success('Step added.');
          this.addingStep.set(false);
          this.stepForm.patchValue({ stepOrder: value.stepOrder + 1, name: '', conditionField: '', conditionValue: '' });
          this.load();
        },
        error: (err) => {
          this.toastService.error(err?.title ?? 'Failed to add step.');
          this.addingStep.set(false);
        },
      });
  }

  protected removeStep(d: WorkflowDefinitionDetail, stepId: string): void {
    this.removingStepId.set(stepId);

    this.definitionsService.removeStep(d.id, stepId).subscribe({
      next: () => {
        this.toastService.success('Step removed.');
        this.removingStepId.set(null);
        this.load();
      },
      error: (err) => {
        this.toastService.error(err?.title ?? 'Failed to remove step.');
        this.removingStepId.set(null);
      },
    });
  }

  protected publish(d: WorkflowDefinitionDetail): void {
    this.actionLoading.set(true);

    this.definitionsService.activate(d.id).subscribe({
      next: () => {
        this.toastService.success('Workflow definition published.');
        this.actionLoading.set(false);
        this.load();
      },
      error: (err) => {
        this.toastService.error(err?.title ?? 'Failed to publish workflow definition.');
        this.actionLoading.set(false);
      },
    });
  }

  protected deactivate(d: WorkflowDefinitionDetail): void {
    this.actionLoading.set(true);

    this.definitionsService.deactivate(d.id).subscribe({
      next: () => {
        this.toastService.success('Workflow definition deactivated.');
        this.actionLoading.set(false);
        this.load();
      },
      error: (err) => {
        this.toastService.error(err?.title ?? 'Failed to deactivate workflow definition.');
        this.actionLoading.set(false);
      },
    });
  }
}
