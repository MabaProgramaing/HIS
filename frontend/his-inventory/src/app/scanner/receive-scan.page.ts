import { ChangeDetectionStrategy, Component, computed, inject, signal, viewChild } from '@angular/core';
import { ActivatedRoute, Router } from '@angular/router';
import { ToastService } from '@greenland/his-shared';
import { TranslatePipe, TranslateService } from '@ngx-translate/core';
import { ButtonModule } from 'primeng/button';
import { BarcodeService } from '../barcodes/barcode.service';
import { GoodsReceiptService } from '../purchase-orders/goods-receipt.service';
import { CreateGoodsReceiptLineInput } from '../purchase-orders/goods-receipt.models';
import { PurchaseOrder } from '../purchase-orders/purchase-order.models';
import { PurchaseOrderService } from '../purchase-orders/purchase-order.service';
import { ScanFeedbackService } from './scan-feedback.service';
import { ScanEcho, ScanFrameComponent } from './scan-frame.component';
import { matchScan, ScannableLine } from './scan-matching';

/** One purchase-order line with what has been scanned against it so far, batch by batch. */
interface ReceiveLine extends ScannableLine {
  purchaseOrderLineId: string;
  itemCode: string;
  ordered: number;
  scanned: number;
  batches: { lotNumber: string | null; expiryDate: string | null; quantity: number }[];
}

/**
 * Receiving on a handheld: scan each unit (or case) as it comes off the pallet and the purchase
 * order fills itself in, batch and expiry taken from the GS1 code where the label carries them.
 * One tap at the end posts the goods receipt exactly as the desktop tab would have.
 */
@Component({
  selector: 'his-inventory-receive-scan-page',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [ScanFrameComponent, ButtonModule, TranslatePipe],
  template: `
    <his-inventory-scan-frame
      #frame
      [kind]="'scanner.receiving' | translate"
      [number]="order()?.number ?? ''"
      [backLink]="['/purchase-orders', orderId]"
      [done]="scannedUnits()"
      [total]="remainingUnits() + scannedUnits()"
      [busy]="loading() || posting()"
      [echo]="echo()"
      [nextExpected]="nextExpected()"
      (scanned)="onScan($event)"
    >
      @if (loadError()) {
        <p class="scan-frame__kind">{{ loadError() }}</p>
      }

      @for (line of lines(); track line.id) {
        <div class="scan-line" [class.scan-line--current]="line.id === nextLine()?.id" [class.scan-line--done]="line.remaining === 0">
          <div class="scan-line__main">
            <span class="scan-line__item">{{ line.itemCode }}</span>
            <span class="scan-line__meta">
              {{ 'scanner.receivedOfOrdered' | translate: { scanned: line.scanned, ordered: line.ordered } }}
              @for (batch of line.batches; track $index) {
                · {{ batch.lotNumber ?? '—' }} × {{ batch.quantity }}
              }
            </span>
          </div>
          <div class="scan-line__adjust">
            <p-button type="button" icon="pi pi-minus" severity="secondary" [rounded]="true" [outlined]="true"
              [disabled]="line.scanned === 0 || posting()" [ariaLabel]="'scanner.minusOne' | translate" (onClick)="adjust(line, -1)" />
            <span class="scan-line__count">{{ line.scanned }}</span>
            <p-button type="button" icon="pi pi-plus" severity="secondary" [rounded]="true" [outlined]="true"
              [disabled]="line.remaining === 0 || posting()" [ariaLabel]="'scanner.plusOne' | translate" (onClick)="adjust(line, 1)" />
          </div>
        </div>
      }

      <ng-container actions>
        <p-button type="button" [label]="'scanner.postReceipt' | translate" icon="pi pi-check"
          [disabled]="scannedUnits() === 0 || posting()" [loading]="posting()" (onClick)="post()" />
      </ng-container>
    </his-inventory-scan-frame>
  `,
  styleUrl: './scan-line.scss',
})
export class ReceiveScanPage {
  private readonly route = inject(ActivatedRoute);
  private readonly router = inject(Router);
  private readonly purchaseOrderService = inject(PurchaseOrderService);
  private readonly goodsReceiptService = inject(GoodsReceiptService);
  private readonly barcodeService = inject(BarcodeService);
  private readonly feedback = inject(ScanFeedbackService);
  private readonly toastService = inject(ToastService);
  private readonly translate = inject(TranslateService);

  private readonly frame = viewChild.required<ScanFrameComponent>('frame');

  protected readonly orderId = this.route.snapshot.paramMap.get('id') ?? '';
  protected readonly order = signal<PurchaseOrder | null>(null);
  protected readonly lines = signal<ReceiveLine[]>([]);
  protected readonly loading = signal(true);
  protected readonly posting = signal(false);
  protected readonly loadError = signal<string | null>(null);
  protected readonly echo = signal<ScanEcho | null>(null);

  protected readonly scannedUnits = computed(() => this.lines().reduce((sum, l) => sum + l.scanned, 0));
  protected readonly remainingUnits = computed(() => this.lines().reduce((sum, l) => sum + l.remaining, 0));
  protected readonly nextLine = computed(() => this.lines().find((l) => l.remaining > 0) ?? null);
  protected readonly nextExpected = computed(() => {
    const line = this.nextLine();
    return line ? `${line.itemCode} · ${this.translate.instant('scanner.stillOwed', { count: line.remaining })}` : null;
  });

  constructor() {
    this.purchaseOrderService.getById(this.orderId).subscribe({
      next: (order) => {
        if (order.status !== 'Approved' && order.status !== 'PartiallyReceived') {
          this.loadError.set(this.translate.instant('scanner.orderNotReceivable'));
        }

        this.order.set(order);
        this.lines.set(
          order.lines.map((line) => ({
            id: line.id,
            purchaseOrderLineId: line.id,
            itemId: line.itemId,
            itemCode: line.itemCode,
            ordered: line.orderedQuantity + (line.bonusQuantity ?? 0),
            remaining: Math.max(0, line.orderedQuantity + (line.bonusQuantity ?? 0) - line.receivedQuantity),
            scanned: 0,
            batches: [],
          })),
        );
        this.loading.set(false);
      },
      error: () => {
        this.loadError.set(this.translate.instant('scanner.loadFailed'));
        this.loading.set(false);
      },
    });
  }

  protected onScan(code: string): void {
    this.barcodeService.resolve(code).subscribe({
      next: (resolution) => {
        const match = matchScan(resolution, this.lines());

        if (match.kind !== 'matched') {
          this.reject(code, this.translate.instant(`scanner.reject.${match.kind === 'blocked' ? match.reason : match.kind}`));
          return;
        }

        const units = Math.min(match.units, match.line.remaining);
        this.apply(match.line, units, resolution.lotNumber, resolution.expiryDate);
        this.accept(code, `${resolution.itemName ?? match.line.itemCode} +${units}`);
      },
      error: () => this.reject(code, this.translate.instant('scanner.reject.unknown')),
    });
  }

  protected adjust(line: ReceiveLine, delta: number): void {
    if (delta > 0) {
      this.apply(line, Math.min(delta, line.remaining), null, null);
    } else if (line.scanned > 0) {
      this.apply(line, -1, null, null);
    }

    this.frame().focusScan();
  }

  protected post(): void {
    const order = this.order();

    if (!order || this.posting()) {
      return;
    }

    const lines: CreateGoodsReceiptLineInput[] = this.lines().flatMap((line) =>
      line.batches.map((batch) => ({
        purchaseOrderLineId: line.purchaseOrderLineId,
        quantity: batch.quantity,
        quantityInCartons: null,
        bonusQuantity: null,
        lotNumber: batch.lotNumber,
        expiryDate: batch.expiryDate,
        manufacturingDate: null,
        manufacturerId: null,
        countryOfOrigin: null,
        locationId: null,
        unitCost: null,
      })),
    );

    this.posting.set(true);
    this.goodsReceiptService
      .create(
        {
          purchaseOrderId: order.id,
          referenceNumber: null,
          lines,
          deliveryNoteNumber: null,
          invoiceReference: null,
          receivingLocationId: null,
          packageCondition: 'Intact',
          packageConditionNote: null,
          recordedTemperatureCelsius: null,
          coldChainIntact: null,
          notes: this.translate.instant('scanner.receiptNote'),
          discrepancies: [],
        },
        crypto.randomUUID(),
      )
      .subscribe({
        next: ({ id }) => {
          this.toastService.success(this.translate.instant('scanner.receiptPosted'));
          this.router.navigate(['/goods-receipts', id]);
        },
        error: (error: { error?: { detail?: string } }) => {
          this.posting.set(false);
          this.toastService.error(error.error?.detail ?? this.translate.instant('scanner.postFailed'));
          this.frame().focusScan();
        },
      });
  }

  /** Adds (or removes) units on a line, keeping one batch row per lot/expiry pair. */
  private apply(line: ReceiveLine, units: number, lotNumber: string | null, expiryDate: string | null): void {
    this.lines.update((lines) =>
      lines.map((l) => {
        if (l.id !== line.id) {
          return l;
        }

        const batches = l.batches.map((b) => ({ ...b }));

        if (units > 0) {
          const batch = batches.find((b) => b.lotNumber === lotNumber && b.expiryDate === expiryDate);

          if (batch) {
            batch.quantity += units;
          } else {
            batches.push({ lotNumber, expiryDate, quantity: units });
          }
        } else {
          // Take back from the most recent batch: the last scan is the one most likely to be undone.
          const last = batches[batches.length - 1];
          last.quantity += units;

          if (last.quantity <= 0) {
            batches.pop();
          }
        }

        return { ...l, batches, scanned: l.scanned + units, remaining: l.remaining - units };
      }),
    );
  }

  private accept(code: string, message: string): void {
    this.echo.set({ code, outcome: 'accepted', message });
    this.feedback.accepted();
  }

  private reject(code: string, message: string): void {
    this.echo.set({ code, outcome: 'rejected', message });
    this.feedback.rejected();
  }
}
