import { ChangeDetectionStrategy, Component, computed, inject, signal, viewChild } from '@angular/core';
import { ActivatedRoute, Router } from '@angular/router';
import { LocalizedNamePipe, ToastService } from '@greenland/his-shared';
import { TranslatePipe, TranslateService } from '@ngx-translate/core';
import { ButtonModule } from 'primeng/button';
import { BarcodeService } from '../barcodes/barcode.service';
import { PickLine, PickList } from '../distribution/distribution.models';
import { PickingService } from '../distribution/distribution.service';
import { ScanFeedbackService } from './scan-feedback.service';
import { ScanEcho, ScanFrameComponent } from './scan-frame.component';
import { matchScan, ScannableLine } from './scan-matching';

/** A pick line with the units scanned towards it and the batch the scans named. */
interface ScanPickLine extends ScannableLine {
  line: PickLine;
  scanned: number;
  scannedStockLotId: string | null;
  scannedLotNumber: string | null;
  scannedExpiryDate: string | null;
  confirming: boolean;
}

/**
 * Picking on a handheld: the list is walked top to bottom, each scan counts one unit (or pack)
 * towards the line the item is owed on, and a line confirms itself the moment the requested
 * quantity is reached -- no tap needed between shelf and trolley. A short pick is confirmed with
 * the big button. Issue at the end is the same call the desktop page makes.
 */
@Component({
  selector: 'his-inventory-pick-scan-page',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [ScanFrameComponent, ButtonModule, TranslatePipe, LocalizedNamePipe],
  template: `
    <his-inventory-scan-frame
      #frame
      [kind]="'scanner.picking' | translate"
      [number]="pickList()?.number ?? ''"
      [backLink]="['/pick-lists', pickListId]"
      [done]="doneLines()"
      [total]="lines().length"
      [busy]="loading() || issuing()"
      [echo]="echo()"
      [nextExpected]="nextExpected()"
      (scanned)="onScan($event)"
    >
      @if (loadError()) {
        <p class="scan-frame__kind">{{ loadError() }}</p>
      }

      @for (row of lines(); track row.id) {
        <div class="scan-line" [class.scan-line--current]="row.id === nextLine()?.id" [class.scan-line--done]="row.remaining === 0">
          <div class="scan-line__main">
            <span class="scan-line__item">{{ row.line.itemCode }} — {{ row.line.itemName | localizedName: row.line.itemArabicName }}</span>
            <span class="scan-line__meta">
              @if (row.line.status === 'Pending' || row.line.status === 'PartiallyPicked') {
                {{ 'scanner.pickedOfRequested' | translate: { picked: row.scanned, requested: row.line.requestedQuantity } }}
                @if (row.line.suggestedLotNumber) {
                  · {{ 'scanner.suggestedLot' | translate: { lot: row.line.suggestedLotNumber } }}
                }
              } @else {
                {{ 'picking.statusValue.' + row.line.status | translate }}
                @if (row.line.pickedQuantity) { · {{ row.line.pickedQuantity }} }
              }
            </span>
          </div>
          <div class="scan-line__adjust">
            @if (row.remaining > 0) {
              <p-button type="button" icon="pi pi-minus" severity="secondary" [rounded]="true" [outlined]="true"
                [disabled]="row.scanned === 0 || row.confirming" [ariaLabel]="'scanner.minusOne' | translate" (onClick)="adjust(row, -1)" />
              <span class="scan-line__count">{{ row.scanned }}</span>
              <p-button type="button" icon="pi pi-plus" severity="secondary" [rounded]="true" [outlined]="true"
                [disabled]="row.confirming" [ariaLabel]="'scanner.plusOne' | translate" (onClick)="adjust(row, 1)" />
            } @else {
              <i class="pi pi-check-circle" aria-hidden="true"></i>
            }
          </div>
        </div>
      }

      <ng-container actions>
        @if (nextLine(); as current) {
          <p-button type="button" [label]="'scanner.confirmShort' | translate: { count: current.scanned }" icon="pi pi-check" severity="secondary"
            [outlined]="true" [disabled]="current.scanned === 0 || current.confirming" (onClick)="confirm(current)" />
        }
        <p-button type="button" [label]="'scanner.issuePicked' | translate" icon="pi pi-send"
          [disabled]="!canIssue() || issuing()" [loading]="issuing()" (onClick)="issue()" />
      </ng-container>
    </his-inventory-scan-frame>
  `,
  styleUrl: './scan-line.scss',
})
export class PickScanPage {
  private readonly route = inject(ActivatedRoute);
  private readonly router = inject(Router);
  private readonly pickingService = inject(PickingService);
  private readonly barcodeService = inject(BarcodeService);
  private readonly feedback = inject(ScanFeedbackService);
  private readonly toastService = inject(ToastService);
  private readonly translate = inject(TranslateService);

  private readonly frame = viewChild.required<ScanFrameComponent>('frame');

  protected readonly pickListId = this.route.snapshot.paramMap.get('id') ?? '';
  protected readonly pickList = signal<PickList | null>(null);
  protected readonly lines = signal<ScanPickLine[]>([]);
  protected readonly loading = signal(true);
  protected readonly issuing = signal(false);
  protected readonly loadError = signal<string | null>(null);
  protected readonly echo = signal<ScanEcho | null>(null);

  protected readonly doneLines = computed(() => this.lines().filter((l) => l.remaining === 0).length);
  protected readonly nextLine = computed(() => this.lines().find((l) => l.remaining > 0) ?? null);
  protected readonly canIssue = computed(() => {
    const list = this.pickList();
    return !!list && list.status !== 'Completed' && list.status !== 'Cancelled' && this.lines().length > 0 && this.nextLine() === null;
  });
  protected readonly nextExpected = computed(() => {
    const row = this.nextLine();

    if (!row) {
      return null;
    }

    const lot = row.line.suggestedLotNumber ? ` · ${row.line.suggestedLotNumber}` : '';
    return `${row.line.itemCode}${lot} · ${this.translate.instant('scanner.stillOwed', { count: row.remaining })}`;
  });

  constructor() {
    this.load();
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
        const row = this.count(match.line, units, resolution.stockLotId, resolution.lotNumber, resolution.expiryDate);
        this.accept(code, `${resolution.itemName ?? match.line.line.itemCode} +${units}`);

        if (row.remaining === 0) {
          this.confirm(row);
        }
      },
      error: () => this.reject(code, this.translate.instant('scanner.reject.unknown')),
    });
  }

  protected adjust(row: ScanPickLine, delta: number): void {
    const updated = this.count(row, delta, null, null, null);

    if (updated.remaining === 0) {
      this.confirm(updated);
    }

    this.frame().focusScan();
  }

  /** Confirms what was scanned so far -- the requested quantity, or a short pick from the button. */
  protected confirm(row: ScanPickLine): void {
    const list = this.pickList();

    if (!list || row.scanned === 0 || row.confirming) {
      return;
    }

    this.setConfirming(row.id, true);

    // The suggested batch is kept unless the scans named another one, so the server's override
    // detection means what it did on the desktop page.
    const scannedAnotherLot = !!row.scannedLotNumber && row.scannedLotNumber !== row.line.suggestedLotNumber;

    this.pickingService
      .confirmPick(
        list.id,
        row.line.id,
        {
          pickedQuantity: row.scanned,
          pickedStockLotId: scannedAnotherLot ? row.scannedStockLotId : row.line.suggestedStockLotId,
          pickedLotNumber: scannedAnotherLot ? row.scannedLotNumber : row.line.suggestedLotNumber,
          pickedExpiryDate: scannedAnotherLot ? row.scannedExpiryDate : row.line.suggestedExpiryDate,
          pickedLocationId: null,
          overrideReason: scannedAnotherLot ? this.translate.instant('scanner.scannedLotOverride') : null,
        },
        crypto.randomUUID(),
      )
      .subscribe({
        next: () => this.load(),
        error: (error: { error?: { detail?: string } }) => {
          this.setConfirming(row.id, false);
          this.toastService.error(error.error?.detail ?? this.translate.instant('picking.confirmError'));
          this.frame().focusScan();
        },
      });
  }

  protected issue(): void {
    const list = this.pickList();

    if (!list || !this.canIssue()) {
      return;
    }

    this.issuing.set(true);
    this.pickingService.issue(list.id, crypto.randomUUID()).subscribe({
      next: () => {
        this.toastService.success(this.translate.instant('picking.issuedToast'));
        this.router.navigate(['/pick-lists', list.id]);
      },
      error: (error: { error?: { detail?: string } }) => {
        this.issuing.set(false);
        this.toastService.error(error.error?.detail ?? this.translate.instant('picking.issueError'));
        this.frame().focusScan();
      },
    });
  }

  private load(): void {
    this.pickingService.getById(this.pickListId).subscribe({
      next: (list) => {
        this.pickList.set(list);
        this.lines.set(
          list.lines.map((line) => {
            const open = line.status === 'Pending' || line.status === 'PartiallyPicked';

            return {
              id: line.id,
              line,
              itemId: line.itemId,
              lotNumber: line.suggestedLotNumber,
              stockLotId: line.suggestedStockLotId,
              remaining: open ? Math.max(0, line.requestedQuantity - line.pickedQuantity) : 0,
              scanned: 0,
              scannedStockLotId: null,
              scannedLotNumber: null,
              scannedExpiryDate: null,
              confirming: false,
            };
          }),
        );
        this.loading.set(false);
        setTimeout(() => this.frame().focusScan());
      },
      error: () => {
        this.loadError.set(this.translate.instant('scanner.loadFailed'));
        this.loading.set(false);
      },
    });
  }

  private count(row: ScanPickLine, units: number, stockLotId: string | null, lotNumber: string | null, expiryDate: string | null): ScanPickLine {
    let updated = row;

    this.lines.update((lines) =>
      lines.map((l) => {
        if (l.id !== row.id) {
          return l;
        }

        const scanned = Math.max(0, l.scanned + units);

        updated = {
          ...l,
          scanned,
          remaining: Math.max(0, l.remaining - (scanned - l.scanned)),
          scannedStockLotId: stockLotId ?? l.scannedStockLotId,
          scannedLotNumber: lotNumber ?? l.scannedLotNumber,
          scannedExpiryDate: expiryDate ?? l.scannedExpiryDate,
        };

        return updated;
      }),
    );

    return updated;
  }

  private setConfirming(id: string, confirming: boolean): void {
    this.lines.update((lines) => lines.map((l) => (l.id === id ? { ...l, confirming } : l)));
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
