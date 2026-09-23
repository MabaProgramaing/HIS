import { ChangeDetectionStrategy, Component, inject, input, output, viewChild } from '@angular/core';
import { RouterLink } from '@angular/router';
import { AppShellLayoutComponent, ScanInputDirective } from '@greenland/his-shared';
import { TranslatePipe } from '@ngx-translate/core';
import { InputTextModule } from 'primeng/inputtext';
import { PharmacyNavComponent } from '../shared/pharmacy-nav.component';
import { ScanEcho } from './handheld.models';
import { PharmacyScannerModeService } from './scanner-mode.service';

/**
 * The handheld frame the pick, delivery and count pages share (HIS-067): the document in hand,
 * one scan field that keeps focus and takes the device's terminator (HIS-050), the last scan
 * echoed in green or red, and what to reach for next. Everything is sized for a thumb on a
 * 4-inch screen and for a scanner's Enter or Tab; a mouse is never required.
 */
@Component({
  selector: 'his-pharmacy-scan-frame',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [RouterLink, AppShellLayoutComponent, ScanInputDirective, InputTextModule, TranslatePipe, PharmacyNavComponent],
  template: `
    <gl-app-shell-layout>
      <div gl-sidebar-nav class="no-print">
        <his-pharmacy-nav />
      </div>

      <div class="scan-frame">
        <header class="scan-frame__header">
          <a class="scan-frame__back" [routerLink]="backLink()" [attr.aria-label]="'handheld.back' | translate">
            <i class="pi pi-arrow-left" aria-hidden="true"></i>
          </a>
          <div class="scan-frame__heading">
            <span class="scan-frame__kind">{{ kind() }}</span>
            <h1 class="scan-frame__number">{{ number() }}</h1>
          </div>
          @if (total() > 0) {
            <span class="scan-frame__progress" [attr.aria-label]="'handheld.progress' | translate">{{ done() }}/{{ total() }}</span>
          }
        </header>

        <label class="scan-frame__scan">
          <span class="scan-frame__scan-label">{{ prompt() || ('handheld.scanPrompt' | translate) }}</span>
          <input
            #scan="glScanInput"
            glScanInput
            [terminator]="scannerMode.terminator()"
            pInputText
            class="scan-frame__scan-input"
            [placeholder]="'handheld.scanPlaceholder' | translate"
            [disabled]="busy()"
            (scanned)="scanned.emit($event)"
          />
        </label>

        @if (echo(); as last) {
          <div
            class="scan-frame__echo"
            [class.scan-frame__echo--accepted]="last.outcome === 'accepted'"
            [class.scan-frame__echo--rejected]="last.outcome === 'rejected'"
            role="status"
            aria-live="polite"
          >
            <i [class]="last.outcome === 'accepted' ? 'pi pi-check-circle' : 'pi pi-times-circle'" aria-hidden="true"></i>
            <span class="scan-frame__echo-text">
              <span class="scan-frame__echo-code">{{ last.code }}</span>
              <span>{{ last.message }}</span>
            </span>
          </div>
        }

        @if (nextExpected(); as next) {
          <div class="scan-frame__next">
            <span class="scan-frame__next-label">{{ 'handheld.nextExpected' | translate }}</span>
            <span class="scan-frame__next-item">{{ next }}</span>
          </div>
        } @else if (total() > 0 && done() >= total()) {
          <div class="scan-frame__next scan-frame__next--done">
            <i class="pi pi-check" aria-hidden="true"></i>
            <span>{{ 'handheld.allDone' | translate }}</span>
          </div>
        }

        <div class="scan-frame__lines">
          <ng-content />
        </div>

        <div class="scan-frame__actions">
          <ng-content select="[actions]" />
        </div>
      </div>
    </gl-app-shell-layout>
  `,
  styleUrl: './scan-frame.component.scss',
})
export class PharmacyScanFrameComponent {
  readonly kind = input.required<string>();
  readonly number = input<string>('');
  readonly backLink = input<string[]>(['/handheld']);
  readonly prompt = input<string>('');
  readonly done = input<number>(0);
  readonly total = input<number>(0);
  readonly busy = input<boolean>(false);
  readonly echo = input<ScanEcho | null>(null);
  readonly nextExpected = input<string | null>(null);

  readonly scanned = output<string>();

  protected readonly scannerMode = inject(PharmacyScannerModeService);

  private readonly scan = viewChild.required<ScanInputDirective>('scan');

  /** After any tap that moved focus away, the scanner needs the field back. */
  focusScan(): void {
    this.scan().focus();
  }
}
