import { ChangeDetectionStrategy, Component, Input, OnInit, computed, inject, signal } from '@angular/core';
import { SlicePipe } from '@angular/common';
import { FormBuilder, ReactiveFormsModule, Validators } from '@angular/forms';
import { SelectModule } from 'primeng/select';
import { TableModule } from 'primeng/table';
import { ButtonComponent, InputComponent, PermissionService, ToastService } from '@greenland/his-shared';
import {
  MEDICATION_RECONCILIATION_CLASSIFICATION_OPTIONS,
  MEDICATION_TRANSITION_TYPE_OPTIONS,
  MedicationReconciliation,
  MedicationReconciliationClassification,
  MedicationTransitionType,
} from '../../medication-reconciliations/medication-reconciliation.models';
import { MedicationReconciliationService } from '../../medication-reconciliations/medication-reconciliation.service';
import { MedicationOrder } from '../../medication-orders/medication-order.models';
import { MedicationOrderService } from '../../medication-orders/medication-order.service';
import { Encounter } from '../../encounters/encounter.models';
import { EncounterService } from '../../encounters/encounter.service';
import { SectionCardComponent } from '../../shared/section-card.component';
import { EmptyStateComponent } from '../../shared/empty-state.component';

@Component({
  selector: 'his-emr-medication-reconciliation-tab',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [ReactiveFormsModule, ButtonComponent, InputComponent, SlicePipe, SelectModule, TableModule, SectionCardComponent, EmptyStateComponent],
  template: `
    <div class="medication-reconciliation-tab">
      <his-emr-section
        heading="Medication reconciliation"
        [count]="loading() ? null : reconciliations().length"
        subtitle="What the patient was on, against what they are on now"
      >
        @if (canWrite()) {
          <gl-button section-actions variant="secondary" (pressed)="formOpen.set(!formOpen())">
            {{ formOpen() ? 'Cancel' : 'Reconcile' }}
          </gl-button>
        }

        @if (formOpen()) {
        @if (encounters().length === 0 || medications().length === 0) {
          <p class="medication-reconciliation-tab__gap-notice">
            Reconciliation needs an open encounter and at least one medication on record.
          </p>
        } @else {
          <form class="medication-reconciliation-tab__inline-form" [formGroup]="form" (ngSubmit)="perform()">
            <label class="medication-reconciliation-tab__field" for="med-reconciliation-tab-encounter">
              Encounter
              <p-select
                inputId="med-reconciliation-tab-encounter"
                formControlName="encounterId"
                [options]="encounterOptions()"
                optionLabel="label"
                optionValue="value"
                placeholder="Select encounter..."
              />
            </label>

            <label class="medication-reconciliation-tab__field" for="med-reconciliation-tab-medication">
              Medication
              <p-select
                inputId="med-reconciliation-tab-medication"
                formControlName="medicationOrderId"
                [options]="medicationOptions()"
                optionLabel="label"
                optionValue="value"
                placeholder="Select medication..."
              />
            </label>

            <label class="medication-reconciliation-tab__field" for="med-reconciliation-tab-transition">
              Transition
              <p-select inputId="med-reconciliation-tab-transition" formControlName="transitionType" [options]="transitionTypeOptions" />
            </label>

            <label class="medication-reconciliation-tab__field" for="med-reconciliation-tab-classification">
              Classification
              <p-select inputId="med-reconciliation-tab-classification" formControlName="classification" [options]="classificationOptions" />
            </label>

            <gl-input label="Notes" formControlName="notes" />

            <gl-button [loading]="performing()" [disabled]="form.invalid" (pressed)="perform()">Submit</gl-button>
          </form>
        }
        }

        @if (loading()) {
          <p class="medication-reconciliation-tab__meta">Loading reconciliation records…</p>
        } @else if (reconciliations().length === 0) {
          <his-emr-empty
            message="No medication has been reconciled."
            hint="Reconciliation at admission, transfer and discharge is where medication errors are caught."
            [actionLabel]="canWrite() && !formOpen() ? 'Reconcile' : null"
            (action)="formOpen.set(true)"
          />
        } @else {
          <p-table [value]="reconciliations()" styleClass="gl-dense">
            <ng-template #header>
              <tr>
                <th>Date</th>
                <th>Medication</th>
                <th>Transition</th>
                <th>Classification</th>
                <th>Notes</th>
              </tr>
            </ng-template>
            <ng-template #body let-reconciliation>
              <tr>
                <td>{{ reconciliation.performedAt | slice: 0 : 10 }}</td>
                <td class="medication-reconciliation-tab__name">{{ medicationName(reconciliation.medicationOrderId) }}</td>
                <td>{{ reconciliation.transitionType }}</td>
                <td>{{ reconciliation.classification }}</td>
                <td>{{ reconciliation.notes ?? '—' }}</td>
              </tr>
            </ng-template>
          </p-table>
        }
      </his-emr-section>
    </div>
  `,
})
export class MedicationReconciliationTabComponent implements OnInit {
  @Input({ required: true }) patientId!: string;

  private readonly reconciliationService = inject(MedicationReconciliationService);
  private readonly medicationService = inject(MedicationOrderService);
  private readonly encounterService = inject(EncounterService);
  private readonly toastService = inject(ToastService);
  private readonly permissionService = inject(PermissionService);
  private readonly formBuilder = inject(FormBuilder);

  protected readonly reconciliations = signal<MedicationReconciliation[]>([]);
  protected readonly medications = signal<MedicationOrder[]>([]);
  protected readonly encounters = signal<Encounter[]>([]);
  protected readonly loading = signal(false);
  protected readonly formOpen = signal(false);
  protected readonly canWrite = computed(() => this.permissionService.hasPermission('emr:medication-reconciliation:write'));
  protected readonly performing = signal(false);

  protected readonly transitionTypeOptions = MEDICATION_TRANSITION_TYPE_OPTIONS;
  protected readonly classificationOptions = MEDICATION_RECONCILIATION_CLASSIFICATION_OPTIONS;

  protected readonly encounterOptions = computed(() =>
    this.encounters().map((encounter) => ({ label: `${encounter.startedAt.slice(0, 10)} — ${encounter.reason}`, value: encounter.id })),
  );

  protected readonly medicationOptions = computed(() =>
    this.medications().map((medication) => ({ label: `${medication.medicationName} (${medication.status})`, value: medication.id })),
  );

  protected readonly form = this.formBuilder.nonNullable.group({
    encounterId: [null as string | null, Validators.required],
    medicationOrderId: [null as string | null, Validators.required],
    transitionType: ['Admission' as MedicationTransitionType, Validators.required],
    classification: ['Continue' as MedicationReconciliationClassification, Validators.required],
    notes: [''],
  });

  ngOnInit(): void {
    this.load();

    this.encounterService.listForPatient(this.patientId, null, 50).subscribe((page) => {
      this.encounters.set([...page.items]);
    });

    this.medicationService.listForPatient(this.patientId, null, 100).subscribe((page) => {
      this.medications.set([...page.items]);
    });
  }

  protected medicationName(medicationOrderId: string): string {
    return this.medications().find((medication) => medication.id === medicationOrderId)?.medicationName ?? medicationOrderId;
  }

  protected perform(): void {
    if (this.form.invalid) {
      return;
    }

    const value = this.form.getRawValue();

    if (!value.encounterId || !value.medicationOrderId) {
      return;
    }

    this.performing.set(true);

    this.reconciliationService
      .perform({
        patientId: this.patientId,
        encounterId: value.encounterId,
        medicationOrderId: value.medicationOrderId,
        transitionType: value.transitionType,
        classification: value.classification,
        notes: value.notes || null,
      })
      .subscribe({
        next: () => {
          this.toastService.success('Reconciliation recorded.');
          this.form.reset({ encounterId: null, medicationOrderId: null, transitionType: 'Admission', classification: 'Continue', notes: '' });
          this.performing.set(false);
          this.load();
        },
        error: () => {
          this.toastService.error('Failed to record reconciliation.');
          this.performing.set(false);
        },
      });
  }

  private load(): void {
    this.loading.set(true);

    this.reconciliationService.listForPatient(this.patientId).subscribe({
      next: (reconciliations) => {
        this.reconciliations.set(reconciliations);
        this.loading.set(false);
      },
      error: () => {
        this.toastService.error('Failed to load reconciliation history.');
        this.loading.set(false);
      },
    });
  }
}
