import { ChangeDetectionStrategy, Component, inject, signal } from '@angular/core';
import { FormBuilder, ReactiveFormsModule, Validators } from '@angular/forms';
import { AppShellLayoutComponent, ButtonComponent, InputComponent, ToastService } from '@greenland/his-shared';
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
  imports: [AppShellLayoutComponent, ButtonComponent, InputComponent, ReactiveFormsModule, HrNavComponent],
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
                <label class="master-data-page__field">
                  Component Type <span aria-hidden="true">*</span>
                  <select class="master-data-page__select" formControlName="componentType">
                    @for (t of componentTypes; track t.value) {
                      <option [ngValue]="t.value">{{ t.label }}</option>
                    }
                  </select>
                </label>
                <label class="master-data-page__field">
                  Calculation Method <span aria-hidden="true">*</span>
                  <select class="master-data-page__select" formControlName="calculationMethod">
                    @for (m of calculationMethods; track m.value) {
                      <option [ngValue]="m.value">{{ m.label }}</option>
                    }
                  </select>
                </label>
              </div>

              @if (form.controls.calculationMethod.value === sourceEventAmountMethod) {
                <label class="master-data-page__field">
                  Source Event Type <span aria-hidden="true">*</span>
                  <select class="master-data-page__select" formControlName="sourceEventType">
                    <option [ngValue]="null">Select source event...</option>
                    @for (s of sourceEventTypes; track s.value) {
                      <option [ngValue]="s.value">{{ s.label }}</option>
                    }
                  </select>
                </label>
              }

              <div class="eval-page__row">
                <gl-input label="Rate Value" type="number" formControlName="rateValue" placeholder="optional" />
                <gl-input label="Calculation Order" type="number" formControlName="calculationOrder" [required]="true" />
              </div>

              <label class="master-data-page__toggle">
                <input type="checkbox" formControlName="requiresManualAmountPerRun" />
                Requires manual amount per run
              </label>

              <label class="master-data-page__field">
                Facility (blank = all facilities)
                <select class="master-data-page__select" formControlName="facilityId">
                  <option [ngValue]="null">All facilities</option>
                  @for (f of facilities(); track f.id) {
                    <option [ngValue]="f.id">{{ f.name }}</option>
                  }
                </select>
              </label>

              <div class="eval-page__row">
                <label class="master-data-page__field">
                  Employee Type (blank = all)
                  <select class="master-data-page__select" formControlName="employeeType">
                    <option [ngValue]="null">All employee types</option>
                    @for (et of employeeTypes; track et.value) {
                      <option [ngValue]="et.value">{{ et.label }}</option>
                    }
                  </select>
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
              <label class="master-data-page__toggle">
                <input type="checkbox" [checked]="showInactive()" (change)="toggleShowInactive()" />
                Show inactive
              </label>
            </div>

            @if (components().length === 0) {
              <p class="master-data-page__empty">No payroll components yet.</p>
            } @else {
              <div class="master-data-page__table-wrap">
                <table class="master-data-page__table">
                  <thead>
                    <tr>
                      <th>Code</th>
                      <th>Name</th>
                      <th>Type</th>
                      <th>Calculation</th>
                      <th>Scope</th>
                      <th>Status</th>
                      <th class="master-data-page__actions-col">Actions</th>
                    </tr>
                  </thead>
                  <tbody>
                    @for (c of components(); track c.id) {
                      <tr>
                        <td class="master-data-page__code">{{ c.code }}</td>
                        <td>{{ c.name }}</td>
                        <td>{{ c.componentType }}</td>
                        <td>{{ c.calculationMethod }}@if (c.sourceEventType) { ({{ c.sourceEventType }}) }</td>
                        <td>{{ c.facilityName ?? 'All facilities' }}@if (c.employeeType) { / {{ c.employeeType }} }</td>
                        <td>{{ c.isActive ? 'Active' : 'Inactive' }}</td>
                        <td class="master-data-page__actions-col">
                          <gl-button variant="ghost" (pressed)="toggleActive(c)">{{ c.isActive ? 'Deactivate' : 'Activate' }}</gl-button>
                        </td>
                      </tr>
                    }
                  </tbody>
                </table>
              </div>
            }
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

  protected readonly componentTypes = PAYROLL_COMPONENT_TYPES;
  protected readonly calculationMethods = PAYROLL_CALCULATION_METHODS;
  protected readonly sourceEventTypes = PAYROLL_SOURCE_EVENT_TYPES;
  protected readonly sourceEventAmountMethod = PAYROLL_SOURCE_EVENT_AMOUNT_METHOD;
  protected readonly employeeTypes = EMPLOYEE_TYPES;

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
