import { ChangeDetectionStrategy, Component, computed, inject, signal } from '@angular/core';
import { FormsModule } from '@angular/forms';
import { ActivatedRoute, RouterLink } from '@angular/router';
import { ScanFeedbackService, ToastService } from '@greenland/his-shared';
import { TranslatePipe, TranslateService } from '@ngx-translate/core';
import { AutoCompleteCompleteEvent, AutoCompleteModule } from 'primeng/autocomplete';
import { ButtonModule } from 'primeng/button';
import { forkJoin } from 'rxjs';
import { PharmacyStaffMember } from '../queue/queue.models';
import { QueueService } from '../queue/queue.service';
import { HandheldService } from './handheld.service';
import { ManifestScan, ScanEcho } from './handheld.models';
import { PharmacyScanFrameComponent } from './scan-frame.component';

/**
 * Ward delivery by scan (HIS-067): the manifest's key opens the batch; each dispense label scanned
 * on the ward ticks its line; the nurse taking the batch is named; confirming marks every ticked,
 * undelivered dispense delivered to that nurse. A dispense already delivered is acknowledged, not
 * refused -- the label was scanned to check, not to deliver twice.
 */
@Component({
  selector: 'his-pharmacy-ward-delivery-page',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [FormsModule, RouterLink, TranslatePipe, ButtonModule, AutoCompleteModule, PharmacyScanFrameComponent],
  styleUrls: ['./scan-line.scss', './ward-delivery.page.scss'],
  template: `
    <his-pharmacy-scan-frame
      [kind]="'handheld.delivery.title' | translate"
      [number]="manifest()?.manifestKey ?? ''"
      [prompt]="(manifest() ? 'handheld.delivery.promptLine' : 'handheld.delivery.promptManifest') | translate"
      [done]="doneCount()"
      [total]="manifest()?.lines?.length ?? 0"
      [busy]="busy()"
      [echo]="echo()"
      [nextExpected]="nextExpected()"
      (scanned)="onScan($event)"
    >
      @if (manifest(); as manifest) {
        <p class="scan-line__meta">
          {{ manifest.wardName || manifest.pharmacyLocationName }} · {{ 'handheld.delivery.delivered' | translate: { count: manifest.deliveredCount, total: manifest.lines.length } }}
        </p>
        @for (line of manifest.lines; track line.dispenseId) {
          <button
            type="button"
            class="scan-line scan-line--button"
            [class.scan-line--done]="line.delivered || ticked().has(line.dispenseId)"
            [attr.aria-pressed]="line.delivered || ticked().has(line.dispenseId)"
            [disabled]="line.delivered"
            (click)="toggle(line.dispenseId)"
          >
            <span class="scan-line__main">
              <span class="scan-line__item">{{ line.patientName }} @if (line.bedCode) { · {{ line.bedCode }} }</span>
              <span class="scan-line__meta">{{ line.dispenseNumber }} · {{ line.medicationDisplay }} × {{ line.quantity }}</span>
            </span>
            <span class="scan-line__state" aria-hidden="true">
              <i [class]="line.delivered ? 'pi pi-check-circle' : ticked().has(line.dispenseId) ? 'pi pi-check' : 'pi pi-circle'"></i>
            </span>
          </button>
        }

        <label class="delivery__receiver" for="delivery-receiver">
          {{ 'handheld.delivery.receivedBy' | translate }}
          <p-autocomplete
            inputId="delivery-receiver"
            [ngModel]="receiver()"
            (ngModelChange)="onReceiverChange($event)"
            [suggestions]="staff()"
            (completeMethod)="searchStaff($event)"
            [forceSelection]="true"
            [delay]="250"
            [showClear]="true"
            fluid
            optionLabel="name"
          />
        </label>
      } @else {
        <p class="scan-line__meta">{{ 'handheld.delivery.empty' | translate }}</p>
      }

      <ng-container actions>
        @if (manifest()) {
          <p-button
            [label]="'handheld.delivery.confirm' | translate: { count: pending().length }"
            icon="pi pi-check"
            [disabled]="pending().length === 0 || !receiver() || busy()"
            (onClick)="confirmDelivery()"
          />
        }
        <p-button [label]="'handheld.done' | translate" severity="secondary" routerLink="/handheld" />
      </ng-container>
    </his-pharmacy-scan-frame>
  `,
})
export class WardDeliveryPage {
  private readonly route = inject(ActivatedRoute);
  private readonly queue = inject(QueueService);
  private readonly handheld = inject(HandheldService);
  private readonly feedback = inject(ScanFeedbackService);
  private readonly toast = inject(ToastService);
  private readonly translate = inject(TranslateService);

  protected readonly busy = signal(false);
  protected readonly manifest = signal<ManifestScan | null>(null);
  protected readonly ticked = signal<ReadonlySet<string>>(new Set());
  protected readonly receiver = signal<PharmacyStaffMember | null>(null);
  protected readonly staff = signal<PharmacyStaffMember[]>([]);
  protected readonly echo = signal<ScanEcho | null>(null);

  /** Ticked here and not yet delivered: what "confirm" will send. */
  protected readonly pending = computed(() =>
    (this.manifest()?.lines ?? []).filter((l) => !l.delivered && this.ticked().has(l.dispenseId)),
  );
  protected readonly doneCount = computed(() =>
    (this.manifest()?.lines ?? []).filter((l) => l.delivered || this.ticked().has(l.dispenseId)).length,
  );
  protected readonly nextExpected = computed(() => {
    const next = (this.manifest()?.lines ?? []).find((l) => !l.delivered && !this.ticked().has(l.dispenseId));
    return next ? `${next.patientName} · ${next.dispenseNumber}` : null;
  });

  constructor() {
    const key = this.route.snapshot.queryParamMap.get('manifest');
    if (key) this.onScan(key);
  }

  protected onScan(code: string): void {
    this.busy.set(true);
    this.handheld.resolve(code).subscribe({
      next: (resolution) => {
        this.busy.set(false);
        if (resolution.kind === 'manifest' && resolution.manifest) {
          this.manifest.set(resolution.manifest);
          this.ticked.set(new Set());
          this.feedback.accepted();
          this.echo.set({ code, outcome: 'accepted', message: this.translate.instant('handheld.delivery.opened', { count: resolution.manifest.lines.length }) });
          return;
        }
        const line = resolution.kind === 'dispense-line' ? resolution.dispenseLine : null;
        const inManifest = line && this.manifest()?.lines.find((l) => l.dispenseId === line.dispenseId);
        if (!line || !inManifest) {
          this.reject(code, this.translate.instant(this.manifest() ? 'handheld.delivery.notInManifest' : 'handheld.delivery.manifestFirst'));
          return;
        }
        this.feedback.accepted();
        if (!inManifest.delivered) this.ticked.set(new Set([...this.ticked(), line.dispenseId]));
        this.echo.set({
          code,
          outcome: 'accepted',
          message: inManifest.delivered ? this.translate.instant('handheld.delivery.alreadyDelivered') : `${inManifest.patientName} · ${line.dispenseNumber}`,
        });
      },
      error: () => {
        this.busy.set(false);
        this.reject(code, this.translate.instant('handheld.unknownCode'));
      },
    });
  }

  protected toggle(dispenseId: string): void {
    const next = new Set(this.ticked());
    if (next.has(dispenseId)) next.delete(dispenseId);
    else next.add(dispenseId);
    this.ticked.set(next);
  }

  protected searchStaff(event: AutoCompleteCompleteEvent): void {
    this.queue.searchStaff(event.query).subscribe({
      next: (rows) => this.staff.set(rows),
      error: () => this.staff.set([]),
    });
  }

  protected onReceiverChange(value: PharmacyStaffMember | string | null): void {
    this.receiver.set(typeof value === 'string' ? null : value);
  }

  protected confirmDelivery(): void {
    const manifest = this.manifest();
    const receiver = this.receiver();
    const pending = this.pending();
    if (!manifest || !receiver || pending.length === 0) return;

    this.busy.set(true);
    const note = this.translate.instant('handheld.delivery.note', { key: manifest.manifestKey });
    forkJoin(pending.map((line) => this.queue.markDelivered(line.dispenseId, receiver.id, note))).subscribe({
      next: () => {
        this.busy.set(false);
        const deliveredIds = new Set(pending.map((l) => l.dispenseId));
        const lines = manifest.lines.map((l) => (deliveredIds.has(l.dispenseId) ? { ...l, delivered: true } : l));
        this.manifest.set({ ...manifest, lines, deliveredCount: lines.filter((l) => l.delivered).length });
        this.toast.success(this.translate.instant('handheld.delivery.confirmed', { count: pending.length }));
      },
      error: () => {
        this.busy.set(false);
        this.toast.error(this.translate.instant('handheld.delivery.failed'));
        // Re-read the manifest so what did land is shown as delivered.
        this.onScan(manifest.manifestKey);
      },
    });
  }

  private reject(code: string, message: string): void {
    this.feedback.rejected();
    this.echo.set({ code, outcome: 'rejected', message });
  }
}
