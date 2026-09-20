import { ChangeDetectionStrategy, Component, computed, inject, signal } from '@angular/core';
import { FormsModule } from '@angular/forms';
import { ActivatedRoute, RouterLink } from '@angular/router';
import { ScanFeedbackService, ToastService } from '@greenland/his-shared';
import { TranslatePipe, TranslateService } from '@ngx-translate/core';
import { AutoCompleteCompleteEvent, AutoCompleteModule } from 'primeng/autocomplete';
import { ButtonModule } from 'primeng/button';
import { InputNumberModule } from 'primeng/inputnumber';
import { ControlledDrugService } from '../controlled/controlled.service';
import { PharmacyStaffMember } from '../queue/queue.models';
import { QueueService } from '../queue/queue.service';
import { HandheldService } from './handheld.service';
import { RegisterLocationProduct, RegisterLocationScan, ScanEcho } from './handheld.models';
import { PharmacyScanFrameComponent } from './scan-frame.component';

/** A count recorded from the handheld, kept so the list shows what has been counted this visit. */
interface CountedRow {
  key: string;
  counted: number;
  variance: number;
}

/**
 * A controlled-drug count by scan (HIS-067): the register location's code (on the cupboard) opens
 * what the register holds there with the balance it expects; one tap picks a product, a number
 * pad enters what is in the drawer, the witness is named, and the count is recorded as a
 * reconciliation for the period since that product was last counted at this location (or since
 * the start of today). A variance is shown at once; the register page carries the investigation.
 */
@Component({
  selector: 'his-pharmacy-controlled-count-page',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [FormsModule, RouterLink, TranslatePipe, ButtonModule, AutoCompleteModule, InputNumberModule, PharmacyScanFrameComponent],
  styleUrls: ['./scan-line.scss', './controlled-count.page.scss'],
  template: `
    <his-pharmacy-scan-frame
      [kind]="'handheld.count.title' | translate"
      [number]="location()?.name ?? ''"
      [prompt]="'handheld.count.prompt' | translate"
      [done]="counted().size"
      [total]="location()?.products?.length ?? 0"
      [busy]="busy()"
      [echo]="echo()"
      (scanned)="onScan($event)"
    >
      @if (location(); as location) {
        @if (!location.allowsControlledDrugs) {
          <p class="scan-line__meta count__warning">{{ 'handheld.count.notControlled' | translate }}</p>
        }
        @if (selected(); as product) {
          <section class="count__form" [attr.aria-label]="'handheld.count.title' | translate">
            <h2 class="count__product">{{ product.medicationName }} · {{ product.productBrandName }}</h2>
            <p class="scan-line__meta">
              @if (product.lotNumber) { {{ product.lotNumber }} · }
              {{ 'handheld.count.expected' | translate: { balance: product.expectedBalance } }}
            </p>
            <label class="count__field" for="count-quantity">
              {{ 'handheld.count.counted' | translate }}
              <p-inputnumber inputId="count-quantity" [ngModel]="countedValue()" (ngModelChange)="countedValue.set($event)" [min]="0" [maxFractionDigits]="4" inputmode="decimal" fluid />
            </label>
            <label class="count__field" for="count-witness">
              {{ 'handheld.count.witness' | translate }}
              <p-autocomplete
                inputId="count-witness"
                [ngModel]="witness()"
                (ngModelChange)="onWitnessChange($event)"
                [suggestions]="staff()"
                (completeMethod)="searchStaff($event)"
                [forceSelection]="true"
                [delay]="250"
                [showClear]="true"
                fluid
                optionLabel="name"
              />
            </label>
            @if (variance(); as variance) {
              <p class="count__variance" [class.count__variance--off]="variance.value !== 0">
                {{ 'handheld.count.variance' | translate: { value: variance.value } }}
              </p>
            }
            <div class="count__form-actions">
              <p-button [label]="'handheld.count.save' | translate" icon="pi pi-check" [disabled]="!canSave()" (onClick)="save()" />
              <p-button [label]="'common.cancel' | translate" severity="secondary" [text]="true" (onClick)="selected.set(null)" />
            </div>
          </section>
        }
        @for (product of location.products; track key(product)) {
          <button
            type="button"
            class="scan-line scan-line--button"
            [class.scan-line--done]="counted().has(key(product))"
            [class.scan-line--current]="selected() === product"
            [attr.aria-pressed]="selected() === product"
            (click)="select(product)"
          >
            <span class="scan-line__main">
              <span class="scan-line__item">{{ product.medicationName }} · {{ product.productBrandName }}</span>
              <span class="scan-line__meta">
                @if (product.lotNumber) { {{ product.lotNumber }} · }
                {{ 'handheld.count.expected' | translate: { balance: product.expectedBalance } }}
                @if (counted().get(key(product)); as row) { · {{ 'handheld.count.countedAs' | translate: { counted: row.counted, variance: row.variance } }} }
              </span>
            </span>
            <span class="scan-line__state" aria-hidden="true">
              <i [class]="counted().has(key(product)) ? 'pi pi-check' : 'pi pi-circle'"></i>
            </span>
          </button>
        } @empty {
          <p class="scan-line__meta">{{ 'handheld.count.noProducts' | translate }}</p>
        }
      } @else {
        <p class="scan-line__meta">{{ 'handheld.count.empty' | translate }}</p>
      }

      <ng-container actions>
        <p-button [label]="'handheld.count.register' | translate" icon="pi pi-book" severity="secondary" routerLink="/controlled" />
        <p-button [label]="'handheld.done' | translate" severity="secondary" routerLink="/handheld" />
      </ng-container>
    </his-pharmacy-scan-frame>
  `,
})
export class ControlledCountPage {
  private readonly route = inject(ActivatedRoute);
  private readonly queue = inject(QueueService);
  private readonly controlled = inject(ControlledDrugService);
  private readonly handheld = inject(HandheldService);
  private readonly feedback = inject(ScanFeedbackService);
  private readonly toast = inject(ToastService);
  private readonly translate = inject(TranslateService);

  protected readonly busy = signal(false);
  protected readonly location = signal<RegisterLocationScan | null>(null);
  protected readonly selected = signal<RegisterLocationProduct | null>(null);
  protected readonly countedValue = signal<number | null>(null);
  protected readonly witness = signal<PharmacyStaffMember | null>(null);
  protected readonly staff = signal<PharmacyStaffMember[]>([]);
  protected readonly counted = signal<ReadonlyMap<string, CountedRow>>(new Map());
  protected readonly echo = signal<ScanEcho | null>(null);

  protected readonly variance = computed(() => {
    const product = this.selected();
    const counted = this.countedValue();
    return product && counted !== null ? { value: counted - product.expectedBalance } : null;
  });
  protected readonly canSave = computed(() => !!this.selected() && this.countedValue() !== null && !!this.witness() && !this.busy());

  constructor() {
    const code = this.route.snapshot.queryParamMap.get('location');
    if (code) this.onScan(code);
  }

  protected key(product: RegisterLocationProduct): string {
    return `${product.medicationProductId}|${product.stockLotId ?? ''}`;
  }

  protected onScan(code: string): void {
    this.busy.set(true);
    this.handheld.resolve(code).subscribe({
      next: (resolution) => {
        this.busy.set(false);
        if (resolution.kind !== 'register-location' || !resolution.registerLocation) {
          this.reject(code, this.translate.instant('handheld.count.notALocation'));
          return;
        }
        this.location.set(resolution.registerLocation);
        this.selected.set(null);
        this.counted.set(new Map());
        this.feedback.accepted();
        this.echo.set({ code, outcome: 'accepted', message: resolution.registerLocation.name });
      },
      error: () => {
        this.busy.set(false);
        this.reject(code, this.translate.instant('handheld.unknownCode'));
      },
    });
  }

  protected select(product: RegisterLocationProduct): void {
    this.selected.set(product);
    this.countedValue.set(null);
  }

  protected searchStaff(event: AutoCompleteCompleteEvent): void {
    this.queue.searchStaff(event.query).subscribe({
      next: (rows) => this.staff.set(rows),
      error: () => this.staff.set([]),
    });
  }

  protected onWitnessChange(value: PharmacyStaffMember | string | null): void {
    this.witness.set(typeof value === 'string' ? null : value);
  }

  protected save(): void {
    const location = this.location();
    const product = this.selected();
    const counted = this.countedValue();
    const witness = this.witness();
    if (!location || !product || counted === null || !witness) return;

    this.busy.set(true);
    const now = new Date();
    const periodStart = product.lastCountedAt ? new Date(product.lastCountedAt) : startOfToday(now);
    this.controlled
      .recordReconciliation(
        {
          pharmacyLocationId: location.pharmacyLocationId,
          medicationProductId: product.medicationProductId,
          periodStart: periodStart.toISOString(),
          periodEnd: now.toISOString(),
          countedClosingBalance: counted,
          witnessUserId: witness.id,
          stockLotId: product.stockLotId,
          notes: this.translate.instant('handheld.count.note', { code: location.code }),
        },
        crypto.randomUUID(),
      )
      .subscribe({
        next: () => {
          this.busy.set(false);
          const variance = counted - product.expectedBalance;
          this.counted.set(new Map([...this.counted(), [this.key(product), { key: this.key(product), counted, variance }]]));
          this.selected.set(null);
          if (variance === 0) this.feedback.accepted();
          else this.feedback.rejected();
          this.toast.success(this.translate.instant(variance === 0 ? 'handheld.count.balanced' : 'handheld.count.discrepant', { value: variance }));
        },
        error: () => {
          this.busy.set(false);
          this.toast.error(this.translate.instant('handheld.count.failed'));
        },
      });
  }

  private reject(code: string, message: string): void {
    this.feedback.rejected();
    this.echo.set({ code, outcome: 'rejected', message });
  }
}

function startOfToday(now: Date): Date {
  return new Date(now.getFullYear(), now.getMonth(), now.getDate());
}
