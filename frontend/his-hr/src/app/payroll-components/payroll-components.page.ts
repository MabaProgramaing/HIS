import { ChangeDetectionStrategy, Component, computed, inject, signal } from '@angular/core';
import { FormsModule } from '@angular/forms';
import {
  AppShellLayoutComponent, ButtonComponent, DataTableCellDirective, DataTableComponent, DataTableFiltersDirective,
  ToastService, type DataTableColumn, type DataTableRowAction,
} from '@greenland/his-shared';
import type { FieldDefinition, FieldOption, FormDefinition } from '@greenland/forms';
import { DynamicFormComponent, FieldRegistryService, buildFormGroup, registerDefaultFields, trackFormInstanceState } from '@greenland/forms';
import { TranslatePipe, TranslateService } from '@ngx-translate/core';
import { CheckboxModule } from 'primeng/checkbox';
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
    DynamicFormComponent,
    FormsModule,
    CheckboxModule,
    DataTableCellDirective,
    DataTableComponent,
    DataTableFiltersDirective,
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

            <form (ngSubmit)="create()" class="master-data-page__form">
              <pf-dynamic-form [definition]="formDefinition()" [form]="form" />

              <div class="master-data-page__form-actions">
                <gl-button [loading]="creating()" [disabled]="!formState.valid()" (pressed)="create()">{{ 'payrollComponents.addButton' | translate }}</gl-button>
              </div>
            </form>
          </section>

          <section class="master-data-page__card">
            <gl-data-table
              [items]="components()"
              [columns]="columns()"
              [lazy]="false"
              [rowKey]="'id'"
              [title]="'payrollComponents.componentsTitle' | translate"
              [showFiltersButton]="true"
              [activeFilterSummary]="showInactive() ? [('common.showInactive' | translate)] : []"
              (clearFilters)="showInactive.set(false); loadComponents()"
              [rowActions]="rowActions()"
            >
              <ng-template glFilters>
                <label class="master-data-page__toggle" for="components-show-inactive">
                  <p-checkbox
                    inputId="components-show-inactive"
                    [binary]="true"
                    [ngModel]="showInactive()"
                    (onChange)="toggleShowInactive()"
                  />
                  {{ 'common.showInactive' | translate }}
                </label>
              </ng-template>
              <ng-template glCell="calculation" let-c>
                {{ calculationMethodLabel(c.calculationMethod) }}@if (c.sourceEventType) { ({{ sourceEventTypeLabel(c.sourceEventType) }}) }
              </ng-template>
              <ng-template glCell="scope" let-c>
                {{ c.facilityName ?? ('payrollComponents.allFacilities' | translate) }}@if (c.employeeType) { / {{ employeeTypeLabel(c.employeeType) }} }
              </ng-template>
              <ng-template glCell="status" let-c>
                <p-tag [severity]="c.isActive ? 'success' : 'secondary'" [value]="(c.isActive ? 'common.active' : 'common.inactive') | translate" />
              </ng-template>
            </gl-data-table>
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
  private readonly translate = inject(TranslateService);

  protected readonly componentTypes = computed(() => {
    this.translate.currentLang();
    return PAYROLL_COMPONENT_TYPES.map((t) => ({ value: t.value, label: this.translate.instant(`payrollComponents.types.${t.translationKey}`) }));
  });
  protected readonly componentTypeFieldOptions = computed<readonly FieldOption[]>(() => this.componentTypes().map((t) => ({ id: String(t.value), label: t.label })));
  protected readonly calculationMethods = computed(() => {
    this.translate.currentLang();
    return PAYROLL_CALCULATION_METHODS.map((m) => ({ value: m.value, label: this.translate.instant(`payrollComponents.calculationMethods.${m.translationKey}`) }));
  });
  protected readonly calculationMethodFieldOptions = computed<readonly FieldOption[]>(() => this.calculationMethods().map((m) => ({ id: String(m.value), label: m.label })));
  protected readonly sourceEventTypes = computed(() => {
    this.translate.currentLang();
    return PAYROLL_SOURCE_EVENT_TYPES.map((s) => ({ value: s.value, label: this.translate.instant(`payrollComponents.sourceEventTypes.${s.translationKey}`) }));
  });
  protected readonly sourceEventTypeFieldOptions = computed<readonly FieldOption[]>(() => this.sourceEventTypes().map((s) => ({ id: String(s.value), label: s.label })));
  protected readonly sourceEventAmountMethod = PAYROLL_SOURCE_EVENT_AMOUNT_METHOD;
  protected readonly employeeTypes = computed(() => {
    this.translate.currentLang();
    return EMPLOYEE_TYPES.map((e) => ({ value: e.value, label: this.translate.instant(`payrollComponents.employeeTypes.${this.employeeTypeKey(e.name)}`) }));
  });
  protected readonly employeeTypeFieldOptions = computed<readonly FieldOption[]>(() => this.employeeTypes().map((e) => ({ id: String(e.value), label: e.label })));

  protected readonly components = signal<PayrollComponent[]>([]);
  protected readonly facilities = signal<Facility[]>([]);
  protected readonly facilityFieldOptions = computed<readonly FieldOption[]>(() => this.facilities().map((f) => ({ id: f.id, label: f.name })));
  protected readonly creating = signal(false);
  protected readonly showInactive = signal(false);
  protected readonly isSourceEventAmountMethod = signal(false);

  protected readonly columns = computed<DataTableColumn<PayrollComponent>[]>(() => {
    this.translate.currentLang();
    return [
      { key: 'code', header: this.translate.instant('common.code'), alwaysVisible: true, cell: (row) => row.code },
      { key: 'name', header: this.translate.instant('common.name'), cell: (row) => row.name },
      { key: 'type', header: this.translate.instant('common.type'), cell: (row) => this.componentTypeLabel(row.componentType) },
      { key: 'calculation', header: this.translate.instant('payrollComponents.columnCalculation'), exportable: false },
      { key: 'scope', header: this.translate.instant('payrollComponents.columnScope'), exportable: false },
      { key: 'status', header: this.translate.instant('common.status'), exportable: false },
    ];
  });

  protected readonly rowActions = computed<DataTableRowAction<PayrollComponent>[]>(() => {
    this.translate.currentLang();
    return [
      { icon: 'pi pi-ban', label: this.translate.instant('common.deactivate'), visible: (row) => row.isActive, onClick: (row) => this.toggleActive(row) },
      { icon: 'pi pi-check', label: this.translate.instant('common.activate'), visible: (row) => !row.isActive, onClick: (row) => this.toggleActive(row) },
    ];
  });

  private static readonly FIELDS: readonly FieldDefinition[] = [
    { key: 'code', fieldType: 'text', required: true },
    { key: 'name', fieldType: 'text', required: true },
    { key: 'arabicName', fieldType: 'text', props: { dir: 'rtl' } },
    { key: 'componentType', fieldType: 'select', required: true },
    { key: 'calculationMethod', fieldType: 'select', required: true },
    { key: 'sourceEventType', fieldType: 'select' },
    { key: 'rateValue', fieldType: 'number' },
    { key: 'calculationOrder', fieldType: 'number', required: true },
    { key: 'requiresManualAmountPerRun', fieldType: 'checkbox' },
    { key: 'facilityId', fieldType: 'select' },
    { key: 'employeeType', fieldType: 'select' },
    { key: 'minJobGradeLevel', fieldType: 'number' },
  ];

  protected readonly form = buildFormGroup(
    { id: 'payroll-component', fields: PayrollComponentsPage.FIELDS },
    { componentType: '1', calculationMethod: '1', calculationOrder: 1, requiresManualAmountPerRun: false },
  );
  protected readonly formState = trackFormInstanceState(this.form);

  protected readonly formDefinition = computed<FormDefinition>(() => {
    this.translate.currentLang();
    const fields: FieldDefinition[] = [
      { ...PayrollComponentsPage.FIELDS[0], label: this.translate.instant('common.code'), props: { placeholder: this.translate.instant('payrollComponents.codePlaceholder') } },
      { ...PayrollComponentsPage.FIELDS[1], label: this.translate.instant('common.nameEnglish') },
      { ...PayrollComponentsPage.FIELDS[2], label: this.translate.instant('common.nameArabic'), props: { dir: 'rtl' } },
      { ...PayrollComponentsPage.FIELDS[3], label: this.translate.instant('payrollComponents.componentType'), props: { options: this.componentTypeFieldOptions() } },
      { ...PayrollComponentsPage.FIELDS[4], label: this.translate.instant('payrollComponents.calculationMethod'), props: { options: this.calculationMethodFieldOptions() } },
    ];

    if (this.isSourceEventAmountMethod()) {
      fields.push({ ...PayrollComponentsPage.FIELDS[5], label: this.translate.instant('payrollComponents.sourceEventType'), props: { options: this.sourceEventTypeFieldOptions(), placeholder: this.translate.instant('payrollComponents.selectSourceEventPlaceholder') } });
    }

    fields.push(
      { ...PayrollComponentsPage.FIELDS[6], label: this.translate.instant('payrollComponents.rateValue'), props: { placeholder: this.translate.instant('payrollComponents.optionalPlaceholder') } },
      { ...PayrollComponentsPage.FIELDS[7], label: this.translate.instant('payrollComponents.calculationOrder') },
      { ...PayrollComponentsPage.FIELDS[8], label: this.translate.instant('payrollComponents.requiresManualAmount') },
      { ...PayrollComponentsPage.FIELDS[9], label: this.translate.instant('payrollComponents.facilityLabel'), props: { options: this.facilityFieldOptions(), showClear: true, placeholder: this.translate.instant('payrollComponents.allFacilities') } },
      { ...PayrollComponentsPage.FIELDS[10], label: this.translate.instant('payrollComponents.employeeTypeLabel'), props: { options: this.employeeTypeFieldOptions(), showClear: true, placeholder: this.translate.instant('payrollComponents.allEmployeeTypes') } },
      { ...PayrollComponentsPage.FIELDS[11], label: this.translate.instant('payrollComponents.minJobGradeLevel'), props: { placeholder: this.translate.instant('payrollComponents.optionalPlaceholder') } },
    );

    return { id: 'payroll-component', fields };
  });

  constructor() {
    registerDefaultFields(inject(FieldRegistryService));
    this.facilityService.list(null, null, false, 1, 200).subscribe((page) => this.facilities.set([...page.items]));
    this.form.controls['calculationMethod'].valueChanges.subscribe((value) => this.isSourceEventAmountMethod.set(Number(value) === this.sourceEventAmountMethod));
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

    const calculationMethod = Number(value.calculationMethod);

    this.componentService
      .create(
        {
          ...value,
          componentType: Number(value.componentType),
          calculationMethod,
          sourceEventType: calculationMethod === this.sourceEventAmountMethod ? Number(value.sourceEventType) : null,
          employeeType: value.employeeType === null ? null : Number(value.employeeType),
          arabicName: value.arabicName || null,
        },
        crypto.randomUUID(),
      )
      .subscribe({
        next: () => {
          this.toastService.success(this.translate.instant('payrollComponents.toast.created'));
          this.form.reset({ componentType: '1', calculationMethod: '1', calculationOrder: 1, requiresManualAmountPerRun: false });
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

  protected loadComponents(): void {
    this.componentService.list(null, this.showInactive()).subscribe((components) => this.components.set([...components]));
  }
}
