import { ChangeDetectionStrategy, Component, computed, inject, signal, viewChild } from '@angular/core';
import { ActivatedRoute, Router } from '@angular/router';
import { LocalizedNamePipe, ToastService } from '@greenland/his-shared';
import { TranslatePipe, TranslateService } from '@ngx-translate/core';
import { ButtonModule } from 'primeng/button';
import { BarcodeService } from '../barcodes/barcode.service';
import { CycleCount, CycleCountLine } from '../cycle-counts/cycle-count.models';
import { CycleCountService } from '../cycle-counts/cycle-count.service';
import { ScanFeedbackService } from './scan-feedback.service';
import { ScanEcho, ScanFrameComponent } from './scan-frame.component';
import { matchScan, ScannableLine } from './scan-matching';

/** A count line with the tally the scans built up; null until the first unit is scanned. */
interface CountLine extends ScannableLine {
  line: CycleCountLine;
  counted: number | null;
  dirty: boolean;
}

/**
 * Counting on a handheld: every scan adds a unit (or pack) to the line for that item and batch,
 * so counting a shelf is scanning every thing on it. Nothing goes to the server until Save; the
 * expected quantity is deliberately not shown while counting, the same blind-count rule the
 * desktop sheet follows.
 */
@Component({
  selector: 'his-inventory-count-scan-page',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [ScanFrameComponent, ButtonModule, TranslatePipe, LocalizedNamePipe],
  template: `
    <his-inventory-scan-frame
      #frame
      [kind]="'scanner.counting' | translate"
      [number]="count()?.number ?? ''"
      [backLink]="['/cycle-counts', countId]"
      [done]="countedLines()"
      [total]="lines().length"
      [busy]="loading() || saving()"
      [echo]="echo()"
      [nextExpected]="nextExpected()"
      (scanned)="onScan($event)"
    >
      @if (loadError()) {
        <p class="scan-frame__kind">{{ loadError() }}</p>
      }

      @for (row of lines(); track row.id) {
        <div class="scan-line" [class.scan-line--current]="row.id === nextLine()?.id" [class.scan-line--done]="row.counted !== null">
          <div class="scan-line__main">
            <span class="scan-line__item">{{ row.line.itemCode }} — {{ row.line.itemName | localizedName: row.line.itemArabicName }}</span>
            <span class="scan-line__meta">
              {{ row.line.lotNumber ?? '' }}{{ row.line.serialNumber ? ' · ' + row.line.serialNumber : '' }}
              @if (row.dirty) { · {{ 'scanner.unsaved' | translate }} }
            </span>
          </div>
          <div class="scan-line__adjust">
            <p-button type="button" icon="pi pi-minus" severity="secondary" [rounded]="true" [outlined]="true"
              [disabled]="!row.counted || saving()" [ariaLabel]="'scanner.minusOne' | translate" (onClick)="adjust(row, -1)" />
            <span class="scan-line__count">{{ row.counted ?? '—' }}</span>
            <p-button type="button" icon="pi pi-plus" severity="secondary" [rounded]="true" [outlined]="true"
              [disabled]="saving()" [ariaLabel]="'scanner.plusOne' | translate" (onClick)="adjust(row, 1)" />
          </div>
        </div>
      }

      <ng-container actions>
        <p-button type="button" [label]="'scanner.saveCounts' | translate" icon="pi pi-save"
          [disabled]="!hasUnsaved() || saving()" [loading]="saving()" (onClick)="save()" />
        <p-button type="button" [label]="'cycleCounts.detail.completeCount' | translate" icon="pi pi-check" severity="secondary" [outlined]="true"
          [disabled]="hasUnsaved() || countedLines() === 0 || saving()" (onClick)="complete()" />
      </ng-container>
    </his-inventory-scan-frame>
  `,
  styleUrl: './scan-line.scss',
})
export class CountScanPage {
  private readonly route = inject(ActivatedRoute);
  private readonly router = inject(Router);
  private readonly cycleCountService = inject(CycleCountService);
  private readonly barcodeService = inject(BarcodeService);
  private readonly feedback = inject(ScanFeedbackService);
  private readonly toastService = inject(ToastService);
  private readonly translate = inject(TranslateService);

  private readonly frame = viewChild.required<ScanFrameComponent>('frame');

  protected readonly countId = this.route.snapshot.paramMap.get('id') ?? '';
  protected readonly count = signal<CycleCount | null>(null);
  protected readonly lines = signal<CountLine[]>([]);
  protected readonly loading = signal(true);
  protected readonly saving = signal(false);
  protected readonly loadError = signal<string | null>(null);
  protected readonly echo = signal<ScanEcho | null>(null);

  protected readonly countedLines = computed(() => this.lines().filter((l) => l.counted !== null).length);
  protected readonly hasUnsaved = computed(() => this.lines().some((l) => l.dirty));
  protected readonly nextLine = computed(() => this.lines().find((l) => l.counted === null) ?? null);
  protected readonly nextExpected = computed(() => {
    const row = this.nextLine();

    if (!row) {
      return null;
    }

    const batch = row.line.lotNumber ? ` · ${row.line.lotNumber}` : '';
    return `${row.line.itemCode}${batch}`;
  });

  constructor() {
    this.load();
  }

  protected onScan(code: string): void {
    this.barcodeService.resolve(code).subscribe({
      next: (resolution) => {
        const match = matchScan(resolution, this.lines());

        if (match.kind !== 'matched') {
          // A recalled or expired batch is still on the shelf and still gets counted; only the
          // scans that name no line here are refused.
          if (match.kind === 'blocked') {
            this.tally(match.line, Math.max(1, resolution.unitsPerScan || 1));
            this.accept(code, `${resolution.itemName ?? match.line.line.itemCode} +${resolution.unitsPerScan} · ${this.translate.instant(`scanner.reject.${match.reason}`)}`);
            return;
          }

          this.reject(code, this.translate.instant(`scanner.reject.${match.kind}`));
          return;
        }

        this.tally(match.line, match.units);
        this.accept(code, `${resolution.itemName ?? match.line.line.itemCode} +${match.units}`);
      },
      error: () => this.reject(code, this.translate.instant('scanner.reject.unknown')),
    });
  }

  protected adjust(row: CountLine, delta: number): void {
    this.tally(row, delta);
    this.frame().focusScan();
  }

  protected save(): void {
    const count = this.count();
    const dirty = this.lines().filter((l) => l.dirty && l.counted !== null);

    if (!count || dirty.length === 0 || this.saving()) {
      return;
    }

    this.saving.set(true);
    this.cycleCountService
      .recordLines(
        count.id,
        dirty.map((l) => ({ lineId: l.id, countedQuantity: l.counted as number })),
      )
      .subscribe({
        next: () => {
          this.toastService.success(this.translate.instant('cycleCounts.detail.savedToast'));
          this.lines.update((lines) => lines.map((l) => ({ ...l, dirty: false })));
          this.saving.set(false);
          this.frame().focusScan();
        },
        error: (error: { error?: { detail?: string } }) => {
          this.saving.set(false);
          this.toastService.error(error.error?.detail ?? this.translate.instant('cycleCounts.detail.saveError'));
          this.frame().focusScan();
        },
      });
  }

  protected complete(): void {
    const count = this.count();

    if (!count || this.hasUnsaved() || this.saving()) {
      return;
    }

    this.saving.set(true);
    this.cycleCountService.complete(count.id, crypto.randomUUID()).subscribe({
      next: () => {
        this.toastService.success(this.translate.instant('cycleCounts.detail.completedToast'));
        this.router.navigate(['/cycle-counts', count.id]);
      },
      error: (error: { error?: { detail?: string } }) => {
        this.saving.set(false);
        this.toastService.error(error.error?.detail ?? this.translate.instant('cycleCounts.detail.completeError'));
        this.frame().focusScan();
      },
    });
  }

  private load(): void {
    this.cycleCountService.getById(this.countId).subscribe({
      next: (count) => {
        if (count.status !== 'InProgress') {
          this.loadError.set(this.translate.instant('scanner.countNotInProgress'));
        }

        this.count.set(count);
        this.lines.set(
          count.lines.map((line) => ({
            id: line.id,
            line,
            itemId: line.itemId,
            lotNumber: line.lotNumber,
            stockLotId: line.stockLotId,
            // A count line is never "full": every scan of the item on the shelf adds to it.
            remaining: Number.POSITIVE_INFINITY,
            counted: line.countedQuantity,
            dirty: false,
          })),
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

  private tally(row: CountLine, units: number): void {
    this.lines.update((lines) =>
      lines.map((l) => (l.id === row.id ? { ...l, counted: Math.max(0, (l.counted ?? 0) + units), dirty: true } : l)),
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
