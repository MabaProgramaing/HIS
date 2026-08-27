import { ChangeDetectionStrategy, Component, Input, OnInit, inject, signal } from '@angular/core';
import { FormBuilder, ReactiveFormsModule, Validators } from '@angular/forms';
import { InputTextModule } from 'primeng/inputtext';
import { TableModule } from 'primeng/table';
import { ButtonComponent, InputComponent, ToastService } from '@greenland/his-shared';
import { PatientDevice, PatientDeviceService } from '../../patient-devices/patient-device.service';
import { ClinicalLookupComponent } from '../../clinical-reference/clinical-lookup.component';
import { ClinicalLookupItem, ClinicalLookupSource } from '../../clinical-reference/clinical-reference.service';

@Component({
  selector: 'his-emr-devices-tab',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [InputTextModule, ReactiveFormsModule, ButtonComponent, InputComponent, TableModule, ClinicalLookupComponent],
  template: `
    <div class="devices-tab">
      <section class="devices-tab__form">
        <h2>Record Device / Implant</h2>
        <form [formGroup]="form" (ngSubmit)="record()">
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
      </section>

      <section>
        <h2>Devices &amp; Implants</h2>
        @if (loading()) {
          <p>Loading...</p>
        } @else if (devices().length === 0) {
          <p class="devices-tab__empty">No devices recorded.</p>
        } @else {
          <p-table [value]="devices()">
            <ng-template #header>
              <tr><th>Type</th><th>Serial / Lot</th><th>Implanted</th><th>Location</th><th>Removed</th><th>Actions</th></tr>
            </ng-template>
            <ng-template #body let-device>
              <tr>
                <td>{{ device.deviceTypeName }}</td>
                <td>{{ device.serialNumber ?? '—' }} / {{ device.lotNumber ?? '—' }}</td>
                <td>{{ device.implantedOn }}</td>
                <td>{{ device.implantLocation ?? '—' }}</td>
                <td>{{ device.removedOn ?? '—' }}</td>
                <td>
                  @if (!device.removedOn) {
                    <gl-button variant="secondary" (pressed)="openRemovalForm(device)">Record Removal</gl-button>
                  }
                </td>
              </tr>
            </ng-template>
          </p-table>
        }
      </section>

      @if (removalTarget(); as device) {
        <section class="devices-tab__inline-form">
          <h3>Record Removal — {{ device.deviceTypeName }}</h3>
          <form [formGroup]="removalForm" (ngSubmit)="submitRemoval(device.id)">
            <label class="devices-tab__field">
              Removed On
              <input pInputText type="date" formControlName="removedOn" />
            </label>
            <gl-input label="Reason" formControlName="reason" />
            <gl-button [loading]="recording()" [disabled]="removalForm.invalid" (pressed)="submitRemoval(device.id)">Submit</gl-button>
            <gl-button variant="secondary" (pressed)="removalTarget.set(null)">Close</gl-button>
          </form>
        </section>
      }
    </div>
  `,
})
export class DevicesTabComponent implements OnInit {
  @Input({ required: true }) patientId!: string;

  private readonly deviceService = inject(PatientDeviceService);
  private readonly toastService = inject(ToastService);
  private readonly formBuilder = inject(FormBuilder);

  protected readonly devices = signal<PatientDevice[]>([]);
  protected readonly loading = signal(false);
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
