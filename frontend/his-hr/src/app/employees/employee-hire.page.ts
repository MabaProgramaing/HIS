import { ChangeDetectionStrategy, Component, computed, inject, signal } from '@angular/core';
import { Router } from '@angular/router';
import { FormBuilder, ReactiveFormsModule, Validators } from '@angular/forms';
import { AppShellLayoutComponent, ButtonComponent, InputComponent, ToastService } from '@greenland/his-shared';
import { SelectModule } from 'primeng/select';
import { TranslatePipe, TranslateService } from '@ngx-translate/core';
import { HrNavComponent } from '../shared/hr-nav.component';
import { Facility } from '../facilities/facility.models';
import { FacilityService } from '../facilities/facility.service';
import { OrgUnit } from '../org-units/org-unit.models';
import { OrgUnitService } from '../org-units/org-unit.service';
import { Position } from '../positions/position.models';
import { PositionService } from '../positions/position.service';
import { Employee, EMPLOYEE_TYPES, GENDERS } from './employee.models';
import { EmployeeService } from './employee.service';

@Component({
  selector: 'his-hr-employee-hire-page',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [AppShellLayoutComponent, ButtonComponent, InputComponent, ReactiveFormsModule, SelectModule, HrNavComponent, TranslatePipe],
  template: `
    <gl-app-shell-layout [showThemeToggle]="true">
      <div gl-sidebar-nav>
        <his-hr-nav />
      </div>

      <div class="employee-hire">
        <h1>{{ 'employees.hire.title' | translate }}</h1>

        <form [formGroup]="form" (ngSubmit)="save()" class="employee-hire__card">
          <div class="employee-hire__section-title">{{ 'employees.sections.identification' | translate }}</div>

          <div class="employee-hire__row">
            <gl-input
              [label]="'employees.fields.employeeNumber' | translate"
              formControlName="employeeNumber"
              [required]="true"
              placeholder="e.g. EMP-000123"
            />
            <label class="employee-hire__field" for="emp-gender-1">
              {{ 'employees.fields.gender' | translate }} <span class="employee-hire__required" aria-hidden="true">*</span>
              <p-select
                inputId="emp-gender-1"
                formControlName="gender"
                [options]="genderOptions()"
                optionLabel="label"
                optionValue="value"
                fluid
              />
            </label>
          </div>

          <div class="employee-hire__row">
            <gl-input [label]="'employees.fields.firstName' | translate" formControlName="firstName" [required]="true" />
            <gl-input [label]="'employees.fields.lastName' | translate" formControlName="lastName" [required]="true" />
          </div>

          <div class="employee-hire__row">
            <gl-input [label]="'employees.fields.middleName' | translate" formControlName="middleName" />
            <gl-input [label]="'employees.fields.arabicFullName' | translate" formControlName="arabicFullName" dir="rtl" />
          </div>

          <div class="employee-hire__row">
            <gl-input [label]="'employees.fields.preferredName' | translate" formControlName="preferredName" />
            <gl-input
              type="date"
              [label]="'employees.fields.dateOfBirth' | translate"
              formControlName="dateOfBirth"
              [required]="true"
              placeholder="YYYY-MM-DD"
            />
          </div>

          <div class="employee-hire__row">
            <gl-input [label]="'employees.fields.nationality' | translate" formControlName="nationality" />
            <gl-input [label]="'employees.fields.nationalId' | translate" formControlName="nationalId" />
          </div>

          <div class="employee-hire__row">
            <gl-input [label]="'employees.fields.passportNumber' | translate" formControlName="passportNumber" />
            <gl-input [label]="'employees.fields.maritalStatus' | translate" formControlName="maritalStatus" placeholder="e.g. Single" />
          </div>

          <div class="employee-hire__section-title">{{ 'employees.sections.contact' | translate }}</div>

          <div class="employee-hire__row">
            <gl-input [label]="'employees.fields.phone' | translate" formControlName="phoneNumber" />
            <gl-input [label]="'employees.fields.mobile' | translate" formControlName="mobileNumber" />
          </div>

          <div class="employee-hire__row">
            <gl-input [label]="'employees.fields.personalEmail' | translate" formControlName="personalEmail" type="email" />
            <gl-input [label]="'employees.fields.workEmail' | translate" formControlName="workEmail" type="email" />
          </div>

          <div class="employee-hire__row">
            <gl-input [label]="'common.address' | translate" formControlName="addressLine" />
            <gl-input [label]="'common.city' | translate" formControlName="city" />
          </div>

          <div class="employee-hire__row">
            <gl-input [label]="'common.country' | translate" formControlName="country" />
          </div>

          <div class="employee-hire__section-title">{{ 'employees.sections.employment' | translate }}</div>

          <div class="employee-hire__row">
            <gl-input
              type="date"
              [label]="'employees.fields.hireDate' | translate"
              formControlName="hireDate"
              [required]="true"
              placeholder="YYYY-MM-DD"
            />
            <label class="employee-hire__field" for="emp-employeeType-2">
              {{ 'employees.fields.employeeType' | translate }} <span class="employee-hire__required" aria-hidden="true">*</span>
              <p-select
                inputId="emp-employeeType-2"
                formControlName="employeeType"
                [options]="employeeTypeOptions()"
                optionLabel="label"
                optionValue="value"
                fluid
              />
            </label>
          </div>

          <div class="employee-hire__row">
            <label class="employee-hire__field" for="emp-facilityId-3">
              {{ 'common.facility' | translate }} <span class="employee-hire__required" aria-hidden="true">*</span>
              <p-select
                inputId="emp-facilityId-3"
                formControlName="facilityId"
                [options]="facilities()"
                optionLabel="name"
                optionValue="id"
                [placeholder]="'employees.placeholders.selectFacility' | translate"
                fluid
              />
            </label>
            <label class="employee-hire__field" for="emp-orgUnitId-4">
              {{ 'employees.fields.orgUnit' | translate }} <span class="employee-hire__required" aria-hidden="true">*</span>
              <p-select
                inputId="emp-orgUnitId-4"
                formControlName="orgUnitId"
                [options]="orgUnits()"
                optionLabel="name"
                optionValue="id"
                [placeholder]="'employees.placeholders.selectOrgUnit' | translate"
                fluid
              />
            </label>
          </div>

          <div class="employee-hire__row">
            <label class="employee-hire__field" for="employee-hire-position">
              {{ 'employees.fields.position' | translate }} <span class="employee-hire__required" aria-hidden="true">*</span>
              <p-select
                inputId="employee-hire-position"
                formControlName="positionId"
                [options]="positionOptions()"
                optionLabel="label"
                optionValue="value"
                [placeholder]="'employees.placeholders.selectPosition' | translate"
                [filter]="true"
                fluid
              />
            </label>
            <gl-input [label]="'employees.fields.fte' | translate" formControlName="fte" type="number" [required]="true" placeholder="1.0" />
          </div>

          <div class="employee-hire__row">
            <label class="employee-hire__field" for="emp-managerId-5">
              {{ 'employees.fields.manager' | translate }}
              <p-select
                inputId="emp-managerId-5"
                formControlName="managerId"
                [options]="managers()"
                optionLabel="fullName"
                optionValue="id"
                [placeholder]="'employees.placeholders.noneOption' | translate"
                [showClear]="true"
                fluid
              />
            </label>
          </div>

          <div class="employee-hire__actions">
            <gl-button variant="secondary" (pressed)="cancel()">{{ 'common.cancel' | translate }}</gl-button>
            <gl-button [loading]="saving()" [disabled]="form.invalid" (pressed)="save()">{{ 'employees.hire.submit' | translate }}</gl-button>
          </div>
        </form>
      </div>
    </gl-app-shell-layout>
  `,
  styleUrl: './employee-hire.page.scss',
})
export class EmployeeHirePage {
  private readonly employeeService = inject(EmployeeService);
  private readonly facilityService = inject(FacilityService);
  private readonly orgUnitService = inject(OrgUnitService);
  private readonly positionService = inject(PositionService);
  private readonly toastService = inject(ToastService);
  private readonly router = inject(Router);
  private readonly formBuilder = inject(FormBuilder);
  private readonly translate = inject(TranslateService);

  protected readonly genderOptions = computed(() => {
    this.translate.currentLang();
    return GENDERS.map((g) => ({ value: g.value, label: this.translate.instant(`employees.types.genders.${this.typeKey(g.name)}`) }));
  });
  protected readonly employeeTypeOptions = computed(() => {
    this.translate.currentLang();
    return EMPLOYEE_TYPES.map((t) => ({
      value: t.value,
      label: this.translate.instant(`employees.types.employeeTypes.${this.typeKey(t.name)}`),
    }));
  });
  protected readonly facilities = signal<Facility[]>([]);
  protected readonly orgUnits = signal<OrgUnit[]>([]);
  protected readonly vacantPositions = signal<Position[]>([]);
  protected readonly positionOptions = computed(() =>
    this.vacantPositions().map((p) => ({ label: `${p.code} — ${p.jobName}`, value: p.id })),
  );
  protected readonly managers = signal<Employee[]>([]);
  protected readonly saving = signal(false);

  protected readonly form = this.formBuilder.nonNullable.group({
    employeeNumber: ['', Validators.required],
    firstName: ['', Validators.required],
    lastName: ['', Validators.required],
    middleName: [''],
    gender: [1, Validators.required],
    dateOfBirth: ['', Validators.required],
    arabicFullName: [''],
    preferredName: [''],
    nationality: [''],
    nationalId: [''],
    passportNumber: [''],
    maritalStatus: [''],
    phoneNumber: [''],
    mobileNumber: [''],
    personalEmail: ['', Validators.email],
    workEmail: ['', Validators.email],
    addressLine: [''],
    city: [''],
    country: [''],
    hireDate: ['', Validators.required],
    employeeType: [1, Validators.required],
    facilityId: [null as string | null, Validators.required],
    orgUnitId: [null as string | null, Validators.required],
    positionId: [null as string | null, Validators.required],
    fte: [1.0, [Validators.required, Validators.min(0.01), Validators.max(1)]],
    managerId: [null as string | null],
  });

  constructor() {
    this.facilityService.list(null, null, false, 1, 200).subscribe((page) => this.facilities.set([...page.items]));
    this.employeeService.list(null, null, null, false, 1, 200).subscribe((page) => this.managers.set([...page.items]));

    this.form.controls.facilityId.valueChanges.subscribe((facilityId) => this.onFacilityChange(facilityId));
    this.form.controls.orgUnitId.valueChanges.subscribe((orgUnitId) => this.onOrgUnitChange(orgUnitId));
  }

  private typeKey(name: string): string {
    return name.charAt(0).toLowerCase() + name.slice(1);
  }

  private onFacilityChange(facilityId: string | null): void {
    this.form.controls.orgUnitId.setValue(null);
    this.orgUnits.set([]);
    this.vacantPositions.set([]);

    if (facilityId) {
      this.orgUnitService.list(facilityId, null, false, 1, 200).subscribe((page) => this.orgUnits.set([...page.items]));
    }
  }

  private onOrgUnitChange(orgUnitId: string | null): void {
    this.form.controls.positionId.setValue(null);
    this.vacantPositions.set([]);

    const facilityId = this.form.controls.facilityId.value;

    if (orgUnitId && facilityId) {
      this.positionService.list(facilityId, orgUnitId, 'Vacant', null, false, 1, 200).subscribe((page) => {
        this.vacantPositions.set([...page.items]);
      });
    }
  }

  protected cancel(): void {
    this.router.navigate(['/employees']);
  }

  protected save(): void {
    if (this.form.invalid) {
      return;
    }

    const value = this.form.getRawValue();

    if (value.positionId === null) {
      return;
    }

    this.saving.set(true);

    this.employeeService
      .hire(
        {
          employeeNumber: value.employeeNumber,
          firstName: value.firstName,
          lastName: value.lastName,
          middleName: value.middleName || null,
          gender: value.gender,
          dateOfBirth: value.dateOfBirth,
          hireDate: value.hireDate,
          employeeType: value.employeeType,
          positionId: value.positionId,
          fte: value.fte,
          managerId: value.managerId,
          arabicFullName: value.arabicFullName || null,
          preferredName: value.preferredName || null,
          nationality: value.nationality || null,
          nationalId: value.nationalId || null,
          passportNumber: value.passportNumber || null,
          maritalStatus: value.maritalStatus || null,
          phoneNumber: value.phoneNumber || null,
          mobileNumber: value.mobileNumber || null,
          personalEmail: value.personalEmail || null,
          workEmail: value.workEmail || null,
          addressLine: value.addressLine || null,
          city: value.city || null,
          country: value.country || null,
        },
        crypto.randomUUID(),
      )
      .subscribe({
        next: () => {
          this.toastService.success(this.translate.instant('employees.toast.hired'));
          this.router.navigate(['/employees']);
        },
        error: () => {
          this.toastService.error(this.translate.instant('employees.toast.hireFailed'));
          this.saving.set(false);
        },
      });
  }
}
