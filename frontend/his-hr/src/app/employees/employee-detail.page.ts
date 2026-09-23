import { ChangeDetectionStrategy, Component, computed, inject, signal } from '@angular/core';
import { ActivatedRoute, RouterLink } from '@angular/router';
import { FormBuilder, FormsModule, ReactiveFormsModule, Validators } from '@angular/forms';
import { AppShellLayoutComponent, ButtonComponent, InputComponent, SelectComponent, SkeletonComponent, ToastService } from '@greenland/his-shared';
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
    ReactiveFormsModule,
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

              <div [formGroup]="personalForm" class="employee-detail__form">
                <div class="employee-detail__row">
                  <gl-input [label]="'employees.fields.firstName' | translate" formControlName="firstName" [required]="true" />
                  <gl-input [label]="'employees.fields.lastName' | translate" formControlName="lastName" [required]="true" />
                </div>
                <div class="employee-detail__row">
                  <gl-input [label]="'employees.fields.middleName' | translate" formControlName="middleName" />
                  <gl-input [label]="'employees.fields.arabicFullName' | translate" formControlName="arabicFullName" dir="rtl" />
                </div>
                <div class="employee-detail__row">
                  <gl-select [label]="'employees.fields.gender' | translate" formControlName="gender" [options]="genderOptions()" optionLabel="label" optionValue="value" />
                  <gl-input
                    type="date"
                    [label]="'employees.fields.dateOfBirth' | translate"
                    formControlName="dateOfBirth"
                    [required]="true"
                    placeholder="YYYY-MM-DD"
                  />
                </div>
                <div class="employee-detail__row">
                  <gl-input [label]="'employees.fields.preferredName' | translate" formControlName="preferredName" />
                  <gl-input [label]="'employees.fields.nationality' | translate" formControlName="nationality" />
                </div>
                <div class="employee-detail__row">
                  <gl-input [label]="'employees.fields.nationalId' | translate" formControlName="nationalId" />
                  <gl-input [label]="'employees.fields.passportNumber' | translate" formControlName="passportNumber" />
                </div>
                <div class="employee-detail__row">
                  <gl-input [label]="'employees.fields.maritalStatus' | translate" formControlName="maritalStatus" />
                </div>
                <div class="employee-detail__form-actions">
                  <gl-button [loading]="savingPersonal()" [disabled]="personalForm.invalid" (pressed)="savePersonal()">
                    {{ 'employees.detail.personal.submit' | translate }}
                  </gl-button>
                </div>
              </div>
            </section>

            <section class="employee-detail__card">
              <h2 class="employee-detail__card-title">{{ 'employees.detail.contact.title' | translate }}</h2>

              <div [formGroup]="contactForm" class="employee-detail__form">
                <div class="employee-detail__row">
                  <gl-input [label]="'employees.fields.phone' | translate" formControlName="phoneNumber" />
                  <gl-input [label]="'employees.fields.mobile' | translate" formControlName="mobileNumber" />
                </div>
                <div class="employee-detail__row">
                  <gl-input [label]="'employees.fields.personalEmail' | translate" formControlName="personalEmail" type="email" />
                  <gl-input [label]="'employees.fields.workEmail' | translate" formControlName="workEmail" type="email" />
                </div>
                <div class="employee-detail__row">
                  <gl-input [label]="'common.address' | translate" formControlName="addressLine" />
                  <gl-input [label]="'common.city' | translate" formControlName="city" />
                </div>
                <div class="employee-detail__row">
                  <gl-input [label]="'common.country' | translate" formControlName="country" />
                </div>
                <div class="employee-detail__form-actions">
                  <gl-button [loading]="savingContact()" [disabled]="contactForm.invalid" (pressed)="saveContact()">
                    {{ 'employees.detail.contact.submit' | translate }}
                  </gl-button>
                </div>
              </div>
            </section>
          }

          @if (activeTab() === 'employment') {
            <section class="employee-detail__card">
              <h2 class="employee-detail__card-title">{{ 'employees.detail.transfer.title' | translate }}</h2>

              <div [formGroup]="transferForm" class="employee-detail__form">
                <div class="employee-detail__row">
                  <gl-select
                    [label]="'common.facility' | translate"
                    formControlName="facilityId"
                    [options]="facilities()"
                    optionLabel="name"
                    optionValue="id"
                    [placeholder]="'employees.placeholders.selectFacility' | translate"
                  />
                  <gl-select
                    [label]="'employees.fields.orgUnit' | translate"
                    formControlName="orgUnitId"
                    [options]="orgUnits()"
                    optionLabel="name"
                    optionValue="id"
                    [placeholder]="'employees.placeholders.selectOrgUnit' | translate"
                  />
                </div>
                <div class="employee-detail__row">
                  <gl-select
                    [label]="'employees.fields.newPosition' | translate"
                    formControlName="newPositionId"
                    [required]="true"
                    [options]="positionOptions()"
                    optionLabel="label"
                    optionValue="value"
                    [placeholder]="'employees.placeholders.selectVacantPosition' | translate"
                    [filter]="true"
                  />
                  <gl-select
                    [label]="'employees.fields.newManager' | translate"
                    formControlName="newManagerId"
                    [options]="managers()"
                    optionLabel="fullName"
                    optionValue="id"
                    [placeholder]="'employees.placeholders.noneOption' | translate"
                    [showClear]="true"
                  />
                </div>
                <div class="employee-detail__row">
                  <gl-input [label]="'employees.fields.fte' | translate" formControlName="fte" type="number" [required]="true" />
                  <gl-input
                    type="date"
                    [label]="'employees.fields.effectiveDate' | translate"
                    formControlName="effectiveDate"
                    [required]="true"
                    placeholder="YYYY-MM-DD"
                  />
                </div>
                <div class="employee-detail__row">
                  <gl-input
                    [label]="'employees.fields.reason' | translate"
                    formControlName="reason"
                    placeholder="e.g. Promotion, Department transfer"
                  />
                  <gl-select
                    [label]="'employees.fields.changeType' | translate"
                    formControlName="changeType"
                    [options]="changeTypeOptions()"
                    optionLabel="label"
                    optionValue="value"
                    [placeholder]="'employees.placeholders.unclassified' | translate"
                    [showClear]="true"
                  />
                </div>
                <div class="employee-detail__form-actions">
                  <gl-button [loading]="transferring()" [disabled]="transferForm.invalid" (pressed)="transfer()">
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
  private readonly formBuilder = inject(FormBuilder);
  private readonly translate = inject(TranslateService);

  protected readonly genderOptions = computed(() => {
    this.translate.currentLang();
    return GENDERS.map((g) => ({ value: g.value, label: this.translate.instant(`employees.types.genders.${this.typeKey(g.name)}`) }));
  });
  protected readonly employmentStatusOptions = computed(() => {
    this.translate.currentLang();
    return EMPLOYMENT_STATUSES.map((s) => ({
      value: s.value,
      label: this.translate.instant(`employees.types.employmentStatuses.${s.translationKey}`),
    }));
  });
  protected readonly changeTypeOptions = computed(() => {
    this.translate.currentLang();
    return TRANSFER_CHANGE_TYPES.map((c) => ({
      value: c.value,
      label: this.translate.instant(`employees.types.transferChangeTypes.${c.translationKey}`),
    }));
  });
  protected readonly activeTab = signal<'personal' | 'employment' | 'access'>('personal');
  protected readonly employee = signal<Employee | null>(null);
  protected readonly duplicates = signal<DuplicateEmployee[]>([]);
  protected readonly facilities = signal<Facility[]>([]);
  protected readonly orgUnits = signal<OrgUnit[]>([]);
  protected readonly vacantPositions = signal<Position[]>([]);
  protected readonly positionOptions = computed(() =>
    this.vacantPositions().map((p) => ({ label: `${p.code} — ${p.jobName}`, value: p.id })),
  );
  protected readonly managers = signal<Employee[]>([]);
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

  protected readonly personalForm = this.formBuilder.nonNullable.group({
    firstName: ['', Validators.required],
    lastName: ['', Validators.required],
    middleName: [''],
    arabicFullName: [''],
    gender: [1, Validators.required],
    dateOfBirth: ['', Validators.required],
    preferredName: [''],
    nationality: [''],
    nationalId: [''],
    passportNumber: [''],
    maritalStatus: [''],
  });

  protected readonly contactForm = this.formBuilder.nonNullable.group({
    phoneNumber: [''],
    mobileNumber: [''],
    personalEmail: ['', Validators.email],
    workEmail: ['', Validators.email],
    addressLine: [''],
    city: [''],
    country: [''],
  });

  protected readonly transferForm = this.formBuilder.nonNullable.group({
    facilityId: [null as string | null],
    orgUnitId: [null as string | null],
    newPositionId: [null as string | null, Validators.required],
    newManagerId: [null as string | null],
    fte: [1.0, [Validators.required, Validators.min(0.01), Validators.max(1)]],
    effectiveDate: ['', Validators.required],
    reason: [''],
    changeType: [null as number | null],
  });

  constructor() {
    this.employeeId = this.route.snapshot.paramMap.get('id') as string;

    this.facilityService.list(null, null, false, 1, 200).subscribe((page) => this.facilities.set([...page.items]));
    this.employeeService.list(null, null, null, false, 1, 200).subscribe((page) => this.managers.set([...page.items]));
    this.employeeService.listAssignableUsers().subscribe({
      next: (users) => this.userOptions.set(users.map((u) => ({ label: u.username, value: u.id }))),
      error: () => undefined,
    });

    this.transferForm.controls.facilityId.valueChanges.subscribe((facilityId) => this.onTransferFacilityChange(facilityId));
    this.transferForm.controls.orgUnitId.valueChanges.subscribe((orgUnitId) => this.onTransferOrgUnitChange(orgUnitId));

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
        gender: GENDERS.find((g) => g.name === employee.gender)?.value ?? 1,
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
    this.transferForm.controls.orgUnitId.setValue(null);
    this.orgUnits.set([]);
    this.vacantPositions.set([]);

    if (facilityId) {
      this.orgUnitService.list(facilityId, null, false, 1, 200).subscribe((page) => this.orgUnits.set([...page.items]));
    }
  }

  private onTransferOrgUnitChange(orgUnitId: string | null): void {
    this.transferForm.controls.newPositionId.setValue(null);
    this.vacantPositions.set([]);

    const facilityId = this.transferForm.controls.facilityId.value;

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
        gender: value.gender,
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
        changeType: value.changeType,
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
