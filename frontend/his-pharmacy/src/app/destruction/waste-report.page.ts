import { DecimalPipe } from '@angular/common';
import { ChangeDetectionStrategy, Component, inject, signal } from '@angular/core';
import { FormsModule } from '@angular/forms';
import { AppShellLayoutComponent } from '@greenland/his-shared';
import { TranslatePipe, TranslateService } from '@ngx-translate/core';
import { ButtonModule } from 'primeng/button';
import { DatePickerModule } from 'primeng/datepicker';
import { MessageModule } from 'primeng/message';
import { SelectModule } from 'primeng/select';
import { TableModule } from 'primeng/table';
import { PharmacyLocation } from '../locations/location.models';
import { LocationService } from '../locations/location.service';
import { PharmacyNavComponent } from '../shared/pharmacy-nav.component';
import { WasteReport } from './destruction.models';
import { DestructionService } from './destruction.service';

/**
 * The waste report (spec §28, §46.3; endpoint by HIS-124, screen by HIS-167).
 *
 * <p>
 * <b>A page of its own, deliberately.</b> This is one of the two routes that are not part of the
 * create → authorise → destroy spine, and it is the one a regulator or a pharmacy-and-therapeutics
 * committee asks for — folding it into the register as a tab is how it ends up half-built.
 * </p>
 *
 * <p>
 * <b>Controlled and non-controlled are shown side by side and never added together.</b> That is the
 * backend's own design and it is load-bearing: the two are destroyed under different rules and reported to
 * different people, so a single total would be useless to both. The controlled figures come from the
 * controlled chain, which has its own register; they appear here as context, and the header says so rather
 * than leaving a reader to assume the totals are comparable.
 * </p>
 */
@Component({
  selector: 'his-pharmacy-waste-report-page',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [
    AppShellLayoutComponent,
    ButtonModule,
    DatePickerModule,
    DecimalPipe,
    FormsModule,
    MessageModule,
    PharmacyNavComponent,
    SelectModule,
    TableModule,
    TranslatePipe,
  ],
  template: `
    <gl-app-shell-layout>
      <div gl-sidebar-nav>
        <his-pharmacy-nav />
      </div>

      <div class="waste">
        <header class="waste__header">
          <div>
            <h1>{{ 'waste.title' | translate }}</h1>
            <p class="waste__subtitle">{{ 'waste.subtitle' | translate }}</p>
          </div>
          <div class="waste__header-actions">
            <label class="waste__field" for="waste-from">
              {{ 'waste.from' | translate }}
              <p-datepicker
                inputId="waste-from"
                [ngModel]="fromDate()"
                (ngModelChange)="fromDate.set($event)"
                dateFormat="yy-mm-dd"
                [showIcon]="true"
              />
            </label>
            <label class="waste__field" for="waste-to">
              {{ 'waste.to' | translate }}
              <p-datepicker
                inputId="waste-to"
                [ngModel]="toDate()"
                (ngModelChange)="toDate.set($event)"
                dateFormat="yy-mm-dd"
                [showIcon]="true"
              />
            </label>
            <label class="waste__field" for="waste-location">
              {{ 'destruction.location' | translate }}
              <p-select
                inputId="waste-location"
                [ngModel]="locationId()"
                (ngModelChange)="locationId.set($event)"
                [options]="locations()"
                optionLabel="nameEn"
                optionValue="id"
                [showClear]="true"
                [placeholder]="'waste.allLocations' | translate"
              />
            </label>
            <p-button icon="pi pi-search" [label]="'waste.run' | translate" (onClick)="load()" />
          </div>
        </header>

        @if (error(); as message) {
          <p-message severity="error" [closable]="false">{{ message }}</p-message>
        }

        @if (report(); as report) {
          <section class="waste__totals">
            <div class="waste__total">
              <span class="waste__total-label">{{ 'waste.quantityDestroyed' | translate }}</span>
              <strong>{{ report.totalQuantityDestroyed | number: '1.0-2' }}</strong>
            </div>
            <div class="waste__total">
              <span class="waste__total-label">{{ 'waste.batchesDestroyed' | translate }}</span>
              <strong>{{ report.batchesDestroyed }}</strong>
            </div>
            <!-- Beside, never inside, the waste totals. -->
            <div class="waste__total waste__total--aside">
              <span class="waste__total-label">{{ 'waste.controlledDestructions' | translate }}</span>
              <strong>{{ report.controlledDestructions }}</strong>
              <span class="waste__meta">
                {{ 'waste.controlledQuantity' | translate }} {{ report.controlledQuantityDestroyed | number: '1.0-2' }}
              </span>
            </div>
          </section>

          <p class="waste__meta">
            {{ 'waste.period' | translate }} {{ report.fromDate }} – {{ report.toDate }} ·
            {{ 'waste.separateCounts' | translate }}
          </p>

          <p-table [value]="report.byReason" dataKey="reason" styleClass="pharmacy-table" [loading]="loading()">
            <ng-template #header>
              <tr>
                <th>{{ 'destruction.reason' | translate }}</th>
                <th class="waste__num">{{ 'destruction.quantity' | translate }}</th>
                <th class="waste__num">{{ 'waste.batches' | translate }}</th>
                <th class="waste__num">{{ 'destruction.lines' | translate }}</th>
                <th class="waste__num">{{ 'waste.products' | translate }}</th>
              </tr>
            </ng-template>
            <ng-template #body let-row>
              <tr>
                <td>{{ 'destruction.reasons.' + row.reason | translate }}</td>
                <td class="waste__num">{{ row.quantity | number: '1.0-2' }}</td>
                <td class="waste__num">{{ row.batchCount }}</td>
                <td class="waste__num">{{ row.lineCount }}</td>
                <td class="waste__num">{{ row.productCount }}</td>
              </tr>
            </ng-template>
            <ng-template #emptymessage>
              <tr>
                <td colspan="5" class="waste__empty">{{ 'waste.none' | translate }}</td>
              </tr>
            </ng-template>
          </p-table>
        }
      </div>
    </gl-app-shell-layout>
  `,
  styleUrl: './waste-report.page.scss',
})
export class WasteReportPage {
  private readonly destructionService = inject(DestructionService);
  private readonly locationService = inject(LocationService);
  private readonly translate = inject(TranslateService);

  protected readonly report = signal<WasteReport | null>(null);
  protected readonly locations = signal<PharmacyLocation[]>([]);
  protected readonly loading = signal(false);
  protected readonly error = signal<string | null>(null);

  protected readonly fromDate = signal<Date | null>(null);
  protected readonly toDate = signal<Date | null>(null);
  protected readonly locationId = signal<string | null>(null);

  constructor() {
    this.load();

    this.locationService.list({ isActive: true }).subscribe({
      next: (locations) => this.locations.set(locations),
      error: () => this.locations.set([]),
    });
  }

  protected load(): void {
    this.loading.set(true);
    this.error.set(null);

    this.destructionService
      .wasteReport({
        fromDate: isoDate(this.fromDate()),
        toDate: isoDate(this.toDate()),
        pharmacyLocationId: this.locationId(),
      })
      .subscribe({
        next: (report) => {
          this.report.set(report);
          this.loading.set(false);
        },
        error: (error: { message?: string }) => {
          this.error.set(error?.message || this.translate.instant('waste.loadError'));
          this.loading.set(false);
        },
      });
  }
}

/**
 * The picker gives a local `Date`; the endpoint takes a `DateOnly`.
 *
 * `toISOString()` would be wrong here and silently so: it converts to UTC first, so a date chosen in a
 * zone ahead of UTC becomes the previous day, and a report run on the 1st would omit the 1st.
 */
export function isoDate(value: Date | null): string | null {
  if (!value) {
    return null;
  }

  const month = `${value.getMonth() + 1}`.padStart(2, '0');
  const day = `${value.getDate()}`.padStart(2, '0');

  return `${value.getFullYear()}-${month}-${day}`;
}
