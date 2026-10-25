import { ChangeDetectionStrategy, Component, computed, inject, signal } from '@angular/core';
import { FormBuilder, ReactiveFormsModule, Validators } from '@angular/forms';
import {
  AppShellLayoutComponent, ButtonComponent, DataTableCellDirective, DataTableComponent, DataTableFiltersDirective,
  FormDialogComponent, InputComponent, SelectComponent, ToastService, type DataTableColumn,
} from '@greenland/his-shared';
import { TranslatePipe, TranslateService } from '@ngx-translate/core';
import { TagModule } from 'primeng/tag';
import { HrNavComponent } from '../shared/hr-nav.component';
import { Facility } from '../facilities/facility.models';
import { FacilityService } from '../facilities/facility.service';
import { OrgUnit } from '../org-units/org-unit.models';
import { OrgUnitService } from '../org-units/org-unit.service';
import { BiometricDevice, DEVICE_TYPES } from './biometric-device.models';
import { BiometricDeviceService } from './biometric-device.service';

@Component({
  selector: 'his-hr-biometric-device-list-page',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [
    AppShellLayoutComponent,
    ButtonComponent,
    InputComponent,
    SelectComponent,
    FormDialogComponent,
    ReactiveFormsModule,
    DataTableCellDirective,
    DataTableComponent,
    DataTableFiltersDirective,
    TagModule,
    HrNavComponent,
    TranslatePipe,
  ],
  template: `
    <gl-app-shell-layout [showThemeToggle]="true">
      <div gl-sidebar-nav>
        <his-hr-nav />
      </div>

      <div class="contract-list">
        <gl-data-table
          [items]="devices()"
          [columns]="columns()"
          [loading]="loading()"
          [lazy]="false"
          [clickableRows]="true"
          [rowKey]="'id'"
          [title]="'biometricDevices.list.title' | translate"
          [showFiltersButton]="true"
          [activeFilterSummary]="showInactive() ? [('common.showInactive' | translate)] : []"
          (clearFilters)="showInactive.set(false); load()"
          (rowClick)="openEdit($event)"
        >
          <gl-button toolbar-actions (pressed)="openCreate()">{{ 'biometricDevices.list.newDevice' | translate }}</gl-button>
          <ng-template glFilters>
            <gl-button variant="secondary" (pressed)="toggleShowInactive()">
              {{ (showInactive() ? 'biometricDevices.list.hideInactive' : 'common.showInactive') | translate }}
            </gl-button>
          </ng-template>
          <ng-template glCell="status" let-device>
            <p-tag [severity]="device.isActive ? 'success' : 'secondary'" [value]="(device.isActive ? 'common.active' : 'common.inactive') | translate" />
          </ng-template>
        </gl-data-table>
      </div>

      <gl-form-dialog
        [visible]="showDialog()"
        (visibleChange)="showDialog.set($event)"
        [header]="(isEditMode() ? 'biometricDevices.form.editTitle' : 'biometricDevices.form.newTitle') | translate"
        [saving]="saving()"
        [saveDisabled]="form.invalid"
        [saveLabel]="'common.save' | translate"
        [cancelLabel]="'common.cancel' | translate"
        (save)="save()"
        (cancelled)="showDialog.set(false)"
      >
        <form [formGroup]="form" class="contract-list__dialog-form">
          @if (isEditMode()) {
            <div class="contract-list__dialog-status">
              <p-tag [severity]="isActive() ? 'success' : 'secondary'" [value]="(isActive() ? 'common.active' : 'common.inactive') | translate" />
              <gl-button variant="ghost" [loading]="togglingActive()" (pressed)="toggleActive()">
                {{ (isActive() ? 'common.deactivate' : 'common.activate') | translate }}
              </gl-button>
            </div>
          }

          <div class="contract-list__dialog-row">
            <gl-select
              [label]="'common.facility' | translate"
              formControlName="facilityId"
              [required]="true"
              [options]="facilities()"
              optionLabel="name"
              optionValue="id"
              [placeholder]="'biometricDevices.form.selectFacility' | translate"
            />
            <gl-select
              [label]="'biometricDevices.form.orgUnit' | translate"
              formControlName="orgUnitId"
              [options]="orgUnits()"
              optionLabel="name"
              optionValue="id"
              [placeholder]="'biometricDevices.form.noneOption' | translate"
              [showClear]="true"
            />
          </div>

          <div class="contract-list__dialog-row">
            <gl-input
              [label]="'biometricDevices.form.deviceSerial' | translate"
              formControlName="deviceSerial"
              [required]="true"
              [placeholder]="'biometricDevices.form.deviceSerialPlaceholder' | translate"
            />
            <gl-input [label]="'common.name' | translate" formControlName="name" [required]="true" [placeholder]="'biometricDevices.form.namePlaceholder' | translate" />
          </div>

          <div class="contract-list__dialog-row">
            <gl-select [label]="'common.type' | translate" formControlName="type" [required]="true" [options]="deviceTypes()" optionLabel="label" optionValue="value" />
            <gl-input
              [label]="'biometricDevices.form.vendorName' | translate"
              formControlName="vendorName"
              [required]="true"
              [placeholder]="'biometricDevices.form.vendorNamePlaceholder' | translate"
            />
          </div>

          <div class="contract-list__dialog-row">
            <gl-input [label]="'biometricDevices.form.ipAddress' | translate" formControlName="ipAddress" [placeholder]="'biometricDevices.form.ipAddressPlaceholder' | translate" />
            <gl-input [label]="'biometricDevices.form.location' | translate" formControlName="location" [placeholder]="'biometricDevices.form.locationPlaceholder' | translate" />
          </div>
        </form>
      </gl-form-dialog>
    </gl-app-shell-layout>
  `,
  styleUrl: '../requisitions/requisition-list.page.scss',
})
export class BiometricDeviceListPage {
  private readonly biometricDeviceService = inject(BiometricDeviceService);
  private readonly facilityService = inject(FacilityService);
  private readonly orgUnitService = inject(OrgUnitService);
  private readonly toastService = inject(ToastService);
  private readonly formBuilder = inject(FormBuilder);
  protected readonly translate = inject(TranslateService);

  protected readonly devices = signal<BiometricDevice[]>([]);
  protected readonly loading = signal(false);
  protected readonly showInactive = signal(false);

  protected readonly columns = computed<DataTableColumn<BiometricDevice>[]>(() => {
    this.translate.currentLang();
    return [
      { key: 'serial', header: this.translate.instant('biometricDevices.list.serial'), alwaysVisible: true, cell: (row) => row.deviceSerial },
      { key: 'name', header: this.translate.instant('common.name'), cell: (row) => row.name },
      { key: 'facility', header: this.translate.instant('common.facility'), cell: (row) => row.facilityName },
      { key: 'orgUnit', header: this.translate.instant('biometricDevices.list.orgUnit'), cell: (row) => row.orgUnitName ?? '—' },
      { key: 'type', header: this.translate.instant('common.type'), cell: (row) => this.deviceTypeLabel(row.type) },
      { key: 'vendor', header: this.translate.instant('biometricDevices.list.vendor'), cell: (row) => row.vendorName },
      { key: 'status', header: this.translate.instant('common.status'), exportable: false },
      { key: 'lastSync', header: this.translate.instant('biometricDevices.list.lastSync'), cell: (row) => (row.lastSyncAt ? row.lastSyncAt.substring(0, 10) : '—') },
    ];
  });

  protected readonly deviceTypes = computed(() => {
    this.translate.currentLang();
    return DEVICE_TYPES.map((t) => ({ value: t.value, label: this.translate.instant(`biometricDevices.types.${t.translationKey}`) }));
  });
  protected readonly facilities = signal<Facility[]>([]);
  protected readonly orgUnits = signal<OrgUnit[]>([]);

  protected readonly showDialog = signal(false);
  protected readonly isEditMode = signal(false);
  protected readonly isActive = signal(true);
  protected readonly togglingActive = signal(false);
  protected readonly saving = signal(false);

  private editingId: string | null = null;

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
    this.load();
    this.form.controls.facilityId.valueChanges.subscribe((facilityId) => this.onFacilityChange(facilityId));
  }

  protected toggleShowInactive(): void {
    this.showInactive.update((value) => !value);
    this.load();
  }

  protected deviceTypeLabel(type: string): string {
    const found = DEVICE_TYPES.find((t) => t.name === type);
    return found ? this.translate.instant(`biometricDevices.types.${found.translationKey}`) : type;
  }

  protected openCreate(): void {
    this.editingId = null;
    this.isEditMode.set(false);
    this.form.reset({ facilityId: null, orgUnitId: null, deviceSerial: '', name: '', type: 1, vendorName: '', ipAddress: null, location: null });
    this.form.controls.facilityId.enable();
    this.form.controls.deviceSerial.enable();
    this.orgUnits.set([]);
    this.facilityService.list(null, null, false, 1, 200).subscribe((page) => this.facilities.set([...page.items]));
    this.showDialog.set(true);
  }

  protected openEdit(device: BiometricDevice): void {
    this.editingId = device.id;
    this.isEditMode.set(true);
    this.isActive.set(device.isActive);
    this.facilities.set([{ id: device.facilityId, name: device.facilityName } as Facility]);
    this.loadOrgUnits(device.facilityId);

    this.form.reset({
      facilityId: device.facilityId,
      orgUnitId: device.orgUnitId,
      deviceSerial: device.deviceSerial,
      name: device.name,
      type: DEVICE_TYPES.find((t) => t.name === device.type)?.value ?? 1,
      vendorName: device.vendorName,
      ipAddress: device.ipAddress,
      location: device.location,
    });
    this.form.controls.facilityId.disable();
    this.form.controls.deviceSerial.disable();
    this.showDialog.set(true);
  }

  protected toggleActive(): void {
    if (!this.editingId) {
      return;
    }

    const nextActive = !this.isActive();
    this.togglingActive.set(true);

    this.biometricDeviceService.setActive(this.editingId, nextActive).subscribe({
      next: () => {
        this.isActive.set(nextActive);
        this.toastService.success(this.translate.instant(nextActive ? 'biometricDevices.toast.activated' : 'biometricDevices.toast.deactivated'));
        this.togglingActive.set(false);
        this.load();
      },
      error: () => {
        this.toastService.error(this.translate.instant('biometricDevices.toast.updateStatusFailed'));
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

    if (this.isEditMode() && this.editingId) {
      this.biometricDeviceService
        .update({
          id: this.editingId,
          name: value.name,
          type: value.type,
          vendorName: value.vendorName,
          ipAddress: value.ipAddress,
          location: value.location,
          orgUnitId: value.orgUnitId,
        })
        .subscribe({
          next: () => {
            this.toastService.success(this.translate.instant('biometricDevices.toast.updated'));
            this.saving.set(false);
            this.showDialog.set(false);
            this.load();
          },
          error: () => {
            this.toastService.error(this.translate.instant('biometricDevices.toast.saveFailed'));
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
          this.toastService.success(this.translate.instant('biometricDevices.toast.created'));
          this.saving.set(false);
          this.showDialog.set(false);
          this.load();
        },
        error: () => {
          this.toastService.error(this.translate.instant('biometricDevices.toast.saveFailed'));
          this.saving.set(false);
        },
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

  protected load(): void {
    this.loading.set(true);

    this.biometricDeviceService.list(null, this.showInactive()).subscribe({
      next: (devices) => {
        this.devices.set([...devices]);
        this.loading.set(false);
      },
      error: () => {
        this.toastService.error(this.translate.instant('biometricDevices.toast.loadFailed'));
        this.loading.set(false);
      },
    });
  }
}
