import { DecimalPipe } from '@angular/common';
import { ChangeDetectionStrategy, Component, computed, inject, signal } from '@angular/core';
import { FormsModule } from '@angular/forms';
import { ActivatedRoute, Router, RouterLink } from '@angular/router';
import { CompareCell, CompareColumn, CompareRow, CompareSelection, CompareTableComponent, LocalizedNamePipe, PermissionService, ToastService } from '@greenland/his-shared';
import { TranslatePipe, TranslateService } from '@ngx-translate/core';
import { ButtonModule } from 'primeng/button';
import { CheckboxModule } from 'primeng/checkbox';
import { InputNumberModule } from 'primeng/inputnumber';
import { MessageModule } from 'primeng/message';
import { SelectModule } from 'primeng/select';
import { TagModule } from 'primeng/tag';
import { forkJoin, of, switchMap } from 'rxjs';
import { Item } from '../items/item.models';
import { ItemService } from '../items/item.service';
import { PurchaseOrderService } from '../purchase-orders/purchase-order.service';
import { RequisitionService } from '../requisitions/requisition.service';
import { Rfq } from '../rfqs/rfq.models';
import { RfqService } from '../rfqs/rfq.service';
import { InventoryPageComponent } from '../shared/inventory-page.component';
import { Warehouse } from '../warehouses/warehouse.models';
import { WarehouseService } from '../warehouses/warehouse.service';
import { QuoteComparison, SupplierHint, WIZARD_STEPS, WizardLine, WizardStep } from './procurement.models';
import { ProcurementService } from './procurement.service';

/** The step an RFQ's status puts a resumed wizard on: nothing sent yet → send; sent or closed → compare. */
export function stepForRfq(status: string): WizardStep {
  switch (status) {
    case 'Draft':
      return 'send';
    case 'Sent':
    case 'Closed':
      return 'compare';
    default:
      return 'compare';
  }
}

/** The comparison as the matrix draws it: one column per quotation, one row per RFQ line, the best price starred. */
export function toCompareModel(
  comparison: QuoteComparison,
  labels: { leadTime: string; days: string; onTime: string; fill: string; expired: string; stale: string; belowMoq: string; unavailable: string; lastPrice: string },
): { columns: CompareColumn[]; rows: CompareRow[] } {
  const columns = comparison.suppliers.map<CompareColumn>((s) => ({
    id: s.quotationId,
    label: s.supplierName,
    sublabel: `${s.quotationNumber} · ${s.currency}`,
    badges: [
      ...(s.leadTimeDays !== null ? [{ text: `${labels.leadTime} ${s.leadTimeDays} ${labels.days}` }] : []),
      ...(s.onTimeDeliveryPercent !== null ? [{ text: `${labels.onTime} ${s.onTimeDeliveryPercent}%`, tone: s.onTimeDeliveryPercent >= 90 ? ('success' as const) : s.onTimeDeliveryPercent >= 70 ? ('warning' as const) : ('danger' as const) }] : []),
      ...(s.fillRatePercent !== null ? [{ text: `${labels.fill} ${s.fillRatePercent}%` }] : []),
      ...(s.grade ? [{ text: s.grade, tone: s.grade === 'A' ? ('success' as const) : s.grade === 'D' ? ('danger' as const) : ('neutral' as const) }] : []),
      ...(s.isExpired ? [{ text: labels.expired, tone: 'danger' as const }] : []),
      ...(s.isStaleVersion ? [{ text: labels.stale, tone: 'warning' as const }] : []),
    ],
  }));

  const rows = comparison.rows.map<CompareRow>((row) => {
    const cells: Record<string, CompareCell> = {};
    for (const cell of row.cells) {
      const column = comparison.suppliers.find((s) => s.quotationId === cell.quotationId);
      const warning = !cell.isAvailable
        ? labels.unavailable
        : column?.isExpired
          ? labels.expired
          : column?.isStaleVersion
            ? labels.stale
            : !cell.meetsMinimumOrder
              ? `${labels.belowMoq} ${cell.minimumOrderQuantity}`
              : null;
      const change = cell.changeFromLastPricePercent;
      cells[cell.quotationId] = {
        value: cell.unitPrice === null ? '' : `${cell.unitPrice}`,
        sublabel: cell.lastPrice !== null ? `${labels.lastPrice} ${cell.lastPrice}${change !== null ? ` (${change > 0 ? '+' : ''}${change}%)` : ''}` : null,
        best: cell.isBestPrice,
        tone: !cell.isAvailable || column?.isExpired ? 'danger' : warning ? 'warning' : cell.isBestPrice ? 'success' : 'neutral',
        warning,
        disabled: !cell.isAvailable || column?.isExpired || column?.isStaleVersion,
      };
    }
    return { id: row.rfqLineId, label: `${row.itemCode} — ${row.itemName}`, sublabel: `× ${row.quantity}`, cells };
  });

  return { columns, rows };
}

/**
 * The procurement wizard (HIS-068): one guided flow from lines to a sent purchase order. Lines come
 * from a requisition, an item (Item 360, the shortage tiles) or by hand; suppliers are chosen with
 * their scorecard and catalogue beside them; the RFQ is created and sent; the quotations are
 * compared in a matrix with the best price starred and a recommendation pre-picked; the award
 * splits by supplier and one purchase order per supplier is created from it, its terms pointing
 * back at the quotation and requisition, then submitted -- and approved and sent where the caller
 * may. Every step is resumable: the RFQ id in the URL is the draft.
 */
@Component({
  selector: 'his-inventory-procurement-wizard-page',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [
    DecimalPipe,
    FormsModule,
    RouterLink,
    InventoryPageComponent,
    CompareTableComponent,
    LocalizedNamePipe,
    ButtonModule,
    CheckboxModule,
    InputNumberModule,
    MessageModule,
    SelectModule,
    TagModule,
    TranslatePipe,
  ],
  template: `
    <his-inventory-page [title]="'procurement.title' | translate" [subtitle]="'procurement.subtitle' | translate">
      <div class="wizard">
        <!-- The stepper: done steps are ticked, the current one is marked, the rest wait; the buttons below move. -->
        <ol class="wizard__steps" [attr.aria-label]="'procurement.steps.label' | translate">
          @for (s of steps; track s; let i = $index) {
            <li class="wizard__step" [class.wizard__step--current]="s === step()" [class.wizard__step--done]="i < stepIndex()" [attr.aria-current]="s === step() ? 'step' : null">
              <span class="wizard__step-number">{{ i + 1 }}</span>
              <span class="wizard__step-label">{{ 'procurement.steps.' + s | translate }}</span>
            </li>
          }
        </ol>

        @if (rfq(); as rfq) {
          <p class="wizard__resume">
            <i class="pi pi-bookmark" aria-hidden="true"></i>
            {{ 'procurement.resumed' | translate }} <a [routerLink]="['/rfqs', rfq.id]">{{ rfq.number }}</a> · {{ 'rfqStatus.' + rfq.status | translate }}
          </p>
        }

        @if (error(); as message) {
          <p-message severity="error" [closable]="true" (onClose)="error.set(null)">{{ message }}</p-message>
        }

        @switch (step()) {
          <!-- 1 · Lines -->
          @case ('lines') {
            <section class="wizard__panel" aria-labelledby="wizard-lines">
              <h2 class="inventory-section-title" id="wizard-lines">{{ 'procurement.lines.title' | translate }}</h2>
              <p class="wizard__hint">{{ 'procurement.lines.hint' | translate }}</p>

              <div class="wizard__add">
                <p-select
                  [options]="items()"
                  optionLabel="name"
                  [filter]="true"
                  filterBy="code,name"
                  [placeholder]="'procurement.lines.pickItem' | translate"
                  [ngModel]="pickedItem()"
                  (ngModelChange)="pickedItem.set($event)"
                  appendTo="body"
                  inputId="wizard-item"
                  styleClass="wizard__item-select"
                >
                  <ng-template #selectedItem let-option>{{ option.code }} — {{ option.name | localizedName: option.arabicName }}</ng-template>
                  <ng-template #item let-option>{{ option.code }} — {{ option.name | localizedName: option.arabicName }}</ng-template>
                </p-select>
                <p-inputnumber [ngModel]="pickedQuantity()" (ngModelChange)="pickedQuantity.set($event)" [min]="0.0001" [minFractionDigits]="0" [maxFractionDigits]="4" inputId="wizard-qty" [placeholder]="'procurement.lines.quantity' | translate" />
                <p-button icon="pi pi-plus" [label]="'procurement.lines.add' | translate" [disabled]="!pickedItem() || !pickedQuantity()" (onClick)="addLine()" />
              </div>

              @if (lines().length) {
                <table class="inventory-table wizard__lines">
                  <thead>
                    <tr>
                      <th>{{ 'procurement.lines.item' | translate }}</th>
                      <th class="wizard__num">{{ 'procurement.lines.quantity' | translate }}</th>
                      <th></th>
                    </tr>
                  </thead>
                  <tbody>
                    @for (line of lines(); track line.itemId) {
                      <tr>
                        <td>{{ line.itemCode }} — {{ line.itemName }}</td>
                        <td class="wizard__num">
                          <p-inputnumber [ngModel]="line.quantity" (ngModelChange)="setQuantity(line.itemId, $event)" [min]="0.0001" [maxFractionDigits]="4" [inputId]="'wizard-line-' + line.itemId" />
                        </td>
                        <td><p-button icon="pi pi-times" [text]="true" severity="danger" size="small" [attr.aria-label]="'procurement.lines.remove' | translate" (onClick)="removeLine(line.itemId)" /></td>
                      </tr>
                    }
                  </tbody>
                </table>
              } @else {
                <p class="wizard__hint">{{ 'procurement.lines.empty' | translate }}</p>
              }

              <label class="wizard__field" for="wizard-warehouse">
                {{ 'procurement.lines.warehouse' | translate }}
                <p-select [options]="warehouses()" optionLabel="name" optionValue="id" [ngModel]="warehouseId()" (ngModelChange)="warehouseId.set($event)" appendTo="body" inputId="wizard-warehouse" [placeholder]="'procurement.lines.pickWarehouse' | translate" />
              </label>

              <div class="wizard__actions">
                <p-button [label]="'procurement.next' | translate" icon="pi pi-arrow-right" iconPos="right" [disabled]="!lines().length || !warehouseId()" (onClick)="goTo('suppliers')" />
              </div>
            </section>
          }

          <!-- 2 · Suppliers -->
          @case ('suppliers') {
            <section class="wizard__panel" aria-labelledby="wizard-suppliers">
              <h2 class="inventory-section-title" id="wizard-suppliers">{{ 'procurement.suppliers.title' | translate }}</h2>
              <p class="wizard__hint">{{ 'procurement.suppliers.hint' | translate }}</p>
              @if (loading()) {
                <p class="wizard__hint">{{ 'common.loading' | translate }}</p>
              } @else {
                <ul class="wizard__suppliers">
                  @for (hint of hints(); track hint.supplierId) {
                    <li class="wizard__supplier" [class.wizard__supplier--picked]="selectedSuppliers().has(hint.supplierId)">
                      <p-checkbox [binary]="true" [ngModel]="selectedSuppliers().has(hint.supplierId)" (ngModelChange)="toggleSupplier(hint.supplierId, $event)" [inputId]="'wizard-supplier-' + hint.supplierId" [ariaLabel]="hint.supplierName" />
                      <div class="wizard__supplier-body">
                        <span class="wizard__supplier-name">{{ hint.supplierCode }} — {{ hint.supplierName }}</span>
                        <span class="wizard__supplier-facts">
                          @if (hint.grade) {
                            <p-tag [severity]="gradeSeverity(hint.grade)" [value]="hint.grade" />
                          }
                          @if (hint.onTimeDeliveryPercent !== null) {
                            <span>{{ 'procurement.suppliers.onTime' | translate }} {{ hint.onTimeDeliveryPercent }}%</span>
                          }
                          @if (hint.fillRatePercent !== null) {
                            <span>{{ 'procurement.suppliers.fill' | translate }} {{ hint.fillRatePercent }}%</span>
                          }
                          @if (hint.grade === null && hint.onTimeDeliveryPercent === null) {
                            <span class="wizard__muted">{{ 'procurement.suppliers.unrated' | translate }}</span>
                          }
                          @for (c of hint.catalogue; track c.itemId) {
                            <span class="wizard__catalogue">
                              {{ itemCode(c.itemId) }}:
                              @if (c.leadTimeDays !== null) { {{ c.leadTimeDays }} {{ 'procurement.days' | translate }} }
                              @if (c.lastPrice !== null) { · {{ c.lastPrice | number: '1.2-4' }} {{ c.currency }} }
                              @if (c.minimumOrderQuantity !== null) { · MOQ {{ c.minimumOrderQuantity }} }
                              @if (c.isPreferred) { · <strong>{{ 'procurement.suppliers.preferred' | translate }}</strong> }
                            </span>
                          }
                        </span>
                      </div>
                    </li>
                  }
                </ul>
              }
              <div class="wizard__actions">
                <p-button severity="secondary" [text]="true" icon="pi pi-arrow-left" [label]="'procurement.back' | translate" (onClick)="goTo('lines')" />
                <p-button [label]="'procurement.next' | translate" icon="pi pi-arrow-right" iconPos="right" [disabled]="selectedSuppliers().size === 0" (onClick)="goTo('send')" />
              </div>
            </section>
          }

          <!-- 3 · Send the RFQ -->
          @case ('send') {
            <section class="wizard__panel" aria-labelledby="wizard-send">
              <h2 class="inventory-section-title" id="wizard-send">{{ 'procurement.send.title' | translate }}</h2>
              @if (rfq(); as rfq) {
                <p class="wizard__hint">{{ 'procurement.send.draftReady' | translate: { number: rfq.number } }}</p>
                <div class="wizard__actions">
                  <p-button severity="secondary" [text]="true" icon="pi pi-arrow-left" [label]="'procurement.back' | translate" (onClick)="goTo('suppliers')" />
                  <p-button icon="pi pi-send" [label]="'procurement.send.send' | translate" [loading]="busy()" [disabled]="rfq.status !== 'Draft'" (onClick)="sendRfq()" />
                </div>
              } @else {
                <p class="wizard__hint">{{ 'procurement.send.summary' | translate: { lines: lines().length, suppliers: selectedSuppliers().size } }}</p>
                <div class="wizard__actions">
                  <p-button severity="secondary" [text]="true" icon="pi pi-arrow-left" [label]="'procurement.back' | translate" (onClick)="goTo('suppliers')" />
                  <p-button icon="pi pi-send" [label]="'procurement.send.createAndSend' | translate" [loading]="busy()" (onClick)="createAndSendRfq()" />
                </div>
              }
            </section>
          }

          <!-- 4 · Compare and award -->
          @case ('compare') {
            <section class="wizard__panel" aria-labelledby="wizard-compare">
              <h2 class="inventory-section-title" id="wizard-compare">{{ 'procurement.compare.title' | translate }}</h2>
              @if (comparison(); as comparison) {
                @if (comparison.scorecardUnavailable) {
                  <p-message severity="info" [closable]="false">{{ 'procurement.compare.noScorecard' | translate }}</p-message>
                }
                @if (!comparison.suppliers.length) {
                  <p class="wizard__hint">{{ 'procurement.compare.noQuotes' | translate }}</p>
                  <p-button severity="secondary" [outlined]="true" icon="pi pi-plus" [label]="'procurement.compare.captureQuote' | translate" [routerLink]="['/rfqs', comparison.rfqId]" />
                } @else {
                  <p class="wizard__hint">{{ 'procurement.compare.hint' | translate }}</p>
                  <gl-compare-table
                    [columns]="compareModel().columns"
                    [rows]="compareModel().rows"
                    [selection]="selectionByRow()"
                    [cornerLabel]="'procurement.compare.line' | translate"
                    [ariaLabel]="'procurement.compare.title' | translate"
                    [bestLabel]="'procurement.compare.best' | translate"
                    (selected)="pick($event)"
                  />
                  <p class="wizard__hint">
                    {{ 'procurement.compare.picked' | translate: { picked: pickedCount(), total: comparison.rows.length } }}
                    @if (awardTotal() !== null) {
                      · {{ 'procurement.compare.total' | translate }} {{ awardTotal() | number: '1.2-2' }}
                    }
                  </p>
                }
              } @else if (loading()) {
                <p class="wizard__hint">{{ 'common.loading' | translate }}</p>
              }
              <div class="wizard__actions">
                <p-button severity="secondary" [text]="true" icon="pi pi-refresh" [label]="'common.refresh' | translate" (onClick)="loadComparison()" />
                <p-button icon="pi pi-check" [label]="'procurement.compare.award' | translate" [loading]="busy()" [disabled]="pickedCount() === 0 || !canAward()" (onClick)="award()" />
              </div>
            </section>
          }

          <!-- 5 · Purchase orders -->
          @case ('order') {
            <section class="wizard__panel" aria-labelledby="wizard-order">
              <h2 class="inventory-section-title" id="wizard-order">{{ 'procurement.order.title' | translate }}</h2>
              @if (orders().length) {
                <ul class="wizard__orders">
                  @for (o of orders(); track o.id) {
                    <li class="wizard__order">
                      <a [routerLink]="['/purchase-orders', o.id]">{{ o.number ?? o.id }}</a>
                      <span>{{ o.supplierName }}</span>
                      <p-tag [severity]="o.state === 'sent' ? 'success' : o.state === 'failed' ? 'danger' : 'info'" [value]="'procurement.order.state.' + o.state | translate" />
                      @if (o.detail) {
                        <span class="wizard__muted">{{ o.detail }}</span>
                      }
                    </li>
                  }
                </ul>
              } @else {
                <p class="wizard__hint">{{ 'procurement.order.hint' | translate }}</p>
              }
              <div class="wizard__actions">
                <p-button severity="secondary" [text]="true" icon="pi pi-arrow-left" [label]="'procurement.back' | translate" (onClick)="goTo('compare')" />
                @if (!orders().length) {
                  <p-button icon="pi pi-shopping-cart" [label]="'procurement.order.create' | translate" [loading]="busy()" [disabled]="pickedCount() === 0 || !warehouseId()" (onClick)="createOrders()" />
                } @else {
                  <p-button icon="pi pi-list" [label]="'procurement.order.openList' | translate" routerLink="/purchase-orders" />
                }
              </div>
            </section>
          }
        }
      </div>
    </his-inventory-page>
  `,
  styleUrl: './procurement-wizard.page.scss',
})
export class ProcurementWizardPage {
  private readonly route = inject(ActivatedRoute);
  private readonly router = inject(Router);
  private readonly translate = inject(TranslateService);
  private readonly toast = inject(ToastService);
  private readonly permissions = inject(PermissionService);
  private readonly itemService = inject(ItemService);
  private readonly warehouseService = inject(WarehouseService);
  private readonly requisitionService = inject(RequisitionService);
  private readonly rfqService = inject(RfqService);
  private readonly purchaseOrderService = inject(PurchaseOrderService);
  private readonly procurement = inject(ProcurementService);

  protected readonly steps = WIZARD_STEPS;
  protected readonly step = signal<WizardStep>('lines');
  protected readonly stepIndex = computed(() => WIZARD_STEPS.indexOf(this.step()));
  protected readonly loading = signal(false);
  protected readonly busy = signal(false);
  protected readonly error = signal<string | null>(null);

  // Step 1
  protected readonly items = signal<Item[]>([]);
  protected readonly warehouses = signal<Warehouse[]>([]);
  protected readonly lines = signal<WizardLine[]>([]);
  protected readonly warehouseId = signal<string | null>(null);
  protected readonly requisitionId = signal<string | null>(null);
  protected readonly pickedItem = signal<Item | null>(null);
  protected readonly pickedQuantity = signal<number | null>(null);

  // Step 2
  protected readonly hints = signal<SupplierHint[]>([]);
  protected readonly selectedSuppliers = signal<ReadonlySet<string>>(new Set());

  // Steps 3–5
  protected readonly rfq = signal<Rfq | null>(null);
  protected readonly comparison = signal<QuoteComparison | null>(null);
  /** rfqLineId → quotationId the buyer picked. */
  protected readonly selectionByRow = signal<Record<string, string | undefined>>({});
  protected readonly orders = signal<{ id: string; number: string | null; supplierName: string; state: 'created' | 'submitted' | 'approved' | 'sent' | 'failed'; detail: string | null }[]>([]);

  protected readonly canAward = computed(() => this.permissions.hasPermission('inventory:quotations:award'));
  protected readonly pickedCount = computed(() => Object.values(this.selectionByRow()).filter((v) => !!v).length);
  protected readonly awardTotal = computed(() => {
    const comparison = this.comparison();
    if (!comparison) {
      return null;
    }
    let total = 0;
    for (const row of comparison.rows) {
      const quotationId = this.selectionByRow()[row.rfqLineId];
      const cell = row.cells.find((c) => c.quotationId === quotationId);
      total += cell?.lineTotal ?? 0;
    }
    return total;
  });

  protected readonly compareModel = computed(() => {
    const comparison = this.comparison();
    if (!comparison) {
      return { columns: [], rows: [] };
    }
    const t = (k: string) => this.translate.instant(k);
    return toCompareModel(comparison, {
      leadTime: t('procurement.compare.leadTime'),
      days: t('procurement.days'),
      onTime: t('procurement.suppliers.onTime'),
      fill: t('procurement.suppliers.fill'),
      expired: t('procurement.compare.expired'),
      stale: t('procurement.compare.stale'),
      belowMoq: t('procurement.compare.belowMoq'),
      unavailable: t('procurement.compare.unavailable'),
      lastPrice: t('procurement.compare.lastPrice'),
    });
  });

  constructor() {
    this.warehouseService.list().subscribe({ next: (w) => this.warehouses.set(w), error: () => undefined });
    this.itemService.list(null, null, 200).subscribe({ next: (page) => this.items.set([...page.items]), error: () => undefined });

    const params = this.route.snapshot.queryParamMap;
    const rfqId = params.get('rfqId');
    const requisitionId = params.get('requisitionId');
    const itemId = params.get('itemId');
    this.warehouseId.set(params.get('warehouseId'));

    if (rfqId) {
      this.resume(rfqId);
    } else if (requisitionId) {
      this.fromRequisition(requisitionId);
    } else if (itemId) {
      this.fromItem(itemId, Number(params.get('quantity') ?? 1));
    }
  }

  // ---- Step 1 ---------------------------------------------------------------------------------

  protected addLine(): void {
    const item = this.pickedItem();
    const quantity = this.pickedQuantity();
    if (!item || !quantity) {
      return;
    }
    this.lines.update((rows) =>
      rows.some((r) => r.itemId === item.id)
        ? rows.map((r) => (r.itemId === item.id ? { ...r, quantity: r.quantity + quantity } : r))
        : [...rows, { itemId: item.id, itemCode: item.code, itemName: item.name, quantity, uomId: item.baseUomId, sourceRequisitionLineId: null }],
    );
    this.pickedItem.set(null);
    this.pickedQuantity.set(null);
  }

  protected setQuantity(itemId: string, quantity: number | null): void {
    this.lines.update((rows) => rows.map((r) => (r.itemId === itemId ? { ...r, quantity: quantity ?? r.quantity } : r)));
  }

  protected removeLine(itemId: string): void {
    this.lines.update((rows) => rows.filter((r) => r.itemId !== itemId));
  }

  // ---- Step 2 ---------------------------------------------------------------------------------

  protected toggleSupplier(id: string, on: boolean): void {
    const next = new Set(this.selectedSuppliers());
    if (on) {
      next.add(id);
    } else {
      next.delete(id);
    }
    this.selectedSuppliers.set(next);
  }

  protected itemCode(itemId: string): string {
    return this.lines().find((l) => l.itemId === itemId)?.itemCode ?? '';
  }

  protected gradeSeverity(grade: string): 'success' | 'warn' | 'danger' | 'secondary' {
    switch (grade) {
      case 'A':
        return 'success';
      case 'B':
      case 'C':
        return 'warn';
      case 'D':
        return 'danger';
      default:
        return 'secondary';
    }
  }

  // ---- Navigation -----------------------------------------------------------------------------

  protected goTo(step: WizardStep): void {
    this.error.set(null);
    this.step.set(step);
    if (step === 'suppliers') {
      this.loadHints();
    }
    if (step === 'compare') {
      this.loadComparison();
    }
    void this.router.navigate([], { relativeTo: this.route, queryParams: { step, rfqId: this.rfq()?.id ?? null }, queryParamsHandling: 'merge', replaceUrl: true });
  }

  // ---- Step 3 ---------------------------------------------------------------------------------

  protected createAndSendRfq(): void {
    this.busy.set(true);
    this.error.set(null);
    this.rfqService
      .create(
        {
          sourceRequisitionId: this.requisitionId(),
          responseDueDate: null,
          notes: this.translate.instant('procurement.send.rfqNote'),
          lines: this.lines().map((l) => ({ itemId: l.itemId, quantity: l.quantity, uomId: l.uomId, specNotes: null, sourceRequisitionLineId: l.sourceRequisitionLineId })),
          supplierIds: [...this.selectedSuppliers()],
        },
        crypto.randomUUID(),
      )
      .pipe(switchMap(({ id }) => this.rfqService.send(id).pipe(switchMap(() => this.rfqService.getById(id)))))
      .subscribe({
        next: (rfq) => {
          this.busy.set(false);
          this.rfq.set(rfq);
          this.toast.success(this.translate.instant('procurement.send.sent', { number: rfq.number }));
          this.goTo('compare');
        },
        error: () => {
          this.busy.set(false);
          this.error.set(this.translate.instant('procurement.send.failed'));
        },
      });
  }

  protected sendRfq(): void {
    const rfq = this.rfq();
    if (!rfq) {
      return;
    }
    this.busy.set(true);
    this.rfqService
      .send(rfq.id)
      .pipe(switchMap(() => this.rfqService.getById(rfq.id)))
      .subscribe({
        next: (updated) => {
          this.busy.set(false);
          this.rfq.set(updated);
          this.goTo('compare');
        },
        error: () => {
          this.busy.set(false);
          this.error.set(this.translate.instant('procurement.send.failed'));
        },
      });
  }

  // ---- Step 4 ---------------------------------------------------------------------------------

  protected loadComparison(): void {
    const rfq = this.rfq();
    if (!rfq) {
      return;
    }
    this.loading.set(true);
    this.procurement.quoteComparison(rfq.id).subscribe({
      next: (comparison) => {
        this.comparison.set(comparison);
        // The recommendation is the starting point; an award already made stands.
        const selection: Record<string, string | undefined> = {};
        for (const row of comparison.rows) {
          const awarded = row.cells.find((c) => c.awardState === 'Awarded');
          const recommended = row.cells.find((c) => c.supplierId === row.recommendedSupplierId);
          selection[row.rfqLineId] = awarded?.quotationId ?? recommended?.quotationId;
        }
        this.selectionByRow.set(selection);
        this.loading.set(false);
      },
      error: () => {
        this.loading.set(false);
        this.error.set(this.translate.instant('procurement.compare.loadError'));
      },
    });
  }

  protected pick(selection: CompareSelection): void {
    this.selectionByRow.update((s) => ({ ...s, [selection.rowId]: s[selection.rowId] === selection.columnId ? undefined : selection.columnId }));
  }

  /** One award call per quotation that won at least one line; the losing lines stay pending for the buyer to decline on the RFQ page. */
  protected award(): void {
    const comparison = this.comparison();
    if (!comparison) {
      return;
    }
    const byQuotation = new Map<string, { quotationLineId: string; rationale: string | null }[]>();
    for (const row of comparison.rows) {
      const quotationId = this.selectionByRow()[row.rfqLineId];
      const cell = row.cells.find((c) => c.quotationId === quotationId);
      if (!quotationId || !cell || cell.awardState === 'Awarded') {
        continue;
      }
      byQuotation.set(quotationId, [...(byQuotation.get(quotationId) ?? []), { quotationLineId: cell.quotationLineId, rationale: cell.isBestPrice ? this.translate.instant('procurement.compare.bestPriceRationale') : null }]);
    }
    if (byQuotation.size === 0) {
      this.goTo('order');
      return;
    }
    this.busy.set(true);
    forkJoin([...byQuotation.entries()].map(([quotationId, lines]) => this.rfqService.awardLines(quotationId, lines, null))).subscribe({
      next: () => {
        this.busy.set(false);
        this.toast.success(this.translate.instant('procurement.compare.awarded'));
        this.goTo('order');
      },
      error: (e: { error?: { detail?: string } }) => {
        this.busy.set(false);
        this.error.set(e?.error?.detail ?? this.translate.instant('procurement.compare.awardFailed'));
      },
    });
  }

  // ---- Step 5 ---------------------------------------------------------------------------------

  /** One purchase order per winning supplier, its terms pointing at the quotation and the requisition; then as far along the lifecycle as the caller may take it. */
  protected createOrders(): void {
    const comparison = this.comparison();
    const warehouseId = this.warehouseId();
    if (!comparison || !warehouseId) {
      return;
    }
    const bySupplier = new Map<string, { quotationId: string; supplierName: string; currency: string; lines: { itemId: string; quantity: number; unitCost: number | null }[] }>();
    for (const row of comparison.rows) {
      const quotationId = this.selectionByRow()[row.rfqLineId];
      const cell = row.cells.find((c) => c.quotationId === quotationId);
      const column = comparison.suppliers.find((s) => s.quotationId === quotationId);
      if (!cell || !column) {
        continue;
      }
      const entry = bySupplier.get(column.supplierId) ?? { quotationId: column.quotationId, supplierName: column.supplierName, currency: column.currency, lines: [] };
      entry.lines.push({ itemId: row.itemId, quantity: row.quantity, unitCost: cell.unitPrice });
      bySupplier.set(column.supplierId, entry);
    }
    if (bySupplier.size === 0) {
      return;
    }

    this.busy.set(true);
    const canApprove = this.permissions.hasPermission('inventory:purchase-orders:confirm');
    forkJoin(
      [...bySupplier.entries()].map(([supplierId, order]) =>
        this.purchaseOrderService
          .create({ supplierId, warehouseId, lines: order.lines.map((l) => ({ itemId: l.itemId, orderedQuantity: l.quantity, orderedQuantityInCartons: null, bonusQuantity: null, unitCost: l.unitCost })) }, crypto.randomUUID())
          .pipe(
            switchMap(({ id }) =>
              this.purchaseOrderService
                .setTerms(id, { currency: order.currency, paymentTerms: null, deliveryTerms: null, taxPercent: null, discountPercent: null, sourceRequisitionId: this.requisitionId(), sourceQuotationId: order.quotationId })
                .pipe(switchMap(() => this.purchaseOrderService.submit(id, crypto.randomUUID())), switchMap(() => of({ id, state: 'submitted' as const }))),
            ),
            switchMap((state) =>
              canApprove
                ? this.purchaseOrderService.approve(state.id, crypto.randomUUID()).pipe(
                    switchMap(() => this.purchaseOrderService.send(state.id)),
                    switchMap(() => of({ id: state.id, state: 'sent' as const })),
                  )
                : of(state),
            ),
            switchMap((state) => this.purchaseOrderService.getById(state.id).pipe(switchMap((po) => of({ ...state, number: po.number as string | null })))),
            switchMap((state) => of({ ...state, supplierName: order.supplierName, detail: null as string | null })),
          ),
      ),
    ).subscribe({
      next: (created) => {
        this.busy.set(false);
        this.orders.set(created.map((c) => ({ id: c.id, number: c.number, supplierName: c.supplierName, state: c.state, detail: c.state === 'submitted' ? this.translate.instant('procurement.order.awaitingApproval') : null })));
        this.toast.success(this.translate.instant('procurement.order.created', { count: created.length }));
      },
      error: (e: { error?: { detail?: string } }) => {
        this.busy.set(false);
        this.error.set(e?.error?.detail ?? this.translate.instant('procurement.order.failed'));
      },
    });
  }

  // ---- Entry points ---------------------------------------------------------------------------

  private resume(rfqId: string): void {
    this.loading.set(true);
    this.rfqService.getById(rfqId).subscribe({
      next: (rfq) => {
        this.rfq.set(rfq);
        this.requisitionId.set(rfq.sourceRequisitionId);
        this.lines.set(rfq.lines.map((l) => ({ itemId: l.itemId, itemCode: l.itemCode, itemName: l.itemName, quantity: l.quantity, uomId: l.uomId, sourceRequisitionLineId: l.sourceRequisitionLineId })));
        this.selectedSuppliers.set(new Set(rfq.invitations.map((i) => i.supplierId)));
        this.loading.set(false);
        const requested = this.route.snapshot.queryParamMap.get('step') as WizardStep | null;
        this.goTo(requested && WIZARD_STEPS.includes(requested) && WIZARD_STEPS.indexOf(requested) >= 2 ? requested : stepForRfq(rfq.status));
      },
      error: () => {
        this.loading.set(false);
        this.error.set(this.translate.instant('procurement.resumeFailed'));
      },
    });
  }

  private fromRequisition(requisitionId: string): void {
    this.requisitionId.set(requisitionId);
    this.requisitionService.getById(requisitionId).subscribe({
      next: (requisition) => {
        this.warehouseId.update((w) => w ?? requisition.departmentWarehouseId);
        this.lines.set(requisition.lines.map((l) => ({ itemId: l.itemId, itemCode: l.itemCode, itemName: l.itemName, quantity: l.quantity, uomId: l.requestedUomId, sourceRequisitionLineId: l.id })));
      },
      error: () => this.error.set(this.translate.instant('procurement.resumeFailed')),
    });
  }

  private fromItem(itemId: string, quantity: number): void {
    this.itemService.getById(itemId).subscribe({
      next: (item) => this.lines.set([{ itemId: item.id, itemCode: item.code, itemName: item.name, quantity: quantity > 0 ? quantity : 1, uomId: item.baseUomId, sourceRequisitionLineId: null }]),
      error: () => undefined,
    });
  }

  private loadHints(): void {
    this.loading.set(true);
    this.procurement.supplierHints(this.lines().map((l) => l.itemId)).subscribe({
      next: (hints) => {
        this.hints.set(hints);
        // Preferred suppliers of any line start ticked; the buyer takes it from there.
        if (this.selectedSuppliers().size === 0) {
          this.selectedSuppliers.set(new Set(hints.filter((h) => h.catalogue.some((c) => c.isPreferred)).map((h) => h.supplierId)));
        }
        this.loading.set(false);
      },
      error: () => {
        this.loading.set(false);
        this.error.set(this.translate.instant('procurement.suppliers.loadError'));
      },
    });
  }
}
