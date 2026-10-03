import { ChangeDetectionStrategy, Component, computed, effect, inject, input, signal, untracked } from '@angular/core';
import { ScanFeedbackService, ScanInputDirective } from '@greenland/his-shared';
import { TranslatePipe } from '@ngx-translate/core';
import { ButtonModule } from 'primeng/button';
import { InputTextModule } from 'primeng/inputtext';
import { MessageModule } from 'primeng/message';
import { LabelMismatch } from '../label-templates/label-templates.models';
import { LabelTemplateService } from '../label-templates/label-templates.service';
import { MedicationInstructionLine } from './pickup.models';
import { PickupService } from './pickup.service';

/**
 * Scan each bag against the dispense before it leaves the counter (spec §26; HIS-081).
 *
 * `GET /pharmacy/labels/scan-check` has existed since HIS-081 and nothing called it: the handheld
 * verifies a label by resolving the code to a line, but the desktop counter -- the last point at
 * which a bag can be stopped before a patient carries it home -- had no check at all.
 *
 * How hard a mismatch stops is the server's decision, not this component's. It answers with
 * `isHardStop`, set when the mismatch is on a controlled, hazardous, IV-admixture or high-alert
 * product, and the reasoning is written down in `CheckLabelScanQuery`: blocking every mismatched
 * paracetamol label teaches people to click through warnings, so a low-risk mismatch is offered as
 * an override and a high-risk one is refused outright.
 *
 * It verifies rather than gates. A hard stop rejects the label that was scanned, which is what the
 * server asked for; it does not block the hand-over, because scanning the right bag next is the
 * normal way out and nothing in the contract says otherwise.
 */
@Component({
  selector: 'his-pharmacy-handover-scan-check',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [ScanInputDirective, InputTextModule, ButtonModule, MessageModule, TranslatePipe],
  template: `
    <section class="handover-scan" aria-labelledby="handover-scan-title">
      <header class="handover-scan__header">
        <h3 class="handover-scan__title" id="handover-scan-title">
          {{ 'pickup.scanCheck.title' | translate }}
        </h3>
        <span class="handover-scan__progress">
          {{ 'pickup.scanCheck.progress' | translate: { verified: verified().size, total: lines().length } }}
        </span>
      </header>

      @if (loadError()) {
        <p-message severity="warn" [closable]="false">{{ 'pickup.scanCheck.loadError' | translate }}</p-message>
      } @else if (lines().length === 0) {
        <p class="handover-scan__muted">{{ 'pickup.scanCheck.noLines' | translate }}</p>
      } @else {
        @if (current(); as line) {
          <label class="handover-scan__field" for="handover-scan-code">
            <span class="handover-scan__prompt">
              {{ 'pickup.scanCheck.prompt' | translate }}
              <strong>{{ line.medicationName }}</strong>
              @if (line.lotNumber) {
                <span class="handover-scan__muted"> · {{ line.lotNumber }}</span>
              }
            </span>
            <input
              #scanField="glScanInput"
              glScanInput
              pInputText
              id="handover-scan-code"
              terminator="both"
              [placeholder]="'pickup.scanCheck.placeholder' | translate"
              [disabled]="checking()"
              (scanned)="onScanned($event)"
            />
          </label>
        } @else {
          <p-message severity="success" [closable]="false">
            {{ 'pickup.scanCheck.allVerified' | translate }}
          </p-message>
        }

        @if (checkError()) {
          <p-message severity="warn" [closable]="false">
            {{ 'pickup.scanCheck.checkFailed' | translate }}
          </p-message>
        }

        @if (mismatch(); as outcome) {
          <p-message [severity]="outcome.isHardStop ? 'error' : 'warn'" [closable]="false">
            <span class="handover-scan__outcome">
              <span>
                {{
                  (outcome.isHardStop ? 'pickup.scanCheck.hardStop' : 'pickup.scanCheck.mismatch') | translate
                }}
              </span>
              @for (warning of outcome.warnings; track warning) {
                <span class="handover-scan__warning">{{ warning }}</span>
              }
              @if (outcome.expectedSerial) {
                <span class="handover-scan__muted">
                  {{ 'pickup.scanCheck.expected' | translate }} {{ outcome.expectedSerial }} ·
                  {{ 'pickup.scanCheck.scanned' | translate }} {{ outcome.scannedCode }}
                </span>
              }
            </span>
          </p-message>

          @if (!outcome.isHardStop) {
            <p-button
              type="button"
              severity="secondary"
              size="small"
              icon="pi pi-exclamation-triangle"
              [label]="'pickup.scanCheck.acceptAnyway' | translate"
              (onClick)="acceptAnyway()"
            />
          }
        }

        <ul class="handover-scan__lines">
          @for (line of lines(); track line.dispenseLineId) {
            <li
              class="handover-scan__line"
              [class.handover-scan__line--verified]="verified().has(line.dispenseLineId)"
              [class.handover-scan__line--current]="line.dispenseLineId === current()?.dispenseLineId"
            >
              <i
                [class]="verified().has(line.dispenseLineId) ? 'pi pi-check-circle' : 'pi pi-circle'"
                aria-hidden="true"
              ></i>
              <span class="handover-scan__line-text">
                <span>{{ line.medicationName }}</span>
                <span class="handover-scan__muted">
                  × {{ line.quantity }}
                  @if (line.lotNumber) {
                    · {{ line.lotNumber }}
                  }
                  @if (line.expiryDate) {
                    · {{ line.expiryDate }}
                  }
                </span>
              </span>
            </li>
          }
        </ul>
      }
    </section>
  `,
  styleUrl: './handover-scan-check.component.scss',
})
export class HandoverScanCheckComponent {
  private readonly pickupService = inject(PickupService);
  private readonly labelService = inject(LabelTemplateService);
  private readonly feedback = inject(ScanFeedbackService);

  readonly dispenseId = input.required<string>();

  protected readonly lines = signal<MedicationInstructionLine[]>([]);
  protected readonly verified = signal<ReadonlySet<string>>(new Set<string>());
  protected readonly mismatch = signal<LabelMismatch | null>(null);
  protected readonly checking = signal(false);
  protected readonly loadError = signal(false);
  protected readonly checkError = signal(false);

  /** The bag to scan next: the first line nobody has verified yet. */
  protected readonly current = computed<MedicationInstructionLine | null>(
    () => this.lines().find((line) => !this.verified().has(line.dispenseLineId)) ?? null,
  );

  /** The line a soft mismatch was offered against, so accepting it marks the right one. */
  private overrideFor: string | null = null;

  constructor() {
    // Keyed on the dispense: the dialog is re-opened per patient, and a verification carried over
    // from the previous one would be a bag nobody looked at.
    effect(() => {
      const dispenseId = this.dispenseId();

      untracked(() => {
        this.lines.set([]);
        this.verified.set(new Set<string>());
        this.mismatch.set(null);
        this.loadError.set(false);
        this.checkError.set(false);
        this.overrideFor = null;

        this.pickupService.instructions(dispenseId).subscribe({
          next: (sheet) => this.lines.set(sheet.lines),
          error: () => this.loadError.set(true),
        });
      });
    });
  }

  protected onScanned(code: string): void {
    const line = this.current();

    if (!line) {
      this.feedback.rejected();
      return;
    }

    this.checking.set(true);
    this.mismatch.set(null);
    this.checkError.set(false);
    this.overrideFor = null;

    this.labelService.checkScan(line.dispenseLineId, code).subscribe({
      next: (outcome) => {
        this.checking.set(false);

        if (outcome.matches) {
          this.markVerified(line.dispenseLineId);
          this.feedback.accepted();
          return;
        }

        this.feedback.rejected();
        this.mismatch.set(outcome);

        // Only a mismatch the server was willing to let through can be overridden.
        if (!outcome.isHardStop) this.overrideFor = line.dispenseLineId;
      },
      // A failed request is not a verdict. Saying "mismatch" here would be inventing an answer
      // the server never gave, and saying "match" would wave a bag through on a network error.
      error: () => {
        this.checking.set(false);
        this.feedback.rejected();
        this.checkError.set(true);
      },
    });
  }

  /**
   * Takes the pharmacist's word for a low-risk mismatch. Never reachable for a hard stop: the
   * button is not rendered, and `overrideFor` is only set when the server allowed it.
   */
  protected acceptAnyway(): void {
    const lineId = this.overrideFor;

    if (!lineId) return;

    this.markVerified(lineId);
    this.mismatch.set(null);
    this.overrideFor = null;
  }

  private markVerified(lineId: string): void {
    this.verified.set(new Set([...this.verified(), lineId]));
    this.mismatch.set(null);
  }
}
