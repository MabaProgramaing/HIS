import { ChangeDetectionStrategy, Component, computed, inject, signal } from '@angular/core';
import { ActivatedRoute, Router } from '@angular/router';
import { FormBuilder, ReactiveFormsModule, Validators } from '@angular/forms';
import { AppShellLayoutComponent, ButtonComponent, InputComponent, ToastService } from '@greenland/his-shared';
import { TranslatePipe, TranslateService } from '@ngx-translate/core';
import { HrNavComponent } from '../shared/hr-nav.component';
import { Facility } from '../facilities/facility.models';
import { FacilityService } from '../facilities/facility.service';
import { OrgUnit } from '../org-units/org-unit.models';
import { OrgUnitService } from '../org-units/org-unit.service';
import { Position } from '../positions/position.models';
import { PositionService } from '../positions/position.service';
import { OffboardingCase } from '../offboarding-cases/offboarding-cases.models';
import { OffboardingCaseService } from '../offboarding-cases/offboarding-cases.service';
import { Employee, EMPLOYEE_TYPES, GENDERS } from './employee.models';
import { EmployeeService } from './employee.service';

@Component({
  selector: 'his-hr-employee-rehire-page',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [AppShellLayoutComponent, ButtonComponent, InputComponent, ReactiveFormsModule, HrNavComponent, TranslatePipe],
  template: `
    <gl-app-shell-layout [showThemeToggle]="true">
      <div gl-sidebar-nav>
        <his-hr-nav />
      </div>

      <div class="employee-hire">
        @if (previousEmployee(); as prev) {
          <h1>{{ 'employees.rehire.title' | translate: { name: prev.fullName } }}</h1>
          <p class="employee-hire__field">
            {{ 'employees.rehire.previously' | translate }} {{ prev.employeeNumber }} · {{ prev.currentJobName }}
          </p>

          @if (lastClosedCase(); as lastCase) {
            @if (lastCase.rehireEligible === false && !overrideIneligibilityInput) {
              <p class="employee-hire__field">
                <strong>{{ 'employees.rehire.notEligible' | translate }}</strong> {{ 'employees.rehire.atClosure' | translate }}
                @if (lastCase.rehireNotes) { ({{ lastCase.rehireNotes }}) }. {{ 'employees.rehire.checkOverride' | translate }}
              </p>
            } @else if (lastCase.rehireEligible === true) {
              <p class="employee-hire__field">{{ 'employees.rehire.eligibleMessage' | translate }}</p>
            }
          } @else {
            <p class="employee-hire__field">{{ 'employees.rehire.noClosedCase' | translate }}</p>
          }
        }

        <form [formGroup]="form" (ngSubmit)="save()" class="employee-hire__card">
          <div class="employee-hire__section-title">{{ 'employees.sections.identification' | translate }}</div>

          <div class="employee-hire__row">
            <gl-input
              [label]="'employees.fields.employeeNumber' | translate"
              formControlName="employeeNumber"
              [required]="true"
              placeholder="e.g. EMP-000123"
            />
            <label class="employee-hire__field">
              {{ 'employees.fields.gender' | translate }} <span class="employee-hire__required" aria-hidden="true">*</span>
              <select class="employee-hire__select" formControlName="gender">
                @for (g of genderOptions(); track g.value) {
                  <option [ngValue]="g.value">{{ g.label }}</option>
                }
              </select>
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
            <label class="employee-hire__field">
              {{ 'employees.fields.employeeType' | translate }} <span class="employee-hire__required" aria-hidden="true">*</span>
              <select class="employee-hire__select" formControlName="employeeType">
                @for (t of employeeTypeOptions(); track t.value) {
                  <option [ngValue]="t.value">{{ t.label }}</option>
                }
              </select>
            </label>
          </div>

          <div class="employee-hire__row">
            <label class="employee-hire__field">
              {{ 'common.facility' | translate }} <span class="employee-hire__required" aria-hidden="true">*</span>
              <select class="employee-hire__select" formControlName="facilityId">
                <option [ngValue]="null">{{ 'employees.placeholders.selectFacility' | translate }}</option>
                @for (facility of facilities(); track facility.id) {
                  <option [ngValue]="facility.id">{{ facility.name }}</option>
                }
              </select>
            </label>
            <label class="employee-hire__field">
              {{ 'employees.fields.orgUnit' | translate }} <span class="employee-hire__required" aria-hidden="true">*</span>
              <select class="employee-hire__select" formControlName="orgUnitId">
                <option [ngValue]="null">{{ 'employees.placeholders.selectOrgUnit' | translate }}</option>
                @for (unit of orgUnits(); track unit.id) {
                  <option [ngValue]="unit.id">{{ unit.name }}</option>
                }
              </select>
            </label>
          </div>

          <div class="employee-hire__row">
            <label class="employee-hire__field">
              {{ 'employees.fields.position' | translate }} <span class="employee-hire__required" aria-hidden="true">*</span>
              <select class="employee-hire__select" formControlName="positionId">
                <option [ngValue]="null">{{ 'employees.placeholders.selectPosition' | translate }}</option>
                @for (position of vacantPositions(); track position.id) {
                  <option [ngValue]="position.id">{{ position.code }} — {{ position.jobName }}</option>
                }
              </select>
            </label>
            <gl-input [label]="'employees.fields.fte' | translate" formControlName="fte" type="number" [required]="true" placeholder="1.0" />
          </div>

          <div class="employee-hire__row">
            <label class="employee-hire__field">
              {{ 'employees.fields.manager' | translate }}
              <select class="employee-hire__select" formControlName="managerId">
                <option [ngValue]="null">{{ 'employees.placeholders.noneOption' | translate }}</option>
                @for (employee of managers(); track employee.id) {
                  <option [ngValue]="employee.id">{{ employee.fullName }}</option>
                }
              </select>
            </label>
          </div>

          <div class="employee-hire__section-title">{{ 'employees.sections.eligibility' | translate }}</div>

          <label class="employee-hire__checkbox">
            <input type="checkbox" formControlName="overrideIneligibility" />
            {{ 'employees.rehire.overrideCheckbox' | translate }}
          </label>

          <div class="employee-hire__actions">
            <gl-button variant="secondary" (pressed)="cancel()">{{ 'common.cancel' | translate }}</gl-button>
            <gl-button [loading]="saving()" [disabled]="form.invalid" (pressed)="save()">{{ 'employees.rehire.submit' | translate }}</gl-button>
          </div>
        </form>
      </div>
    </gl-app-shell-layout>
  `,
  styleUrl: './employee-hire.page.scss',
})
export class EmployeeRehirePage {
  private readonly employeeService = inject(EmployeeService);
  private readonly facilityService = inject(FacilityService);
  private readonly orgUnitService = inject(OrgUnitService);
  private readonly positionService = inject(PositionService);
  private readonly offboardingCaseService = inject(OffboardingCaseService);
  private readonly toastService = inject(ToastService);
  private readonly router = inject(Router);
  private readonly route = inject(ActivatedRoute);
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
  protected readonly previousEmployee = signal<Employee | null>(null);
  protected readonly lastClosedCase = signal<OffboardingCase | null>(null);
  protected readonly facilities = signal<Facility[]>([]);
  protected readonly orgUnits = signal<OrgUnit[]>([]);
  protected readonly vacantPositions = signal<Position[]>([]);
  protected readonly managers = signal<Employee[]>([]);
  protected readonly saving = signal(false);

  private readonly previousEmployeeId: string;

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
    overrideIneligibility: [false],
  });

  protected get overrideIneligibilityInput(): boolean {
    return this.form.controls.overrideIneligibility.value;
  }

  constructor() {
    this.previousEmployeeId = this.route.snapshot.paramMap.get('id') as string;

    this.facilityService.list(null, null, false, 1, 200).subscribe((page) => this.facilities.set([...page.items]));
    this.employeeService.list(null, null, null, false, 1, 200).subscribe((page) => this.managers.set([...page.items]));

    this.form.controls.facilityId.valueChanges.subscribe((facilityId) => this.onFacilityChange(facilityId));
    this.form.controls.orgUnitId.valueChanges.subscribe((orgUnitId) => this.onOrgUnitChange(orgUnitId));

    this.employeeService.getById(this.previousEmployeeId).subscribe((employee) => {
      this.previousEmployee.set(employee);

      this.form.patchValue({
        firstName: employee.firstName,
        lastName: employee.lastName,
        middleName: employee.middleName ?? '',
        gender: GENDERS.find((g) => g.name === employee.gender)?.value ?? 1,
        dateOfBirth: employee.dateOfBirth,
        arabicFullName: employee.arabicFullName ?? '',
        preferredName: employee.preferredName ?? '',
        nationality: employee.nationality ?? '',
        nationalId: employee.nationalId ?? '',
        passportNumber: employee.passportNumber ?? '',
        maritalStatus: employee.maritalStatus ?? '',
        phoneNumber: employee.phoneNumber ?? '',
        mobileNumber: employee.mobileNumber ?? '',
        personalEmail: employee.personalEmail ?? '',
        workEmail: employee.workEmail ?? '',
        addressLine: employee.addressLine ?? '',
        city: employee.city ?? '',
        country: employee.country ?? '',
      });
    });

    this.offboardingCaseService.list(this.previousEmployeeId, 7 /* Closed */, 1, 1).subscribe((page) => {
      this.lastClosedCase.set(page.items[0] ?? null);
    });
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
    this.router.navigate(['/employees', this.previousEmployeeId]);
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
      .rehire(
        {
          previousEmployeeId: this.previousEmployeeId,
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
          overrideIneligibility: value.overrideIneligibility,
        },
        crypto.randomUUID(),
      )
      .subscribe({
        next: (result) => {
          this.toastService.success(this.translate.instant('employees.toast.rehired'));
          this.saving.set(false);
          this.router.navigate(['/employees', result.id]);
        },
        error: () => {
          this.toastService.error(this.translate.instant('employees.toast.rehireFailed'));
          this.saving.set(false);
        },
      });
  }
}
