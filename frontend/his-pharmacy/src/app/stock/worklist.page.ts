import { DecimalPipe } from '@angular/common';
import { ChangeDetectionStrategy, Component, computed, inject, signal } from '@angular/core';
import { toSignal } from '@angular/core/rxjs-interop';
import { FormsModule } from '@angular/forms';
import { ActivatedRoute, RouterLink } from '@angular/router';
import {
  AppShellLayoutComponent,
  DataTableCellDirective,
  DataTableComponent,
  DataTableExpansionDirective,
  LocalizedNamePipe,
  StockCodePipe,
  ToastService,
  type DataTableColumn,
} from '@greenland/his-shared';
import { TranslatePipe, TranslateService } from '@ngx-translate/core';
import { ButtonModule } from 'primeng/button';
import { CheckboxModule } from 'primeng/checkbox';
import { SelectModule } from 'primeng/select';
import { TagModule } from 'primeng/tag';
import { map } from 'rxjs';
import { PharmacyLocation } from '../locations/location.models';
import { LocationService } from '../locations/location.service';
import { PharmacyNavComponent } from '../shared/pharmacy-nav.component';
import { PharmacyAvailabilityComponent } from './availability.component';
import { PharmacyWorklistItem, PharmacyWorklistKind } from './stock.models';
import { PharmacyStockService } from './stock.service';

/**
 * The three stock worklists (spec §9; HIS-072) -- low stock, near expiry, stock-out with open
 * demand -- one page, the kind from the route. Every line is a projection the Inventory events
 * keep; nothing here reads the ledger and nothing here edits a quantity. A line expands into the
 * availability panel for its medication at its location, which is where the pharmacist decides
 * what to do about it (transfer, substitute, reorder -- each its own screen).
 */
@Component({
  selector: 'his-pharmacy-worklist-page',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [
    AppShellLayoutComponent,
    ButtonModule,
    CheckboxModule,
    DataTableCellDirective,
    DataTableComponent,
    DataTableExpansionDirective,
    FormsModule,
    LocalizedNamePipe,
    StockCodePipe,
    PharmacyAvailabilityComponent,
    PharmacyNavComponent,
    RouterLink,
    SelectModule,
    TagModule,
    TranslatePipe,
  ],
  template: `
    <gl-app-shell-layout>
      <div gl-sidebar-nav>
        <his-pharmacy-nav />
      </div>

      <div class="worklist">
        <header class="worklist__header">
          <div>
            <h1>{{ 'stock.worklists.' + kind() + '.title' | translate }}</h1>
            <p class="worklist__subtitle">{{ 'stock.worklists.' + kind() + '.subtitle' | translate }}</p>
          </div>
          <div class="worklist__header-actions">
            <nav class="worklist__switch" aria-label="worklists">
              @for (other of kinds; track other.kind) {
                <a
                  class="worklist__switch-link"
                  [class.worklist__switch-link--active]="other.kind === kind()"
                  [routerLink]="['/worklists', other.route]"
                >
                  {{ 'stock.worklists.' + other.kind + '.short' | translate }}
                </a>
              }
            </nav>
            <p-button icon="pi pi-refresh" [text]="true" [label]="'queue.refresh' | translate" (onClick)="load()" />
          </div>
        </header>

        <div class="worklist__filters">
          <p-select
            inputId="worklist-location"
            [ngModel]="locationId()"
            (ngModelChange)="onLocationChange($event)"
            [options]="locations()"
            optionLabel="nameEn"
            optionValue="id"
            [showClear]="true"
            [placeholder]="'stock.allLocations' | translate"
            appendTo="body"
          />
          <label class="worklist__check" for="worklist-resolved">
            <p-checkbox inputId="worklist-resolved" [ngModel]="includeResolved()" (ngModelChange)="onIncludeResolvedChange($event)" [binary]="true" />
            {{ 'stock.includeResolved' | translate }}
          </label>
        </div>

        <gl-data-table
          [items]="rows()"
          [columns]="columns()"
          [loading]="loading()"
          [lazy]="false"
          [rowKey]="'id'"
          [expandable]="true"
        >
          <ng-template glCell="medication" let-row>
            {{ row.medicationGenericName | localizedName: row.medicationGenericNameAr }}
            <!--
              Composed against the pharmacy location rather than a warehouse: "where" in a
              pharmacy is the satellite or the main dispensary, which is what locationCode
              names. It was already in the payload and rendered nowhere.
            -->
            <div class="worklist__meta">
              {{ row.locationCode | glStockCode: row.medicationCode }} ·
              {{ row.brandNameEn | localizedName: row.brandNameAr }}
            </div>
          </ng-template>
          <ng-template glCell="expiry" let-row>
            {{ row.expiryDate }}
            @if (row.daysToExpiry !== null) {
              <p-tag [severity]="row.daysToExpiry <= 30 ? 'danger' : 'warn'" [value]="('stock.daysLeft' | translate: { days: row.daysToExpiry })" />
            }
          </ng-template>
          <ng-template glCell="status" let-row>
            <p-tag
              [severity]="row.resolvedAt ? 'success' : 'warn'"
              [value]="(row.resolvedAt ? 'stock.resolved' : 'stock.open') | translate"
            />
          </ng-template>
          <ng-template glExpansion let-row>
            <his-pharmacy-availability [locationId]="row.pharmacyLocationId" [productId]="row.medicationProductId" />
          </ng-template>
        </gl-data-table>
      </div>
    </gl-app-shell-layout>
  `,
  styleUrl: './worklist.page.scss',
  // LocalizedNamePipe and DecimalPipe are also used from the `columns()` cell callbacks (not just the template).
  providers: [LocalizedNamePipe, DecimalPipe],
})
export class PharmacyWorklistPage {
  private readonly route = inject(ActivatedRoute);
  private readonly stockService = inject(PharmacyStockService);
  private readonly locationService = inject(LocationService);
  private readonly toastService = inject(ToastService);
  private readonly translate = inject(TranslateService);
  private readonly localizedName = inject(LocalizedNamePipe);
  private readonly decimalPipe = inject(DecimalPipe);

  protected readonly kinds: { kind: PharmacyWorklistKind; route: string }[] = [
    { kind: 'LowStock', route: 'low-stock' },
    { kind: 'NearExpiry', route: 'near-expiry' },
    { kind: 'StockOut', route: 'stock-out' },
  ];

  protected readonly kind = toSignal(this.route.data.pipe(map((data) => data['kind'] as PharmacyWorklistKind)), {
    initialValue: 'LowStock' as PharmacyWorklistKind,
  });

  protected readonly rows = signal<PharmacyWorklistItem[]>([]);
  protected readonly locations = signal<PharmacyLocation[]>([]);
  protected readonly locationId = signal<string | null>(null);
  protected readonly includeResolved = signal(false);
  protected readonly loading = signal(false);

  protected readonly columns = computed<DataTableColumn<PharmacyWorklistItem>[]>(() => {
    this.translate.currentLang();
    const kind = this.kind();

    const columns: DataTableColumn<PharmacyWorklistItem>[] = [
      { key: 'medication', header: this.translate.instant('products.medication'), alwaysVisible: true },
      {
        key: 'location',
        header: this.translate.instant('locations.title'),
        cell: (row) => this.localizedName.transform(row.locationNameEn, row.locationNameAr),
      },
    ];

    if (kind === 'NearExpiry') {
      columns.push(
        { key: 'lot', header: this.translate.instant('review.lot'), cell: (row) => row.lotNumber ?? '' },
        { key: 'expiry', header: this.translate.instant('review.expiry'), exportable: false },
      );
    }

    columns.push({
      key: 'available',
      header: this.translate.instant('stock.panel.available'),
      cell: (row) => `${this.decimalPipe.transform(row.availableQuantity, '1.0-4') ?? ''} ${row.stockUnitName}`,
    });

    if (kind === 'LowStock') {
      columns.push({
        key: 'threshold',
        header: this.translate.instant('stock.reorderPoint'),
        cell: (row) => this.decimalPipe.transform(row.thresholdQuantity, '1.0-4') ?? '',
      });
    }

    if (kind === 'StockOut') {
      columns.push({
        key: 'openDemand',
        header: this.translate.instant('stock.openDemand'),
        cell: (row) => `${row.openDemandCount} · ${this.decimalPipe.transform(row.openDemandQuantity, '1.0-4') ?? ''}`,
      });
    }

    columns.push(
      { key: 'since', header: this.translate.instant('stock.since'), cell: (row) => row.detectedAt.slice(0, 10) },
      { key: 'status', header: this.translate.instant('common.status'), exportable: false },
    );

    return columns;
  });

  constructor() {
    this.locationService.list({ isActive: true }).subscribe({
      next: (rows) => this.locations.set(rows),
      error: () => this.locations.set([]),
    });
    this.route.data.subscribe(() => this.load());
  }

  protected onLocationChange(locationId: string | null): void {
    this.locationId.set(locationId);
    this.load();
  }

  protected onIncludeResolvedChange(value: boolean): void {
    this.includeResolved.set(value);
    this.load();
  }

  protected load(): void {
    this.loading.set(true);
    this.stockService.worklist(this.kind(), { locationId: this.locationId(), includeResolved: this.includeResolved() }).subscribe({
      next: (rows) => {
        this.rows.set(rows);
        this.loading.set(false);
      },
      error: () => {
        this.toastService.error(this.translate.instant('stock.loadError'));
        this.loading.set(false);
      },
    });
  }
}
