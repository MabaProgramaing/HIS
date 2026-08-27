import { ChangeDetectionStrategy, Component, inject, signal } from '@angular/core';
import { FormBuilder, ReactiveFormsModule, Validators } from '@angular/forms';
import { AppShellLayoutComponent, ButtonComponent, InputComponent, ToastService } from '@greenland/his-shared';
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
  ],
  template: `
    <gl-app-shell-layout>
      <div gl-sidebar-nav>
        <his-hr-nav />
      </div>

      <div class="master-data-page">
        <h1>Payroll Components</h1>

        <div class="master-data-page__grid">
          <section class="master-data-page__card">
            <h2 class="master-data-page__card-title">New Payroll Component</h2>

            <form [formGroup]="form" (ngSubmit)="create()" class="master-data-page__form">
              <gl-input label="Code" formControlName="code" [required]="true" placeholder="e.g. BASIC" />
              <gl-input label="Name (English)" formControlName="name" [required]="true" />
              <gl-input label="Name (Arabic)" formControlName="arabicName" dir="rtl" />

              <div class="eval-page__row">
                <label class="master-data-page__field" for="component-type">
                  Component Type <span aria-hidden="true">*</span>
                  <p-select
                    inputId="component-type"
                    formControlName="componentType"
                    [options]="componentTypes"
                    optionLabel="label"
                    optionValue="value"
                    fluid
                  />
                </label>
                <label class="master-data-page__field" for="component-calculation-method">
                  Calculation Method <span aria-hidden="true">*</span>
                  <p-select
                    inputId="component-calculation-method"
                    formControlName="calculationMethod"
                    [options]="calculationMethods"
                    optionLabel="label"
                    optionValue="value"
                    fluid
                  />
                </label>
              </div>

              @if (form.controls.calculationMethod.value === sourceEventAmountMethod) {
                <label class="master-data-page__field" for="component-source-event">
                  Source Event Type <span aria-hidden="true">*</span>
                  <p-select
                    inputId="component-source-event"
                    formControlName="sourceEventType"
                    [options]="sourceEventTypes"
                    optionLabel="label"
                    optionValue="value"
                    placeholder="Select source event..."
                    fluid
                  />
                </label>
              }

              <div class="eval-page__row">
                <gl-input label="Rate Value" type="number" formControlName="rateValue" placeholder="optional" />
                <gl-input label="Calculation Order" type="number" formControlName="calculationOrder" [required]="true" />
              </div>

              <label class="master-data-page__toggle" for="component-manual-amount">
                <p-checkbox inputId="component-manual-amount" [binary]="true" formControlName="requiresManualAmountPerRun" />
                Requires manual amount per run
              </label>

              <label class="master-data-page__field" for="component-facility">
                Facility (blank = all facilities)
                <p-select
                  inputId="component-facility"
                  formControlName="facilityId"
                  [options]="facilities()"
                  optionLabel="name"
                  optionValue="id"
                  placeholder="All facilities"
                  [showClear]="true"
                  fluid
                />
              </label>

              <div class="eval-page__row">
                <label class="master-data-page__field" for="component-employee-type">
                  Employee Type (blank = all)
                  <p-select
                    inputId="component-employee-type"
                    formControlName="employeeType"
                    [options]="employeeTypes"
                    optionLabel="label"
                    optionValue="value"
                    placeholder="All employee types"
                    [showClear]="true"
                    fluid
                  />
                </label>
                <gl-input label="Min Job Grade Level" type="number" formControlName="minJobGradeLevel" placeholder="optional" />
              </div>

              <div class="master-data-page__form-actions">
                <gl-button [loading]="creating()" [disabled]="form.invalid" (pressed)="create()">Add Component</gl-button>
              </div>
            </form>
          </section>

          <section class="master-data-page__card">
            <div class="master-data-page__card-header">
              <h2 class="master-data-page__card-title">Components</h2>
              <label class="master-data-page__toggle" for="components-show-inactive">
                <p-checkbox
                  inputId="components-show-inactive"
                  [binary]="true"
                  [ngModel]="showInactive()"
                  (onChange)="toggleShowInactive()"
                />
                Show inactive
              </label>
            </div>

            <p-table [value]="components()" [rowHover]="true">
              <ng-template #header>
                <tr>
                  <th>Code</th>
                  <th>Name</th>
                  <th>Type</th>
                  <th>Calculation</th>
                  <th>Scope</th>
                  <th>Status</th>
                  <th class="master-data-page__actions-col">Actions</th>
                </tr>
              </ng-template>
              <ng-template #body let-c>
                <tr>
                  <td class="master-data-page__code">{{ c.code }}</td>
                  <td>{{ c.name }}</td>
                  <td>{{ c.componentType }}</td>
                  <td>{{ c.calculationMethod }}@if (c.sourceEventType) { ({{ c.sourceEventType }}) }</td>
                  <td>{{ c.facilityName ?? 'All facilities' }}@if (c.employeeType) { / {{ c.employeeType }} }</td>
                  <td><p-tag [severity]="c.isActive ? 'success' : 'secondary'" [value]="c.isActive ? 'Active' : 'Inactive'" /></td>
                  <td class="master-data-page__actions-col">
                    <gl-button variant="ghost" (pressed)="toggleActive(c)">{{ c.isActive ? 'Deactivate' : 'Activate' }}</gl-button>
                  </td>
                </tr>
              </ng-template>
              <ng-template #emptymessage>
                <tr><td colspan="7" class="master-data-page__empty">No payroll components yet.</td></tr>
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

  protected readonly componentTypes = [...PAYROLL_COMPONENT_TYPES];
  protected readonly calculationMethods = [...PAYROLL_CALCULATION_METHODS];
  protected readonly sourceEventTypes = [...PAYROLL_SOURCE_EVENT_TYPES];
  protected readonly sourceEventAmountMethod = PAYROLL_SOURCE_EVENT_AMOUNT_METHOD;
  protected readonly employeeTypes = [...EMPLOYEE_TYPES];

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
          this.toastService.success('Payroll component created.');
          this.form.reset({ componentType: 1, calculationMethod: 1, calculationOrder: 1, requiresManualAmountPerRun: false });
          this.creating.set(false);
          this.loadComponents();
        },
        error: () => {
          this.toastService.error('Failed to create payroll component.');
          this.creating.set(false);
        },
      });
  }

  protected toggleActive(component: PayrollComponent): void {
    const nextActive = !component.isActive;

    this.componentService.setActive(component.id, nextActive).subscribe({
      next: () => {
        this.toastService.success(nextActive ? 'Component activated.' : 'Component deactivated.');
        this.loadComponents();
      },
      error: () => this.toastService.error('Failed to update component status.'),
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
