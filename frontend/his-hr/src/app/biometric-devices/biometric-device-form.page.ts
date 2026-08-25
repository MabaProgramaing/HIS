import { ChangeDetectionStrategy, Component, inject, signal } from '@angular/core';
import { ActivatedRoute, Router } from '@angular/router';
import { FormBuilder, ReactiveFormsModule, Validators } from '@angular/forms';
import { AppShellLayoutComponent, ButtonComponent, InputComponent, ToastService } from '@greenland/his-shared';
import { SelectModule } from 'primeng/select';
import { HrNavComponent } from '../shared/hr-nav.component';
import { Facility } from '../facilities/facility.models';
import { FacilityService } from '../facilities/facility.service';
import { OrgUnit } from '../org-units/org-unit.models';
import { OrgUnitService } from '../org-units/org-unit.service';
import { DEVICE_TYPES } from './biometric-device.models';
import { BiometricDeviceService } from './biometric-device.service';

@Component({
  selector: 'his-hr-biometric-device-form-page',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [AppShellLayoutComponent, ButtonComponent, InputComponent, ReactiveFormsModule, SelectModule, HrNavComponent],
  template: `
    <gl-app-shell-layout>
      <div gl-sidebar-nav>
        <his-hr-nav />
      </div>

      <div class="contract-form">
        <h1>{{ isEditMode() ? 'Edit Biometric Device' : 'New Biometric Device' }}</h1>

        @if (isEditMode()) {
          <div class="contract-form__status-bar">
            <span>Status: <strong>{{ isActive() ? 'Active' : 'Inactive' }}</strong></span>
            <div class="contract-form__status-actions">
              <gl-button [variant]="isActive() ? 'danger' : 'primary'" [loading]="togglingActive()" (pressed)="toggleActive()">
                {{ isActive() ? 'Deactivate' : 'Activate' }}
              </gl-button>
            </div>
          </div>
        }

        <form [formGroup]="form" (ngSubmit)="save()" class="contract-form__card">
          <div class="contract-form__section-title">Identification</div>

          <div class="contract-form__row">
            <label class="contract-form__field" for="device-facility">
              Facility <span class="contract-form__required" aria-hidden="true">*</span>
              <p-select
                inputId="device-facility"
                formControlName="facilityId"
                [options]="facilities()"
                optionLabel="name"
                optionValue="id"
                placeholder="Select facility..."
                fluid
              />
            </label>
            <label class="contract-form__field" for="device-org-unit">
              Org Unit
              <p-select
                inputId="device-org-unit"
                formControlName="orgUnitId"
                [options]="orgUnits()"
                optionLabel="name"
                optionValue="id"
                placeholder="— (none)"
                [showClear]="true"
                fluid
              />
            </label>
          </div>

          <div class="contract-form__row">
            <gl-input label="Device Serial" formControlName="deviceSerial" [required]="true" placeholder="e.g. BIO-0042" />
            <gl-input label="Name" formControlName="name" [required]="true" placeholder="e.g. Main Entrance Scanner" />
          </div>

          <div class="contract-form__section-title">Device Details</div>

          <div class="contract-form__row">
            <label class="contract-form__field" for="device-type">
              Type <span class="contract-form__required" aria-hidden="true">*</span>
              <p-select
                inputId="device-type"
                formControlName="type"
                [options]="deviceTypes"
                optionLabel="label"
                optionValue="value"
                fluid
              />
            </label>
            <gl-input label="Vendor Name" formControlName="vendorName" [required]="true" placeholder="e.g. ZKTeco" />
          </div>

          <div class="contract-form__row">
            <gl-input label="IP Address" formControlName="ipAddress" placeholder="e.g. 192.168.1.50" />
            <gl-input label="Location" formControlName="location" placeholder="e.g. Building A, Main Gate" />
          </div>

          <div class="contract-form__actions">
            <gl-button variant="secondary" (pressed)="cancel()">Cancel</gl-button>
            <gl-button [loading]="saving()" [disabled]="form.invalid" (pressed)="save()">Save</gl-button>
          </div>
        </form>
      </div>
    </gl-app-shell-layout>
  `,
  styleUrl: '../contracts/contract-form.page.scss',
})
export class BiometricDeviceFormPage {
  private readonly biometricDeviceService = inject(BiometricDeviceService);
  private readonly facilityService = inject(FacilityService);
  private readonly orgUnitService = inject(OrgUnitService);
  private readonly toastService = inject(ToastService);
  private readonly router = inject(Router);
  private readonly route = inject(ActivatedRoute);
  private readonly formBuilder = inject(FormBuilder);

  protected readonly deviceTypes = [...DEVICE_TYPES];
  protected readonly facilities = signal<Facility[]>([]);
  protected readonly orgUnits = signal<OrgUnit[]>([]);
  protected readonly saving = signal(false);
  protected readonly isEditMode = signal(false);
  protected readonly isActive = signal(true);
  protected readonly togglingActive = signal(false);

  private deviceId: string | null = null;

  protected readonly form = this.formBuilder.nonNullable.group({
    facilityId: [null as string | null, Validators.required],
    orgUnitId: [null as string | null],
    deviceSerial: ['', Validators.required],
    name: ['', Validators.required],
    type: [1, Validators.required],
    vendorName: ['', Validators.required],
    ipAddress: [null as string | null],
    location: [null as string | null],
  });

  constructor() {
    this.form.controls.facilityId.valueChanges.subscribe((facilityId) => this.onFacilityChange(facilityId));

    this.route.paramMap.subscribe((params) => {
      const id = params.get('id');

      if (id) {
        this.deviceId = id;
        this.isEditMode.set(true);
        this.form.controls.facilityId.disable();
        this.form.controls.deviceSerial.disable();
        this.load();
      } else {
        this.facilityService.list(null, null, false, 1, 200).subscribe((page) => this.facilities.set([...page.items]));
      }
    });
  }

  private load(): void {
    if (!this.deviceId) {
      return;
    }

    this.biometricDeviceService.getById(this.deviceId).subscribe((device) => {
      this.isActive.set(device.isActive);
      this.facilities.set([{ id: device.facilityId, name: device.facilityName } as Facility]);
      this.loadOrgUnits(device.facilityId);

      this.form.patchValue({
        facilityId: device.facilityId,
        orgUnitId: device.orgUnitId,
        deviceSerial: device.deviceSerial,
        name: device.name,
        type: this.deviceTypes.find((t) => t.name === device.type)?.value ?? 1,
        vendorName: device.vendorName,
        ipAddress: device.ipAddress,
        location: device.location,
      });
    });
  }

  private onFacilityChange(facilityId: string | null): void {
    this.form.controls.orgUnitId.setValue(null);
    this.orgUnits.set([]);

    if (facilityId) {
      this.loadOrgUnits(facilityId);
    }
  }

  private loadOrgUnits(facilityId: string): void {
    this.orgUnitService.list(facilityId, null, false, 1, 200).subscribe((page) => this.orgUnits.set([...page.items]));
  }

  protected cancel(): void {
    this.router.navigate(['/biometric-devices']);
  }

  protected toggleActive(): void {
    if (!this.deviceId) {
      return;
    }

    const nextActive = !this.isActive();
    this.togglingActive.set(true);

    this.biometricDeviceService.setActive(this.deviceId, nextActive).subscribe({
      next: () => {
        this.isActive.set(nextActive);
        this.toastService.success(nextActive ? 'Device activated.' : 'Device deactivated.');
        this.togglingActive.set(false);
      },
      error: () => {
        this.toastService.error('Failed to update device status.');
        this.togglingActive.set(false);
      },
    });
  }

  protected save(): void {
    if (this.form.invalid) {
      return;
    }

    const value = this.form.getRawValue();
    this.saving.set(true);

    if (this.isEditMode() && this.deviceId) {
      this.biometricDeviceService
        .update({
          id: this.deviceId,
          name: value.name,
          type: value.type,
          vendorName: value.vendorName,
          ipAddress: value.ipAddress,
          location: value.location,
          orgUnitId: value.orgUnitId,
        })
        .subscribe({
          next: () => {
            this.toastService.success('Biometric device updated.');
            this.router.navigate(['/biometric-devices']);
          },
          error: () => {
            this.toastService.error('Failed to save biometric device.');
            this.saving.set(false);
          },
        });
      return;
    }

    if (value.facilityId === null) {
      return;
    }

    this.biometricDeviceService
      .create(
        {
          facilityId: value.facilityId,
          orgUnitId: value.orgUnitId,
          deviceSerial: value.deviceSerial,
          name: value.name,
          type: value.type,
          vendorName: value.vendorName,
          ipAddress: value.ipAddress,
          location: value.location,
        },
        crypto.randomUUID(),
      )
      .subscribe({
        next: () => {
          this.toastService.success('Biometric device created.');
          this.router.navigate(['/biometric-devices']);
        },
        error: () => {
          this.toastService.error('Failed to save biometric device.');
          this.saving.set(false);
        },
      });
  }
}
