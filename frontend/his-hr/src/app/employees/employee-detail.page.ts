import { ChangeDetectionStrategy, Component, computed, inject, signal } from '@angular/core';
import { ActivatedRoute, RouterLink } from '@angular/router';
import { FormsModule, Validators } from '@angular/forms';
import { AppShellLayoutComponent, ButtonComponent, InputComponent, SelectComponent, SkeletonComponent, ToastService } from '@greenland/his-shared';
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
import { AccessManagementService } from '../access-management/access-management.service';
import { EmployeeAccessStatus } from '../access-management/access-management.models';
import { EMPLOYMENT_STATUSES, Employee, DuplicateEmployee, GENDERS, TRANSFER_CHANGE_TYPES } from './employee.models';
import { EmployeeService } from './employee.service';

@Component({
  selector: 'his-hr-employee-detail-page',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [
    AppShellLayoutComponent,
    ButtonComponent,
    InputComponent,
    SelectComponent,
    SkeletonComponent,
    DynamicFormComponent,
    FormsModule,
    RouterLink,
    HrNavComponent,
    TranslatePipe,
  ],
  template: `
    <gl-app-shell-layout [showThemeToggle]="true">
      <div gl-sidebar-nav>
        <his-hr-nav />
      </div>

      @if (employee(); as emp) {
        <div class="employee-detail">
          <header class="employee-detail__header">
            <div>
              <h1>{{ emp.fullName }}</h1>
              <p class="employee-detail__subtitle">
                {{ emp.employeeNumber }} · {{ emp.currentPositionCode }} · {{ emp.currentJobName }} ·
                <strong>{{ statusKey(emp.employmentStatus) | translate }}</strong>
              </p>
            </div>
            <div class="employee-detail__status-row">
              @if (emp.employmentStatus === 'Terminated') {
                <gl-button variant="secondary" [routerLink]="['/employees', emp.id, 'rehire']">{{ 'employees.detail.rehire' | translate }}</gl-button>
              }
              <gl-button variant="danger" [loading]="togglingActive()" (pressed)="toggleActive()">
                {{ (emp.isActive ? 'employees.detail.deactivateRecord' : 'employees.detail.activateRecord') | translate }}
              </gl-button>
            </div>
          </header>

          <div class="employee-detail__tabs" role="tablist">
            <button
              type="button"
              role="tab"
              class="employee-detail__tab"
              [class.employee-detail__tab--active]="activeTab() === 'personal'"
              (click)="activeTab.set('personal')"
            >
              <i class="pi pi-user" aria-hidden="true"></i>
              {{ 'employees.detail.tabs.personal' | translate }}
            </button>
            <button
              type="button"
              role="tab"
              class="employee-detail__tab"
              [class.employee-detail__tab--active]="activeTab() === 'employment'"
              (click)="activeTab.set('employment')"
            >
              <i class="pi pi-briefcase" aria-hidden="true"></i>
              {{ 'employees.detail.tabs.employment' | translate }}
            </button>
            <button
              type="button"
              role="tab"
              class="employee-detail__tab"
              [class.employee-detail__tab--active]="activeTab() === 'access'"
              (click)="activeTab.set('access')"
            >
              <i class="pi pi-key" aria-hidden="true"></i>
              {{ 'employees.detail.tabs.access' | translate }}
            </button>
          </div>

          @if (activeTab() === 'personal') {
            <section class="employee-detail__card">
              <h2 class="employee-detail__card-title">{{ 'employees.detail.duplicates.title' | translate }}</h2>
              @if (duplicates().length === 0) {
                <p class="employee-detail__subtitle">{{ 'employees.detail.duplicates.empty' | translate }}</p>
              } @else {
                <ul>
                  @for (candidate of duplicates(); track candidate.employeeId) {
                    <li>
                      {{ candidate.fullName }} ({{ candidate.employeeNumber }}) — {{ candidate.dateOfBirth }} ·
                      {{ 'employees.detail.duplicates.matchedOn' | translate }}: {{ candidate.matchedOn.join(', ') }}
                    </li>
                  }
                </ul>
              }
            </section>

            <section class="employee-detail__card">
              <h2 class="employee-detail__card-title">{{ 'employees.detail.personal.title' | translate }}</h2>

              <div class="employee-detail__form">
                <pf-dynamic-form [definition]="personalFormDefinition()" [form]="personalForm" />
                <div class="employee-detail__form-actions">
                  <gl-button [loading]="savingPersonal()" [disabled]="!personalFormState.valid()" (pressed)="savePersonal()">
                    {{ 'employees.detail.personal.submit' | translate }}
                  </gl-button>
                </div>
              </div>
            </section>

            <section class="employee-detail__card">
              <h2 class="employee-detail__card-title">{{ 'employees.detail.contact.title' | translate }}</h2>

              <div class="employee-detail__form">
                <pf-dynamic-form [definition]="contactFormDefinition()" [form]="contactForm" />
                <div class="employee-detail__form-actions">
                  <gl-button [loading]="savingContact()" [disabled]="!contactFormState.valid()" (pressed)="saveContact()">
                    {{ 'employees.detail.contact.submit' | translate }}
                  </gl-button>
                </div>
              </div>
            </section>
          }

          @if (activeTab() === 'employment') {
            <section class="employee-detail__card">
              <h2 class="employee-detail__card-title">{{ 'employees.detail.transfer.title' | translate }}</h2>

              <div class="employee-detail__form">
                <pf-dynamic-form [definition]="transferFormDefinition()" [form]="transferForm" />
                <div class="employee-detail__form-actions">
                  <gl-button [loading]="transferring()" [disabled]="!transferFormState.valid()" (pressed)="transfer()">
                    {{ 'employees.detail.transfer.submit' | translate }}
                  </gl-button>
                </div>
              </div>
            </section>

            <section class="employee-detail__card">
              <h2 class="employee-detail__card-title">{{ 'employees.detail.status.title' | translate }}</h2>

              <div class="employee-detail__status-row">
                <gl-select
                  [label]="'common.status' | translate"
                  [ngModel]="selectedStatus()"
                  (ngModelChange)="selectedStatus.set($event)"
                  [options]="employmentStatusOptions()"
                  optionLabel="label"
                  optionValue="value"
                />
                <gl-button [loading]="changingStatus()" (pressed)="changeStatus()">{{ 'employees.detail.status.submit' | translate }}</gl-button>
              </div>
            </section>
          }

          @if (activeTab() === 'access') {
            <section class="employee-detail__card">
              <h2 class="employee-detail__card-title">{{ 'employees.detail.account.title' | translate }}</h2>

              <p class="employee-detail__subtitle">
                {{ 'employees.detail.account.description' | translate }}
              </p>
              <div class="employee-detail__status-row">
                <gl-select
                  [label]="'employees.fields.linkedUser' | translate"
                  [ngModel]="appUserId()"
                  (ngModelChange)="appUserId.set($event)"
                  [options]="userOptions()"
                  optionLabel="label"
                  optionValue="value"
                  [filter]="true"
                  [showClear]="true"
                  [placeholder]="'employees.detail.account.noLinkedAccount' | translate"
                />
                <gl-button [loading]="savingAppUser()" (pressed)="saveAppUser()">{{ 'employees.detail.account.submit' | translate }}</gl-button>
              </div>
            </section>

            <section class="employee-detail__card">
              <h2 class="employee-detail__card-title">{{ 'employees.detail.access.title' | translate }}</h2>

              @if (accessStatus(); as status) {
                @if (status.userId) {
                  <p>
                    {{ 'employees.detail.access.linkedTo' | translate }} <strong>{{ status.username }}</strong> —
                    <strong>{{ (status.isUserActive ? 'common.active' : 'common.inactive') | translate }}</strong>
                  </p>
                  <div class="employee-detail__status-row">
                    <gl-button variant="secondary" [loading]="accessActionLoading()" (pressed)="unlinkAccess()">
                      {{ 'employees.detail.access.unlink' | translate }}
                    </gl-button>
                    <gl-button variant="danger" [loading]="accessActionLoading()" [disabled]="!status.isUserActive" (pressed)="revokeAccess()">
                      {{ 'employees.detail.access.revoke' | translate }}
                    </gl-button>
                  </div>
                } @else {
                  <p class="employee-detail__subtitle">{{ 'employees.detail.access.noAccount' | translate }}</p>

                  <div class="employee-detail__row">
                    <gl-input
                      [label]="'employees.fields.existingUserId' | translate"
                      [(ngModel)]="linkUserIdInput"
                      [ngModelOptions]="{ standalone: true }"
                      [placeholder]="'employees.placeholders.userGuid' | translate"
                    />
                    <div class="employee-detail__status-row">
                      <gl-button variant="secondary" [loading]="accessActionLoading()" [disabled]="!linkUserIdInput" (pressed)="linkAccess()">
                        {{ 'employees.detail.access.linkExisting' | translate }}
                      </gl-button>
                    </div>
                  </div>

                  <div class="employee-detail__row">
                    <gl-input
                      [label]="'employees.fields.newUsername' | translate"
                      [(ngModel)]="provisionUsernameInput"
                      [ngModelOptions]="{ standalone: true }"
                    />
                    <gl-input
                      [label]="'employees.fields.newPassword' | translate"
                      type="password"
                      [(ngModel)]="provisionPasswordInput"
                      [ngModelOptions]="{ standalone: true }"
                    />
                  </div>
                  <div class="employee-detail__form-actions">
                    <gl-button
                      [loading]="accessActionLoading()"
                      [disabled]="!provisionUsernameInput || !provisionPasswordInput"
                      (pressed)="provisionAccess()"
                    >
                      {{ 'employees.detail.access.provisionNew' | translate }}
                    </gl-button>
                  </div>
                }
              }
            </section>
          }
        </div>
      } @else {
        <div class="employee-detail employee-detail--loading">
          <div class="employee-detail__card">
            <gl-skeleton height="1.75rem" width="14rem" />
            <gl-skeleton height="1rem" width="20rem" />
          </div>
          <div class="employee-detail__card">
            <gl-skeleton height="1.25rem" width="10rem" />
            <gl-skeleton height="1rem" />
            <gl-skeleton height="1rem" />
            <gl-skeleton height="1rem" width="60%" />
          </div>
        </div>
      }
    </gl-app-shell-layout>
  `,
  styleUrl: './employee-detail.page.scss',
})
export class EmployeeDetailPage {
  private readonly employeeService = inject(EmployeeService);
  private readonly facilityService = inject(FacilityService);
  private readonly orgUnitService = inject(OrgUnitService);
  private readonly positionService = inject(PositionService);
  private readonly accessManagementService = inject(AccessManagementService);
  private readonly toastService = inject(ToastService);
  private readonly route = inject(ActivatedRoute);
  private readonly translate = inject(TranslateService);

  protected readonly genderFieldOptions = computed<readonly FieldOption[]>(() => {
    this.translate.currentLang();
    return GENDERS.map((g) => ({ id: String(g.value), label: this.translate.instant(`employees.types.genders.${this.typeKey(g.name)}`) }));
  });
  protected readonly employmentStatusOptions = computed(() => {
    this.translate.currentLang();
    return EMPLOYMENT_STATUSES.map((s) => ({
      value: s.value,
      label: this.translate.instant(`employees.types.employmentStatuses.${s.translationKey}`),
    }));
  });
  protected readonly changeTypeFieldOptions = computed<readonly FieldOption[]>(() => {
    this.translate.currentLang();
    return TRANSFER_CHANGE_TYPES.map((c) => ({
      id: String(c.value),
      label: this.translate.instant(`employees.types.transferChangeTypes.${c.translationKey}`),
    }));
  });
  protected readonly activeTab = signal<'personal' | 'employment' | 'access'>('personal');
  protected readonly employee = signal<Employee | null>(null);
  protected readonly duplicates = signal<DuplicateEmployee[]>([]);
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
  protected readonly selectedStatus = signal(1);
  protected readonly userOptions = signal<{ label: string; value: string }[]>([]);
  protected readonly appUserId = signal<string | null>(null);
  protected readonly savingAppUser = signal(false);

  protected readonly savingPersonal = signal(false);
  protected readonly savingContact = signal(false);
  protected readonly transferring = signal(false);
  protected readonly changingStatus = signal(false);
  protected readonly togglingActive = signal(false);

  protected readonly accessStatus = signal<EmployeeAccessStatus | null>(null);
  protected readonly accessActionLoading = signal(false);
  protected linkUserIdInput = '';
  protected provisionUsernameInput = '';
  protected provisionPasswordInput = '';

  private employeeId!: string;

  private static readonly PERSONAL_FORM_FIELDS: readonly FieldDefinition[] = [
    { key: 'firstName', fieldType: 'text', required: true },
    { key: 'lastName', fieldType: 'text', required: true },
    { key: 'middleName', fieldType: 'text' },
    { key: 'arabicFullName', fieldType: 'text' },
    { key: 'gender', fieldType: 'select', required: true },
    { key: 'dateOfBirth', fieldType: 'date', required: true },
    { key: 'preferredName', fieldType: 'text' },
    { key: 'nationality', fieldType: 'text' },
    { key: 'nationalId', fieldType: 'text' },
    { key: 'passportNumber', fieldType: 'text' },
    { key: 'maritalStatus', fieldType: 'text' },
  ];

  protected readonly personalForm = buildFormGroup({ id: 'employee-personal', fields: EmployeeDetailPage.PERSONAL_FORM_FIELDS }, { gender: '1' });
  protected readonly personalFormState = trackFormInstanceState(this.personalForm);

  protected readonly personalFormDefinition = computed<FormDefinition>(() => {
    this.translate.currentLang();
    return {
      id: 'employee-personal',
      fields: [
        { ...EmployeeDetailPage.PERSONAL_FORM_FIELDS[0], label: this.translate.instant('employees.fields.firstName') },
        { ...EmployeeDetailPage.PERSONAL_FORM_FIELDS[1], label: this.translate.instant('employees.fields.lastName') },
        { ...EmployeeDetailPage.PERSONAL_FORM_FIELDS[2], label: this.translate.instant('employees.fields.middleName') },
        { ...EmployeeDetailPage.PERSONAL_FORM_FIELDS[3], label: this.translate.instant('employees.fields.arabicFullName') },
        { ...EmployeeDetailPage.PERSONAL_FORM_FIELDS[4], label: this.translate.instant('employees.fields.gender'), props: { options: this.genderFieldOptions() } },
        { ...EmployeeDetailPage.PERSONAL_FORM_FIELDS[5], label: this.translate.instant('employees.fields.dateOfBirth') },
        { ...EmployeeDetailPage.PERSONAL_FORM_FIELDS[6], label: this.translate.instant('employees.fields.preferredName') },
        { ...EmployeeDetailPage.PERSONAL_FORM_FIELDS[7], label: this.translate.instant('employees.fields.nationality') },
        { ...EmployeeDetailPage.PERSONAL_FORM_FIELDS[8], label: this.translate.instant('employees.fields.nationalId') },
        { ...EmployeeDetailPage.PERSONAL_FORM_FIELDS[9], label: this.translate.instant('employees.fields.passportNumber') },
        { ...EmployeeDetailPage.PERSONAL_FORM_FIELDS[10], label: this.translate.instant('employees.fields.maritalStatus') },
      ],
    };
  });

  private static readonly CONTACT_FORM_FIELDS: readonly FieldDefinition[] = [
    { key: 'phoneNumber', fieldType: 'text' },
    { key: 'mobileNumber', fieldType: 'text' },
    { key: 'personalEmail', fieldType: 'text', validators: [Validators.email] },
    { key: 'workEmail', fieldType: 'text', validators: [Validators.email] },
    { key: 'addressLine', fieldType: 'text' },
    { key: 'city', fieldType: 'text' },
    { key: 'country', fieldType: 'text' },
  ];

  protected readonly contactForm = buildFormGroup({ id: 'employee-contact', fields: EmployeeDetailPage.CONTACT_FORM_FIELDS }, {});
  protected readonly contactFormState = trackFormInstanceState(this.contactForm);

  protected readonly contactFormDefinition = computed<FormDefinition>(() => {
    this.translate.currentLang();
    return {
      id: 'employee-contact',
      fields: [
        { ...EmployeeDetailPage.CONTACT_FORM_FIELDS[0], label: this.translate.instant('employees.fields.phone') },
        { ...EmployeeDetailPage.CONTACT_FORM_FIELDS[1], label: this.translate.instant('employees.fields.mobile') },
        { ...EmployeeDetailPage.CONTACT_FORM_FIELDS[2], label: this.translate.instant('employees.fields.personalEmail') },
        { ...EmployeeDetailPage.CONTACT_FORM_FIELDS[3], label: this.translate.instant('employees.fields.workEmail') },
        { ...EmployeeDetailPage.CONTACT_FORM_FIELDS[4], label: this.translate.instant('common.address') },
        { ...EmployeeDetailPage.CONTACT_FORM_FIELDS[5], label: this.translate.instant('common.city') },
        { ...EmployeeDetailPage.CONTACT_FORM_FIELDS[6], label: this.translate.instant('common.country') },
      ],
    };
  });

  private static readonly TRANSFER_FORM_FIELDS: readonly FieldDefinition[] = [
    { key: 'facilityId', fieldType: 'select' },
    { key: 'orgUnitId', fieldType: 'select' },
    { key: 'newPositionId', fieldType: 'select', required: true },
    { key: 'newManagerId', fieldType: 'select' },
    { key: 'fte', fieldType: 'number', required: true, validators: [Validators.min(0.01), Validators.max(1)] },
    { key: 'effectiveDate', fieldType: 'date', required: true },
    { key: 'reason', fieldType: 'textarea' },
    { key: 'changeType', fieldType: 'select' },
  ];

  protected readonly transferForm = buildFormGroup({ id: 'employee-transfer', fields: EmployeeDetailPage.TRANSFER_FORM_FIELDS }, { fte: 1.0 });
  protected readonly transferFormState = trackFormInstanceState(this.transferForm);

  protected readonly transferFormDefinition = computed<FormDefinition>(() => {
    this.translate.currentLang();
    return {
      id: 'employee-transfer',
      fields: [
        { ...EmployeeDetailPage.TRANSFER_FORM_FIELDS[0], label: this.translate.instant('common.facility'), props: { options: this.facilityFieldOptions(), placeholder: this.translate.instant('employees.placeholders.selectFacility') } },
        { ...EmployeeDetailPage.TRANSFER_FORM_FIELDS[1], label: this.translate.instant('employees.fields.orgUnit'), props: { options: this.orgUnitFieldOptions(), placeholder: this.translate.instant('employees.placeholders.selectOrgUnit') } },
        { ...EmployeeDetailPage.TRANSFER_FORM_FIELDS[2], label: this.translate.instant('employees.fields.newPosition'), props: { options: this.positionFieldOptions(), filter: true, placeholder: this.translate.instant('employees.placeholders.selectVacantPosition') } },
        { ...EmployeeDetailPage.TRANSFER_FORM_FIELDS[3], label: this.translate.instant('employees.fields.newManager'), props: { options: this.managerFieldOptions(), showClear: true, placeholder: this.translate.instant('employees.placeholders.noneOption') } },
        { ...EmployeeDetailPage.TRANSFER_FORM_FIELDS[4], label: this.translate.instant('employees.fields.fte') },
        { ...EmployeeDetailPage.TRANSFER_FORM_FIELDS[5], label: this.translate.instant('employees.fields.effectiveDate') },
        { ...EmployeeDetailPage.TRANSFER_FORM_FIELDS[6], label: this.translate.instant('employees.fields.reason'), props: { placeholder: 'e.g. Promotion, Department transfer' } },
        { ...EmployeeDetailPage.TRANSFER_FORM_FIELDS[7], label: this.translate.instant('employees.fields.changeType'), props: { options: this.changeTypeFieldOptions(), showClear: true, placeholder: this.translate.instant('employees.placeholders.unclassified') } },
      ],
    };
  });

  constructor() {
    registerDefaultFields(inject(FieldRegistryService));
    this.employeeId = this.route.snapshot.paramMap.get('id') as string;

    this.facilityService.list(null, null, false, 1, 200).subscribe((page) => this.facilities.set([...page.items]));
    this.employeeService.list(null, null, null, false, 1, 200).subscribe((page) => this.managers.set([...page.items]));
    this.employeeService.listAssignableUsers().subscribe({
      next: (users) => this.userOptions.set(users.map((u) => ({ label: u.username, value: u.id }))),
      error: () => undefined,
    });

    this.transferForm.controls['facilityId'].valueChanges.subscribe((facilityId) => this.onTransferFacilityChange(facilityId));
    this.transferForm.controls['orgUnitId'].valueChanges.subscribe((orgUnitId) => this.onTransferOrgUnitChange(orgUnitId));

    this.loadEmployee();
    this.loadAccessStatus();
    this.employeeService.findDuplicates(this.employeeId).subscribe((duplicates) => this.duplicates.set(duplicates));
  }

  /** Maps a raw `EmploymentStatus` enum name (e.g. "OnLeave") from the API to its i18n key. */
  protected statusKey(name: string): string {
    const translationKey = EMPLOYMENT_STATUSES.find((s) => s.name === name)?.translationKey ?? this.typeKey(name);
    return `employees.types.employmentStatuses.${translationKey}`;
  }

  private typeKey(name: string): string {
    return name.charAt(0).toLowerCase() + name.slice(1);
  }

  private loadAccessStatus(): void {
    this.accessManagementService.getStatus(this.employeeId).subscribe((status) => this.accessStatus.set(status));
  }

  protected linkAccess(): void {
    if (!this.linkUserIdInput) {
      return;
    }

    this.accessActionLoading.set(true);

    this.accessManagementService.link(this.employeeId, this.linkUserIdInput).subscribe({
      next: () => {
        this.toastService.success(this.translate.instant('employees.toast.accountLinked'));
        this.linkUserIdInput = '';
        this.accessActionLoading.set(false);
        this.loadAccessStatus();
      },
      error: () => {
        this.toastService.error(this.translate.instant('employees.toast.linkAccountFailed'));
        this.accessActionLoading.set(false);
      },
    });
  }

  protected provisionAccess(): void {
    if (!this.provisionUsernameInput || !this.provisionPasswordInput) {
      return;
    }

    this.accessActionLoading.set(true);

    this.accessManagementService.provision(this.employeeId, this.provisionUsernameInput, this.provisionPasswordInput).subscribe({
      next: () => {
        this.toastService.success(this.translate.instant('employees.toast.accountProvisioned'));
        this.provisionUsernameInput = '';
        this.provisionPasswordInput = '';
        this.accessActionLoading.set(false);
        this.loadAccessStatus();
      },
      error: () => {
        this.toastService.error(this.translate.instant('employees.toast.provisionAccountFailed'));
        this.accessActionLoading.set(false);
      },
    });
  }

  protected unlinkAccess(): void {
    this.accessActionLoading.set(true);

    this.accessManagementService.unlink(this.employeeId).subscribe({
      next: () => {
        this.toastService.success(this.translate.instant('employees.toast.accountUnlinked'));
        this.accessActionLoading.set(false);
        this.loadAccessStatus();
      },
      error: () => {
        this.toastService.error(this.translate.instant('employees.toast.unlinkAccountFailed'));
        this.accessActionLoading.set(false);
      },
    });
  }

  protected revokeAccess(): void {
    this.accessActionLoading.set(true);

    this.accessManagementService.revoke(this.employeeId).subscribe({
      next: () => {
        this.toastService.success(this.translate.instant('employees.toast.accessRevoked'));
        this.accessActionLoading.set(false);
        this.loadAccessStatus();
      },
      error: () => {
        this.toastService.error(this.translate.instant('employees.toast.revokeAccessFailed'));
        this.accessActionLoading.set(false);
      },
    });
  }

  protected saveAppUser(): void {
    this.savingAppUser.set(true);
    this.employeeService.linkAppUser(this.employeeId, this.appUserId()).subscribe({
      next: () => {
        this.toastService.success(this.translate.instant('employees.toast.accountLinkSaved'));
        this.savingAppUser.set(false);
        this.loadEmployee();
      },
      error: () => {
        this.toastService.error(this.translate.instant('employees.toast.accountLinkSaveFailed'));
        this.savingAppUser.set(false);
      },
    });
  }

  private loadEmployee(): void {
    this.employeeService.getById(this.employeeId).subscribe((employee) => {
      this.employee.set(employee);
      this.selectedStatus.set(EMPLOYMENT_STATUSES.find((s) => s.name === employee.employmentStatus)?.value ?? 1);
      this.appUserId.set(employee.appUserId);

      this.personalForm.patchValue({
        firstName: employee.firstName,
        lastName: employee.lastName,
        middleName: employee.middleName ?? '',
        arabicFullName: employee.arabicFullName ?? '',
        gender: String(GENDERS.find((g) => g.name === employee.gender)?.value ?? 1),
        dateOfBirth: employee.dateOfBirth,
        preferredName: employee.preferredName ?? '',
        nationality: employee.nationality ?? '',
        nationalId: employee.nationalId ?? '',
        passportNumber: employee.passportNumber ?? '',
        maritalStatus: employee.maritalStatus ?? '',
      });

      this.contactForm.patchValue({
        phoneNumber: employee.phoneNumber ?? '',
        mobileNumber: employee.mobileNumber ?? '',
        personalEmail: employee.personalEmail ?? '',
        workEmail: employee.workEmail ?? '',
        addressLine: employee.addressLine ?? '',
        city: employee.city ?? '',
        country: employee.country ?? '',
      });

      this.transferForm.patchValue({ fte: employee.fte });
    });
  }

  private onTransferFacilityChange(facilityId: string | null): void {
    this.transferForm.controls['orgUnitId'].setValue(null);
    this.orgUnits.set([]);
    this.vacantPositions.set([]);

    if (facilityId) {
      this.orgUnitService.list(facilityId, null, false, 1, 200).subscribe((page) => this.orgUnits.set([...page.items]));
    }
  }

  private onTransferOrgUnitChange(orgUnitId: string | null): void {
    this.transferForm.controls['newPositionId'].setValue(null);
    this.vacantPositions.set([]);

    const facilityId = this.transferForm.controls['facilityId'].value;

    if (orgUnitId && facilityId) {
      this.positionService.list(facilityId, orgUnitId, 'Vacant', null, false, 1, 200).subscribe((page) => {
        this.vacantPositions.set([...page.items]);
      });
    }
  }

  protected savePersonal(): void {
    if (this.personalForm.invalid) {
      return;
    }

    const value = this.personalForm.getRawValue();
    this.savingPersonal.set(true);

    this.employeeService
      .updatePersonalInfo({
        id: this.employeeId,
        firstName: value.firstName,
        lastName: value.lastName,
        middleName: value.middleName || null,
        gender: Number(value.gender),
        dateOfBirth: value.dateOfBirth,
        arabicFullName: value.arabicFullName || null,
        preferredName: value.preferredName || null,
        nationality: value.nationality || null,
        nationalId: value.nationalId || null,
        passportNumber: value.passportNumber || null,
        maritalStatus: value.maritalStatus || null,
      })
      .subscribe({
        next: () => {
          this.toastService.success(this.translate.instant('employees.toast.personalUpdated'));
          this.savingPersonal.set(false);
          this.loadEmployee();
        },
        error: () => {
          this.toastService.error(this.translate.instant('employees.toast.personalUpdateFailed'));
          this.savingPersonal.set(false);
        },
      });
  }

  protected saveContact(): void {
    if (this.contactForm.invalid) {
      return;
    }

    const value = this.contactForm.getRawValue();
    this.savingContact.set(true);

    this.employeeService
      .updateContactInfo({
        id: this.employeeId,
        phoneNumber: value.phoneNumber || null,
        mobileNumber: value.mobileNumber || null,
        personalEmail: value.personalEmail || null,
        workEmail: value.workEmail || null,
        addressLine: value.addressLine || null,
        city: value.city || null,
        country: value.country || null,
      })
      .subscribe({
        next: () => {
          this.toastService.success(this.translate.instant('employees.toast.contactUpdated'));
          this.savingContact.set(false);
        },
        error: () => {
          this.toastService.error(this.translate.instant('employees.toast.contactUpdateFailed'));
          this.savingContact.set(false);
        },
      });
  }

  protected transfer(): void {
    if (this.transferForm.invalid) {
      return;
    }

    const value = this.transferForm.getRawValue();

    if (value.newPositionId === null) {
      return;
    }

    this.transferring.set(true);

    this.employeeService
      .transfer({
        id: this.employeeId,
        newPositionId: value.newPositionId,
        newManagerId: value.newManagerId,
        fte: value.fte,
        effectiveDate: value.effectiveDate,
        reason: value.reason || null,
        changeType: value.changeType === null ? null : Number(value.changeType),
      })
      .subscribe({
        next: () => {
          this.toastService.success(this.translate.instant('employees.toast.transferred'));
          this.transferring.set(false);
          this.transferForm.reset({ fte: value.fte });
          this.vacantPositions.set([]);
          this.loadEmployee();
        },
        error: () => {
          this.toastService.error(this.translate.instant('employees.toast.transferFailed'));
          this.transferring.set(false);
        },
      });
  }

  protected changeStatus(): void {
    this.changingStatus.set(true);

    this.employeeService.setStatus(this.employeeId, this.selectedStatus()).subscribe({
      next: () => {
        this.toastService.success(this.translate.instant('employees.toast.statusUpdated'));
        this.changingStatus.set(false);
        this.loadEmployee();
      },
      error: () => {
        this.toastService.error(this.translate.instant('employees.toast.statusUpdateFailed'));
        this.changingStatus.set(false);
      },
    });
  }

  protected toggleActive(): void {
    const current = this.employee();

    if (!current) {
      return;
    }

    const nextActive = !current.isActive;
    this.togglingActive.set(true);

    this.employeeService.setActive(this.employeeId, nextActive).subscribe({
      next: () => {
        this.toastService.success(
          this.translate.instant(nextActive ? 'employees.toast.recordActivated' : 'employees.toast.recordDeactivated'),
        );
        this.togglingActive.set(false);
        this.loadEmployee();
      },
      error: () => {
        this.toastService.error(this.translate.instant('employees.toast.recordStatusUpdateFailed'));
        this.togglingActive.set(false);
      },
    });
  }
}
