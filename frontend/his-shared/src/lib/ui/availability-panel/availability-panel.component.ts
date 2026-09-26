import { DecimalPipe } from '@angular/common';
import { ChangeDetectionStrategy, Component, computed, input, output } from '@angular/core';
import { RouterLink } from '@angular/router';
import { SkeletonModule } from 'primeng/skeleton';

/** The six figures spec §8.1/§9 name, in one unit (the caller says which). */
export interface AvailabilityQuantities {
  available: number;
  reserved: number;
  quarantined: number;
  damaged: number;
  expired: number;
  inTransit: number;
}

export interface AvailabilityLot {
  id: string;
  lotNumber: string;
  expiryDate: string | null;
  manufacturerName: string | null;
  quantity: number;
  /** The same quantity in the unit the pharmacist dispenses in, when that differs from the stock unit. */
  dispensingQuantity?: number | null;
  isFefoSuggestion: boolean;
  isNearExpiry: boolean;
}

/** Who a reserved quantity is held for; the host decides what it may say (a patient, or just an order reference). */
export interface AvailabilityReservation {
  id: string;
  label: string;
  quantity: number;
  detail?: string | null;
  route?: string | null;
}

export interface AvailabilityAlternative {
  id: string;
  name: string;
  quantity: number;
  dispensingQuantity?: number | null;
}

/** Every caption the panel renders; the host passes its translations so the component stays language-agnostic. */
export interface AvailabilityPanelLabels {
  available: string;
  reserved: string;
  quarantined: string;
  damaged: string;
  expired: string;
  inTransit: string;
  lots: string;
  lot: string;
  expiry: string;
  manufacturer: string;
  quantity: string;
  fefo: string;
  nearExpiry: string;
  noLots: string;
  alternatives: string;
  noAlternatives: string;
  asOf: string;
  reservedFor?: string;
}

/**
 * Real-time stock of one product at one place, as the pharmacy spec (§8.1, §9) lists it: the six
 * quantities, the eligible lots in FEFO order, and where else the same product is held. Purely
 * presentational -- it renders what it is given and never asks a server -- so the pharmacy's order
 * review, its queue board and Inventory's Item 360 show the same panel from their own services. The
 * numbers are read-only by design: §9 forbids the pharmacy UI from editing on-hand quantities, and a
 * panel with no inputs cannot. `quantities` null renders skeletons; an empty lot list says so.
 */
@Component({
  selector: 'gl-availability-panel',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [DecimalPipe, RouterLink, SkeletonModule],
  template: `
    <section class="gl-availability" [class.gl-availability--compact]="compact()">
      @if (title(); as title) {
        <h3 class="gl-availability__title">{{ title }}</h3>
      }

      <dl class="gl-availability__figures">
        @for (figure of figures(); track figure.key) {
          <div class="gl-availability__figure" [class]="'gl-availability__figure gl-availability__figure--' + figure.key">
            <dt>{{ figure.label }}</dt>
            <dd>
              @if (quantities() === null) {
                <p-skeleton width="2.5rem" height="1.25rem" />
              } @else {
                {{ figure.value | number: '1.0-4' }}
                @if (unit(); as unit) {
                  <span class="gl-availability__unit">{{ unit }}</span>
                }
              }
            </dd>
          </div>
        }
      </dl>

      @if (!compact()) {
        <h4 class="gl-availability__subtitle">{{ labels().lots }}</h4>
        @if (quantities() === null) {
          <p-skeleton width="100%" height="2rem" />
        } @else if (lots().length === 0) {
          <p class="gl-availability__empty">{{ labels().noLots }}</p>
        } @else {
          <div class="gl-availability__scroll">
            <table class="gl-availability__table">
              <thead>
                <tr>
                  <th>{{ labels().lot }}</th>
                  <th>{{ labels().expiry }}</th>
                  <th>{{ labels().manufacturer }}</th>
                  <th class="gl-availability__num">{{ labels().quantity }}</th>
                </tr>
              </thead>
              <tbody>
                @for (lot of lots(); track lot.id) {
                  <tr
                    class="gl-availability__lot"
                    [class.gl-availability__lot--fefo]="lot.isFefoSuggestion"
                    [class.gl-availability__lot--near-expiry]="lot.isNearExpiry"
                    [class.gl-availability__lot--selectable]="selectable()"
                    (click)="selectable() && lotSelected.emit(lot)"
                    (keydown.enter)="selectable() && lotSelected.emit(lot)"
                    [attr.tabindex]="selectable() ? 0 : null"
                  >
                    <td>
                      {{ lot.lotNumber }}
                      @if (lot.isFefoSuggestion) {
                        <span class="gl-availability__mark gl-availability__mark--fefo">{{ labels().fefo }}</span>
                      }
                    </td>
                    <td>
                      {{ lot.expiryDate ?? '—' }}
                      @if (lot.isNearExpiry) {
                        <span class="gl-availability__mark gl-availability__mark--near-expiry">{{ labels().nearExpiry }}</span>
                      }
                    </td>
                    <td>{{ lot.manufacturerName ?? '—' }}</td>
                    <td class="gl-availability__num">
                      {{ lot.quantity | number: '1.0-4' }}
                      @if (unit(); as unit) {
                        <span class="gl-availability__unit">{{ unit }}</span>
                      }
                      @if (lot.dispensingQuantity !== null && lot.dispensingQuantity !== undefined && dispensingUnit()) {
                        <span class="gl-availability__unit">= {{ lot.dispensingQuantity | number: '1.0-4' }} {{ dispensingUnit() }}</span>
                      }
                    </td>
                  </tr>
                }
              </tbody>
            </table>
          </div>
        }

        @if (reservations().length > 0) {
          <h4 class="gl-availability__subtitle">{{ labels().reservedFor }}</h4>
          <ul class="gl-availability__alternatives gl-availability__reservations">
            @for (reservation of reservations(); track reservation.id) {
              <li>
                <span>
                  @if (reservation.route) {
                    <a class="gl-availability__link" [routerLink]="reservation.route">{{ reservation.label }}</a>
                  } @else {
                    {{ reservation.label }}
                  }
                  @if (reservation.detail) {
                    <span class="gl-availability__unit">{{ reservation.detail }}</span>
                  }
                </span>
                <span class="gl-availability__num">
                  {{ reservation.quantity | number: '1.0-4' }}
                  @if (unit(); as unit) {
                    <span class="gl-availability__unit">{{ unit }}</span>
                  }
                </span>
              </li>
            }
          </ul>
        }

        <h4 class="gl-availability__subtitle">{{ labels().alternatives }}</h4>
        @if (quantities() === null) {
          <p-skeleton width="60%" height="1.25rem" />
        } @else if (alternatives().length === 0) {
          <p class="gl-availability__empty">{{ labels().noAlternatives }}</p>
        } @else {
          <ul class="gl-availability__alternatives">
            @for (alternative of alternatives(); track alternative.id) {
              <li>
                <span>{{ alternative.name }}</span>
                <span class="gl-availability__num">
                  {{ alternative.quantity | number: '1.0-4' }}
                  @if (unit(); as unit) {
                    <span class="gl-availability__unit">{{ unit }}</span>
                  }
                </span>
              </li>
            }
          </ul>
        }

        @if (asOf(); as asOf) {
          <p class="gl-availability__as-of">{{ labels().asOf }} {{ asOf }}</p>
        }
      }
    </section>
  `,
  styleUrl: './availability-panel.component.scss',
})
export class AvailabilityPanelComponent {
  readonly title = input<string | null>(null);
  /** Null while loading. */
  readonly quantities = input<AvailabilityQuantities | null>(null);
  /** The stock unit the quantities are in, e.g. "Box"; shown next to every figure. */
  readonly unit = input<string | null>(null);
  /** The dispensing unit, when lots also carry a converted quantity. */
  readonly dispensingUnit = input<string | null>(null);
  readonly lots = input<AvailabilityLot[]>([]);
  readonly alternatives = input<AvailabilityAlternative[]>([]);
  /** Holds behind the Reserved figure, with a link each when the host can route to the document. */
  readonly reservations = input<AvailabilityReservation[]>([]);
  readonly labels = input.required<AvailabilityPanelLabels>();
  /** A one-line rendering (figures only) for a board card or a table cell. */
  readonly compact = input(false);
  /** When true a lot row can be picked -- the order review uses it to choose the lot to dispense from. */
  readonly selectable = input(false);
  /** A formatted "as of" caption; the host formats the time in its locale. */
  readonly asOf = input<string | null>(null);

  readonly lotSelected = output<AvailabilityLot>();

  protected readonly figures = computed(() => {
    const q = this.quantities();
    const l = this.labels();
    return [
      { key: 'available', label: l.available, value: q?.available ?? 0 },
      { key: 'reserved', label: l.reserved, value: q?.reserved ?? 0 },
      { key: 'quarantined', label: l.quarantined, value: q?.quarantined ?? 0 },
      { key: 'damaged', label: l.damaged, value: q?.damaged ?? 0 },
      { key: 'expired', label: l.expired, value: q?.expired ?? 0 },
      { key: 'in-transit', label: l.inTransit, value: q?.inTransit ?? 0 },
    ];
  });
}
