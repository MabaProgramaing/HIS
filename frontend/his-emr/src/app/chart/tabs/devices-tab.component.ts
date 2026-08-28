import { ChangeDetectionStrategy, Component, Input, OnInit, computed, inject, signal } from '@angular/core';
import { FormBuilder, ReactiveFormsModule, Validators } from '@angular/forms';
import { InputTextModule } from 'primeng/inputtext';
import { TableModule } from 'primeng/table';
import { ButtonComponent, InputComponent, PermissionService, ToastService } from '@greenland/his-shared';
import { PatientDevice, PatientDeviceService } from '../../patient-devices/patient-device.service';
import { ClinicalLookupComponent } from '../../clinical-reference/clinical-lookup.component';
import { ClinicalLookupItem, ClinicalLookupSource } from '../../clinical-reference/clinical-reference.service';
import { SectionCardComponent } from '../../shared/section-card.component';
import { EmptyStateComponent } from '../../shared/empty-state.component';

@Component({
  selector: 'his-emr-devices-tab',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [InputTextModule, ReactiveFormsModule, ButtonComponent, InputComponent, TableModule, ClinicalLookupComponent, SectionCardComponent, EmptyStateComponent],
  template: `
    <div class="devices-tab">
      <his-emr-section heading="Devices in place" [count]="loading() ? null : implantedDevices().length">
        @if (canWrite()) {
          <gl-button section-actions variant="secondary" (pressed)="formOpen.set(!formOpen())">
            {{ formOpen() ? 'Cancel' : 'Record device' }}
          </gl-button>
        }

        @if (formOpen()) {
        <form class="devices-tab__inline-form" [formGroup]="form" (ngSubmit)="record()">
          <his-emr-clinical-lookup [source]="deviceTypeSource" label="Device Type" [required]="true"
            [item]="deviceTypeItem()" (itemChange)="deviceTypeItem.set($event)" />
          @if (!deviceTypeItem()) {
            <gl-input label="Device Type (other — not in catalog)" formControlName="deviceTypeName" />
          }

          <label class="devices-tab__field">
            Implanted On
            <input pInputText type="date" formControlName="implantedOn" />
          </label>

          <gl-input label="Manufacturer" formControlName="manufacturer" />
          <gl-input label="Model" formControlName="model" />
          <gl-input label="Serial Number" formControlName="serialNumber" />
          <gl-input label="Lot Number" formControlName="lotNumber" />
          <gl-input label="Implant Location" formControlName="implantLocation" />
          <gl-input label="Notes" formControlName="notes" />

          <gl-button [loading]="recording()" [disabled]="!canRecord()" (pressed)="record()">Record Device</gl-button>
        </form>
        }

        @if (loading()) {
          <p class="devices-tab__meta">Loading devices…</p>
        } @else if (implantedDevices().length === 0) {
          <his-emr-empty
            message="No devices or implants currently in place."
            hint="Manufacturer, model, serial and lot are what make a device traceable in a recall."
            [actionLabel]="canWrite() && !formOpen() ? 'Record device' : null"
            (action)="formOpen.set(true)"
          />
        } @else {
          <p-table [value]="implantedDevices()" styleClass="gl-dense">
            <ng-template #header>
              <tr>
                <th>Device</th>
                <th>Manufacturer</th>
                <th>Model</th>
                <th>Serial</th>
                <th>Lot</th>
                <th>Implanted</th>
                <th>Site</th>
                <th class="devices-tab__actions-col">Actions</th>
              </tr>
            </ng-template>
            <ng-template #body let-device>
              <tr>
                <td class="devices-tab__name">{{ device.deviceTypeName }}</td>
                <td>{{ device.manufacturer ?? '—' }}</td>
                <td>{{ device.model ?? '—' }}</td>
                <td class="devices-tab__code">{{ device.serialNumber ?? '—' }}</td>
                <td class="devices-tab__code">{{ device.lotNumber ?? '—' }}</td>
                <td>{{ device.implantedOn }}</td>
                <td>{{ device.implantLocation ?? '—' }}</td>
                <td class="devices-tab__actions-col">
                  @if (canWrite()) {
                    <gl-button variant="secondary" (pressed)="openRemovalForm(device)">Record removal</gl-button>
                  }
                </td>
              </tr>
            </ng-template>
          </p-table>
        }
      </his-emr-section>

      @if (removedDevices().length > 0) {
        <his-emr-section heading="Removed devices" [count]="removedDevices().length">
          <p-table [value]="removedDevices()" styleClass="gl-dense">
            <ng-template #header>
              <tr>
                <th>Device</th>
                <th>Serial</th>
                <th>Implanted</th>
                <th>Removed</th>
                <th>Site</th>
              </tr>
            </ng-template>
            <ng-template #body let-device>
              <tr class="gl-row--inactive">
                <td>{{ device.deviceTypeName }}</td>
                <td class="devices-tab__code">{{ device.serialNumber ?? '—' }}</td>
                <td>{{ device.implantedOn }}</td>
                <td>{{ device.removedOn }}</td>
                <td>{{ device.implantLocation ?? '—' }}</td>
              </tr>
            </ng-template>
          </p-table>
        </his-emr-section>
      }

      @if (removalTarget(); as device) {
        <his-emr-section [heading]="'Record removal — ' + device.deviceTypeName">
          <form class="devices-tab__inline-form" [formGroup]="removalForm" (ngSubmit)="submitRemoval(device.id)">
            <label class="devices-tab__field">
              Removed On
              <input pInputText type="date" formControlName="removedOn" />
            </label>
            <gl-input label="Reason" formControlName="reason" />
            <gl-button [loading]="recording()" [disabled]="removalForm.invalid" (pressed)="submitRemoval(device.id)">Submit</gl-button>
            <gl-button variant="secondary" (pressed)="removalTarget.set(null)">Cancel</gl-button>
          </form>
        </his-emr-section>
      }
    </div>
  `,
})
export class DevicesTabComponent implements OnInit {
  @Input({ required: true }) patientId!: string;

  private readonly deviceService = inject(PatientDeviceService);
  private readonly toastService = inject(ToastService);
  private readonly permissionService = inject(PermissionService);
  private readonly formBuilder = inject(FormBuilder);

  protected readonly devices = signal<PatientDevice[]>([]);
  protected readonly loading = signal(false);
  protected readonly formOpen = signal(false);
  protected readonly canWrite = computed(() => this.permissionService.hasPermission('emr:devices:write'));

  protected readonly implantedDevices = computed(() => this.devices().filter((device) => !device.removedOn));
  protected readonly removedDevices = computed(() => this.devices().filter((device) => device.removedOn));
  protected readonly recording = signal(false);
  protected readonly removalTarget = signal<PatientDevice | null>(null);

  protected readonly deviceTypeSource: ClinicalLookupSource = { kind: 'catalog', catalog: 'device-type' };
  protected readonly deviceTypeItem = signal<ClinicalLookupItem | null>(null);

  protected readonly form = this.formBuilder.nonNullable.group({
    deviceTypeName: [''],
    implantedOn: [new Date().toISOString().slice(0, 10), Validators.required],
    manufacturer: [''],
    model: [''],
    serialNumber: [''],
    lotNumber: [''],
    implantLocation: [''],
    notes: [''],
  });

  protected readonly removalForm = this.formBuilder.nonNullable.group({
    removedOn: [new Date().toISOString().slice(0, 10), Validators.required],
    reason: [''],
  });

  ngOnInit(): void {
    this.load();
  }

  protected canRecord(): boolean {
    const hasType = this.deviceTypeItem() !== null || this.form.getRawValue().deviceTypeName.trim().length > 0;
    return this.form.valid && hasType;
  }

  protected record(): void {
    if (!this.canRecord()) {
      return;
    }

    const value = this.form.getRawValue();
    this.recording.set(true);

    this.deviceService
      .record({
        patientId: this.patientId,
        deviceTypeName: this.deviceTypeItem() ? null : value.deviceTypeName,
        implantedOn: value.implantedOn,
        deviceTypeItemId: this.deviceTypeItem()?.id ?? null,
        manufacturer: value.manufacturer || null,
        model: value.model || null,
        serialNumber: value.serialNumber || null,
        lotNumber: value.lotNumber || null,
        implantLocation: value.implantLocation || null,
        notes: value.notes || null,
      })
      .subscribe({
        next: () => {
          this.toastService.success('Device recorded.');
          this.deviceTypeItem.set(null);
          this.form.reset({
            deviceTypeName: '', implantedOn: new Date().toISOString().slice(0, 10), manufacturer: '', model: '',
            serialNumber: '', lotNumber: '', implantLocation: '', notes: '',
          });
          this.recording.set(false);
          this.load();
        },
        error: () => {
          this.toastService.error('Failed to record device.');
          this.recording.set(false);
        },
      });
  }

  protected openRemovalForm(device: PatientDevice): void {
    this.removalForm.reset({ removedOn: new Date().toISOString().slice(0, 10), reason: '' });
    this.removalTarget.set(device);
  }

  protected submitRemoval(id: string): void {
    if (this.removalForm.invalid) {
      return;
    }

    const value = this.removalForm.getRawValue();
    this.recording.set(true);

    this.deviceService.recordRemoval(id, value.removedOn, value.reason || null).subscribe({
      next: () => {
        this.toastService.success('Removal recorded.');
        this.removalTarget.set(null);
        this.recording.set(false);
        this.load();
      },
      error: () => {
        this.toastService.error('Failed to record removal.');
        this.recording.set(false);
      },
    });
  }

  private load(): void {
    this.loading.set(true);

    this.deviceService.listForPatient(this.patientId).subscribe({
      next: (devices) => {
        this.devices.set(devices);
        this.loading.set(false);
      },
      error: () => {
        this.toastService.error('Failed to load devices.');
        this.loading.set(false);
      },
    });
  }
}
