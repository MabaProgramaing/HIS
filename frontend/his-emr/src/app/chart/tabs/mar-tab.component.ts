import { ChangeDetectionStrategy, Component, Input, OnInit, computed, inject, signal } from '@angular/core';
import { SlicePipe } from '@angular/common';
import { FormBuilder, ReactiveFormsModule, Validators } from '@angular/forms';
import { SelectModule } from 'primeng/select';
import { InputTextModule } from 'primeng/inputtext';
import { TableModule } from 'primeng/table';
import { ButtonComponent, InputComponent, ToastService } from '@greenland/his-shared';
import {
  MedicationAdministration,
  MedicationAdministrationService,
  MedicationAdministrationStatus,
  NOT_GIVEN_STATUS_OPTIONS,
} from '../../medication-administrations/medication-administration.service';
import { MedicationOrder } from '../../medication-orders/medication-order.models';
import { MedicationOrderService } from '../../medication-orders/medication-order.service';
import { ClinicalLookupComponent } from '../../clinical-reference/clinical-lookup.component';
import { ClinicalLookupItem, ClinicalLookupSource } from '../../clinical-reference/clinical-reference.service';

@Component({
  selector: 'his-emr-mar-tab',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [InputTextModule, ReactiveFormsModule, ButtonComponent, InputComponent, SlicePipe, SelectModule, TableModule, ClinicalLookupComponent],
  template: `
    <div class="mar-tab">
      <section class="mar-tab__form">
        <h2>Schedule Administration</h2>
        @if (activeOrders().length === 0) {
          <p class="mar-tab__empty">No active medication orders to schedule.</p>
        } @else {
          <form [formGroup]="scheduleForm" (ngSubmit)="schedule()">
            <label class="mar-tab__field" for="mar-tab-order">
              Medication Order
              <p-select
                inputId="mar-tab-order"
                formControlName="medicationOrderId"
                [options]="orderOptions()"
                optionLabel="label"
                optionValue="value"
                placeholder="Select order..."
              />
            </label>
            <label class="mar-tab__field">
              Scheduled Time
              <input pInputText type="datetime-local" formControlName="scheduledAt" />
            </label>
            <gl-button [loading]="acting()" [disabled]="scheduleForm.invalid" (pressed)="schedule()">Schedule</gl-button>
          </form>
        }
      </section>

      <section>
        <h2>Medication Administration Record</h2>
        @if (loading()) {
          <p>Loading...</p>
        } @else if (administrations().length === 0) {
          <p class="mar-tab__empty">No administrations recorded.</p>
        } @else {
          <p-table [value]="administrations()">
            <ng-template #header>
              <tr><th>Scheduled</th><th>Medication</th><th>Dose</th><th>Route</th><th>Status</th><th>Reason</th><th>Actions</th></tr>
            </ng-template>
            <ng-template #body let-administration>
              <tr>
                <td>{{ administration.scheduledAt | slice: 0 : 16 }}</td>
                <td>{{ administration.medicationName }}</td>
                <td>{{ administration.dose ?? '—' }}</td>
                <td>{{ administration.route ?? '—' }}</td>
                <td>{{ administration.status }}</td>
                <td>{{ administration.notGivenReason ?? '—' }}</td>
                <td>
                  @if (administration.status === 'Scheduled') {
                    <gl-button variant="secondary" (pressed)="recordGiven(administration)">Given</gl-button>
                    <gl-button variant="danger" (pressed)="openNotGivenForm(administration)">Not Given</gl-button>
                  }
                </td>
              </tr>
            </ng-template>
          </p-table>
        }
      </section>

      @if (notGivenTarget(); as administration) {
        <section class="mar-tab__inline-form">
          <h3>Record Not Given — {{ administration.medicationName }}</h3>
          <form [formGroup]="notGivenForm" (ngSubmit)="submitNotGiven(administration.id)">
            <label class="mar-tab__field" for="mar-tab-not-given-status">
              Status
              <p-select inputId="mar-tab-not-given-status" formControlName="status" [options]="notGivenStatusOptions" />
            </label>
            <his-emr-clinical-lookup [source]="reasonSource" label="Reason" [required]="true"
              [item]="reasonItem()" (itemChange)="reasonItem.set($event)" />
            @if (!reasonItem()) {
              <gl-input label="Reason (other — free text)" formControlName="reason" />
            }
            <gl-input label="Notes" formControlName="notes" />
            <gl-button [loading]="acting()" [disabled]="!canSubmitNotGiven()" (pressed)="submitNotGiven(administration.id)">Submit</gl-button>
            <gl-button variant="secondary" (pressed)="notGivenTarget.set(null)">Close</gl-button>
          </form>
        </section>
      }
    </div>
  `,
})
export class MarTabComponent implements OnInit {
  @Input({ required: true }) patientId!: string;

  private readonly marService = inject(MedicationAdministrationService);
  private readonly medicationService = inject(MedicationOrderService);
  private readonly toastService = inject(ToastService);
  private readonly formBuilder = inject(FormBuilder);

  protected readonly administrations = signal<MedicationAdministration[]>([]);
  protected readonly activeOrders = signal<MedicationOrder[]>([]);
  protected readonly loading = signal(false);
  protected readonly acting = signal(false);
  protected readonly notGivenTarget = signal<MedicationAdministration | null>(null);

  protected readonly notGivenStatusOptions = NOT_GIVEN_STATUS_OPTIONS;
  protected readonly reasonSource: ClinicalLookupSource = { kind: 'catalog', catalog: 'reason-not-administered' };
  protected readonly reasonItem = signal<ClinicalLookupItem | null>(null);

  protected readonly orderOptions = computed(() =>
    this.activeOrders().map((order) => ({
      label: `${order.medicationName} — ${order.dose}, ${order.frequency}`,
      value: order.id,
    })),
  );

  protected readonly scheduleForm = this.formBuilder.nonNullable.group({
    medicationOrderId: [null as string | null, Validators.required],
    scheduledAt: ['', Validators.required],
  });

  protected readonly notGivenForm = this.formBuilder.nonNullable.group({
    status: ['NotGiven' as MedicationAdministrationStatus, Validators.required],
    reason: [''],
    notes: [''],
  });

  ngOnInit(): void {
    this.load();
    this.medicationService.listForPatient(this.patientId, null, 50, 'Active').subscribe((page) => {
      this.activeOrders.set([...page.items]);
    });
  }

  protected schedule(): void {
    const value = this.scheduleForm.getRawValue();

    if (this.scheduleForm.invalid || !value.medicationOrderId) {
      return;
    }

    this.acting.set(true);

    this.marService.schedule(value.medicationOrderId, new Date(value.scheduledAt).toISOString()).subscribe({
      next: () => {
        this.toastService.success('Administration scheduled.');
        this.scheduleForm.reset({ medicationOrderId: null, scheduledAt: '' });
        this.acting.set(false);
        this.load();
      },
      error: () => {
        this.toastService.error('Failed to schedule administration.');
        this.acting.set(false);
      },
    });
  }

  protected recordGiven(administration: MedicationAdministration): void {
    this.marService.recordGiven(administration.id, null).subscribe({
      next: () => {
        this.toastService.success('Administration recorded as given.');
        this.load();
      },
      error: () => this.toastService.error('Failed to record administration.'),
    });
  }

  protected openNotGivenForm(administration: MedicationAdministration): void {
    this.notGivenForm.reset({ status: 'NotGiven', reason: '', notes: '' });
    this.reasonItem.set(null);
    this.notGivenTarget.set(administration);
  }

  protected canSubmitNotGiven(): boolean {
    return this.reasonItem() !== null || this.notGivenForm.getRawValue().reason.trim().length > 0;
  }

  protected submitNotGiven(id: string): void {
    if (!this.canSubmitNotGiven()) {
      return;
    }

    const value = this.notGivenForm.getRawValue();
    this.acting.set(true);

    const item = this.reasonItem();

    this.marService.recordNotGiven(id, value.status, item ? null : value.reason, item?.id ?? null, value.notes || null).subscribe({
      next: () => {
        this.toastService.success('Administration outcome recorded.');
        this.notGivenTarget.set(null);
        this.acting.set(false);
        this.load();
      },
      error: () => {
        this.toastService.error('Failed to record administration outcome.');
        this.acting.set(false);
      },
    });
  }

  private load(): void {
    this.loading.set(true);

    this.marService.listForPatient(this.patientId).subscribe({
      next: (administrations) => {
        this.administrations.set(administrations);
        this.loading.set(false);
      },
      error: () => {
        this.toastService.error('Failed to load the MAR.');
        this.loading.set(false);
      },
    });
  }
}
