import { ChangeDetectionStrategy, Component, computed, inject, signal } from '@angular/core';
import { FormBuilder, ReactiveFormsModule, Validators } from '@angular/forms';
import { AppShellLayoutComponent, ButtonComponent, InputComponent, ToastService } from '@greenland/his-shared';
import { TranslatePipe, TranslateService } from '@ngx-translate/core';
import { CheckboxModule } from 'primeng/checkbox';
import { FormsModule } from '@angular/forms';
import { SelectModule } from 'primeng/select';
import { TableModule } from 'primeng/table';
import { TagModule } from 'primeng/tag';
import { HrNavComponent } from '../shared/hr-nav.component';
import { EMPLOYEE_TYPES } from '../employees/employee.models';
import { Facility } from '../facilities/facility.models';
import { FacilityService } from '../facilities/facility.service';
import {
  PAYROLL_CALCULATION_METHODS,
  PAYROLL_COMPONENT_TYPES,
  PAYROLL_SOURCE_EVENT_AMOUNT_METHOD,
  PAYROLL_SOURCE_EVENT_TYPES,
  PayrollComponent,
} from './payroll-components.models';
import { PayrollComponentService } from './payroll-components.service';

@Component({
  selector: 'his-hr-payroll-components-page',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [
    AppShellLayoutComponent,
    ButtonComponent,
    InputComponent,
    ReactiveFormsModule,
    FormsModule,
    CheckboxModule,
    SelectModule,
    TableModule,
    TagModule,
    HrNavComponent,
    TranslatePipe,
  ],
  template: `
    <gl-app-shell-layout [showThemeToggle]="true">
      <div gl-sidebar-nav>
        <his-hr-nav />
      </div>

      <div class="master-data-page">
        <h1>{{ 'payrollComponents.title' | translate }}</h1>

        <div class="master-data-page__grid">
          <section class="master-data-page__card">
            <h2 class="master-data-page__card-title">{{ 'payrollComponents.newTitle' | translate }}</h2>

            <form [formGroup]="form" (ngSubmit)="create()" class="master-data-page__form">
              <gl-input
                [label]="'common.code' | translate"
                formControlName="code"
                [required]="true"
                [placeholder]="'payrollComponents.codePlaceholder' | translate"
              />
              <gl-input [label]="'common.nameEnglish' | translate" formControlName="name" [required]="true" />
              <gl-input [label]="'common.nameArabic' | translate" formControlName="arabicName" dir="rtl" />

              <div class="eval-page__row">
                <label class="master-data-page__field" for="component-type">
                  {{ 'payrollComponents.componentType' | translate }} <span aria-hidden="true">*</span>
                  <p-select
                    inputId="component-type"
                    formControlName="componentType"
                    [options]="componentTypes()"
                    optionLabel="label"
                    optionValue="value"
                    fluid
                  />
                </label>
                <label class="master-data-page__field" for="component-calculation-method">
                  {{ 'payrollComponents.calculationMethod' | translate }} <span aria-hidden="true">*</span>
                  <p-select
                    inputId="component-calculation-method"
                    formControlName="calculationMethod"
                    [options]="calculationMethods()"
                    optionLabel="label"
                    optionValue="value"
                    fluid
                  />
                </label>
              </div>

              @if (form.controls.calculationMethod.value === sourceEventAmountMethod) {
                <label class="master-data-page__field" for="component-source-event">
                  {{ 'payrollComponents.sourceEventType' | translate }} <span aria-hidden="true">*</span>
                  <p-select
                    inputId="component-source-event"
                    formControlName="sourceEventType"
                    [options]="sourceEventTypes()"
                    optionLabel="label"
                    optionValue="value"
                    [placeholder]="'payrollComponents.selectSourceEventPlaceholder' | translate"
                    fluid
                  />
                </label>
              }

              <div class="eval-page__row">
                <gl-input
                  [label]="'payrollComponents.rateValue' | translate"
                  type="number"
                  formControlName="rateValue"
                  [placeholder]="'payrollComponents.optionalPlaceholder' | translate"
                />
                <gl-input [label]="'payrollComponents.calculationOrder' | translate" type="number" formControlName="calculationOrder" [required]="true" />
              </div>

              <label class="master-data-page__toggle" for="component-manual-amount">
                <p-checkbox inputId="component-manual-amount" [binary]="true" formControlName="requiresManualAmountPerRun" />
                {{ 'payrollComponents.requiresManualAmount' | translate }}
              </label>

              <label class="master-data-page__field" for="component-facility">
                {{ 'payrollComponents.facilityLabel' | translate }}
                <p-select
                  inputId="component-facility"
                  formControlName="facilityId"
                  [options]="facilities()"
                  optionLabel="name"
                  optionValue="id"
                  [placeholder]="'payrollComponents.allFacilities' | translate"
                  [showClear]="true"
                  fluid
                />
              </label>

              <div class="eval-page__row">
                <label class="master-data-page__field" for="component-employee-type">
                  {{ 'payrollComponents.employeeTypeLabel' | translate }}
                  <p-select
                    inputId="component-employee-type"
                    formControlName="employeeType"
                    [options]="employeeTypes()"
                    optionLabel="label"
                    optionValue="value"
                    [placeholder]="'payrollComponents.allEmployeeTypes' | translate"
                    [showClear]="true"
                    fluid
                  />
                </label>
                <gl-input
                  [label]="'payrollComponents.minJobGradeLevel' | translate"
                  type="number"
                  formControlName="minJobGradeLevel"
                  [placeholder]="'payrollComponents.optionalPlaceholder' | translate"
                />
              </div>

              <div class="master-data-page__form-actions">
                <gl-button [loading]="creating()" [disabled]="form.invalid" (pressed)="create()">{{ 'payrollComponents.addButton' | translate }}</gl-button>
              </div>
            </form>
          </section>

          <section class="master-data-page__card">
            <div class="master-data-page__card-header">
              <h2 class="master-data-page__card-title">{{ 'payrollComponents.componentsTitle' | translate }}</h2>
              <label class="master-data-page__toggle" for="components-show-inactive">
                <p-checkbox
                  inputId="components-show-inactive"
                  [binary]="true"
                  [ngModel]="showInactive()"
                  (onChange)="toggleShowInactive()"
                />
                {{ 'common.showInactive' | translate }}
              </label>
            </div>

            <p-table [value]="components()" [rowHover]="true">
              <ng-template #header>
                <tr>
                  <th>{{ 'common.code' | translate }}</th>
                  <th>{{ 'common.name' | translate }}</th>
                  <th>{{ 'common.type' | translate }}</th>
                  <th>{{ 'payrollComponents.columnCalculation' | translate }}</th>
                  <th>{{ 'payrollComponents.columnScope' | translate }}</th>
                  <th>{{ 'common.status' | translate }}</th>
                  <th class="master-data-page__actions-col">{{ 'common.actions' | translate }}</th>
                </tr>
              </ng-template>
              <ng-template #body let-c>
                <tr>
                  <td class="master-data-page__code">{{ c.code }}</td>
                  <td>{{ c.name }}</td>
                  <td>{{ componentTypeLabel(c.componentType) }}</td>
                  <td>{{ calculationMethodLabel(c.calculationMethod) }}@if (c.sourceEventType) { ({{ sourceEventTypeLabel(c.sourceEventType) }}) }</td>
                  <td>{{ c.facilityName ?? ('payrollComponents.allFacilities' | translate) }}@if (c.employeeType) { / {{ employeeTypeLabel(c.employeeType) }} }</td>
                  <td><p-tag [severity]="c.isActive ? 'success' : 'secondary'" [value]="(c.isActive ? 'common.active' : 'common.inactive') | translate" /></td>
                  <td class="master-data-page__actions-col">
                    <gl-button variant="ghost" (pressed)="toggleActive(c)">{{ (c.isActive ? 'common.deactivate' : 'common.activate') | translate }}</gl-button>
                  </td>
                </tr>
              </ng-template>
              <ng-template #emptymessage>
                <tr><td colspan="7" class="master-data-page__empty">{{ 'payrollComponents.empty' | translate }}</td></tr>
              </ng-template>
            </p-table>
          </section>
        </div>
      </div>
    </gl-app-shell-layout>
  `,
  styleUrl: '../privileges/privileges.page.scss',
})
export class PayrollComponentsPage {
  private readonly componentService = inject(PayrollComponentService);
  private readonly facilityService = inject(FacilityService);
  private readonly toastService = inject(ToastService);
  private readonly formBuilder = inject(FormBuilder);
  private readonly translate = inject(TranslateService);

  protected readonly componentTypes = computed(() => {
    this.translate.currentLang();
    return PAYROLL_COMPONENT_TYPES.map((t) => ({ value: t.value, label: this.translate.instant(`payrollComponents.types.${t.translationKey}`) }));
  });
  protected readonly calculationMethods = computed(() => {
    this.translate.currentLang();
    return PAYROLL_CALCULATION_METHODS.map((m) => ({ value: m.value, label: this.translate.instant(`payrollComponents.calculationMethods.${m.translationKey}`) }));
  });
  protected readonly sourceEventTypes = computed(() => {
    this.translate.currentLang();
    return PAYROLL_SOURCE_EVENT_TYPES.map((s) => ({ value: s.value, label: this.translate.instant(`payrollComponents.sourceEventTypes.${s.translationKey}`) }));
  });
  protected readonly sourceEventAmountMethod = PAYROLL_SOURCE_EVENT_AMOUNT_METHOD;
  protected readonly employeeTypes = computed(() => {
    this.translate.currentLang();
    return EMPLOYEE_TYPES.map((e) => ({ value: e.value, label: this.translate.instant(`payrollComponents.employeeTypes.${this.employeeTypeKey(e.name)}`) }));
  });

  protected readonly components = signal<PayrollComponent[]>([]);
  protected readonly facilities = signal<Facility[]>([]);
  protected readonly creating = signal(false);
  protected readonly showInactive = signal(false);

  protected readonly form = this.formBuilder.nonNullable.group({
    code: ['', Validators.required],
    name: ['', Validators.required],
    arabicName: [''],
    componentType: [1, Validators.required],
    calculationMethod: [1, Validators.required],
    sourceEventType: [null as number | null],
    rateValue: [null as number | null],
    calculationOrder: [1, Validators.required],
    requiresManualAmountPerRun: [false],
    facilityId: [null as string | null],
    employeeType: [null as number | null],
    minJobGradeLevel: [null as number | null],
  });

  constructor() {
    this.facilityService.list(null, null, false, 1, 200).subscribe((page) => this.facilities.set([...page.items]));
    this.loadComponents();
  }

  protected componentTypeLabel(name: string): string {
    const t = PAYROLL_COMPONENT_TYPES.find((x) => x.name === name);
    return t ? this.translate.instant(`payrollComponents.types.${t.translationKey}`) : name;
  }

  protected calculationMethodLabel(name: string): string {
    const m = PAYROLL_CALCULATION_METHODS.find((x) => x.name === name);
    return m ? this.translate.instant(`payrollComponents.calculationMethods.${m.translationKey}`) : name;
  }

  protected sourceEventTypeLabel(name: string): string {
    const s = PAYROLL_SOURCE_EVENT_TYPES.find((x) => x.name === name);
    return s ? this.translate.instant(`payrollComponents.sourceEventTypes.${s.translationKey}`) : name;
  }

  protected employeeTypeLabel(name: string): string {
    const e = EMPLOYEE_TYPES.find((x) => x.name === name);
    return e ? this.translate.instant(`payrollComponents.employeeTypes.${this.employeeTypeKey(e.name)}`) : name;
  }

  private employeeTypeKey(name: string): string {
    return name.charAt(0).toLowerCase() + name.slice(1);
  }

  protected create(): void {
    if (this.form.invalid) {
      return;
    }

    const value = this.form.getRawValue();
    this.creating.set(true);

    this.componentService
      .create(
        {
          ...value,
          arabicName: value.arabicName || null,
          sourceEventType: value.calculationMethod === this.sourceEventAmountMethod ? value.sourceEventType : null,
        },
        crypto.randomUUID(),
      )
      .subscribe({
        next: () => {
          this.toastService.success(this.translate.instant('payrollComponents.toast.created'));
          this.form.reset({ componentType: 1, calculationMethod: 1, calculationOrder: 1, requiresManualAmountPerRun: false });
          this.creating.set(false);
          this.loadComponents();
        },
        error: () => {
          this.toastService.error(this.translate.instant('payrollComponents.toast.createFailed'));
          this.creating.set(false);
        },
      });
  }

  protected toggleActive(component: PayrollComponent): void {
    const nextActive = !component.isActive;

    this.componentService.setActive(component.id, nextActive).subscribe({
      next: () => {
        this.toastService.success(this.translate.instant(nextActive ? 'payrollComponents.toast.activated' : 'payrollComponents.toast.deactivated'));
        this.loadComponents();
      },
      error: () => this.toastService.error(this.translate.instant('payrollComponents.toast.updateStatusFailed')),
    });
  }

  protected toggleShowInactive(): void {
    this.showInactive.update((v) => !v);
    this.loadComponents();
  }

  private loadComponents(): void {
    this.componentService.list(null, this.showInactive()).subscribe((components) => this.components.set([...components]));
  }
}
