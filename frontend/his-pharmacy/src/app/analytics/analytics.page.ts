import { ChangeDetectionStrategy, Component, computed, inject, signal } from '@angular/core';
import { FormsModule } from '@angular/forms';
import { AppShellLayoutComponent, ToastService } from '@greenland/his-shared';
import { TranslatePipe, TranslateService } from '@ngx-translate/core';
import { AutoCompleteModule } from 'primeng/autocomplete';
import { ButtonModule } from 'primeng/button';
import { CheckboxModule } from 'primeng/checkbox';
import { DatePickerModule } from 'primeng/datepicker';
import { DialogModule } from 'primeng/dialog';
import { MessageModule } from 'primeng/message';
import { SelectModule } from 'primeng/select';
import { TableModule } from 'primeng/table';
import { TagModule } from 'primeng/tag';
import { PharmacyLocation } from '../locations/location.models';
import { LocationService } from '../locations/location.service';
import { PharmacyStaffMember } from '../queue/queue.models';
import { QueueService } from '../queue/queue.service';
import { PharmacyNavComponent } from '../shared/pharmacy-nav.component';
import {
  ConsumptionByDimension,
  ConsumptionDimension,
  ConsumptionDrill,
  ConsumptionGroupRow,
  ConsumptionReport,
  Movers,
  OutpatientTurnaroundReport,
  RecallExposure,
  StockOutExposure,
  TurnaroundPercentileReport,
  TurnaroundReport,
  WorkloadRow,
  turnaroundStepKey,
} from './analytics.models';
import { AnalyticsService } from './analytics.service';

/**
 * The reporting screen behind the dashboards (spec §46.3, §46.4).
 *
 * Turnaround is shown as a median beside the mean, because that is what a target is actually judged
 * against: a handful of orders stuck behind a clarification drags an average somewhere no individual
 * order ever was. Consumption shows returned and wasted beside dispensed rather than netting them
 * away — "we issued 400" and "we issued 400 and 90 came back" are different months.
 */
@Component({
  selector: 'his-pharmacy-analytics-page',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [
    AppShellLayoutComponent,
    FormsModule,
    PharmacyNavComponent,
    AutoCompleteModule,
    ButtonModule,
    CheckboxModule,
    DatePickerModule,
    MessageModule,
    DialogModule,
    SelectModule,
    TableModule,
    TagModule,
    TranslatePipe,
  ],
  template: `
    <gl-app-shell-layout>
      <div gl-sidebar-nav>
        <his-pharmacy-nav />
      </div>

      <div class="analytics">
        <header class="analytics__header">
          <div>
            <h1>{{ 'analytics.title' | translate }}</h1>
            <p class="analytics__subtitle">{{ 'analytics.subtitle' | translate }}</p>
          </div>
          <p-button icon="pi pi-refresh" [text]="true" [label]="'queue.refresh' | translate" (onClick)="load()" />
        </header>

        <div class="analytics__filters">
          <label class="analytics__field" for="analytics-from">
            {{ 'analytics.from' | translate }}
            <p-datepicker inputId="analytics-from" [(ngModel)]="fromDate" dateFormat="yy-mm-dd" appendTo="body" />
          </label>
          <label class="analytics__field" for="analytics-to">
            {{ 'analytics.to' | translate }}
            <p-datepicker inputId="analytics-to" [(ngModel)]="toDate" dateFormat="yy-mm-dd" appendTo="body" />
          </label>
          <p-button [label]="'analytics.apply' | translate" (onClick)="load()" />
        </div>

        @if (turnaround(); as report) {
          <h2 class="analytics__section">{{ 'analytics.turnaround' | translate }}</h2>

          <div class="pharmacy-kpi-grid">
            <article class="pharmacy-kpi-card">
              <div class="pharmacy-kpi-card__label">{{ 'analytics.ordersReceived' | translate }}</div>
              <div class="pharmacy-kpi-card__value">{{ report.ordersReceived }}</div>
            </article>
            <article class="pharmacy-kpi-card">
              <div class="pharmacy-kpi-card__label">{{ 'analytics.medianVerification' | translate }}</div>
              <div class="pharmacy-kpi-card__value">
                @if (report.medianVerificationMinutes !== null) {
                  {{ report.medianVerificationMinutes }} {{ 'analytics.minutes' | translate }}
                } @else {
                  —
                }
              </div>
            </article>
            <article class="pharmacy-kpi-card">
              <div class="pharmacy-kpi-card__label">{{ 'analytics.medianDispense' | translate }}</div>
              <div class="pharmacy-kpi-card__value">
                @if (report.medianDispenseMinutes !== null) {
                  {{ report.medianDispenseMinutes }} {{ 'analytics.minutes' | translate }}
                } @else {
                  —
                }
              </div>
            </article>
            <article class="pharmacy-kpi-card pharmacy-kpi-card--success">
              <div class="pharmacy-kpi-card__label">
                {{ 'analytics.withinTarget' | translate }} ({{ report.targetMinutes }} {{ 'analytics.minutes' | translate }})
              </div>
              <div class="pharmacy-kpi-card__value">{{ report.verifiedWithinTargetCount }} / {{ report.ordersVerified }}</div>
            </article>
          </div>

          @if (report.averageVerificationMinutes !== null && report.medianVerificationMinutes !== null) {
            <p class="analytics__hint">
              {{ 'analytics.meanVerification' | translate }}: {{ report.averageVerificationMinutes }}
              {{ 'analytics.minutes' | translate }}
            </p>
          }
        }

        <!-- The distribution, beside the mean rather than instead of it: the mean is the one figure that
             moves when any value moves, and the tail is where a service failure actually lives. -->
        @if (percentiles(); as report) {
          <h2 class="analytics__section">{{ 'analytics.distribution' | translate }}</h2>

          <label class="analytics__field" for="analytics-pharmacist">
            {{ 'analytics.pharmacist' | translate }}
            <p-autocomplete
              inputId="analytics-pharmacist"
              [ngModel]="pharmacist()"
              (ngModelChange)="onPharmacistChange($event)"
              [suggestions]="staffSuggestions()"
              (completeMethod)="searchStaff($event)"
              [forceSelection]="true"
              [delay]="250"
              [showClear]="true"
              optionLabel="name"
            />
          </label>

          <p-table [value]="report.steps" dataKey="step" styleClass="pharmacy-table">
            <ng-template #header>
              <tr>
                <th>{{ 'analytics.step' | translate }}</th>
                <!-- The volume sits next to the percentiles, not in a tooltip: a p99 over four orders is
                     a different claim from a p99 over four thousand. -->
                <th class="analytics__num">{{ 'analytics.measured' | translate }}</th>
                <th class="analytics__num">{{ 'analytics.mean' | translate }}</th>
                <th class="analytics__num">{{ 'analytics.p50' | translate }}</th>
                <th class="analytics__num">{{ 'analytics.p90' | translate }}</th>
                <th class="analytics__num">{{ 'analytics.p99' | translate }}</th>
                <th class="analytics__num">{{ 'analytics.withinTarget' | translate }}</th>
              </tr>
            </ng-template>
            <ng-template #body let-step>
              <tr>
                <td>{{ stepLabel(step.step) | translate }}</td>
                <td class="analytics__num">{{ step.count }}</td>
                <td class="analytics__num">{{ minutes(step.meanMinutes) }}</td>
                <td class="analytics__num">{{ minutes(step.p50Minutes) }}</td>
                <td class="analytics__num">{{ minutes(step.p90Minutes) }}</td>
                <td class="analytics__num">{{ minutes(step.p99Minutes) }}</td>
                <td class="analytics__num">
                  {{ step.withinTargetCount }} / {{ step.count }}
                  <div class="analytics__hint">
                    &le; {{ step.targetMinutes }} {{ 'analytics.minutes' | translate }}
                  </div>
                </td>
              </tr>
            </ng-template>
            <ng-template #emptymessage>
              <tr>
                <td colspan="7" class="analytics__empty">{{ 'analytics.noTurnaround' | translate }}</td>
              </tr>
            </ng-template>
          </p-table>

          <p class="analytics__hint">
            {{ 'analytics.ordersReceived' | translate }}: {{ report.ordersReceived }} ·
            {{ 'analytics.tailHint' | translate }}
          </p>
        }

        <!-- A separate report, not an extra column above: the wait at the counter is a step no
             order-level figure measures at all. -->
        @if (outpatient(); as report) {
          <h2 class="analytics__section">{{ 'analytics.outpatientJourney' | translate }}</h2>

          <div class="pharmacy-kpi-grid">
            <article class="pharmacy-kpi-card">
              <div class="pharmacy-kpi-card__label">{{ 'analytics.prescriptionsReceived' | translate }}</div>
              <div class="pharmacy-kpi-card__value">{{ report.prescriptionsReceived }}</div>
            </article>
            <article class="pharmacy-kpi-card">
              <div class="pharmacy-kpi-card__label">{{ 'analytics.prescriptionsFilled' | translate }}</div>
              <div class="pharmacy-kpi-card__value">{{ report.prescriptionsFilled }}</div>
            </article>
            <article class="pharmacy-kpi-card">
              <div class="pharmacy-kpi-card__label">{{ 'analytics.prescriptionsCollected' | translate }}</div>
              <div class="pharmacy-kpi-card__value">{{ report.prescriptionsCollected }}</div>
            </article>
          </div>

          <p-table [value]="report.steps" dataKey="step" styleClass="pharmacy-table">
            <ng-template #header>
              <tr>
                <th>{{ 'analytics.step' | translate }}</th>
                <th class="analytics__num">{{ 'analytics.measured' | translate }}</th>
                <th class="analytics__num">{{ 'analytics.mean' | translate }}</th>
                <th class="analytics__num">{{ 'analytics.p50' | translate }}</th>
                <th class="analytics__num">{{ 'analytics.p90' | translate }}</th>
                <th class="analytics__num">{{ 'analytics.p99' | translate }}</th>
                <th class="analytics__num">{{ 'analytics.withinTarget' | translate }}</th>
              </tr>
            </ng-template>
            <ng-template #body let-step>
              <tr>
                <td>{{ stepLabel(step.step) | translate }}</td>
                <td class="analytics__num">{{ step.count }}</td>
                <td class="analytics__num">{{ minutes(step.meanMinutes) }}</td>
                <td class="analytics__num">{{ minutes(step.p50Minutes) }}</td>
                <td class="analytics__num">{{ minutes(step.p90Minutes) }}</td>
                <td class="analytics__num">{{ minutes(step.p99Minutes) }}</td>
                <td class="analytics__num">
                  {{ step.withinTargetCount }} / {{ step.count }}
                  <div class="analytics__hint">
                    &le; {{ step.targetMinutes }} {{ 'analytics.minutes' | translate }}
                  </div>
                </td>
              </tr>
            </ng-template>
            <ng-template #emptymessage>
              <tr>
                <td colspan="7" class="analytics__empty">{{ 'analytics.noTurnaround' | translate }}</td>
              </tr>
            </ng-template>
          </p-table>

          <!-- The limitation, stated where the figure is read. A chart that silently means something
               narrower than its title is the same defect class as a comment nothing enforces. -->
          <p class="analytics__hint">{{ 'analytics.outpatientAnchorHint' | translate }}</p>
        }

        @if (consumption(); as report) {
          <h2 class="analytics__section">{{ 'analytics.consumption' | translate }}</h2>

          <label class="analytics__toggle" for="analytics-controlled">
            <p-checkbox
              inputId="analytics-controlled"
              [binary]="true"
              [ngModel]="controlledOnly()"
              (ngModelChange)="toggleControlledOnly()"
            />
            {{ 'analytics.controlledOnly' | translate }}
          </label>

          <p-table [value]="report.rows" dataKey="medicationConceptId" [rowHover]="true" styleClass="pharmacy-table">
            <ng-template #header>
              <tr>
                <th>{{ 'products.medication' | translate }}</th>
                <th>{{ 'analytics.dispensed' | translate }}</th>
                <th>{{ 'analytics.returned' | translate }}</th>
                <th>{{ 'analytics.wasted' | translate }}</th>
                <th>{{ 'analytics.net' | translate }}</th>
                <th>{{ 'analytics.patients' | translate }}</th>
              </tr>
            </ng-template>
            <ng-template #body let-row>
              <tr>
                <td>
                  {{ row.medicationName }}
                  <div class="analytics__meta">{{ row.medicationCode }}</div>
                  @if (row.isControlled) {
                    <p-tag severity="danger" [value]="'analytics.controlled' | translate" />
                  }
                  @if (row.isHighAlert) {
                    <p-tag severity="warn" [value]="'analytics.highAlert' | translate" />
                  }
                </td>
                <td>{{ row.quantityDispensed }}</td>
                <td>{{ row.quantityReturned }}</td>
                <td>{{ row.quantityWasted }}</td>
                <td>{{ row.netQuantity }}</td>
                <td>{{ row.patientCount }}</td>
              </tr>
            </ng-template>
            <ng-template #emptymessage>
              <tr>
                <td colspan="6" class="analytics__empty">{{ 'analytics.noConsumption' | translate }}</td>
              </tr>
            </ng-template>
          </p-table>
        }

        <!-- The rest of §46.3 (HIS-121): the same numbers cut four ways, movers, and the drill. -->
        <h2 class="analytics__section">{{ 'analytics.consumptionBy' | translate }}</h2>

        <label class="analytics__toggle" for="analytics-dimension">
          {{ 'analytics.groupBy' | translate }}
          <p-select
            inputId="analytics-dimension"
            [options]="dimensions"
            optionLabel="label"
            optionValue="value"
            [ngModel]="dimension()"
            (ngModelChange)="setDimension($event)"
            appendTo="body"
          />
        </label>

        @if (grouped(); as report) {
          <p-table [value]="report.rows" [rowHover]="true" styleClass="pharmacy-table">
            <ng-template #header>
              <tr>
                <th>{{ 'analytics.group' | translate }}</th>
                <th>{{ 'analytics.dispensed' | translate }}</th>
                <th>{{ 'analytics.returned' | translate }}</th>
                <th>{{ 'analytics.wasted' | translate }}</th>
                <th>{{ 'analytics.net' | translate }}</th>
                <th>{{ 'analytics.patients' | translate }}</th>
                <th></th>
              </tr>
            </ng-template>
            <ng-template #body let-row>
              <tr>
                <td>
                  {{ row.groupName }}
                  @if (row.groupCode) {
                    <div class="analytics__meta">{{ row.groupCode }}</div>
                  }
                </td>
                <td>{{ row.quantityDispensed }}</td>
                <td>{{ row.quantityReturned }}</td>
                <td>{{ row.quantityWasted }}</td>
                <td>{{ row.netQuantity }}</td>
                <td>{{ row.patientCount }}</td>
                <td>
                  <p-button
                    icon="pi pi-search"
                    [text]="true"
                    [label]="'analytics.drill' | translate"
                    (onClick)="openDrill(row)"
                  />
                </td>
              </tr>
            </ng-template>
            <ng-template #emptymessage>
              <tr>
                <td colspan="7" class="analytics__empty">{{ 'analytics.noConsumption' | translate }}</td>
              </tr>
            </ng-template>
          </p-table>
        }

        <h2 class="analytics__section">{{ 'analytics.movers' | translate }}</h2>

        @if (movers(); as report) {
          <p class="analytics__hint">{{ 'analytics.moversHint' | translate }}</p>

          <div class="analytics__movers">
            <section>
              <h3>{{ 'analytics.fastest' | translate }}</h3>
              <ol class="analytics__ranked">
                @for (row of report.fastest; track row.medicationConceptId) {
                  <li>
                    <span>#{{ row.rank }} {{ row.medicationName }}</span>
                    <span class="analytics__meta">{{ row.netQuantity }} · {{ row.shareOfTotal }}%</span>
                  </li>
                }
              </ol>
            </section>
            <section>
              <h3>{{ 'analytics.slowest' | translate }}</h3>
              <ol class="analytics__ranked">
                @for (row of report.slowest; track row.medicationConceptId) {
                  <li>
                    <!-- The rank it holds in the full ordering, so "48 of 50" reads as what it is. -->
                    <span>#{{ row.rank }} {{ 'analytics.of' | translate }} {{ report.rankedCount }} · {{ row.medicationName }}</span>
                    <span class="analytics__meta">{{ row.netQuantity }} · {{ row.shareOfTotal }}%</span>
                  </li>
                }
              </ol>
            </section>
          </div>
        }

        <h2 class="analytics__section">{{ 'analytics.stockOuts' | translate }}</h2>

        @if (stockOuts(); as report) {
          <!-- Not a frequency, and the hint says so: the worklist keeps one row per item and
               overwrites its detection time when it reopens, so episode history is not retained. -->
          <p class="analytics__hint">{{ 'analytics.stockOutsHint' | translate }}</p>

          <p-table [value]="report.rows" [rowHover]="true" styleClass="pharmacy-table">
            <ng-template #header>
              <tr>
                <th>{{ 'products.medication' | translate }}</th>
                <th>{{ 'analytics.location' | translate }}</th>
                <th>{{ 'analytics.openDays' | translate }}</th>
                <th>{{ 'analytics.unmetDemand' | translate }}</th>
              </tr>
            </ng-template>
            <ng-template #body let-row>
              <tr>
                <td>{{ row.medicationName }}</td>
                <td>{{ row.locationName }}</td>
                <td>{{ row.openDays }}</td>
                <td>{{ row.openDemandQuantity }} ({{ row.openDemandCount }})</td>
              </tr>
            </ng-template>
            <ng-template #emptymessage>
              <tr>
                <td colspan="4" class="analytics__empty">{{ 'analytics.noStockOuts' | translate }}</td>
              </tr>
            </ng-template>
          </p-table>
        }

        <h2 class="analytics__section">{{ 'analytics.recallExposure' | translate }}</h2>

        @if (recallExposure(); as report) {
          <p-table [value]="report.rows" [rowHover]="true" styleClass="pharmacy-table">
            <ng-template #header>
              <tr>
                <th>{{ 'analytics.exposureKind' | translate }}</th>
                <th>{{ 'analytics.quantity' | translate }}</th>
                <th>{{ 'analytics.retrieved' | translate }}</th>
                <th>{{ 'analytics.outstanding' | translate }}</th>
                <th>{{ 'analytics.patients' | translate }}</th>
              </tr>
            </ng-template>
            <ng-template #body let-row>
              <tr>
                <td>{{ 'analytics.exposureKinds.' + row.exposureKind | translate }}</td>
                <td>{{ row.quantity }}</td>
                <td>{{ row.retrievedQuantity }}</td>
                <td>{{ row.outstandingQuantity }}</td>
                <td>{{ row.patientCount }}</td>
              </tr>
            </ng-template>
            <ng-template #emptymessage>
              <tr>
                <td colspan="5" class="analytics__empty">{{ 'analytics.noRecallExposure' | translate }}</td>
              </tr>
            </ng-template>
          </p-table>
        }

        <p-dialog
          [visible]="drill() !== null"
          (visibleChange)="drill.set(null)"
          [modal]="true"
          [style]="{ width: '60rem' }"
          [header]="'analytics.drillTitle' | translate"
        >
          @if (drill(); as detail) {
            <p class="analytics__hint">
              {{ detail.lineCount }} {{ 'analytics.lines' | translate }} · {{ detail.totalQuantity }}
            </p>

            <p-table [value]="detail.rows" [rowHover]="true" styleClass="pharmacy-table">
              <ng-template #header>
                <tr>
                  <th>{{ 'analytics.dispense' | translate }}</th>
                  <th>{{ 'analytics.patient' | translate }}</th>
                  <th>{{ 'products.medication' | translate }}</th>
                  <th>{{ 'analytics.location' | translate }}</th>
                  <th>{{ 'analytics.quantity' | translate }}</th>
                </tr>
              </ng-template>
              <ng-template #body let-row>
                <tr>
                  <td>{{ row.dispenseNumber }}</td>
                  <td>
                    {{ row.patientName }}
                    <div class="analytics__meta">{{ row.patientMrn }}</div>
                  </td>
                  <td>
                    {{ row.productName }}
                    <div class="analytics__meta">{{ row.departmentName }}</div>
                  </td>
                  <td>{{ row.locationName }}</td>
                  <td>{{ row.quantity }}</td>
                </tr>
              </ng-template>
            </p-table>
          }
        </p-dialog>

        <h2 class="analytics__section">{{ 'analytics.workload' | translate }}</h2>

        <div class="analytics__filters">
          <label class="analytics__toggle" for="analytics-by-staff">
            <p-checkbox
              inputId="analytics-by-staff"
              [binary]="true"
              [ngModel]="byStaff()"
              (ngModelChange)="toggleByStaff()"
            />
            {{ 'analytics.byStaff' | translate }}
          </label>

          <!-- Two filters the endpoint has always accepted and this page never sent (HIS-169). -->
          <label class="analytics__field" for="analytics-workload-location">
            {{ 'destruction.location' | translate }}
            <p-select
              inputId="analytics-workload-location"
              [ngModel]="workloadLocationId()"
              (ngModelChange)="onWorkloadLocationChange($event)"
              [options]="locations()"
              optionLabel="nameEn"
              optionValue="id"
              [showClear]="true"
              [placeholder]="'waste.allLocations' | translate"
              appendTo="body"
            />
          </label>

          <label class="analytics__field" for="analytics-workload-staff">
            {{ 'analytics.staff' | translate }}
            <p-autocomplete
              inputId="analytics-workload-staff"
              [ngModel]="workloadStaff()"
              (ngModelChange)="onWorkloadStaffChange($event)"
              [suggestions]="staffSuggestions()"
              (completeMethod)="searchStaff($event)"
              [forceSelection]="true"
              [delay]="250"
              [showClear]="true"
              optionLabel="name"
            />
          </label>
        </div>

        <p-table [value]="workload()" [rowHover]="true" styleClass="pharmacy-table">
          <ng-template #header>
            <tr>
              <th>{{ byStaff() ? ('analytics.staff' | translate) : ('locations.title' | translate) }}</th>
              <th>{{ 'analytics.verifications' | translate }}</th>
              <th>{{ 'analytics.dispenses' | translate }}</th>
              <th>{{ 'analytics.preparations' | translate }}</th>
              <th>{{ 'analytics.interventions' | translate }}</th>
            </tr>
          </ng-template>
          <ng-template #body let-row>
            <tr>
              <td>{{ byStaff() ? row.userName : row.pharmacyLocationName }}</td>
              <td>{{ row.verificationCount }}</td>
              <td>{{ row.dispenseCount }}</td>
              <td>{{ row.preparationCount }}</td>
              <td>{{ row.interventionCount }}</td>
            </tr>
          </ng-template>
          <ng-template #emptymessage>
            <tr>
              <td colspan="5" class="analytics__empty">{{ 'analytics.noWorkload' | translate }}</td>
            </tr>
          </ng-template>
        </p-table>

        @if (!byStaff()) {
          <p class="analytics__hint">{{ 'analytics.interventionScopeHint' | translate }}</p>
        }
      </div>
    </gl-app-shell-layout>
  `,
  styleUrl: './analytics.page.scss',
})
export class PharmacyAnalyticsPage {
  private readonly analyticsService = inject(AnalyticsService);
  private readonly locationService = inject(LocationService);
  private readonly queueService = inject(QueueService);
  private readonly toastService = inject(ToastService);
  private readonly translate = inject(TranslateService);

  protected readonly consumption = signal<ConsumptionReport | null>(null);

  // §46.3's remaining figures (HIS-121).
  protected readonly dimension = signal<ConsumptionDimension>('Medication');
  protected readonly grouped = signal<ConsumptionByDimension | null>(null);
  protected readonly movers = signal<Movers | null>(null);
  protected readonly stockOuts = signal<StockOutExposure | null>(null);
  protected readonly recallExposure = signal<RecallExposure | null>(null);
  protected readonly drill = signal<ConsumptionDrill | null>(null);

  protected readonly dimensions: { value: ConsumptionDimension; label: string }[] = [
    { value: 'Medication', label: this.translate.instant('analytics.dimensions.Medication') },
    { value: 'Product', label: this.translate.instant('analytics.dimensions.Product') },
    { value: 'PharmacyLocation', label: this.translate.instant('analytics.dimensions.PharmacyLocation') },
    { value: 'Department', label: this.translate.instant('analytics.dimensions.Department') },
  ];
  protected readonly turnaround = signal<TurnaroundReport | null>(null);
  protected readonly percentiles = signal<TurnaroundPercentileReport | null>(null);
  protected readonly outpatient = signal<OutpatientTurnaroundReport | null>(null);
  protected readonly workload = signal<WorkloadRow[]>([]);
  protected readonly locations = signal<PharmacyLocation[]>([]);
  protected readonly staffSuggestions = signal<PharmacyStaffMember[]>([]);

  /** The distribution can be narrowed to one pharmacist; the mean-based report above cannot. */
  protected readonly pharmacist = signal<PharmacyStaffMember | null>(null);
  protected readonly workloadLocationId = signal<string | null>(null);
  protected readonly workloadStaff = signal<PharmacyStaffMember | null>(null);
  protected readonly controlledOnly = signal(false);
  protected readonly byStaff = signal(false);

  protected readonly fromDate = signal<Date | null>(startOfLastThirtyDays());
  protected readonly toDate = signal<Date | null>(new Date());

  private readonly period = computed(() => ({
    fromDate: toIsoDate(this.fromDate()) ?? undefined,
    toDate: toIsoDate(this.toDate()) ?? undefined,
  }));

  constructor() {
    this.load();

    this.locationService.list({ isActive: true }).subscribe({
      next: (locations) => this.locations.set(locations),
      error: () => this.locations.set([]),
    });
  }

  /** The step's label key. Each one names its anchor, which is the point (HIS-169). */
  protected stepLabel(step: string): string {
    return turnaroundStepKey(step);
  }

  /** A measured figure or an em dash. Never a zero: no measurement is not a fast one. */
  protected minutes(value: number | null): string {
    return value === null ? '—' : `${value}`;
  }

  protected searchStaff(event: { query: string }): void {
    this.queueService.searchStaff(event.query).subscribe({
      next: (staff) => this.staffSuggestions.set(staff),
      error: () => this.staffSuggestions.set([]),
    });
  }

  protected onPharmacistChange(staff: PharmacyStaffMember | null): void {
    this.pharmacist.set(staff);
    this.loadPercentiles();
  }

  protected onWorkloadLocationChange(locationId: string | null): void {
    this.workloadLocationId.set(locationId);
    this.loadWorkload();
  }

  protected onWorkloadStaffChange(staff: PharmacyStaffMember | null): void {
    this.workloadStaff.set(staff);
    this.loadWorkload();
  }

  protected toggleControlledOnly(): void {
    this.controlledOnly.set(!this.controlledOnly());
    this.loadConsumption();
  }

  protected toggleByStaff(): void {
    this.byStaff.set(!this.byStaff());
    this.loadWorkload();
  }

  protected load(): void {
    this.loadConsumption();
    this.loadWorkload();
    this.loadPercentiles();

    this.analyticsService.turnaround(this.period()).subscribe({
      next: (report) => this.turnaround.set(report),
      error: () => {
        this.turnaround.set(null);
        this.toastService.error(this.translate.instant('analytics.loadError'));
      },
    });

    this.analyticsService.outpatientTurnaround(this.period()).subscribe({
      next: (report) => this.outpatient.set(report),
      error: () => this.outpatient.set(null),
    });
  }

  /**
   * Its own method because the pharmacist filter re-reads only this figure. Re-reading the whole page
   * on that control would be eight wasted requests to change one table.
   */
  private loadPercentiles(): void {
    this.analyticsService
      .turnaroundPercentiles({ ...this.period(), pharmacistUserId: this.pharmacist()?.id ?? null })
      .subscribe({
        next: (report) => this.percentiles.set(report),
        error: () => this.percentiles.set(null),
      });
  }

  private loadConsumption(): void {
    this.loadGrouped();

    this.analyticsService.movers(this.period()).subscribe({
      next: (report) => this.movers.set(report),
      error: () => this.movers.set(null),
    });

    this.analyticsService.stockOuts().subscribe({
      next: (report) => this.stockOuts.set(report),
      error: () => this.stockOuts.set(null),
    });

    this.analyticsService.recallExposure(this.period().fromDate ?? null, this.period().toDate ?? null).subscribe({
      next: (report) => this.recallExposure.set(report),
      error: () => this.recallExposure.set(null),
    });

    this.analyticsService.consumption({ ...this.period(), controlledOnly: this.controlledOnly() }).subscribe({
      next: (report) => this.consumption.set(report),
      error: () => this.consumption.set(null),
    });
  }

  private loadWorkload(): void {
    this.analyticsService
      .workload({
        ...this.period(),
        byStaff: this.byStaff(),
        pharmacyLocationId: this.workloadLocationId(),
        userId: this.workloadStaff()?.id ?? null,
      })
      .subscribe({
        next: (rows) => this.workload.set(rows),
        error: () => this.workload.set([]),
      });
  }

  protected setDimension(dimension: ConsumptionDimension): void {
    this.dimension.set(dimension);

    // Only the grouped figure is cut by this control, so re-reading the movers, stock-outs and
    // recall exposure here would be three wasted requests on every click.
    this.loadGrouped();
  }

  protected openDrill(row: ConsumptionGroupRow): void {
    this.analyticsService.consumptionDrill(this.dimension(), row.groupId, this.period()).subscribe({
      next: (detail) => this.drill.set(detail),
      error: () => this.drill.set(null),
    });
  }

  private loadGrouped(): void {
    this.analyticsService
      .consumptionBy(this.dimension(), { ...this.period(), controlledOnly: this.controlledOnly() })
      .subscribe({
        next: (report) => this.grouped.set(report),
        error: () => this.grouped.set(null),
      });
  }
}

function startOfLastThirtyDays(): Date {
  const date = new Date();
  date.setDate(date.getDate() - 30);

  return date;
}

/** The picker yields a local Date; the API takes a plain calendar date. */
function toIsoDate(value: Date | null): string | null {
  if (!value) {
    return null;
  }

  const month = `${value.getMonth() + 1}`.padStart(2, '0');
  const day = `${value.getDate()}`.padStart(2, '0');

  return `${value.getFullYear()}-${month}-${day}`;
}
