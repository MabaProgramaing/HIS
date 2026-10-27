import { ChangeDetectionStrategy, Component, computed, inject, signal } from '@angular/core';
import { ActivatedRoute, Router } from '@angular/router';
import { Validators } from '@angular/forms';
import { AppShellLayoutComponent, ButtonComponent, ToastService } from '@greenland/his-shared';
import type { FieldDefinition, FieldOption, FormDefinition } from '@greenland/forms';
import { DynamicFormComponent, FieldRegistryService, buildFormGroup, registerDefaultFields, trackFormInstanceState } from '@greenland/forms';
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
  imports: [AppShellLayoutComponent, ButtonComponent, DynamicFormComponent, HrNavComponent, TranslatePipe],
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

        <form (ngSubmit)="save()" class="employee-hire__card">
          <pf-dynamic-form [definition]="formDefinition()" [form]="form" />

          <div class="employee-hire__actions">
            <gl-button variant="secondary" (pressed)="cancel()">{{ 'common.cancel' | translate }}</gl-button>
            <gl-button [loading]="saving()" [disabled]="!formState.valid()" (pressed)="save()">{{ 'employees.rehire.submit' | translate }}</gl-button>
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
  private readonly translate = inject(TranslateService);

  protected readonly genderFieldOptions = computed<readonly FieldOption[]>(() => {
    this.translate.currentLang();
    return GENDERS.map((g) => ({ id: String(g.value), label: this.translate.instant(`employees.types.genders.${this.typeKey(g.name)}`) }));
  });
  protected readonly employeeTypeFieldOptions = computed<readonly FieldOption[]>(() => {
    this.translate.currentLang();
    return EMPLOYEE_TYPES.map((t) => ({
      id: String(t.value),
      label: this.translate.instant(`employees.types.employeeTypes.${this.typeKey(t.name)}`),
    }));
  });
  protected readonly previousEmployee = signal<Employee | null>(null);
  protected readonly lastClosedCase = signal<OffboardingCase | null>(null);
  protected readonly facilities = signal<Facility[]>([]);
  protected readonly facilityFieldOptions = computed<readonly FieldOption[]>(() => this.facilities().map((f) => ({ id: f.id, label: f.name })));
  protected readonly orgUnits = signal<OrgUnit[]>([]);
  protected readonly orgUnitFieldOptions = computed<readonly FieldOption[]>(() => this.orgUnits().map((u) => ({ id: u.id, label: u.name })));
  protected readonly vacantPositions = signal<Position[]>([]);
  protected readonly positionFieldOptions = computed<readonly FieldOption[]>(() =>
    this.vacantPositions().map((p) => ({ id: p.id, label: `${p.code} — ${p.jobName}` })),
  );
  protected readonly managers = signal<Employee[]>([]);
  protected readonly managerFieldOptions = computed<readonly FieldOption[]>(() => this.managers().map((m) => ({ id: m.id, label: m.fullName })));
  protected readonly saving = signal(false);

  private readonly previousEmployeeId: string;

  private static readonly FORM_FIELDS: readonly FieldDefinition[] = [
    { key: 'employeeNumber', fieldType: 'text', required: true },
    { key: 'gender', fieldType: 'select', required: true },
    { key: 'firstName', fieldType: 'text', required: true },
    { key: 'lastName', fieldType: 'text', required: true },
    { key: 'middleName', fieldType: 'text' },
    { key: 'arabicFullName', fieldType: 'text' },
    { key: 'preferredName', fieldType: 'text' },
    { key: 'dateOfBirth', fieldType: 'date', required: true },
    { key: 'nationality', fieldType: 'text' },
    { key: 'nationalId', fieldType: 'text' },
    { key: 'passportNumber', fieldType: 'text' },
    { key: 'maritalStatus', fieldType: 'text' },
    { key: 'phoneNumber', fieldType: 'text' },
    { key: 'mobileNumber', fieldType: 'text' },
    { key: 'personalEmail', fieldType: 'text', validators: [Validators.email] },
    { key: 'workEmail', fieldType: 'text', validators: [Validators.email] },
    { key: 'addressLine', fieldType: 'text' },
    { key: 'city', fieldType: 'text' },
    { key: 'country', fieldType: 'text' },
    { key: 'hireDate', fieldType: 'date', required: true },
    { key: 'employeeType', fieldType: 'select', required: true },
    { key: 'facilityId', fieldType: 'select', required: true },
    { key: 'orgUnitId', fieldType: 'select', required: true },
    { key: 'positionId', fieldType: 'select', required: true },
    { key: 'fte', fieldType: 'number', required: true, validators: [Validators.min(0.01), Validators.max(1)] },
    { key: 'managerId', fieldType: 'select' },
    { key: 'overrideIneligibility', fieldType: 'checkbox' },
  ];

  protected readonly form = buildFormGroup(
    { id: 'employee-rehire', fields: EmployeeRehirePage.FORM_FIELDS },
    { gender: '1', employeeType: '1', fte: 1.0, overrideIneligibility: false },
  );
  protected readonly formState = trackFormInstanceState(this.form);

  protected readonly formDefinition = computed<FormDefinition>(() => {
    this.translate.currentLang();
    return {
      id: 'employee-rehire',
      fields: [
        { ...EmployeeRehirePage.FORM_FIELDS[0], label: this.translate.instant('employees.fields.employeeNumber'), props: { placeholder: 'e.g. EMP-000123' } },
        { ...EmployeeRehirePage.FORM_FIELDS[1], label: this.translate.instant('employees.fields.gender'), props: { options: this.genderFieldOptions() } },
        { ...EmployeeRehirePage.FORM_FIELDS[2], label: this.translate.instant('employees.fields.firstName') },
        { ...EmployeeRehirePage.FORM_FIELDS[3], label: this.translate.instant('employees.fields.lastName') },
        { ...EmployeeRehirePage.FORM_FIELDS[4], label: this.translate.instant('employees.fields.middleName') },
        { ...EmployeeRehirePage.FORM_FIELDS[5], label: this.translate.instant('employees.fields.arabicFullName') },
        { ...EmployeeRehirePage.FORM_FIELDS[6], label: this.translate.instant('employees.fields.preferredName') },
        { ...EmployeeRehirePage.FORM_FIELDS[7], label: this.translate.instant('employees.fields.dateOfBirth') },
        { ...EmployeeRehirePage.FORM_FIELDS[8], label: this.translate.instant('employees.fields.nationality') },
        { ...EmployeeRehirePage.FORM_FIELDS[9], label: this.translate.instant('employees.fields.nationalId') },
        { ...EmployeeRehirePage.FORM_FIELDS[10], label: this.translate.instant('employees.fields.passportNumber') },
        { ...EmployeeRehirePage.FORM_FIELDS[11], label: this.translate.instant('employees.fields.maritalStatus'), props: { placeholder: 'e.g. Single' } },
        { ...EmployeeRehirePage.FORM_FIELDS[12], label: this.translate.instant('employees.fields.phone') },
        { ...EmployeeRehirePage.FORM_FIELDS[13], label: this.translate.instant('employees.fields.mobile') },
        { ...EmployeeRehirePage.FORM_FIELDS[14], label: this.translate.instant('employees.fields.personalEmail') },
        { ...EmployeeRehirePage.FORM_FIELDS[15], label: this.translate.instant('employees.fields.workEmail') },
        { ...EmployeeRehirePage.FORM_FIELDS[16], label: this.translate.instant('common.address') },
        { ...EmployeeRehirePage.FORM_FIELDS[17], label: this.translate.instant('common.city') },
        { ...EmployeeRehirePage.FORM_FIELDS[18], label: this.translate.instant('common.country') },
        { ...EmployeeRehirePage.FORM_FIELDS[19], label: this.translate.instant('employees.fields.hireDate') },
        { ...EmployeeRehirePage.FORM_FIELDS[20], label: this.translate.instant('employees.fields.employeeType'), props: { options: this.employeeTypeFieldOptions() } },
        { ...EmployeeRehirePage.FORM_FIELDS[21], label: this.translate.instant('common.facility'), props: { options: this.facilityFieldOptions(), placeholder: this.translate.instant('employees.placeholders.selectFacility') } },
        { ...EmployeeRehirePage.FORM_FIELDS[22], label: this.translate.instant('employees.fields.orgUnit'), props: { options: this.orgUnitFieldOptions(), placeholder: this.translate.instant('employees.placeholders.selectOrgUnit') } },
        { ...EmployeeRehirePage.FORM_FIELDS[23], label: this.translate.instant('employees.fields.position'), props: { options: this.positionFieldOptions(), filter: true, placeholder: this.translate.instant('employees.placeholders.selectPosition') } },
        { ...EmployeeRehirePage.FORM_FIELDS[24], label: this.translate.instant('employees.fields.fte'), props: { placeholder: '1.0' } },
        { ...EmployeeRehirePage.FORM_FIELDS[25], label: this.translate.instant('employees.fields.manager'), props: { options: this.managerFieldOptions(), showClear: true, placeholder: this.translate.instant('employees.placeholders.noneOption') } },
        { ...EmployeeRehirePage.FORM_FIELDS[26], label: this.translate.instant('employees.rehire.overrideCheckbox') },
      ],
    };
  });

  protected get overrideIneligibilityInput(): boolean {
    return this.form.controls['overrideIneligibility'].value;
  }

  constructor() {
    registerDefaultFields(inject(FieldRegistryService));
    this.previousEmployeeId = this.route.snapshot.paramMap.get('id') as string;

    this.facilityService.list(null, null, false, 1, 200).subscribe((page) => this.facilities.set([...page.items]));
    this.employeeService.list(null, null, null, false, 1, 200).subscribe((page) => this.managers.set([...page.items]));

    this.form.controls['facilityId'].valueChanges.subscribe((facilityId) => this.onFacilityChange(facilityId));
    this.form.controls['orgUnitId'].valueChanges.subscribe((orgUnitId) => this.onOrgUnitChange(orgUnitId));

    this.employeeService.getById(this.previousEmployeeId).subscribe((employee) => {
      this.previousEmployee.set(employee);

      this.form.patchValue({
        firstName: employee.firstName,
        lastName: employee.lastName,
        middleName: employee.middleName ?? '',
        gender: String(GENDERS.find((g) => g.name === employee.gender)?.value ?? 1),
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
    this.form.controls['orgUnitId'].setValue(null);
    this.orgUnits.set([]);
    this.vacantPositions.set([]);

    if (facilityId) {
      this.orgUnitService.list(facilityId, null, false, 1, 200).subscribe((page) => this.orgUnits.set([...page.items]));
    }
  }

  private onOrgUnitChange(orgUnitId: string | null): void {
    this.form.controls['positionId'].setValue(null);
    this.vacantPositions.set([]);

    const facilityId = this.form.controls['facilityId'].value;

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
          gender: Number(value.gender),
          dateOfBirth: value.dateOfBirth,
          hireDate: value.hireDate,
          employeeType: Number(value.employeeType),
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
