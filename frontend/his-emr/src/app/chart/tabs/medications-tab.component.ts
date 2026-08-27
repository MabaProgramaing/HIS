import { ChangeDetectionStrategy, Component, Input, OnInit, computed, inject, signal } from '@angular/core';
import { SlicePipe } from '@angular/common';
import { FormBuilder, ReactiveFormsModule, Validators } from '@angular/forms';
import { SelectModule } from 'primeng/select';
import { InputTextModule } from 'primeng/inputtext';
import { TableModule } from 'primeng/table';
import { ButtonComponent, InputComponent, ToastService } from '@greenland/his-shared';
import {
  MEDICATION_FORWARD_STATUS_OPTIONS,
  MEDICATION_ROUTE_OPTIONS,
  MEDICATION_SOURCE_OPTIONS,
  MedicationOrder,
  MedicationOrderStatus,
  MedicationRoute,
  MedicationSource,
} from '../../medication-orders/medication-order.models';
import { MedicationOrderService } from '../../medication-orders/medication-order.service';
import { ClinicalLookupComponent } from '../../clinical-reference/clinical-lookup.component';
import { ClinicalLookupItem, ClinicalLookupSource } from '../../clinical-reference/clinical-reference.service';
import { Encounter } from '../../encounters/encounter.models';
import { EncounterService } from '../../encounters/encounter.service';

@Component({
  selector: 'his-emr-medications-tab',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [InputTextModule, ReactiveFormsModule, ButtonComponent, InputComponent, SlicePipe, SelectModule, TableModule, ClinicalLookupComponent],
  template: `
    <div class="medications-tab">
      <section>
        <h2>Active Medications</h2>
        <p class="medications-tab__hint">Review the active list below before prescribing to avoid duplicates.</p>
        @if (activeMedications().length === 0) {
          <p class="medications-tab__empty">No active medications.</p>
        } @else {
          <ul class="medications-tab__active-list">
            @for (medication of activeMedications(); track medication.id) {
              <li>{{ medication.medicationName }} — {{ medication.dose }}, {{ medication.route }}, {{ medication.frequency }}</li>
            }
          </ul>
        }
      </section>

      <section class="medications-tab__form">
        <h2>Prescribe Medication</h2>
        @if (encounters().length === 0) {
          <p class="medications-tab__empty">Open an encounter first before prescribing.</p>
        } @else {
          <form [formGroup]="form" (ngSubmit)="prescribe()">
            <label class="medications-tab__field" for="medications-tab-encounter">
              Encounter
              <p-select
                inputId="medications-tab-encounter"
                formControlName="encounterId"
                [options]="encounterOptions()"
                optionLabel="label"
                optionValue="value"
                placeholder="Select encounter..."
              />
            </label>

            <his-emr-clinical-lookup [source]="medicationSource" label="Medication" [required]="true"
              [item]="medicationItem()" (itemChange)="medicationItem.set($event)" />
            @if (!medicationItem()) {
              <gl-input label="Medication Name (other — not in formulary)" formControlName="medicationName" />
              <gl-input label="Generic Name" formControlName="genericName" />
              <gl-input label="Strength" formControlName="strength" />
            }

            <label class="medications-tab__field">
              Dose Value
              <input pInputText type="number" min="0" step="any" formControlName="doseValue" />
            </label>
            <his-emr-clinical-lookup [source]="doseUnitSource" label="Dose Unit"
              [item]="doseUnitItem()" (itemChange)="doseUnitItem.set($event)" />
            @if (!doseUnitItem()) {
              <gl-input label="Dose (other — free text)" formControlName="dose" />
            }

            <label class="medications-tab__field" for="medications-tab-route">
              Route
              <p-select inputId="medications-tab-route" formControlName="route" [options]="routeOptions" />
            </label>

            <his-emr-clinical-lookup [source]="frequencySource" label="Frequency" [required]="true"
              [item]="frequencyItem()" (itemChange)="frequencyItem.set($event)" />
            @if (!frequencyItem()) {
              <gl-input label="Frequency (other — free text)" formControlName="frequency" />
            }

            <label class="medications-tab__field">
              Duration (days)
              <input pInputText type="number" min="1" step="1" formControlName="durationDays" />
            </label>

            <label class="medications-tab__field">
              Start Date
              <input pInputText type="date" formControlName="startDate" />
            </label>

            <label class="medications-tab__field" for="medications-tab-source">
              Setting
              <p-select inputId="medications-tab-source" formControlName="source" [options]="sourceOptions" />
            </label>

            <his-emr-clinical-lookup [source]="diagnosisSource" label="Indication (diagnosis)"
              [item]="indicationItem()" (itemChange)="indicationItem.set($event)" />
            @if (!indicationItem()) {
              <gl-input label="Indication (other — free text)" formControlName="indication" />
            }
            <gl-input label="Instructions" formControlName="instructions" />

            <gl-button [loading]="prescribing()" [disabled]="!canPrescribe()" (pressed)="prescribe()">Prescribe</gl-button>
          </form>
        }
      </section>

      <section>
        <h2>Medication History</h2>
        @if (loading()) {
          <p>Loading...</p>
        } @else if (medications().length === 0) {
          <p class="medications-tab__empty">No medications recorded.</p>
        } @else {
          <p-table [value]="medications()">
            <ng-template #header>
              <tr><th>Start</th><th>Medication</th><th>Dose</th><th>Route</th><th>Frequency</th><th>Status</th><th>Actions</th></tr>
            </ng-template>
            <ng-template #body let-medication>
              <tr>
                <td>{{ medication.startDate | slice: 0 : 10 }}</td>
                <td>{{ medication.medicationName }}</td>
                <td>{{ medication.dose }}</td>
                <td>{{ medication.route }}</td>
                <td>{{ medication.frequency }}</td>
                <td>{{ medication.status }}</td>
                <td>
                  @if (medication.status === 'Active' || medication.status === 'OnHold') {
                    <gl-button variant="secondary" (pressed)="openAdvanceForm(medication)">Advance</gl-button>
                    <gl-button variant="danger" (pressed)="openDiscontinueForm(medication)">Discontinue</gl-button>
                  }
                </td>
              </tr>
            </ng-template>
          </p-table>
          @if (hasMore()) {
            <gl-button variant="secondary" [loading]="loading()" (pressed)="loadMore()">Load more</gl-button>
          }
        }
      </section>

      @if (advancingOrder(); as medication) {
        <section class="medications-tab__inline-form">
          <h3>Advance Status</h3>
          <form [formGroup]="advanceForm" (ngSubmit)="submitAdvance(medication.id)">
            <label class="medications-tab__field" for="medications-tab-target-status">
              Target Status
              <p-select inputId="medications-tab-target-status" formControlName="targetStatus" [options]="forwardStatusOptions" />
            </label>
            <gl-button [loading]="transitioning()" (pressed)="submitAdvance(medication.id)">Submit</gl-button>
            <gl-button variant="secondary" (pressed)="advancingOrder.set(null)">Cancel</gl-button>
          </form>
        </section>
      }

      @if (discontinuingOrder(); as medication) {
        <section class="medications-tab__inline-form">
          <h3>Discontinue Medication</h3>
          <form [formGroup]="discontinueForm" (ngSubmit)="submitDiscontinue(medication.id)">
            <his-emr-clinical-lookup [source]="discontinueReasonSource" label="Reason" [required]="true"
              [item]="discontinueReasonItem()" (itemChange)="discontinueReasonItem.set($event)" />
            @if (!discontinueReasonItem()) {
              <gl-input label="Reason (other — free text)" formControlName="reason" />
            }
            <gl-button [loading]="transitioning()" [disabled]="!canDiscontinue()" (pressed)="submitDiscontinue(medication.id)">Submit</gl-button>
            <gl-button variant="secondary" (pressed)="discontinuingOrder.set(null)">Cancel</gl-button>
          </form>
        </section>
      }
    </div>
  `,
})
export class MedicationsTabComponent implements OnInit {
  @Input({ required: true }) patientId!: string;

  private readonly medicationService = inject(MedicationOrderService);
  private readonly encounterService = inject(EncounterService);
  private readonly toastService = inject(ToastService);
  private readonly formBuilder = inject(FormBuilder);

  protected readonly medications = signal<MedicationOrder[]>([]);
  protected readonly activeMedications = signal<MedicationOrder[]>([]);
  protected readonly encounters = signal<Encounter[]>([]);
  protected readonly loading = signal(false);
  protected readonly prescribing = signal(false);
  protected readonly transitioning = signal(false);
  protected readonly hasMore = signal(false);

  protected readonly advancingOrder = signal<MedicationOrder | null>(null);
  protected readonly discontinuingOrder = signal<MedicationOrder | null>(null);

  protected readonly routeOptions = MEDICATION_ROUTE_OPTIONS;

  protected readonly medicationSource: ClinicalLookupSource = { kind: 'medications' };
  protected readonly doseUnitSource: ClinicalLookupSource = { kind: 'catalog', catalog: 'dose-unit' };
  protected readonly frequencySource: ClinicalLookupSource = { kind: 'catalog', catalog: 'frequency' };
  protected readonly diagnosisSource: ClinicalLookupSource = { kind: 'diagnoses' };
  protected readonly discontinueReasonSource: ClinicalLookupSource = { kind: 'catalog', catalog: 'reason-discontinuation' };
  protected readonly medicationItem = signal<ClinicalLookupItem | null>(null);
  protected readonly doseUnitItem = signal<ClinicalLookupItem | null>(null);
  protected readonly frequencyItem = signal<ClinicalLookupItem | null>(null);
  protected readonly indicationItem = signal<ClinicalLookupItem | null>(null);
  protected readonly discontinueReasonItem = signal<ClinicalLookupItem | null>(null);
  protected readonly sourceOptions = MEDICATION_SOURCE_OPTIONS;
  protected readonly forwardStatusOptions = MEDICATION_FORWARD_STATUS_OPTIONS;

  protected readonly encounterOptions = computed(() =>
    this.encounters().map((encounter) => ({ label: `${encounter.startedAt.slice(0, 10)} — ${encounter.reason}`, value: encounter.id })),
  );

  private nextCursor: string | null = null;

  protected readonly form = this.formBuilder.nonNullable.group({
    encounterId: [null as string | null, Validators.required],
    medicationName: [''],
    genericName: [''],
    strength: [''],
    dose: [''],
    doseValue: [null as number | null],
    route: ['Oral' as MedicationRoute, Validators.required],
    frequency: [''],
    durationDays: [null as number | null],
    startDate: [new Date().toISOString().slice(0, 10), Validators.required],
    source: ['Outpatient' as MedicationSource, Validators.required],
    indication: [''],
    instructions: [''],
  });

  protected readonly advanceForm = this.formBuilder.nonNullable.group({
    targetStatus: ['OnHold' as MedicationOrderStatus, Validators.required],
  });

  protected readonly discontinueForm = this.formBuilder.nonNullable.group({
    reason: [''],
  });

  protected canDiscontinue(): boolean {
    return this.discontinueReasonItem() !== null || this.discontinueForm.getRawValue().reason.trim().length > 0;
  }

  ngOnInit(): void {
    this.load(true);
    this.loadActive();

    this.encounterService.listForPatient(this.patientId, null, 50).subscribe((page) => {
      this.encounters.set([...page.items]);
    });
  }

  protected loadMore(): void {
    this.load(false);
  }

  protected canPrescribe(): boolean {
    const value = this.form.getRawValue();
    const hasMedication = this.medicationItem() !== null || value.medicationName.trim().length > 0;
    const hasDose = (value.doseValue !== null && this.doseUnitItem() !== null) || value.dose.trim().length > 0;
    const hasFrequency = this.frequencyItem() !== null || value.frequency.trim().length > 0;
    return this.form.valid && hasMedication && hasDose && hasFrequency;
  }

  protected prescribe(): void {
    if (!this.canPrescribe()) {
      return;
    }

    const value = this.form.getRawValue();

    if (!value.encounterId) {
      return;
    }

    this.prescribing.set(true);

    const doseUnit = this.doseUnitItem();
    const dose = value.doseValue !== null && doseUnit ? value.doseValue + ' ' + doseUnit.nameEn : value.dose;
    const frequency = this.frequencyItem()?.nameEn ?? value.frequency;

    this.medicationService
      .prescribe({
        patientId: this.patientId,
        encounterId: value.encounterId,
        medicationName: this.medicationItem() ? null : value.medicationName,
        dose,
        route: value.route,
        frequency,
        startDate: value.startDate,
        source: value.source,
        genericName: value.genericName || null,
        brand: null,
        strength: value.strength || null,
        duration: value.durationDays !== null ? value.durationDays + ' days' : null,
        timing: null,
        endDate: null,
        indication: this.indicationItem()?.nameEn ?? (value.indication || null),
        instructions: value.instructions || null,
        medicationDefinitionId: this.medicationItem()?.id ?? null,
        doseValue: value.doseValue,
        doseUnitItemId: doseUnit?.id ?? null,
        frequencyItemId: this.frequencyItem()?.id ?? null,
        durationDays: value.durationDays,
        indicationDiagnosisId: this.indicationItem()?.id ?? null,
      })
      .subscribe({
        next: () => {
          this.toastService.success('Medication prescribed.');
          this.medicationItem.set(null);
          this.doseUnitItem.set(null);
          this.frequencyItem.set(null);
          this.indicationItem.set(null);
          this.form.reset({
            encounterId: null,
            medicationName: '',
            genericName: '',
            strength: '',
            dose: '',
            doseValue: null,
            route: 'Oral',
            frequency: '',
            durationDays: null,
            startDate: new Date().toISOString().slice(0, 10),
            source: 'Outpatient',
            indication: '',
            instructions: '',
          });
          this.prescribing.set(false);
          this.load(true);
          this.loadActive();
        },
        error: () => {
          this.toastService.error('Failed to prescribe medication.');
          this.prescribing.set(false);
        },
      });
  }

  protected openAdvanceForm(medication: MedicationOrder): void {
    this.advanceForm.reset({ targetStatus: medication.status === 'Active' ? 'OnHold' : 'Active' });
    this.advancingOrder.set(medication);
    this.discontinuingOrder.set(null);
  }

  protected submitAdvance(id: string): void {
    if (this.advanceForm.invalid) {
      return;
    }

    this.transitioning.set(true);

    this.medicationService.advanceStatus(id, this.advanceForm.getRawValue().targetStatus).subscribe({
      next: () => {
        this.toastService.success('Medication status updated.');
        this.transitioning.set(false);
        this.advancingOrder.set(null);
        this.load(true);
        this.loadActive();
      },
      error: () => {
        this.toastService.error('Failed to update medication status.');
        this.transitioning.set(false);
      },
    });
  }

  protected openDiscontinueForm(medication: MedicationOrder): void {
    this.discontinueForm.reset({ reason: '' });
    this.discontinueReasonItem.set(null);
    this.discontinuingOrder.set(medication);
    this.advancingOrder.set(null);
  }

  protected submitDiscontinue(id: string): void {
    if (!this.canDiscontinue()) {
      return;
    }

    this.transitioning.set(true);

    const reasonItem = this.discontinueReasonItem();
    const reason = reasonItem?.nameEn ?? this.discontinueForm.getRawValue().reason;

    this.medicationService.discontinue(id, reason, reasonItem?.id ?? null).subscribe({
      next: () => {
        this.toastService.success('Medication discontinued.');
        this.transitioning.set(false);
        this.discontinuingOrder.set(null);
        this.load(true);
        this.loadActive();
      },
      error: () => {
        this.toastService.error('Failed to discontinue medication.');
        this.transitioning.set(false);
      },
    });
  }

  private loadActive(): void {
    this.medicationService.listForPatient(this.patientId, null, 50, 'Active').subscribe((page) => {
      this.activeMedications.set([...page.items]);
    });
  }

  private load(reset: boolean): void {
    if (reset) {
      this.nextCursor = null;
      this.medications.set([]);
    }

    this.loading.set(true);

    this.medicationService.listForPatient(this.patientId, this.nextCursor).subscribe({
      next: (page) => {
        this.medications.update((current) => [...current, ...page.items]);
        this.nextCursor = page.nextCursor;
        this.hasMore.set(page.hasMore);
        this.loading.set(false);
      },
      error: () => {
        this.toastService.error('Failed to load medications.');
        this.loading.set(false);
      },
    });
  }
}
