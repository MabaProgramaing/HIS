import { ChangeDetectionStrategy, Component, computed, inject, signal } from '@angular/core';
import { ActivatedRoute, RouterLink } from '@angular/router';
import { ScanFeedbackService } from '@greenland/his-shared';
import { TranslatePipe, TranslateService } from '@ngx-translate/core';
import { ButtonModule } from 'primeng/button';
import { Dispense, DispenseLine } from '../queue/queue.models';
import { QueueService } from '../queue/queue.service';
import { HandheldService } from './handheld.service';
import { ScanEcho } from './handheld.models';
import { PharmacyScanFrameComponent } from './scan-frame.component';

/**
 * Picking a dispense by scan (HIS-067): every line's HIS-053 label, scanned, confirms that line;
 * a label from another dispense, or one whose lot or expiry does not match what was dispensed, is
 * refused with a beep. A row can be tapped instead when a label will not read. Arriving from the
 * hub with `?line=` confirms the line that was scanned there.
 */
@Component({
  selector: 'his-pharmacy-dispense-pick-page',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [RouterLink, TranslatePipe, ButtonModule, PharmacyScanFrameComponent],
  styleUrl: './scan-line.scss',
  template: `
    <his-pharmacy-scan-frame
      [kind]="'handheld.pick.title' | translate"
      [number]="dispense()?.number ?? ''"
      [prompt]="'handheld.pick.prompt' | translate"
      [done]="confirmed().size"
      [total]="lines().length"
      [busy]="busy()"
      [echo]="echo()"
      [nextExpected]="nextExpected()"
      (scanned)="onScan($event)"
    >
      @if (dispense(); as dispense) {
        <p class="scan-line__meta">{{ dispense.patientName }} @if (dispense.patientMrn) { · {{ dispense.patientMrn }} }</p>
      }
      @for (line of lines(); track line.id) {
        <button
          type="button"
          class="scan-line scan-line--button"
          [class.scan-line--done]="confirmed().has(line.id)"
          [class.scan-line--current]="line.id === nextLine()?.id"
          [attr.aria-pressed]="confirmed().has(line.id)"
          (click)="toggle(line.id)"
        >
          <span class="scan-line__main">
            <span class="scan-line__item">{{ line.medicationName }} · {{ line.productBrandName }}</span>
            <span class="scan-line__meta">× {{ line.quantity }} @if (line.lotNumber) { · {{ line.lotNumber }} } @if (line.expiryDate) { · {{ line.expiryDate }} }</span>
          </span>
          <span class="scan-line__state" aria-hidden="true">
            <i [class]="confirmed().has(line.id) ? 'pi pi-check' : 'pi pi-circle'"></i>
          </span>
        </button>
      } @empty {
        @if (!loading()) {
          <p class="scan-line__meta">{{ 'handheld.pick.noLines' | translate }}</p>
        }
      }

      <ng-container actions>
        @if (dispense(); as dispense) {
          <p-button [label]="'handheld.pick.labels' | translate" icon="pi pi-print" severity="secondary" [routerLink]="['/dispenses', dispense.id, 'labels']" />
        }
        <p-button [label]="'handheld.done' | translate" icon="pi pi-check" [disabled]="!allConfirmed()" routerLink="/handheld" />
      </ng-container>
    </his-pharmacy-scan-frame>
  `,
})
export class DispensePickPage {
  private readonly route = inject(ActivatedRoute);
  private readonly queue = inject(QueueService);
  private readonly handheld = inject(HandheldService);
  private readonly feedback = inject(ScanFeedbackService);
  private readonly translate = inject(TranslateService);

  protected readonly loading = signal(true);
  protected readonly busy = signal(false);
  protected readonly dispense = signal<Dispense | null>(null);
  protected readonly confirmed = signal<ReadonlySet<string>>(new Set());
  protected readonly echo = signal<ScanEcho | null>(null);

  protected readonly lines = computed<DispenseLine[]>(() => this.dispense()?.lines ?? []);
  protected readonly nextLine = computed(() => this.lines().find((l) => !this.confirmed().has(l.id)) ?? null);
  protected readonly nextExpected = computed(() => {
    const next = this.nextLine();
    return next ? `${next.medicationName} · ${next.productBrandName}` : null;
  });
  protected readonly allConfirmed = computed(() => this.lines().length > 0 && this.confirmed().size >= this.lines().length);

  constructor() {
    const id = this.route.snapshot.paramMap.get('dispenseId') ?? '';
    const preConfirmed = this.route.snapshot.queryParamMap.get('line');
    this.queue.dispense(id).subscribe({
      next: (dispense) => {
        this.dispense.set(dispense);
        this.loading.set(false);
        if (preConfirmed && dispense.lines.some((l) => l.id === preConfirmed)) {
          this.confirm(preConfirmed);
        }
      },
      error: () => this.loading.set(false),
    });
  }

  protected onScan(code: string): void {
    this.busy.set(true);
    this.handheld.resolve(code).subscribe({
      next: (resolution) => {
        this.busy.set(false);
        const line = resolution.kind === 'dispense-line' ? resolution.dispenseLine : null;
        if (!line || line.dispenseId !== this.dispense()?.id) {
          this.reject(code, this.translate.instant('handheld.pick.otherDispense', { number: line?.dispenseNumber ?? '' }));
          return;
        }
        if (line.warnings.length > 0) {
          this.reject(code, line.warnings[0]);
          return;
        }
        this.confirm(line.dispenseLineId);
        this.feedback.accepted();
        this.echo.set({ code, outcome: 'accepted', message: `${line.medicationGenericName} · ${line.brandName}` });
      },
      error: () => {
        this.busy.set(false);
        this.reject(code, this.translate.instant('handheld.unknownCode'));
      },
    });
  }

  protected toggle(lineId: string): void {
    const next = new Set(this.confirmed());
    if (next.has(lineId)) next.delete(lineId);
    else next.add(lineId);
    this.confirmed.set(next);
  }

  private confirm(lineId: string): void {
    this.confirmed.set(new Set([...this.confirmed(), lineId]));
  }

  private reject(code: string, message: string): void {
    this.feedback.rejected();
    this.echo.set({ code, outcome: 'rejected', message });
  }
}
