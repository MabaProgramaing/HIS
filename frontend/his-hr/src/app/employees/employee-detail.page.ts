import { ChangeDetectionStrategy, Component, computed, inject, signal } from '@angular/core';
import { ActivatedRoute, RouterLink } from '@angular/router';
import { FormBuilder, FormsModule, ReactiveFormsModule, Validators } from '@angular/forms';
import { AppShellLayoutComponent, ButtonComponent, InputComponent, ToastService } from '@greenland/his-shared';
import { SelectModule } from 'primeng/select';
import { HrNavComponent } from '../shared/hr-nav.component';
import { Facility } from '../facilities/facility.models';
import { FacilityService } from '../facilities/facility.service';
import { OrgUnit } from '../org-units/org-unit.models';
import { OrgUnitService } from '../org-units/org-unit.service';
import { Position } from '../positions/position.models';
import { PositionService } from '../positions/position.service';
import { AccessManagementService } from '../access-management/access-management.service';
import { EmployeeAccessStatus } from '../access-management/access-management.models';
import { EMPLOYEE_TYPES, EMPLOYMENT_STATUSES, Employee, GENDERS, TRANSFER_CHANGE_TYPES } from './employee.models';
import { EmployeeService } from './employee.service';

@Component({
  selector: 'his-hr-employee-detail-page',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [AppShellLayoutComponent, ButtonComponent, InputComponent, ReactiveFormsModule, FormsModule, RouterLink, SelectModule, HrNavComponent],
  template: `
    <gl-app-shell-layout>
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
                <strong>{{ emp.employmentStatus }}</strong>
              </p>
            </div>
            <div class="employee-detail__status-row">
              @if (emp.employmentStatus === 'Terminated') {
                <gl-button variant="secondary" [routerLink]="['/employees', emp.id, 'rehire']">Rehire</gl-button>
              }
              <gl-button variant="danger" [loading]="togglingActive()" (pressed)="toggleActive()">
                {{ emp.isActive ? 'Deactivate Record' : 'Activate Record' }}
              </gl-button>
            </div>
          </header>

          <section class="employee-detail__card">
            <h2 class="employee-detail__card-title">Personal Information</h2>

            <div [formGroup]="personalForm" class="employee-detail__form">
              <div class="employee-detail__row">
                <gl-input label="First Name" formControlName="firstName" [required]="true" />
                <gl-input label="Last Name" formControlName="lastName" [required]="true" />
              </div>
              <div class="employee-detail__row">
                <gl-input label="Middle Name" formControlName="middleName" />
                <gl-input label="Full Name (Arabic)" formControlName="arabicFullName" dir="rtl" />
              </div>
              <div class="employee-detail__row">
                <label class="employee-detail__field" for="emp-gender-1">
                  Gender
                  <p-select
                    inputId="emp-gender-1"
                    formControlName="gender"
                    [options]="genders"
                    optionLabel="label"
                    optionValue="value"
                    fluid
                  />
                </label>
                <gl-input type="date" label="Date of Birth" formControlName="dateOfBirth" [required]="true" placeholder="YYYY-MM-DD" />
              </div>
              <div class="employee-detail__row">
                <gl-input label="Preferred Name" formControlName="preferredName" />
                <gl-input label="Nationality" formControlName="nationality" />
              </div>
              <div class="employee-detail__row">
                <gl-input label="National ID" formControlName="nationalId" />
                <gl-input label="Passport Number" formControlName="passportNumber" />
              </div>
              <div class="employee-detail__row">
                <gl-input label="Marital Status" formControlName="maritalStatus" />
              </div>
              <div class="employee-detail__form-actions">
                <gl-button [loading]="savingPersonal()" [disabled]="personalForm.invalid" (pressed)="savePersonal()">
                  Save Personal Info
                </gl-button>
              </div>
            </div>
          </section>

          <section class="employee-detail__card">
            <h2 class="employee-detail__card-title">Contact Information</h2>

            <div [formGroup]="contactForm" class="employee-detail__form">
              <div class="employee-detail__row">
                <gl-input label="Phone" formControlName="phoneNumber" />
                <gl-input label="Mobile" formControlName="mobileNumber" />
              </div>
              <div class="employee-detail__row">
                <gl-input label="Personal Email" formControlName="personalEmail" type="email" />
                <gl-input label="Work Email" formControlName="workEmail" type="email" />
              </div>
              <div class="employee-detail__row">
                <gl-input label="Address" formControlName="addressLine" />
                <gl-input label="City" formControlName="city" />
              </div>
              <div class="employee-detail__row">
                <gl-input label="Country" formControlName="country" />
              </div>
              <div class="employee-detail__form-actions">
                <gl-button [loading]="savingContact()" [disabled]="contactForm.invalid" (pressed)="saveContact()">
                  Save Contact Info
                </gl-button>
              </div>
            </div>
          </section>

          <section class="employee-detail__card">
            <h2 class="employee-detail__card-title">System Account</h2>

            <p class="employee-detail__subtitle">
              Linking a login account enables workflow routing for this employee — direct-manager
              approvals reach the manager only through this link.
            </p>
            <div class="employee-detail__status-row">
              <label class="employee-detail__field" for="emp-appUser">
                Linked user
                <p-select
                inputId="emp-appUser"
                [ngModel]="appUserId()"
                (ngModelChange)="appUserId.set($event)"
                [options]="userOptions()"
                optionLabel="label"
                optionValue="value"
                [filter]="true"
                [showClear]="true"
                placeholder="No linked account"
                fluid
              />
            </label>
              <gl-button [loading]="savingAppUser()" (pressed)="saveAppUser()">Save Account Link</gl-button>
            </div>
          </section>

          <section class="employee-detail__card">
            <h2 class="employee-detail__card-title">Transfer</h2>

            <div [formGroup]="transferForm" class="employee-detail__form">
              <div class="employee-detail__row">
                <label class="employee-detail__field" for="emp-facilityId-2">
                  Facility
                  <p-select
                inputId="emp-facilityId-2"
                formControlName="facilityId"
                [options]="facilities()"
                optionLabel="name"
                optionValue="id"
                placeholder="Select facility..."
                fluid
              />
            </label>
                <label class="employee-detail__field" for="emp-orgUnitId-3">
                  Org Unit
                  <p-select
                inputId="emp-orgUnitId-3"
                formControlName="orgUnitId"
                [options]="orgUnits()"
                optionLabel="name"
                optionValue="id"
                placeholder="Select org unit..."
                fluid
              />
            </label>
              </div>
              <div class="employee-detail__row">
                <label class="employee-detail__field" for="employee-detail-new-position">
                  New Position <span class="employee-detail__required" aria-hidden="true">*</span>
                  <p-select
                    inputId="employee-detail-new-position"
                    formControlName="newPositionId"
                    [options]="positionOptions()"
                    optionLabel="label"
                    optionValue="value"
                    placeholder="Select vacant position..."
                    [filter]="true"
                    fluid
                  />
                </label>
                <label class="employee-detail__field" for="emp-newManagerId-4">
                  New Manager
                  <p-select
                inputId="emp-newManagerId-4"
                formControlName="newManagerId"
                [options]="managers()"
                optionLabel="fullName"
                optionValue="id"
                placeholder="— (none)"
                [showClear]="true"
                fluid
              />
            </label>
              </div>
              <div class="employee-detail__row">
                <gl-input label="FTE" formControlName="fte" type="number" [required]="true" />
                <gl-input type="date" label="Effective Date" formControlName="effectiveDate" [required]="true" placeholder="YYYY-MM-DD" />
              </div>
              <div class="employee-detail__row">
                <gl-input label="Reason" formControlName="reason" placeholder="e.g. Promotion, Department transfer" />
                <label class="employee-detail__field" for="emp-changeType-5">
                  Change Type (optional)
                  <p-select
                inputId="emp-changeType-5"
                formControlName="changeType"
                [options]="changeTypes"
                optionLabel="label"
                optionValue="value"
                placeholder="— (unclassified)"
                [showClear]="true"
                fluid
              />
            </label>
              </div>
              <div class="employee-detail__form-actions">
                <gl-button [loading]="transferring()" [disabled]="transferForm.invalid" (pressed)="transfer()">
                  Transfer Employee
                </gl-button>
              </div>
            </div>
          </section>

          <section class="employee-detail__card">
            <h2 class="employee-detail__card-title">Employment Status</h2>

            <div class="employee-detail__status-row">
              <label class="employee-detail__field" for="emp-sel-6">
                Status
                <p-select
                inputId="emp-sel-6"
                [ngModel]="selectedStatus()"
                (ngModelChange)="selectedStatus.set($event)"
                [options]="employmentStatuses"
                optionLabel="label"
                optionValue="value"
                fluid
              />
            </label>
              <gl-button [loading]="changingStatus()" (pressed)="changeStatus()">Update Status</gl-button>
            </div>
          </section>

          <section class="employee-detail__card">
            <h2 class="employee-detail__card-title">Access Management</h2>

            @if (accessStatus(); as status) {
              @if (status.userId) {
                <p>
                  Linked to <strong>{{ status.username }}</strong> —
                  <strong>{{ status.isUserActive ? 'Active' : 'Inactive' }}</strong>
                </p>
                <div class="employee-detail__status-row">
                  <gl-button variant="secondary" [loading]="accessActionLoading()" (pressed)="unlinkAccess()">Unlink</gl-button>
                  <gl-button variant="danger" [loading]="accessActionLoading()" [disabled]="!status.isUserActive" (pressed)="revokeAccess()">
                    Revoke Access
                  </gl-button>
                </div>
              } @else {
                <p class="employee-detail__subtitle">No user account linked to this employee.</p>

                <div class="employee-detail__row">
                  <gl-input label="Existing User ID" [(ngModel)]="linkUserIdInput" [ngModelOptions]="{ standalone: true }" placeholder="user GUID" />
                  <div class="employee-detail__status-row">
                    <gl-button variant="secondary" [loading]="accessActionLoading()" [disabled]="!linkUserIdInput" (pressed)="linkAccess()">
                      Link Existing Account
                    </gl-button>
                  </div>
                </div>

                <div class="employee-detail__row">
                  <gl-input label="New Username" [(ngModel)]="provisionUsernameInput" [ngModelOptions]="{ standalone: true }" />
                  <gl-input label="New Password" type="password" [(ngModel)]="provisionPasswordInput" [ngModelOptions]="{ standalone: true }" />
                </div>
                <div class="employee-detail__form-actions">
                  <gl-button
                    [loading]="accessActionLoading()"
                    [disabled]="!provisionUsernameInput || !provisionPasswordInput"
                    (pressed)="provisionAccess()"
                  >
                    Provision New Account
                  </gl-button>
                </div>
              }
            }
          </section>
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

  protected readonly genders = [...GENDERS];
  protected readonly employeeTypes = [...EMPLOYEE_TYPES];
  protected readonly employmentStatuses = [...EMPLOYMENT_STATUSES];
  protected readonly changeTypes = [...TRANSFER_CHANGE_TYPES];
  protected readonly employee = signal<Employee | null>(null);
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
        this.toastService.success('Account linked.');
        this.linkUserIdInput = '';
        this.accessActionLoading.set(false);
        this.loadAccessStatus();
      },
      error: () => {
        this.toastService.error('Failed to link account.');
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
        this.toastService.success('Account provisioned and linked.');
        this.provisionUsernameInput = '';
        this.provisionPasswordInput = '';
        this.accessActionLoading.set(false);
        this.loadAccessStatus();
      },
      error: () => {
        this.toastService.error('Failed to provision account.');
        this.accessActionLoading.set(false);
      },
    });
  }

  protected unlinkAccess(): void {
    this.accessActionLoading.set(true);

    this.accessManagementService.unlink(this.employeeId).subscribe({
      next: () => {
        this.toastService.success('Account unlinked.');
        this.accessActionLoading.set(false);
        this.loadAccessStatus();
      },
      error: () => {
        this.toastService.error('Failed to unlink account.');
        this.accessActionLoading.set(false);
      },
    });
  }

  protected revokeAccess(): void {
    this.accessActionLoading.set(true);

    this.accessManagementService.revoke(this.employeeId).subscribe({
      next: () => {
        this.toastService.success('Account access revoked.');
        this.accessActionLoading.set(false);
        this.loadAccessStatus();
      },
      error: () => {
        this.toastService.error('Failed to revoke account access.');
        this.accessActionLoading.set(false);
      },
    });
  }

  protected saveAppUser(): void {
    this.savingAppUser.set(true);
    this.employeeService.linkAppUser(this.employeeId, this.appUserId()).subscribe({
      next: () => {
        this.toastService.success('Account link saved.');
        this.savingAppUser.set(false);
        this.loadEmployee();
      },
      error: () => {
        this.toastService.error('Failed to save the account link — the user may already be linked to another employee.');
        this.savingAppUser.set(false);
      },
    });
  }

  private loadEmployee(): void {
    this.employeeService.getById(this.employeeId).subscribe((employee) => {
      this.employee.set(employee);
      this.selectedStatus.set(this.employmentStatuses.find((s) => s.name === employee.employmentStatus)?.value ?? 1);
      this.appUserId.set(employee.appUserId);

      this.personalForm.patchValue({
        firstName: employee.firstName,
        lastName: employee.lastName,
        middleName: employee.middleName ?? '',
        arabicFullName: employee.arabicFullName ?? '',
        gender: this.genders.find((g) => g.name === employee.gender)?.value ?? 1,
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
          this.toastService.success('Personal information updated.');
          this.savingPersonal.set(false);
          this.loadEmployee();
        },
        error: () => {
          this.toastService.error('Failed to update personal information.');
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
          this.toastService.success('Contact information updated.');
          this.savingContact.set(false);
        },
        error: () => {
          this.toastService.error('Failed to update contact information.');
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
          this.toastService.success('Employee transferred.');
          this.transferring.set(false);
          this.transferForm.reset({ fte: value.fte });
          this.vacantPositions.set([]);
          this.loadEmployee();
        },
        error: () => {
          this.toastService.error('Failed to transfer employee.');
          this.transferring.set(false);
        },
      });
  }

  protected changeStatus(): void {
    this.changingStatus.set(true);

    this.employeeService.setStatus(this.employeeId, this.selectedStatus()).subscribe({
      next: () => {
        this.toastService.success('Employment status updated.');
        this.changingStatus.set(false);
        this.loadEmployee();
      },
      error: () => {
        this.toastService.error('Failed to update employment status.');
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
        this.toastService.success(nextActive ? 'Employee record activated.' : 'Employee record deactivated.');
        this.togglingActive.set(false);
        this.loadEmployee();
      },
      error: () => {
        this.toastService.error('Failed to update employee record status.');
        this.togglingActive.set(false);
      },
    });
  }
}
