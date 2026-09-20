import { ChangeDetectionStrategy, Component, computed, effect, inject, input, output, signal, untracked } from '@angular/core';
import {
  AvailabilityAlternative,
  AvailabilityLot,
  AvailabilityPanelComponent,
  AvailabilityQuantities,
  AvailabilityReservation,
  LocalizedNamePipe,
} from '@greenland/his-shared';
import { TranslatePipe, TranslateService } from '@ngx-translate/core';
import { EligibleLotAvailability, PharmacyAvailability, ProductAvailability } from './stock.models';
import { PharmacyStockService } from './stock.service';

/**
 * The pharmacy's availability panel (spec §8.1, §9; HIS-072): fetches one location's stock of a
 * medication (or one product) and renders it through `gl-availability-panel`. A concept with
 * several products shows the preferred one first with a switch between them. `compact` is the
 * board-card form -- six figures for the preferred product, nothing else -- and re-uses the same
 * request as the full panel through the service's share.
 */
@Component({
  selector: 'his-pharmacy-availability',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [AvailabilityPanelComponent, LocalizedNamePipe, TranslatePipe],
  template: `
    @if (error()) {
      <p class="availability__error">{{ 'stock.loadError' | translate }}</p>
    } @else if (loaded() && products().length === 0) {
      @if (!compact()) {
        <p class="availability__empty">{{ 'stock.noProduct' | translate }}</p>
      }
    } @else {
      @if (!compact() && products().length > 1) {
        <div class="availability__products" role="tablist">
          @for (product of products(); track product.medicationProductId) {
            <button
              type="button"
              role="tab"
              class="availability__product"
              [class.availability__product--active]="product.medicationProductId === activeProductId()"
              [attr.aria-selected]="product.medicationProductId === activeProductId()"
              (click)="activeProductId.set(product.medicationProductId)"
            >
              {{ product.brandNameEn | localizedName: product.brandNameAr }}
              @if (product.isPreferred) {
                <span class="availability__preferred">{{ 'products.preferredShort' | translate }}</span>
              }
            </button>
          }
        </div>
      }
      <gl-availability-panel
        [title]="compact() ? null : title()"
        [quantities]="quantities()"
        [unit]="active()?.stockUnitName ?? null"
        [dispensingUnit]="active()?.dispensingUnitName ?? null"
        [lots]="lots()"
        [alternatives]="alternatives()"
        [reservations]="reservations()"
        [labels]="labels"
        [compact]="compact()"
        [selectable]="selectable()"
        [asOf]="asOf()"
        (lotSelected)="onLotSelected($event)"
      />
    }
  `,
  styles: `
    .availability__products {
      display: flex;
      flex-wrap: wrap;
      gap: var(--gl-space-2);
      margin-bottom: var(--gl-space-2);
    }

    .availability__product {
      padding: var(--gl-space-1) var(--gl-space-3);
      border: 1px solid var(--gl-color-border);
      border-radius: var(--gl-radius-full);
      background: var(--gl-color-surface);
      color: var(--gl-color-text);
      font: inherit;
      font-size: var(--gl-font-size-sm);
      cursor: pointer;
    }

    .availability__product--active {
      border-color: var(--gl-color-primary);
      background: var(--gl-color-primary-soft);
      color: var(--gl-color-primary);
    }

    .availability__preferred {
      margin-inline-start: var(--gl-space-1);
      font-size: var(--gl-font-size-xs);
      color: var(--gl-color-text-muted);
    }

    .availability__error,
    .availability__empty {
      margin: 0;
      font-size: var(--gl-font-size-sm);
      color: var(--gl-color-text-muted);
    }
  `,
})
export class PharmacyAvailabilityComponent {
  private readonly stockService = inject(PharmacyStockService);
  private readonly translate = inject(TranslateService);

  readonly locationId = input.required<string>();
  readonly conceptId = input<string | null>(null);
  readonly productId = input<string | null>(null);
  readonly compact = input(false);
  readonly selectable = input(false);
  /** Bumping this re-fetches -- the order review does it after a dispense. */
  readonly refreshToken = input(0);

  readonly lotSelected = output<EligibleLotAvailability>();
  /** Fires with the product the panel is currently showing, so a host can preselect it. */
  readonly productShown = output<ProductAvailability>();

  protected readonly labels = this.stockService.panelLabels();
  protected readonly availability = signal<PharmacyAvailability | null>(null);
  protected readonly loaded = signal(false);
  protected readonly error = signal(false);
  protected readonly activeProductId = signal<string | null>(null);

  protected readonly products = computed(() => this.availability()?.products ?? []);
  protected readonly active = computed<ProductAvailability | null>(() => {
    const products = this.products();
    return products.find((p) => p.medicationProductId === this.activeProductId()) ?? (products.length > 0 ? products[0] : null);
  });
  protected readonly title = computed(() => {
    const product = this.active();
    return product ? `${product.brandNameEn} · ${product.medicationGenericName}` : null;
  });
  protected readonly quantities = computed<AvailabilityQuantities | null>(() => this.active()?.quantities ?? null);
  protected readonly lots = computed<AvailabilityLot[]>(() =>
    (this.active()?.eligibleLots ?? []).map((lot) => ({
      id: lot.stockLotId,
      lotNumber: lot.lotNumber,
      expiryDate: lot.expiryDate,
      manufacturerName: lot.manufacturerName,
      quantity: lot.availableQuantity,
      dispensingQuantity: lot.availableDispensingUnits,
      isFefoSuggestion: lot.isFefoSuggestion,
      isNearExpiry: lot.isNearExpiry,
    })),
  );
  protected readonly alternatives = computed<AvailabilityAlternative[]>(() =>
    (this.active()?.alternativeLocations ?? []).map((a) => ({
      id: a.pharmacyLocationId,
      name: this.translate.currentLang() === 'ar' && a.locationNameAr ? a.locationNameAr : a.locationNameEn,
      quantity: a.availableQuantity,
      dispensingQuantity: a.availableDispensingUnits,
    })),
  );
  protected readonly reservations = computed<AvailabilityReservation[]>(() =>
    (this.active()?.reservedForOrders ?? []).map((r) => ({
      id: r.reservationId,
      label: r.patientName ?? r.reservationNumber,
      detail: [r.medicationDisplay, r.lotNumber, r.expiresAt ? this.translate.instant('stock.panel.holdUntil', { time: new Date(r.expiresAt).toLocaleString() }) : null]
        .filter(Boolean)
        .join(' · '),
      quantity: r.remainingQuantity,
      route: `/queue/${r.pharmacyOrderId}`,
    })),
  );
  protected readonly asOf = computed(() => {
    const asOf = this.availability()?.asOf;
    return asOf ? new Date(asOf).toLocaleTimeString() : null;
  });

  constructor() {
    effect(() => {
      const locationId = this.locationId();
      const conceptId = this.conceptId();
      const productId = this.productId();
      this.refreshToken();

      if (!locationId || (!conceptId && !productId)) {
        untracked(() => {
          this.availability.set(null);
          this.loaded.set(false);
        });
        return;
      }

      untracked(() => {
        this.error.set(false);
        this.stockService
          .availability(locationId, { conceptId: conceptId ?? undefined, productId: productId ?? undefined })
          .subscribe({
            next: (availability) => {
              this.availability.set(availability);
              this.loaded.set(true);
              const shown = availability.products.find((p) => p.medicationProductId === this.activeProductId()) ?? availability.products[0];
              if (shown) {
                this.activeProductId.set(shown.medicationProductId);
                this.productShown.emit(shown);
              }
            },
            error: () => {
              this.error.set(true);
              this.loaded.set(true);
            },
          });
      });
    });
  }

  protected onLotSelected(lot: AvailabilityLot): void {
    const source = this.active()?.eligibleLots.find((l) => l.stockLotId === lot.id);
    if (source) {
      this.lotSelected.emit(source);
    }
  }
}
