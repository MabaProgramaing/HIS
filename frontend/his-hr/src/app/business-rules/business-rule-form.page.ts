import { ChangeDetectionStrategy, Component, computed, inject, signal } from '@angular/core';
import { ActivatedRoute, Router } from '@angular/router';
import { FormsModule } from '@angular/forms';
import { AppShellLayoutComponent, ButtonComponent, InputComponent, ToastService } from '@greenland/his-shared';
import type { FieldDefinition, FieldOption, FormDefinition } from '@greenland/forms';
import { DynamicFormComponent, FieldRegistryService, buildFormGroup, registerDefaultFields, trackFormInstanceState } from '@greenland/forms';
import { TranslatePipe, TranslateService } from '@ngx-translate/core';
import { Observable } from 'rxjs';
import { HrNavComponent } from '../shared/hr-nav.component';
import { ALWAYS_TRUE_CONDITION_JSON, CONDITION_OPERATORS, buildConditionJson, parseConditionJson } from '../shared/rule-condition.util';
import { BusinessRuleAction } from './business-rules.models';
import { BusinessRulesService } from './business-rules.service';

@Component({
  selector: 'his-hr-business-rule-form-page',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [AppShellLayoutComponent, ButtonComponent, InputComponent, DynamicFormComponent, FormsModule, HrNavComponent, TranslatePipe],
  template: `
    <gl-app-shell-layout [showThemeToggle]="true">
      <div gl-sidebar-nav>
        <his-hr-nav />
      </div>

      <div class="contract-form">
        <h1>{{ (isEditMode() ? 'businessRules.form.editTitle' : 'businessRules.form.newTitle') | translate }}</h1>

        @if (isEditMode() && isActive()) {
          <p class="privilege-detail__empty">
            {{ 'businessRules.form.activeRuleNotice' | translate }}
          </p>
        }

        <form (ngSubmit)="save()" class="contract-form__card">
          <pf-dynamic-form [definition]="formDefinition()" [form]="form" />

          <div class="contract-form__section-title">{{ 'businessRules.form.actionsSectionTitle' | translate }}</div>
          @for (action of actions(); track $index) {
            <div class="contract-form__row">
              <gl-input
                [label]="'businessRules.form.actionType' | translate"
                [ngModel]="action.actionType"
                (ngModelChange)="updateAction($index, 'actionType', $event)"
                [ngModelOptions]="{ standalone: true }"
                [placeholder]="'businessRules.form.actionTypePlaceholder' | translate"
              />
              <gl-input
                [label]="'businessRules.form.value' | translate"
                [ngModel]="action.value"
                (ngModelChange)="updateAction($index, 'value', $event)"
                [ngModelOptions]="{ standalone: true }"
                [placeholder]="'businessRules.form.actionValuePlaceholder' | translate"
              />
              <gl-button variant="ghost" (pressed)="removeAction($index)">{{ 'businessRules.form.removeAction' | translate }}</gl-button>
            </div>
          }
          <div class="master-data-page__form-actions" style="justify-content: flex-start;">
            <gl-button variant="secondary" (pressed)="addAction()">{{ 'businessRules.form.addAction' | translate }}</gl-button>
          </div>

          <div class="contract-form__status-actions">
            <gl-button variant="secondary" (pressed)="cancel()">{{ 'common.cancel' | translate }}</gl-button>
            @if (isEditMode()) {
              <gl-button variant="danger" [loading]="togglingActive()" (pressed)="toggleActive()">
                {{ (isActive() ? 'common.deactivate' : 'common.activate') | translate }}
              </gl-button>
            }
            <gl-button [loading]="saving()" [disabled]="!formState.valid() || (isEditMode() && isActive())" (pressed)="save()">{{
              'common.save' | translate
            }}</gl-button>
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
  private readonly translate = inject(TranslateService);

  protected readonly conditionOperators = CONDITION_OPERATORS;
  protected readonly conditionOperatorFieldOptions = computed<readonly FieldOption[]>(() => {
    this.translate.currentLang();
    return CONDITION_OPERATORS.map((op) => ({ id: op, label: this.translate.instant(`businessRules.form.operators.${this.operatorKey(op)}`) }));
  });
  protected readonly actions = signal<BusinessRuleAction[]>([{ actionType: 'RequireCredentialType', value: '' }]);
  protected readonly saving = signal(false);
  protected readonly isEditMode = signal(false);
  protected readonly isActive = signal(false);
  protected readonly togglingActive = signal(false);

  private ruleId: string | null = null;

  private static readonly KEY_FIELD: FieldDefinition = { key: 'key', fieldType: 'text', required: true };
  private static readonly FIELDS: readonly FieldDefinition[] = [
    { key: 'name', fieldType: 'text', required: true },
    { key: 'category', fieldType: 'text', required: true },
    { key: 'priority', fieldType: 'number', required: true },
    { key: 'effectiveFrom', fieldType: 'date', required: true },
    { key: 'effectiveTo', fieldType: 'date' },
    { key: 'conditionField', fieldType: 'text' },
    { key: 'conditionOperator', fieldType: 'select' },
    { key: 'conditionValue', fieldType: 'text' },
  ];

  protected readonly form = buildFormGroup(
    { id: 'business-rule', fields: [BusinessRuleFormPage.KEY_FIELD, ...BusinessRuleFormPage.FIELDS] },
    { conditionOperator: 'Equals', priority: 100 },
  );
  protected readonly formState = trackFormInstanceState(this.form);

  protected readonly formDefinition = computed<FormDefinition>(() => {
    this.translate.currentLang();
    const fields: FieldDefinition[] = [];

    if (!this.isEditMode()) {
      fields.push({ ...BusinessRuleFormPage.KEY_FIELD, label: this.translate.instant('businessRules.form.key'), props: { placeholder: this.translate.instant('businessRules.form.keyPlaceholder') } });
    }

    fields.push(
      { ...BusinessRuleFormPage.FIELDS[0], label: this.translate.instant('common.name') },
      { ...BusinessRuleFormPage.FIELDS[1], label: this.translate.instant('businessRules.form.category'), props: { placeholder: this.translate.instant('businessRules.form.categoryPlaceholder') } },
      { ...BusinessRuleFormPage.FIELDS[2], label: this.translate.instant('businessRules.form.priority') },
      { ...BusinessRuleFormPage.FIELDS[3], label: this.translate.instant('businessRules.form.effectiveFrom'), props: { placeholder: this.translate.instant('businessRules.form.dateFormatPlaceholder') } },
      { ...BusinessRuleFormPage.FIELDS[4], label: this.translate.instant('businessRules.form.effectiveTo'), props: { placeholder: this.translate.instant('businessRules.form.dateFormatPlaceholderOptional') } },
      { ...BusinessRuleFormPage.FIELDS[5], label: this.translate.instant('businessRules.form.field'), props: { placeholder: this.translate.instant('businessRules.form.fieldPlaceholder') } },
      { ...BusinessRuleFormPage.FIELDS[6], label: this.translate.instant('businessRules.form.operator'), props: { options: this.conditionOperatorFieldOptions() } },
      { ...BusinessRuleFormPage.FIELDS[7], label: this.translate.instant('businessRules.form.value'), props: { placeholder: this.translate.instant('businessRules.form.conditionValuePlaceholder') } },
    );

    return { id: 'business-rule', fields };
  });

  constructor() {
    registerDefaultFields(inject(FieldRegistryService));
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
        this.form.controls['key'].disable();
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

  protected operatorKey(operator: string): string {
    return operator.charAt(0).toLowerCase() + operator.slice(1);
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
        this.toastService.success(this.translate.instant(nextActive ? 'businessRules.toast.activated' : 'businessRules.toast.deactivated'));
        this.togglingActive.set(false);
      },
      error: (err) => {
        this.toastService.error(err?.title ?? this.translate.instant('businessRules.toast.updateStatusFailed'));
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
        this.toastService.success(this.translate.instant(this.isEditMode() ? 'businessRules.toast.updated' : 'businessRules.toast.created'));
        this.router.navigate(['/business-rules']);
      },
      error: (err) => {
        this.toastService.error(err?.title ?? this.translate.instant('businessRules.toast.saveFailed'));
        this.saving.set(false);
      },
    });
  }
}
