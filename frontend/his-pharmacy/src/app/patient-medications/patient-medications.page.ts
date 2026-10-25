import { DatePipe } from '@angular/common';
import { ChangeDetectionStrategy, Component, computed, inject, signal } from '@angular/core';
import { FormsModule } from '@angular/forms';
import { ActivatedRoute, Router, RouterLink } from '@angular/router';
import {
  AppShellLayoutComponent,
  DataTableCellDirective,
  DataTableComponent,
  ToastService,
  type DataTableColumn,
  type DataTableRowAction,
} from '@greenland/his-shared';
import { TranslatePipe, TranslateService } from '@ngx-translate/core';
import { AutoCompleteCompleteEvent, AutoCompleteModule } from 'primeng/autocomplete';
import { ButtonModule } from 'primeng/button';
import { MessageModule } from 'primeng/message';
import { TagModule } from 'primeng/tag';
import { Dispense, PharmacyOrderStatus, PharmacyQueueItem } from '../queue/queue.models';
import { QueueService } from '../queue/queue.service';
import { PharmacyNavComponent } from '../shared/pharmacy-nav.component';

/** One patient the pharmacy actually holds orders for. */
interface PatientOption {
  patientId: string;
  patientName: string;
  patientMrn: string | null;
  orderCount: number;
  openCount: number;
}

/**
 * Everything the pharmacy holds for one patient (spec §15, §24): every order the EMR has sent, what
 * state each is in, and what has actually been handed over.
 *
 * The patient picker is built from the pharmacy's own orders rather than the patient directory. A
 * pharmacist has no business browsing every patient in the hospital, and a patient with no
 * prescription has nothing to show on this screen anyway -- so the list of choosable patients is
 * exactly the list this screen can answer for.
 */
@Component({
  selector: 'his-pharmacy-patient-medications-page',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [
    AppShellLayoutComponent,
    DataTableCellDirective,
    DataTableComponent,
    DatePipe,
    FormsModule,
    RouterLink,
    PharmacyNavComponent,
    AutoCompleteModule,
    ButtonModule,
    MessageModule,
    TagModule,
    TranslatePipe,
  ],
  template: `
    <gl-app-shell-layout>
      <div gl-sidebar-nav>
        <his-pharmacy-nav />
      </div>

      <div class="patient-meds">
        <header class="patient-meds__header">
          <div>
            <h1>{{ 'patientMeds.title' | translate }}</h1>
            <p class="patient-meds__subtitle">{{ 'patientMeds.subtitle' | translate }}</p>
          </div>
          <p-button icon="pi pi-refresh" [text]="true" [label]="'queue.refresh' | translate" (onClick)="load()" />
        </header>

        <div class="patient-meds__filters">
          <label class="patient-meds__field" for="patient-meds-patient">
            {{ 'queue.patient' | translate }}
            <p-autocomplete
              inputId="patient-meds-patient"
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
                <div class="patient-meds__option">
                  <span>{{ option.patientName }}</span>
                  <span class="patient-meds__meta">
                    {{ option.patientMrn }} · {{ option.orderCount }} {{ 'patientMeds.orders' | translate }}
                    @if (option.openCount > 0) {
                      · {{ option.openCount }} {{ 'patientMeds.open' | translate }}
                    }
                  </span>
                </div>
              </ng-template>
            </p-autocomplete>
          </label>
        </div>

        @if (loading()) {
          <p-message severity="info" [closable]="false">{{ 'patientMeds.loading' | translate }}</p-message>
        } @else if (patients().length === 0) {
          <p-message severity="info" [closable]="false">{{ 'patientMeds.noPatients' | translate }}</p-message>
        } @else if (selected() === null) {
          <p-message severity="info" [closable]="false">{{ 'patientMeds.pickToBegin' | translate }}</p-message>
        } @else {
          <!-- The full profile (HIS-065): flags, parameters, the timeline. -->
          <p-button icon="pi pi-user" [label]="'patientMeds.openProfile' | translate" [routerLink]="['/patients', selected()!.patientId, 'profile']" />

          <div class="pharmacy-kpi-grid">
            <article class="pharmacy-kpi-card pharmacy-kpi-card--warning">
              <div class="pharmacy-kpi-card__label">{{ 'patientMeds.openOrders' | translate }}</div>
              <div class="pharmacy-kpi-card__value">{{ openOrders().length }}</div>
            </article>
            <article class="pharmacy-kpi-card">
              <div class="pharmacy-kpi-card__label">{{ 'patientMeds.totalOrders' | translate }}</div>
              <div class="pharmacy-kpi-card__value">{{ orders().length }}</div>
            </article>
            <article class="pharmacy-kpi-card pharmacy-kpi-card--danger">
              <div class="pharmacy-kpi-card__label">{{ 'patientMeds.controlled' | translate }}</div>
              <div class="pharmacy-kpi-card__value">{{ controlledCount() }}</div>
            </article>
            <article class="pharmacy-kpi-card pharmacy-kpi-card--success">
              <div class="pharmacy-kpi-card__label">{{ 'patientMeds.dispenses' | translate }}</div>
              <div class="pharmacy-kpi-card__value">{{ dispenses().length }}</div>
            </article>
          </div>

          <h2 class="patient-meds__section">{{ 'patientMeds.requested' | translate }}</h2>

          <gl-data-table
            [items]="orders()"
            [columns]="orderColumns()"
            [lazy]="false"
            [rowKey]="'id'"
            [rowActions]="orderActions()"
          >
            <ng-template glCell="medication" let-order>
              {{ order.medicationDisplay }}
              <div class="patient-meds__flags">
                @if (order.isControlled) {
                  <p-tag severity="danger" [value]="'patientMeds.controlledFlag' | translate" />
                }
                @if (order.isHighAlert) {
                  <p-tag severity="warn" [value]="'patientMeds.highAlertFlag' | translate" />
                }
                @if (order.openClarificationCount > 0) {
                  <p-tag severity="warn" [value]="'patientMeds.clarification' | translate" />
                }
              </div>
            </ng-template>
            <ng-template glCell="dose" let-order>
              {{ order.doseDisplay || '—' }}
              <div class="patient-meds__meta">{{ order.frequencyDisplay }}</div>
            </ng-template>
            <ng-template glCell="status" let-order>
              <p-tag [severity]="statusTone(order.status)" [value]="'queue.statuses.' + order.status | translate" />
              @if (!order.isVerifiedForCurrentVersion) {
                <div class="patient-meds__meta">{{ 'patientMeds.notVerified' | translate }}</div>
              }
            </ng-template>
            <ng-template glCell="received" let-order>
              {{ order.receivedAt | date: 'short' }}
            </ng-template>
          </gl-data-table>

          <h2 class="patient-meds__section">{{ 'patientMeds.handedOver' | translate }}</h2>

          <gl-data-table [items]="dispenses()" [columns]="dispenseColumns()" [lazy]="false" [rowKey]="'id'">
            <ng-template glCell="medication" let-dispense>
              @for (line of dispense.lines; track line.id) {
                <div>
                  {{ line.medicationName }}
                  @if (line.isSubstitution) {
                    <p-tag severity="info" [value]="'patientMeds.substituted' | translate" />
                  }
                  @if (line.lotNumber) {
                    <span class="patient-meds__meta"> · {{ line.lotNumber }}</span>
                  }
                </div>
              }
            </ng-template>
            <ng-template glCell="quantity" let-dispense>
              @for (line of dispense.lines; track line.id) {
                <div>{{ line.quantity }}</div>
              }
            </ng-template>
            <ng-template glCell="status" let-dispense>
              <p-tag [severity]="dispense.status === 'Finalized' ? 'success' : 'warn'" [value]="dispense.status" />
            </ng-template>
            <ng-template glCell="finalizedAt" let-dispense>
              {{ dispense.finalizedAt ? (dispense.finalizedAt | date: 'short') : '—' }}
            </ng-template>
          </gl-data-table>
        }
      </div>
    </gl-app-shell-layout>
  `,
  styleUrl: './patient-medications.page.scss',
})
export class PatientMedicationsPage {
  private readonly queueService = inject(QueueService);
  private readonly route = inject(ActivatedRoute);
  private readonly router = inject(Router);
  private readonly toastService = inject(ToastService);
  private readonly translate = inject(TranslateService);

  protected readonly loading = signal(true);
  protected readonly selected = signal<PatientOption | null>(null);
  protected readonly suggestions = signal<PatientOption[]>([]);
  protected readonly orders = signal<PharmacyQueueItem[]>([]);
  protected readonly dispenses = signal<Dispense[]>([]);

  /** Every order the pharmacy holds, kept only to derive the patient list and its counts. */
  private readonly allOrders = signal<PharmacyQueueItem[]>([]);

  protected readonly patients = computed<PatientOption[]>(() => {
    const byPatient = new Map<string, PatientOption>();

    for (const order of this.allOrders()) {
      const existing = byPatient.get(order.patientId);

      if (existing) {
        existing.orderCount += 1;
        existing.openCount += isOpen(order.status) ? 1 : 0;
        continue;
      }

      byPatient.set(order.patientId, {
        patientId: order.patientId,
        patientName: order.patientName,
        patientMrn: order.patientMrn,
        orderCount: 1,
        openCount: isOpen(order.status) ? 1 : 0,
      });
    }

    return [...byPatient.values()].sort((a, b) => b.openCount - a.openCount || a.patientName.localeCompare(b.patientName));
  });

  protected readonly openOrders = computed(() => this.orders().filter((order) => isOpen(order.status)));
  protected readonly controlledCount = computed(() => this.orders().filter((order) => order.isControlled).length);

  protected readonly orderColumns = computed<DataTableColumn<PharmacyQueueItem>[]>(() => {
    this.translate.currentLang();
    return [
      { key: 'medication', header: this.translate.instant('products.medication'), alwaysVisible: true },
      { key: 'dose', header: this.translate.instant('queue.dose'), exportable: false },
      { key: 'status', header: this.translate.instant('common.status'), exportable: false },
      {
        key: 'quantity',
        header: this.translate.instant('patientMeds.quantity'),
        cell: (order) => (order.requestedQuantity !== null ? `${order.dispensedQuantity} / ${order.requestedQuantity}` : `${order.dispensedQuantity}`),
      },
      { key: 'received', header: this.translate.instant('queue.received'), exportable: false },
    ];
  });

  protected readonly orderActions = computed<DataTableRowAction<PharmacyQueueItem>[]>(() => {
    this.translate.currentLang();
    return [
      {
        icon: 'pi pi-arrow-right',
        label: this.translate.instant('compounding.open'),
        onClick: (order) => this.router.navigate(['/queue', order.id]),
      },
    ];
  });

  protected readonly dispenseColumns = computed<DataTableColumn<Dispense>[]>(() => {
    this.translate.currentLang();
    return [
      { key: 'number', header: this.translate.instant('patientMeds.dispenseNumber'), alwaysVisible: true, cell: (row) => row.number },
      { key: 'medication', header: this.translate.instant('products.medication'), exportable: false },
      { key: 'quantity', header: this.translate.instant('patientMeds.quantity'), exportable: false },
      { key: 'status', header: this.translate.instant('common.status'), exportable: false },
      { key: 'finalizedAt', header: this.translate.instant('patientMeds.finalizedAt'), exportable: false },
    ];
  });

  constructor() {
    this.load();
  }

  /** A `?patientId=` in the URL (the palette's patient hit, HIS-063) selects that patient once the list is in. */
  private selectFromUrl(): void {
    const patientId = this.route.snapshot.queryParamMap?.get('patientId');
    if (!patientId || this.selected()) {
      return;
    }
    const patient = this.patients().find((p) => p.patientId === patientId);
    if (patient) {
      this.selected.set(patient);
      this.loadPatient(patient.patientId);
    }
  }

  protected statusTone(status: PharmacyOrderStatus): 'success' | 'danger' | 'warn' | 'info' | 'secondary' {
    switch (status) {
      case 'Dispensed':
        return 'success';
      case 'Rejected':
      case 'Cancelled':
      case 'Discontinued':
        return 'danger';
      case 'Received':
      case 'UnderReview':
      case 'WaitingForClarification':
        return 'warn';
      case 'ReadyForPreparation':
      case 'Prepared':
      case 'ReadyForPickup':
      case 'PartiallyDispensed':
        return 'info';
      default:
        return 'secondary';
    }
  }

  protected search(event: AutoCompleteCompleteEvent): void {
    const term = event.query.trim().toLowerCase();

    this.suggestions.set(
      term.length === 0
        ? this.patients()
        : this.patients().filter(
            (patient) =>
              patient.patientName.toLowerCase().includes(term) ||
              (patient.patientMrn ?? '').toLowerCase().includes(term),
          ),
    );
  }

  protected onSelect(value: PatientOption | string | null): void {
    // forceSelection still streams keystrokes through ngModel; only a real selection counts.
    const patient = typeof value === 'string' ? null : value;

    this.selected.set(patient);
    this.orders.set([]);
    this.dispenses.set([]);

    if (patient) {
      this.loadPatient(patient.patientId);
    }
  }

  protected load(): void {
    this.loading.set(true);

    this.queueService.queue({ limit: 500 }).subscribe({
      next: (rows) => {
        this.allOrders.set(rows);
        this.loading.set(false);

        // Keep the current patient selected across a refresh, so a pharmacist watching one patient
        // is not thrown back to an empty screen every time the list reloads.
        const current = this.selected();
        if (current) {
          this.loadPatient(current.patientId);
        } else {
          this.selectFromUrl();
        }
      },
      error: () => {
        this.allOrders.set([]);
        this.loading.set(false);
        this.toastService.error(this.translate.instant('patientMeds.loadError'));
      },
    });
  }

  private loadPatient(patientId: string): void {
    this.queueService.queue({ patientId, limit: 200 }).subscribe({
      next: (rows) => this.orders.set(rows),
      error: () => this.orders.set([]),
    });

    this.queueService.dispenses({ patientId, limit: 200 }).subscribe({
      next: (rows) => this.dispenses.set(rows),
      error: () => this.dispenses.set([]),
    });
  }
}

/** An order the pharmacy still owes something on. A superseded version owes nothing -- the version
 * that replaced it does (HIS-082). */
function isOpen(status: PharmacyOrderStatus): boolean {
  return status !== 'Dispensed'
    && status !== 'Cancelled'
    && status !== 'Rejected'
    && status !== 'Discontinued'
    && status !== 'Superseded';
}
