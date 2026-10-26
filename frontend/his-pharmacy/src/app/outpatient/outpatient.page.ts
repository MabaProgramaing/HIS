import { DatePipe, DecimalPipe } from '@angular/common';
import { ChangeDetectionStrategy, Component, computed, inject, signal } from '@angular/core';
import { FormsModule } from '@angular/forms';
import {
  AppShellLayoutComponent,
  DataTableCellDirective,
  DataTableComponent,
  PermissionService,
  ToastService,
  type DataTableColumn,
  type DataTableRowAction,
} from '@greenland/his-shared';
import { TranslatePipe, TranslateService } from '@ngx-translate/core';
import { AutoCompleteCompleteEvent, AutoCompleteModule } from 'primeng/autocomplete';
import { ButtonModule } from 'primeng/button';
import { DialogModule } from 'primeng/dialog';
import { InputNumberModule } from 'primeng/inputnumber';
import { InputTextModule } from 'primeng/inputtext';
import { MessageModule } from 'primeng/message';
import { SelectModule } from 'primeng/select';
import { TagModule } from 'primeng/tag';
import { PharmacyQueueItem } from '../queue/queue.models';
import { QueueService } from '../queue/queue.service';
import { PharmacyNavComponent } from '../shared/pharmacy-nav.component';
import { OutpatientPrescription, OutpatientPrescriptionFill, OutpatientPrescriptionStatus, RefillEligibility } from './outpatient.models';
import { OutpatientPrescriptionService } from './outpatient.service';

/** One patient the pharmacy holds outpatient orders for. */
interface PatientOption {
  patientId: string;
  patientName: string;
  patientMrn: string | null;
  orderCount: number;
}

/**
 * Outpatient prescriptions (spec §13; HIS-083): what one collection supplies, how many are left,
 * until when, and whether the next one may go out today.
 *
 * The refusal is shown before the refill button, not after it: a pharmacist who learns "too soon"
 * having already counted out the tablets has wasted the count and the patient's time. Where the
 * refusal is one a pharmacist may judge, the button says so and the reason is asked for at the
 * dispense itself, where it is recorded against the fill.
 */
@Component({
  selector: 'his-pharmacy-outpatient-page',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [
    AppShellLayoutComponent,
    AutoCompleteModule,
    ButtonModule,
    DataTableCellDirective,
    DataTableComponent,
    DatePipe,
    DecimalPipe,
    DialogModule,
    FormsModule,
    InputNumberModule,
    InputTextModule,
    MessageModule,
    PharmacyNavComponent,
    SelectModule,
    TagModule,
    TranslatePipe,
  ],
  template: `
    <gl-app-shell-layout>
      <div gl-sidebar-nav>
        <his-pharmacy-nav />
      </div>

      <div class="outpatient">
        <header class="outpatient__header">
          <div>
            <h1>{{ 'outpatient.title' | translate }}</h1>
            <p class="outpatient__subtitle">{{ 'outpatient.subtitle' | translate }}</p>
          </div>
          <div class="outpatient__header-actions">
            @if (canEnterExternal() && policyAllowsExternal()) {
              <p-button icon="pi pi-file-import" [text]="true" [label]="'outpatient.enterExternal' | translate" (onClick)="openExternal()" />
            }
            <p-button icon="pi pi-refresh" [text]="true" [label]="'queue.refresh' | translate" (onClick)="load()" />
          </div>
        </header>

        @if (error(); as message) {
          <p-message severity="error" [closable]="false">{{ message }}</p-message>
        }

        <div class="outpatient__filters">
          <label class="outpatient__field" for="outpatient-patient">
            {{ 'queue.patient' | translate }}
            <p-autocomplete
              inputId="outpatient-patient"
              [ngModel]="selected()"
              (ngModelChange)="onSelect($event)"
              [suggestions]="suggestions()"
              (completeMethod)="search($event)"
              [forceSelection]="true"
              [delay]="200"
              [showClear]="true"
              [placeholder]="'patientMeds.pickPatient' | translate"
              optionLabel="patientName"
              fluid
            >
              <ng-template let-option #item>
                <div class="outpatient__option">
                  <span>{{ option.patientName }}</span>
                  <span class="outpatient__meta">{{ option.patientMrn }} · {{ option.orderCount }} {{ 'patientMeds.orders' | translate }}</span>
                </div>
              </ng-template>
            </p-autocomplete>
          </label>
        </div>

        @if (selected() === null) {
          <p-message severity="info" [closable]="false">{{ 'outpatient.pickPatient' | translate }}</p-message>
        } @else {
          @if (unprescribedOrders().length > 0 && canManage()) {
            <section class="outpatient__section">
              <h2>{{ 'outpatient.newFromOrder' | translate }}</h2>
              <p class="outpatient__meta">{{ 'outpatient.newFromOrderHint' | translate }}</p>

              <gl-data-table
                [items]="unprescribedOrders()"
                [columns]="unprescribedColumns()"
                [lazy]="false"
                [rowKey]="'id'"
                [rowActions]="unprescribedActions()"
              >
                <ng-template glCell="doseRoute" let-order>{{ order.doseDisplay || '—' }} · {{ order.route }}</ng-template>
                <ng-template glCell="status" let-order>
                  <p-tag severity="secondary" [value]="'queue.statuses.' + order.status | translate" />
                </ng-template>
              </gl-data-table>
            </section>
          }

          <section class="outpatient__section">
            <h2>{{ 'outpatient.prescriptions' | translate }}</h2>

            @if (prescriptions().length === 0) {
              <p-message severity="info" [closable]="false">{{ 'outpatient.none' | translate }}</p-message>
            }

            @for (prescription of prescriptions(); track prescription.id) {
              <article class="outpatient__card">
                <div class="outpatient__card-top">
                  <div>
                    <h3>{{ prescription.medicationDisplay }}</h3>
                    <p class="outpatient__meta">
                      {{ prescription.doseDisplay || '—' }}
                      @if (prescription.frequencyDisplay) {
                        · {{ prescription.frequencyDisplay }}
                      }
                    </p>
                  </div>
                  <div class="outpatient__tags">
                    <p-tag [severity]="statusTone(prescription.status)" [value]="'outpatient.statuses.' + prescription.status | translate" />
                    @if (prescription.isExternal) {
                      <p-tag severity="warn" [value]="'outpatient.external' | translate" />
                    }
                  </div>
                </div>

                <dl class="outpatient__facts">
                  <div>
                    <dt>{{ 'outpatient.quantityPerFill' | translate }}</dt>
                    <dd>{{ prescription.quantityPerFill | number: '1.0-2' }}</dd>
                  </div>
                  <div>
                    <dt>{{ 'outpatient.daysSupply' | translate }}</dt>
                    <dd>{{ prescription.daysSupply ?? '—' }}</dd>
                  </div>
                  <div>
                    <dt>{{ 'outpatient.fills' | translate }}</dt>
                    <dd>{{ prescription.fillsUsed }} / {{ prescription.fillsAllowed }}</dd>
                  </div>
                  <div>
                    <dt>{{ 'outpatient.validity' | translate }}</dt>
                    <dd>{{ prescription.validFrom }} → {{ prescription.validUntil }}</dd>
                  </div>
                  @if (prescription.earliestNextFill) {
                    <div>
                      <dt>{{ 'outpatient.earliestNextFill' | translate }}</dt>
                      <dd>{{ prescription.earliestNextFill | date: 'short' }}</dd>
                    </div>
                  }
                  @if (prescription.isExternal) {
                    <div>
                      <dt>{{ 'outpatient.prescriber' | translate }}</dt>
                      <dd>
                        {{ prescription.externalPrescriberName }}
                        @if (prescription.externalPrescriberLicence) {
                          · {{ prescription.externalPrescriberLicence }}
                        }
                      </dd>
                    </div>
                  }
                </dl>

                @if (eligibility()[prescription.id]; as check) {
                  @if (check.isBlocked) {
                    <p-message [severity]="check.isOverridable ? 'warn' : 'error'" [closable]="false">
                      {{ 'outpatient.blocks.' + check.block | translate }}
                      @if (check.block === 'TooSoon' && check.earliestNextFill) {
                        — {{ 'outpatient.notUntil' | translate }} {{ check.earliestNextFill | date: 'short' }}
                      }
                      @if (check.block === 'DuplicateDispense' && check.duplicateMedicationDisplay) {
                        — {{ check.duplicateMedicationDisplay }},
                        {{ check.duplicateDispensedAt | date: 'short' }}
                      }
                      @if (check.isOverridable) {
                        — {{ 'outpatient.overridable' | translate }}
                      }
                    </p-message>
                  } @else {
                    <p-message severity="success" [closable]="false">{{ 'outpatient.mayFill' | translate }}</p-message>
                  }
                }

                <div class="outpatient__card-actions">
                  <p-button
                    icon="pi pi-search"
                    [text]="true"
                    size="small"
                    [label]="'outpatient.checkRefill' | translate"
                    (onClick)="checkRefill(prescription.id)"
                  />
                  <p-button
                    icon="pi pi-arrow-right"
                    [text]="true"
                    size="small"
                    [label]="'outpatient.openOrder' | translate"
                    (onClick)="openOrder(prescription)"
                  />
                </div>

                @if (prescription.fills.length > 0) {
                  <gl-data-table [items]="prescription.fills" [columns]="fillColumns()" [lazy]="false" [rowKey]="'id'">
                    <ng-template glCell="filledAt" let-fill>{{ fill.filledAt | date: 'short' }}</ng-template>
                    <ng-template glCell="quantity" let-fill>{{ fill.quantity | number: '1.0-2' }}</ng-template>
                    <ng-template glCell="override" let-fill>
                      @if (fill.overriddenBlock) {
                        <p-tag severity="warn" [value]="'outpatient.blocks.' + fill.overriddenBlock | translate" />
                        <span class="outpatient__meta">{{ fill.overrideReasonName }}</span>
                      } @else {
                        —
                      }
                    </ng-template>
                  </gl-data-table>
                }
              </article>
            }
          </section>
        }
      </div>
    </gl-app-shell-layout>

    <p-dialog
      [visible]="creatingFor() !== null"
      (visibleChange)="closeCreate()"
      [modal]="true"
      [style]="{ width: '32rem' }"
      [header]="'outpatient.prescribeTitle' | translate"
    >
      @if (dialogError(); as message) {
        <p-message severity="error" [closable]="false">{{ message }}</p-message>
      }

      <div class="outpatient__form">
        <label class="outpatient__field" for="outpatient-quantity">
          {{ 'outpatient.quantityPerFill' | translate }}
          <p-inputnumber inputId="outpatient-quantity" [ngModel]="quantityPerFill()" (ngModelChange)="quantityPerFill.set($event)" [min]="0" fluid />
        </label>
        <label class="outpatient__field" for="outpatient-refills">
          {{ 'outpatient.refillsAllowed' | translate }}
          <p-inputnumber inputId="outpatient-refills" [ngModel]="refillsAllowed()" (ngModelChange)="refillsAllowed.set($event)" [min]="0" fluid />
        </label>
        <label class="outpatient__field" for="outpatient-days">
          {{ 'outpatient.daysSupply' | translate }}
          <p-inputnumber inputId="outpatient-days" [ngModel]="daysSupply()" (ngModelChange)="daysSupply.set($event)" [min]="0" fluid />
          <span class="outpatient__meta">{{ 'outpatient.daysSupplyHint' | translate }}</span>
        </label>
      </div>

      <ng-template #footer>
        <p-button [text]="true" [label]="'common.cancel' | translate" (onClick)="closeCreate()" />
        <p-button [label]="'common.save' | translate" [disabled]="submitting()" (onClick)="create()" />
      </ng-template>
    </p-dialog>

    <p-dialog
      [visible]="enteringExternal()"
      (visibleChange)="closeExternal()"
      [modal]="true"
      [style]="{ width: '36rem' }"
      [header]="'outpatient.enterExternal' | translate"
    >
      @if (dialogError(); as message) {
        <p-message severity="error" [closable]="false">{{ message }}</p-message>
      }

      <p-message severity="info" [closable]="false">{{ 'outpatient.externalHint' | translate }}</p-message>

      <div class="outpatient__form">
        <label class="outpatient__field" for="external-medication">
          {{ 'queue.medication' | translate }}
          <input pInputText id="external-medication" [ngModel]="medicationName()" (ngModelChange)="medicationName.set($event)" fluid />
        </label>
        <label class="outpatient__field" for="external-strength">
          {{ 'outpatient.strength' | translate }}
          <input pInputText id="external-strength" [ngModel]="strength()" (ngModelChange)="strength.set($event)" fluid />
        </label>
        <label class="outpatient__field" for="external-dose">
          {{ 'outpatient.dose' | translate }}
          <input pInputText id="external-dose" [ngModel]="dose()" (ngModelChange)="dose.set($event)" fluid />
        </label>
        <label class="outpatient__field" for="external-frequency">
          {{ 'outpatient.frequency' | translate }}
          <input pInputText id="external-frequency" [ngModel]="frequency()" (ngModelChange)="frequency.set($event)" fluid />
        </label>
        <label class="outpatient__field" for="external-prescriber">
          {{ 'outpatient.prescriber' | translate }}
          <input pInputText id="external-prescriber" [ngModel]="prescriberName()" (ngModelChange)="prescriberName.set($event)" fluid />
        </label>
        <label class="outpatient__field" for="external-licence">
          {{ 'outpatient.prescriberLicence' | translate }}
          <input pInputText id="external-licence" [ngModel]="prescriberLicence()" (ngModelChange)="prescriberLicence.set($event)" fluid />
        </label>
        <label class="outpatient__field" for="external-document">
          {{ 'outpatient.documentReference' | translate }}
          <input pInputText id="external-document" [ngModel]="documentReference()" (ngModelChange)="documentReference.set($event)" fluid />
        </label>
        <label class="outpatient__field" for="external-quantity">
          {{ 'outpatient.quantityPerFill' | translate }}
          <p-inputnumber inputId="external-quantity" [ngModel]="quantityPerFill()" (ngModelChange)="quantityPerFill.set($event)" [min]="0" fluid />
        </label>
        <label class="outpatient__field" for="external-refills">
          {{ 'outpatient.refillsAllowed' | translate }}
          <p-inputnumber inputId="external-refills" [ngModel]="refillsAllowed()" (ngModelChange)="refillsAllowed.set($event)" [min]="0" fluid />
        </label>
        <label class="outpatient__field" for="external-days">
          {{ 'outpatient.daysSupply' | translate }}
          <p-inputnumber inputId="external-days" [ngModel]="daysSupply()" (ngModelChange)="daysSupply.set($event)" [min]="0" fluid />
        </label>
      </div>

      <ng-template #footer>
        <p-button [text]="true" [label]="'common.cancel' | translate" (onClick)="closeExternal()" />
        <p-button [label]="'common.save' | translate" [disabled]="submitting()" (onClick)="enterExternal()" />
      </ng-template>
    </p-dialog>
  `,
  styleUrl: './outpatient.page.scss',
})
export class OutpatientPage {
  private readonly outpatientService = inject(OutpatientPrescriptionService);
  private readonly queueService = inject(QueueService);
  private readonly permissions = inject(PermissionService);
  private readonly toastService = inject(ToastService);
  private readonly translate = inject(TranslateService);

  protected readonly orders = signal<PharmacyQueueItem[]>([]);
  protected readonly prescriptions = signal<OutpatientPrescription[]>([]);
  protected readonly eligibility = signal<Record<string, RefillEligibility>>({});
  protected readonly suggestions = signal<PatientOption[]>([]);
  protected readonly selected = signal<PatientOption | null>(null);
  protected readonly error = signal<string | null>(null);
  protected readonly dialogError = signal<string | null>(null);
  protected readonly submitting = signal(false);
  protected readonly policyAllowsExternal = signal(false);

  protected readonly creatingFor = signal<PharmacyQueueItem | null>(null);
  protected readonly enteringExternal = signal(false);

  protected readonly quantityPerFill = signal<number | null>(null);
  protected readonly refillsAllowed = signal<number>(0);
  protected readonly daysSupply = signal<number | null>(null);
  protected readonly medicationName = signal<string | null>(null);
  protected readonly strength = signal<string | null>(null);
  protected readonly dose = signal<string | null>(null);
  protected readonly frequency = signal<string | null>(null);
  protected readonly prescriberName = signal<string | null>(null);
  protected readonly prescriberLicence = signal<string | null>(null);
  protected readonly documentReference = signal<string | null>(null);

  protected readonly canManage = computed(() => this.permissions.hasPermission('pharmacy:outpatient:manage'));
  protected readonly canEnterExternal = computed(() => this.permissions.hasPermission('pharmacy:outpatient:enter-external'));

  protected readonly patients = computed(() => {
    const byPatient = new Map<string, PatientOption>();

    for (const order of this.orders()) {
      const existing = byPatient.get(order.patientId);

      if (existing) {
        existing.orderCount += 1;
        continue;
      }

      byPatient.set(order.patientId, {
        patientId: order.patientId,
        patientName: order.patientName,
        patientMrn: order.patientMrn,
        orderCount: 1,
      });
    }

    return [...byPatient.values()].sort((a, b) => a.patientName.localeCompare(b.patientName));
  });

  /** Orders for the selected patient that nobody has turned into a prescription yet. */
  protected readonly unprescribedOrders = computed(() => {
    const patientId = this.selected()?.patientId;

    if (!patientId) {
      return [];
    }

    const prescribed = new Set(this.prescriptions().map((p) => p.pharmacyOrderId));

    return this.orders().filter((order) => order.patientId === patientId && !prescribed.has(order.id));
  });

  protected readonly unprescribedColumns = computed<DataTableColumn<PharmacyQueueItem>[]>(() => {
    this.translate.currentLang();
    return [
      { key: 'medicationDisplay', header: this.translate.instant('queue.medication'), alwaysVisible: true },
      { key: 'doseRoute', header: this.translate.instant('queue.doseRoute') },
      { key: 'status', header: this.translate.instant('common.status') },
    ];
  });

  protected readonly unprescribedActions = computed<DataTableRowAction<PharmacyQueueItem>[]>(() => [
    {
      icon: 'pi pi-plus',
      label: this.translate.instant('outpatient.prescribe'),
      onClick: (order) => this.openCreate(order),
    },
  ]);

  protected readonly fillColumns = computed<DataTableColumn<OutpatientPrescriptionFill>[]>(() => {
    this.translate.currentLang();
    return [
      { key: 'fillNumber', header: this.translate.instant('outpatient.fill'), alwaysVisible: true, cell: (row) => String(row.fillNumber) },
      { key: 'filledAt', header: this.translate.instant('outpatient.filledAt') },
      { key: 'quantity', header: this.translate.instant('outpatient.quantity') },
      { key: 'daysSupply', header: this.translate.instant('outpatient.daysSupply'), cell: (row) => (row.daysSupply ?? '—').toString() },
      { key: 'dispenseNumber', header: this.translate.instant('outpatient.dispense') },
      { key: 'filledByName', header: this.translate.instant('outpatient.filledBy') },
      { key: 'override', header: this.translate.instant('outpatient.override') },
    ];
  });

  constructor() {
    this.load();

    this.outpatientService.policy().subscribe({
      next: (policy) => this.policyAllowsExternal.set(policy.allowExternalPrescriptionEntry),
      error: () => this.policyAllowsExternal.set(false),
    });
  }

  protected statusTone(status: OutpatientPrescriptionStatus): 'success' | 'danger' | 'warn' | 'info' {
    switch (status) {
      case 'Completed':
        return 'success';
      case 'Cancelled':
        return 'danger';
      case 'Expired':
        return 'warn';
      default:
        return 'info';
    }
  }

  protected search(event: AutoCompleteCompleteEvent): void {
    const term = event.query.trim().toLowerCase();

    this.suggestions.set(
      term.length === 0
        ? this.patients()
        : this.patients().filter(
            (patient) =>
              patient.patientName.toLowerCase().includes(term) || (patient.patientMrn ?? '').toLowerCase().includes(term),
          ),
    );
  }

  protected onSelect(value: PatientOption | string | null): void {
    const patient = typeof value === 'string' ? null : value;

    this.selected.set(patient);
    this.prescriptions.set([]);
    this.eligibility.set({});

    if (patient) {
      this.loadPatient(patient.patientId);
    }
  }

  protected load(): void {
    this.error.set(null);

    this.queueService.queue({ limit: 200 }).subscribe({
      next: (rows: PharmacyQueueItem[]) => {
        this.orders.set(rows);

        const patientId = this.selected()?.patientId;

        if (patientId) {
          this.loadPatient(patientId);
        }
      },
      error: (error: { message?: string }) => this.error.set(error?.message || this.translate.instant('outpatient.loadError')),
    });
  }

  private loadPatient(patientId: string): void {
    this.outpatientService.prescriptions({ patientId }).subscribe({
      next: (rows) => {
        this.prescriptions.set(rows);

        // The open ones are asked about up front, so the refusal is on screen before anybody
        // reaches for a bottle.
        for (const prescription of rows.filter((p) => p.status === 'Active')) {
          this.checkRefill(prescription.id);
        }
      },
      error: (error: { message?: string }) => this.error.set(error?.message || this.translate.instant('outpatient.loadError')),
    });
  }

  protected checkRefill(prescriptionId: string): void {
    this.outpatientService.refillCheck(prescriptionId).subscribe({
      next: (check) => this.eligibility.update((current) => ({ ...current, [prescriptionId]: check })),
      error: () => undefined,
    });
  }

  protected openOrder(prescription: OutpatientPrescription): void {
    window.location.assign(`/queue/${prescription.pharmacyOrderId}`);
  }

  protected openCreate(order: PharmacyQueueItem): void {
    this.creatingFor.set(order);
    this.dialogError.set(null);
    this.quantityPerFill.set(order.requestedQuantity ?? null);
    this.refillsAllowed.set(0);
    this.daysSupply.set(null);
  }

  protected closeCreate(): void {
    this.creatingFor.set(null);
    this.dialogError.set(null);
  }

  protected create(): void {
    const order = this.creatingFor();
    const quantity = this.quantityPerFill();

    if (!order || !quantity) {
      this.dialogError.set(this.translate.instant('outpatient.quantityRequired'));
      return;
    }

    this.submitting.set(true);
    this.dialogError.set(null);

    this.outpatientService
      .create({
        pharmacyOrderId: order.id,
        quantityPerFill: quantity,
        refillsAllowed: this.refillsAllowed(),
        daysSupply: this.daysSupply(),
      })
      .subscribe({
        next: () => {
          this.toastService.success(this.translate.instant('outpatient.savedToast'));
          this.submitting.set(false);
          this.closeCreate();
          this.load();
        },
        error: (error: { message?: string }) => {
          this.dialogError.set(error?.message || this.translate.instant('outpatient.saveError'));
          this.submitting.set(false);
        },
      });
  }

  protected openExternal(): void {
    this.enteringExternal.set(true);
    this.dialogError.set(null);
    this.quantityPerFill.set(null);
    this.refillsAllowed.set(0);
    this.daysSupply.set(null);
    this.medicationName.set(null);
    this.strength.set(null);
    this.dose.set(null);
    this.frequency.set(null);
    this.prescriberName.set(null);
    this.prescriberLicence.set(null);
    this.documentReference.set(null);
  }

  protected closeExternal(): void {
    this.enteringExternal.set(false);
    this.dialogError.set(null);
  }

  protected enterExternal(): void {
    const patient = this.selected();
    const encounterId = this.orders().find((order) => order.patientId === patient?.patientId)?.encounterId;
    const locationId = this.orders().find((order) => order.patientId === patient?.patientId)?.pharmacyLocationId;
    const quantity = this.quantityPerFill();

    if (!patient || !encounterId || !locationId) {
      // The encounter and the dispensing location come from an order this pharmacy already holds
      // for the patient; without one there is nothing to attach the entry to.
      this.dialogError.set(this.translate.instant('outpatient.externalNeedsEncounter'));
      return;
    }

    const medicationName = this.medicationName();
    const dose = this.dose();
    const frequency = this.frequency();
    const prescriberName = this.prescriberName();

    if (!quantity || !medicationName || !dose || !frequency || !prescriberName) {
      this.dialogError.set(this.translate.instant('outpatient.externalIncomplete'));
      return;
    }

    this.submitting.set(true);
    this.dialogError.set(null);

    this.outpatientService
      .enterExternal({
        patientId: patient.patientId,
        encounterId,
        pharmacyLocationId: locationId,
        medicationName,
        dose,
        // The route is not on the paper form yet; oral is the honest default for a walk-in
        // prescription and the pharmacist corrects the order if it is not.
        route: 'Oral',
        frequency,
        quantityPerFill: quantity,
        refillsAllowed: this.refillsAllowed(),
        externalPrescriberName: prescriberName,
        externalPrescriberLicence: this.prescriberLicence(),
        externalDocumentReference: this.documentReference(),
        strength: this.strength(),
        daysSupply: this.daysSupply(),
      })
      .subscribe({
        next: () => {
          this.toastService.success(this.translate.instant('outpatient.savedToast'));
          this.submitting.set(false);
          this.closeExternal();
          this.load();
        },
        error: (error: { message?: string }) => {
          this.dialogError.set(error?.message || this.translate.instant('outpatient.saveError'));
          this.submitting.set(false);
        },
      });
  }
}
