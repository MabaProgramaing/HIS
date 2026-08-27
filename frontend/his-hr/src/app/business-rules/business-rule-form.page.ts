import { ChangeDetectionStrategy, Component, inject, signal } from '@angular/core';
import { ActivatedRoute, Router } from '@angular/router';
import { FormBuilder, FormsModule, ReactiveFormsModule, Validators } from '@angular/forms';
import { AppShellLayoutComponent, ButtonComponent, InputComponent, ToastService } from '@greenland/his-shared';
import { Observable } from 'rxjs';
import { HrNavComponent } from '../shared/hr-nav.component';
import { ALWAYS_TRUE_CONDITION_JSON, CONDITION_OPERATORS, buildConditionJson, parseConditionJson } from '../shared/rule-condition.util';
import { BusinessRuleAction } from './business-rules.models';
import { BusinessRulesService } from './business-rules.service';

@Component({
  selector: 'his-hr-business-rule-form-page',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [AppShellLayoutComponent, ButtonComponent, InputComponent, ReactiveFormsModule, FormsModule, HrNavComponent],
  template: `
    <gl-app-shell-layout>
      <div gl-sidebar-nav>
        <his-hr-nav />
      </div>

      <div class="contract-form">
        <h1>{{ isEditMode() ? 'Edit Business Rule' : 'New Business Rule' }}</h1>

        @if (isEditMode() && isActive()) {
          <p class="privilege-detail__empty">
            This rule is active. Deactivate it before its fields can be edited -- an active rule that already fired real decisions
            is never silently rewritten.
          </p>
        }

        <form [formGroup]="form" (ngSubmit)="save()" class="contract-form__card">
          <div class="contract-form__row">
            @if (!isEditMode()) {
              <gl-input label="Key" formControlName="key" [required]="true" placeholder="e.g. bls-required-icu" />
            }
            <gl-input label="Name" formControlName="name" [required]="true" />
          </div>

          <div class="contract-form__row">
            <gl-input label="Category" formControlName="category" [required]="true" placeholder="e.g. Credentialing.RequiredForJob" />
            <gl-input label="Priority" type="number" formControlName="priority" [required]="true" />
          </div>

          <div class="contract-form__row">
            <gl-input type="date" label="Effective From" formControlName="effectiveFrom" [required]="true" placeholder="YYYY-MM-DD" />
            <gl-input type="date" label="Effective To" formControlName="effectiveTo" placeholder="YYYY-MM-DD (optional)" />
          </div>

          <div class="contract-form__section-title">Condition (optional -- applies to every record when left blank)</div>
          <div class="contract-form__row">
            <gl-input label="Field" formControlName="conditionField" placeholder="e.g. Job.Code" />
            <label class="contract-form__field">
              Operator
              <select class="contract-form__select" formControlName="conditionOperator">
                @for (op of conditionOperators; track op) {
                  <option [ngValue]="op">{{ op }}</option>
                }
              </select>
            </label>
          </div>
          <gl-input label="Value" formControlName="conditionValue" placeholder="e.g. ICU-RN" />

          <div class="contract-form__section-title">Actions</div>
          @for (action of actions(); track $index) {
            <div class="contract-form__row">
              <gl-input
                label="Action Type"
                [ngModel]="action.actionType"
                (ngModelChange)="updateAction($index, 'actionType', $event)"
                [ngModelOptions]="{ standalone: true }"
                placeholder="RequireCredentialType"
              />
              <gl-input
                label="Value"
                [ngModel]="action.value"
                (ngModelChange)="updateAction($index, 'value', $event)"
                [ngModelOptions]="{ standalone: true }"
                placeholder="e.g. Bls"
              />
              <gl-button variant="ghost" (pressed)="removeAction($index)">Remove</gl-button>
            </div>
          }
          <div class="master-data-page__form-actions" style="justify-content: flex-start;">
            <gl-button variant="secondary" (pressed)="addAction()">+ Add Action</gl-button>
          </div>

          <div class="contract-form__status-actions">
            <gl-button variant="secondary" (pressed)="cancel()">Cancel</gl-button>
            @if (isEditMode()) {
              <gl-button variant="danger" [loading]="togglingActive()" (pressed)="toggleActive()">
                {{ isActive() ? 'Deactivate' : 'Activate' }}
              </gl-button>
            }
            <gl-button [loading]="saving()" [disabled]="form.invalid || (isEditMode() && isActive())" (pressed)="save()">Save</gl-button>
          </div>
        </form>
      </div>
    </gl-app-shell-layout>
  `,
  styleUrl: '../privileges/privilege-request-detail.page.scss',
})
export class BusinessRuleFormPage {
  private readonly rulesService = inject(BusinessRulesService);
  private readonly toastService = inject(ToastService);
  private readonly router = inject(Router);
  private readonly route = inject(ActivatedRoute);
  private readonly formBuilder = inject(FormBuilder);

  protected readonly conditionOperators = CONDITION_OPERATORS;
  protected readonly actions = signal<BusinessRuleAction[]>([{ actionType: 'RequireCredentialType', value: '' }]);
  protected readonly saving = signal(false);
  protected readonly isEditMode = signal(false);
  protected readonly isActive = signal(false);
  protected readonly togglingActive = signal(false);

  private ruleId: string | null = null;

  protected readonly form = this.formBuilder.nonNullable.group({
    key: ['', Validators.required],
    name: ['', Validators.required],
    category: ['', Validators.required],
    priority: [100, Validators.required],
    effectiveFrom: ['', Validators.required],
    effectiveTo: [''],
    conditionField: [''],
    conditionOperator: ['Equals'],
    conditionValue: [''],
  });

  constructor() {
    const id = this.route.snapshot.paramMap.get('id');

    if (id) {
      this.ruleId = id;
      this.isEditMode.set(true);

      this.rulesService.getById(id).subscribe((rule) => {
        const condition = parseConditionJson(rule.conditionJson);

        this.form.patchValue({
          key: rule.key,
          name: rule.name,
          category: rule.category,
          priority: rule.priority,
          effectiveFrom: rule.effectiveFrom,
          effectiveTo: rule.effectiveTo ?? '',
          conditionField: condition.field,
          conditionOperator: condition.operator,
          conditionValue: condition.value,
        });
        this.form.controls.key.disable();
        this.isActive.set(rule.isActive);

        try {
          const parsedActions = JSON.parse(rule.actionsJson) as BusinessRuleAction[];
          this.actions.set(parsedActions.length > 0 ? parsedActions : [{ actionType: 'RequireCredentialType', value: '' }]);
        } catch {
          this.actions.set([{ actionType: 'RequireCredentialType', value: '' }]);
        }
      });
    }
  }

  protected updateAction(index: number, key: 'actionType' | 'value', value: string): void {
    this.actions.update((rows) => rows.map((row, i) => (i === index ? { ...row, [key]: value } : row)));
  }

  protected addAction(): void {
    this.actions.update((rows) => [...rows, { actionType: '', value: '' }]);
  }

  protected removeAction(index: number): void {
    this.actions.update((rows) => rows.filter((_, i) => i !== index));
  }

  protected cancel(): void {
    this.router.navigate(['/business-rules']);
  }

  protected toggleActive(): void {
    if (!this.ruleId) {
      return;
    }

    const nextActive = !this.isActive();
    this.togglingActive.set(true);

    const request$ = nextActive ? this.rulesService.activate(this.ruleId) : this.rulesService.deactivate(this.ruleId);

    request$.subscribe({
      next: () => {
        this.isActive.set(nextActive);
        this.toastService.success(nextActive ? 'Business rule activated.' : 'Business rule deactivated.');
        this.togglingActive.set(false);
      },
      error: (err) => {
        this.toastService.error(err?.title ?? 'Failed to update business rule status.');
        this.togglingActive.set(false);
      },
    });
  }

  protected save(): void {
    if (this.form.invalid || (this.isEditMode() && this.isActive())) {
      return;
    }

    const value = this.form.getRawValue();
    const conditionJson =
      buildConditionJson({ field: value.conditionField, operator: value.conditionOperator, value: value.conditionValue }) ??
      ALWAYS_TRUE_CONDITION_JSON;

    const actionsJson = JSON.stringify(this.actions().filter((a) => a.actionType.trim() && a.value.trim()));

    const payload = {
      name: value.name,
      category: value.category,
      conditionJson,
      actionsJson,
      priority: value.priority,
      effectiveFrom: value.effectiveFrom,
      effectiveTo: value.effectiveTo || null,
    };

    this.saving.set(true);

    const request$: Observable<unknown> = this.isEditMode()
      ? this.rulesService.update(this.ruleId as string, payload)
      : this.rulesService.create({ key: value.key, ...payload }, crypto.randomUUID());

    request$.subscribe({
      next: () => {
        this.toastService.success(this.isEditMode() ? 'Business rule updated.' : 'Business rule created.');
        this.router.navigate(['/business-rules']);
      },
      error: (err) => {
        this.toastService.error(err?.title ?? 'Failed to save business rule.');
        this.saving.set(false);
      },
    });
  }
}
