import { ChangeDetectionStrategy, Component, inject, signal } from '@angular/core';
import { ActivatedRoute, Router } from '@angular/router';
import { FormBuilder, ReactiveFormsModule, Validators } from '@angular/forms';
import { AppShellLayoutComponent, ButtonComponent, InputComponent, ToastService } from '@greenland/his-shared';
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
  imports: [AppShellLayoutComponent, ButtonComponent, InputComponent, ReactiveFormsModule, HrNavComponent],
  template: `
    <gl-app-shell-layout>
      <div gl-sidebar-nav>
        <his-hr-nav />
      </div>

      <div class="employee-hire">
        @if (previousEmployee(); as prev) {
          <h1>Rehire {{ prev.fullName }}</h1>
          <p class="employee-hire__field">Previously {{ prev.employeeNumber }} · {{ prev.currentJobName }}</p>

          @if (lastClosedCase(); as lastCase) {
            @if (lastCase.rehireEligible === false && !overrideIneligibilityInput) {
              <p class="employee-hire__field">
                <strong>Not marked rehire-eligible</strong> at closure of the previous case
                @if (lastCase.rehireNotes) { ({{ lastCase.rehireNotes }}) }. Check "Override ineligibility" below to proceed anyway.
              </p>
            } @else if (lastCase.rehireEligible === true) {
              <p class="employee-hire__field">Marked rehire-eligible at closure of the previous case.</p>
            }
          } @else {
            <p class="employee-hire__field">No closed offboarding case found for this employee — override will be required.</p>
          }
        }

        <form [formGroup]="form" (ngSubmit)="save()" class="employee-hire__card">
          <div class="employee-hire__section-title">Identification</div>

          <div class="employee-hire__row">
            <gl-input label="Employee Number" formControlName="employeeNumber" [required]="true" placeholder="e.g. EMP-000123" />
            <label class="employee-hire__field">
              Gender <span class="employee-hire__required" aria-hidden="true">*</span>
              <select class="employee-hire__select" formControlName="gender">
                @for (g of genders; track g.value) {
                  <option [ngValue]="g.value">{{ g.label }}</option>
                }
              </select>
            </label>
          </div>

          <div class="employee-hire__row">
            <gl-input label="First Name" formControlName="firstName" [required]="true" />
            <gl-input label="Last Name" formControlName="lastName" [required]="true" />
          </div>

          <div class="employee-hire__row">
            <gl-input label="Middle Name" formControlName="middleName" />
            <gl-input label="Full Name (Arabic)" formControlName="arabicFullName" dir="rtl" />
          </div>

          <div class="employee-hire__row">
            <gl-input label="Preferred Name" formControlName="preferredName" />
            <gl-input type="date" label="Date of Birth" formControlName="dateOfBirth" [required]="true" placeholder="YYYY-MM-DD" />
          </div>

          <div class="employee-hire__row">
            <gl-input label="Nationality" formControlName="nationality" />
            <gl-input label="National ID" formControlName="nationalId" />
          </div>

          <div class="employee-hire__row">
            <gl-input label="Passport Number" formControlName="passportNumber" />
            <gl-input label="Marital Status" formControlName="maritalStatus" placeholder="e.g. Single" />
          </div>

          <div class="employee-hire__section-title">Contact</div>

          <div class="employee-hire__row">
            <gl-input label="Phone" formControlName="phoneNumber" />
            <gl-input label="Mobile" formControlName="mobileNumber" />
          </div>

          <div class="employee-hire__row">
            <gl-input label="Personal Email" formControlName="personalEmail" type="email" />
            <gl-input label="Work Email" formControlName="workEmail" type="email" />
          </div>

          <div class="employee-hire__row">
            <gl-input label="Address" formControlName="addressLine" />
            <gl-input label="City" formControlName="city" />
          </div>

          <div class="employee-hire__row">
            <gl-input label="Country" formControlName="country" />
          </div>

          <div class="employee-hire__section-title">Employment</div>

          <div class="employee-hire__row">
            <gl-input type="date" label="Hire Date" formControlName="hireDate" [required]="true" placeholder="YYYY-MM-DD" />
            <label class="employee-hire__field">
              Employee Type <span class="employee-hire__required" aria-hidden="true">*</span>
              <select class="employee-hire__select" formControlName="employeeType">
                @for (t of employeeTypes; track t.value) {
                  <option [ngValue]="t.value">{{ t.label }}</option>
                }
              </select>
            </label>
          </div>

          <div class="employee-hire__row">
            <label class="employee-hire__field">
              Facility <span class="employee-hire__required" aria-hidden="true">*</span>
              <select class="employee-hire__select" formControlName="facilityId">
                <option [ngValue]="null">Select facility...</option>
                @for (facility of facilities(); track facility.id) {
                  <option [ngValue]="facility.id">{{ facility.name }}</option>
                }
              </select>
            </label>
            <label class="employee-hire__field">
              Org Unit <span class="employee-hire__required" aria-hidden="true">*</span>
              <select class="employee-hire__select" formControlName="orgUnitId">
                <option [ngValue]="null">Select org unit...</option>
                @for (unit of orgUnits(); track unit.id) {
                  <option [ngValue]="unit.id">{{ unit.name }}</option>
                }
              </select>
            </label>
          </div>

          <div class="employee-hire__row">
            <label class="employee-hire__field">
              Position (vacant) <span class="employee-hire__required" aria-hidden="true">*</span>
              <select class="employee-hire__select" formControlName="positionId">
                <option [ngValue]="null">Select position...</option>
                @for (position of vacantPositions(); track position.id) {
                  <option [ngValue]="position.id">{{ position.code }} — {{ position.jobName }}</option>
                }
              </select>
            </label>
            <gl-input label="FTE" formControlName="fte" type="number" [required]="true" placeholder="1.0" />
          </div>

          <div class="employee-hire__row">
            <label class="employee-hire__field">
              Manager
              <select class="employee-hire__select" formControlName="managerId">
                <option [ngValue]="null">— (none)</option>
                @for (employee of managers(); track employee.id) {
                  <option [ngValue]="employee.id">{{ employee.fullName }}</option>
                }
              </select>
            </label>
          </div>

          <div class="employee-hire__section-title">Eligibility</div>

          <label class="employee-hire__checkbox">
            <input type="checkbox" formControlName="overrideIneligibility" />
            Override ineligibility (rehire even though not marked eligible, or no closed case exists)
          </label>

          <div class="employee-hire__actions">
            <gl-button variant="secondary" (pressed)="cancel()">Cancel</gl-button>
            <gl-button [loading]="saving()" [disabled]="form.invalid" (pressed)="save()">Rehire</gl-button>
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

  protected readonly genders = GENDERS;
  protected readonly employeeTypes = EMPLOYEE_TYPES;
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
        gender: this.genders.find((g) => g.name === employee.gender)?.value ?? 1,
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
          this.toastService.success('Employee rehired.');
          this.saving.set(false);
          this.router.navigate(['/employees', result.id]);
        },
        error: () => {
          this.toastService.error('Failed to rehire employee. Check rehire eligibility or try Override.');
          this.saving.set(false);
        },
      });
  }
}
