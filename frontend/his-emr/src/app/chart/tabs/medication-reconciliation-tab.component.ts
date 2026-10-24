import { TranslatePipe, TranslateService } from '@ngx-translate/core';
import { ChangeDetectionStrategy, Component, Input, OnInit, computed, inject, signal } from '@angular/core';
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
import { EmrEnumPipe } from '../../shared/enum-label';
import { EmrWhenPipe, localDay } from '../../shared/local-time';

interface CompareRow {
  name: string;
  home: MedicationOrder | null;
  hospital: MedicationOrder | null;
  decision: MedicationReconciliation | null;
}

@Component({
  selector: 'his-emr-medication-reconciliation-tab',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [EmrWhenPipe, EmrEnumPipe, TranslatePipe, ReactiveFormsModule, ButtonComponent, InputComponent, SelectModule, TableModule, SectionCardComponent, EmptyStateComponent],
  template: `
    <div class="medication-reconciliation-tab">
      <his-emr-section
        [heading]="'emr.s.medicationReconciliation' | translate"
        [count]="loading() ? null : reconciliations().length"
        [subtitle]="'emr.s.whatThePatientWasOnAgainstWhatTheyAreOnNow' | translate"
      >
        @if (canWrite()) {
          <gl-button section-actions variant="secondary" (pressed)="formOpen.set(!formOpen())">
            {{ formOpen() ? ('emr.s.cancel' | translate) : ('emr.s.reconcile' | translate) }}
          </gl-button>
        }

        @if (formOpen()) {
        @if (encounters().length === 0 || medications().length === 0) {
          <p class="medication-reconciliation-tab__gap-notice">
            {{ 'emr.s.reconciliationNeedsAnOpenEncounterAndAtLeast' | translate }}
          </p>
        } @else {
          <form class="medication-reconciliation-tab__inline-form" [formGroup]="form" (ngSubmit)="perform()">
            <label class="medication-reconciliation-tab__field" for="med-reconciliation-tab-encounter">
              {{ 'emr.s.encounter' | translate }}
              <p-select
                inputId="med-reconciliation-tab-encounter"
                formControlName="encounterId"
                [options]="encounterOptions()"
                optionLabel="label"
                optionValue="value"
                [placeholder]="'emr.s.selectEncounter' | translate"
              />
            </label>

            <label class="medication-reconciliation-tab__field" for="med-reconciliation-tab-medication">
              {{ 'emr.s.medication' | translate }}
              <p-select
                inputId="med-reconciliation-tab-medication"
                formControlName="medicationOrderId"
                [options]="medicationOptions()"
                optionLabel="label"
                optionValue="value"
                [placeholder]="'emr.s.selectMedication' | translate"
              />
            </label>

            <label class="medication-reconciliation-tab__field" for="med-reconciliation-tab-transition">
              {{ 'emr.s.transition' | translate }}
              <p-select inputId="med-reconciliation-tab-transition" formControlName="transitionType" [options]="transitionTypeOptions">
                <ng-template #item let-option>{{ option | emrEnum }}</ng-template>
                <ng-template #selectedItem let-option>{{ option | emrEnum }}</ng-template>
              </p-select>
            </label>

            <label class="medication-reconciliation-tab__field" for="med-reconciliation-tab-classification">
              {{ 'emr.s.classification' | translate }}
              <p-select inputId="med-reconciliation-tab-classification" formControlName="classification" [options]="classificationOptions">
                <ng-template #item let-option>{{ option | emrEnum }}</ng-template>
                <ng-template #selectedItem let-option>{{ option | emrEnum }}</ng-template>
              </p-select>
            </label>

            <gl-input [label]="'emr.s.notes' | translate" formControlName="notes" />

            <gl-button [loading]="performing()" [disabled]="form.invalid" (pressed)="perform()">{{ 'emr.s.submit' | translate }}</gl-button>
          </form>
        }
        }

        @if (compareRows().length > 0) {
          <h3 class="medication-reconciliation-tab__compare-title">{{ 'emr.s.homePriorMedicationVsInHospitalSideBySide' | translate }}</h3>
          <p-table [value]="compareRows()" styleClass="gl-dense">
            <ng-template #header>
              <tr>
                <th>{{ 'emr.s.medication' | translate }}</th>
                <th>{{ 'emr.s.homePrior' | translate }}</th>
                <th>{{ 'emr.s.inHospital' | translate }}</th>
                <th>{{ 'emr.s.decision' | translate }}</th>
                @if (canWrite()) {
                  <th></th>
                }
              </tr>
            </ng-template>
            <ng-template #body let-row>
              <tr [class.medication-reconciliation-tab__row--needs]="!row.decision && row.home && !row.hospital">
                <td class="medication-reconciliation-tab__name">{{ row.name }}</td>
                <td>
                  @if (row.home; as home) {
                    {{ home.dose }} {{ home.route | emrEnum }} {{ home.frequency }} <small>({{ home.source | emrEnum }}, {{ home.status | emrEnum }})</small>
                  } @else {
                    <span class="medication-reconciliation-tab__new">{{ 'emr.s.notOnHomeList' | translate }}</span>
                  }
                </td>
                <td>
                  @if (row.hospital; as hospital) {
                    {{ hospital.dose }} {{ hospital.route | emrEnum }} {{ hospital.frequency }} <small>({{ hospital.status | emrEnum }})</small>
                  } @else {
                    <span class="medication-reconciliation-tab__gap">{{ 'emr.s.notOrderedInHospital' | translate }}</span>
                  }
                </td>
                <td>
                  @if (row.decision; as decision) {
                    {{ decision.classification | emrEnum }}
                    <small>{{ decision.performedAt | emrWhen: 'date' }}{{ decision.notes ? ' — ' + decision.notes : '' }}</small>
                  } @else if (row.home && !row.hospital) {
                    <strong>{{ 'emr.s.noDecisionRecorded' | translate }}</strong>
                  } @else {
                    —
                  }
                </td>
                @if (canWrite()) {
                  <td>
                    <gl-button variant="ghost" (pressed)="reconcileRow(row)">{{ 'emr.s.reconcile' | translate }}</gl-button>
                  </td>
                }
              </tr>
            </ng-template>
          </p-table>
        }

        @if (loading()) {
          <p class="medication-reconciliation-tab__meta">{{ 'emr.s.loadingReconciliationRecords' | translate }}</p>
        } @else if (reconciliations().length === 0) {
          <his-emr-empty
            [message]="'emr.s.noMedicationHasBeenReconciled' | translate"
            [hint]="'emr.s.reconciliationAtAdmissionTransferAndDischarg' | translate"
            [actionLabel]="canWrite() && !formOpen() ? ('emr.s.reconcile' | translate) : null"
            (action)="formOpen.set(true)"
          />
        } @else {
          <p-table [value]="reconciliations()" styleClass="gl-dense">
            <ng-template #header>
              <tr>
                <th>{{ 'emr.s.date' | translate }}</th>
                <th>{{ 'emr.s.medication' | translate }}</th>
                <th>{{ 'emr.s.transition' | translate }}</th>
                <th>{{ 'emr.s.classification' | translate }}</th>
                <th>{{ 'emr.s.notes' | translate }}</th>
              </tr>
            </ng-template>
            <ng-template #body let-reconciliation>
              <tr>
                <td>{{ reconciliation.performedAt | emrWhen: 'date' }}</td>
                <td class="medication-reconciliation-tab__name">{{ medicationName(reconciliation.medicationOrderId) }}</td>
                <td>{{ reconciliation.transitionType | emrEnum }}</td>
                <td>{{ reconciliation.classification | emrEnum }}</td>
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
  private readonly translate = inject(TranslateService);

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
    this.encounters().map((encounter) => ({ label: `${localDay(encounter.startedAt)} — ${encounter.reason}`, value: encounter.id })),
  );

  protected readonly medicationOptions = computed(() =>
    this.medications().map((medication) => ({ label: `${medication.medicationName} (${medication.status})`, value: medication.id })),
  );

  /** Home/prior list against active hospital orders, matched by name — the admission compare. */
  protected readonly compareRows = computed<CompareRow[]>(() => {
    const key = (name: string) => name.trim().toLowerCase();
    const homeMeds = this.medications().filter((m) => m.source !== 'Inpatient');
    const hospitalMeds = this.medications().filter(
      (m) => m.source === 'Inpatient' && (m.status === 'Active' || m.status === 'OnHold'),
    );

    if (homeMeds.length === 0) {
      return [];
    }

    const names = new Map<string, string>();

    for (const medication of [...homeMeds, ...hospitalMeds]) {
      if (!names.has(key(medication.medicationName))) {
        names.set(key(medication.medicationName), medication.medicationName);
      }
    }

    const latestDecision = (...orderIds: (string | undefined)[]): MedicationReconciliation | null => {
      const ids = new Set(orderIds.filter(Boolean));
      const matches = this.reconciliations().filter((r) => ids.has(r.medicationOrderId));
      return matches.length === 0
        ? null
        : matches.reduce((latest, r) => (r.performedAt > latest.performedAt ? r : latest));
    };

    return [...names.entries()].map(([nameKey, name]) => {
      const home = homeMeds.find((m) => key(m.medicationName) === nameKey) ?? null;
      const hospital = hospitalMeds.find((m) => key(m.medicationName) === nameKey) ?? null;

      return { name, home, hospital, decision: latestDecision(home?.id, hospital?.id) };
    });
  });

  protected reconcileRow(row: CompareRow): void {
    this.formOpen.set(true);
    this.form.patchValue({ medicationOrderId: row.home?.id ?? row.hospital?.id ?? null });
  }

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
          this.toastService.success(this.translate.instant('emr.s.reconciliationRecorded'));
          this.form.reset({ encounterId: null, medicationOrderId: null, transitionType: 'Admission', classification: 'Continue', notes: '' });
          this.performing.set(false);
          this.load();
        },
        error: () => {
          this.toastService.error(this.translate.instant('emr.s.failedToRecordReconciliation'));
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
        this.toastService.error(this.translate.instant('emr.s.failedToLoadReconciliationHistory'));
        this.loading.set(false);
      },
    });
  }
}
