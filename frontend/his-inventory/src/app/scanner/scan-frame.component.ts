import { ChangeDetectionStrategy, Component, inject, input, output, viewChild } from '@angular/core';
import { RouterLink } from '@angular/router';
import { ScanInputDirective } from '@greenland/his-shared';
import { TranslatePipe } from '@ngx-translate/core';
import { ButtonModule } from 'primeng/button';
import { InputTextModule } from 'primeng/inputtext';
import { InventoryPageComponent } from '../shared/inventory-page.component';
import { ScannerModeService } from './scanner-mode.service';

/** What the last scan did, said the way a glance at the screen needs it: a colour and one line. */
export interface ScanEcho {
  code: string;
  outcome: 'accepted' | 'rejected';
  message: string;
}

/**
 * The handheld frame the receiving, picking and counting pages share: the document's number, one
 * scan field that keeps focus, the last scan echoed in green or red, and the line the operator is
 * expected to reach for next. Everything is sized for a thumb on a 4-inch screen and for a
 * scanner's Enter key; a mouse is never required.
 */
@Component({
  selector: 'his-inventory-scan-frame',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [RouterLink, ScanInputDirective, ButtonModule, InputTextModule, TranslatePipe, InventoryPageComponent],
  template: `
    <his-inventory-page bare>
      <div class="scan-frame">
        <header class="scan-frame__header">
          <a class="scan-frame__back" [routerLink]="backLink()" [queryParams]="{ desktop: 1 }" [attr.aria-label]="'scanner.backToDesktop' | translate">
            <i class="pi pi-arrow-left" aria-hidden="true"></i>
          </a>
          <div class="scan-frame__heading">
            <span class="scan-frame__kind">{{ kind() }}</span>
            <h1 class="scan-frame__number">{{ number() }}</h1>
          </div>
          <span class="scan-frame__progress" [attr.aria-label]="'scanner.progress' | translate">{{ done() }}/{{ total() }}</span>
        </header>

        <label class="scan-frame__scan">
          <span class="scan-frame__scan-label">{{ 'scanner.scanPrompt' | translate }}</span>
          <input
            #scan="glScanInput"
            glScanInput
            [terminator]="scannerMode.terminator()"
            pInputText
            class="scan-frame__scan-input"
            [placeholder]="'scanner.scanPlaceholder' | translate"
            [disabled]="busy()"
            (scanned)="scanned.emit($event)"
          />
        </label>

        @if (echo(); as last) {
          <div class="scan-frame__echo" [class.scan-frame__echo--accepted]="last.outcome === 'accepted'"
            [class.scan-frame__echo--rejected]="last.outcome === 'rejected'" role="status" aria-live="polite">
            <i [class]="last.outcome === 'accepted' ? 'pi pi-check-circle' : 'pi pi-times-circle'" aria-hidden="true"></i>
            <span class="scan-frame__echo-text">
              <span class="scan-frame__echo-code">{{ last.code }}</span>
              <span>{{ last.message }}</span>
            </span>
          </div>
        }

        @if (nextExpected(); as next) {
          <div class="scan-frame__next">
            <span class="scan-frame__next-label">{{ 'scanner.nextExpected' | translate }}</span>
            <span class="scan-frame__next-item">{{ next }}</span>
          </div>
        } @else if (total() > 0 && done() >= total()) {
          <div class="scan-frame__next scan-frame__next--done">
            <i class="pi pi-check" aria-hidden="true"></i>
            <span>{{ 'scanner.allDone' | translate }}</span>
          </div>
        }

        <div class="scan-frame__lines">
          <ng-content />
        </div>

        <div class="scan-frame__actions">
          <ng-content select="[actions]" />
        </div>
      </div>
    </his-inventory-page>
  `,
  styleUrl: './scan-frame.component.scss',
})
export class ScanFrameComponent {
  readonly kind = input.required<string>();
  readonly number = input<string>('');
  readonly backLink = input.required<string[]>();
  readonly done = input<number>(0);
  readonly total = input<number>(0);
  readonly busy = input<boolean>(false);
  readonly echo = input<ScanEcho | null>(null);
  readonly nextExpected = input<string | null>(null);

  readonly scanned = output<string>();

  private readonly scan = viewChild.required<ScanInputDirective>('scan');
  /** The wedge terminator this device was set to in the sidebar (HIS-050). */
  protected readonly scannerMode = inject(ScannerModeService);

  /** After any tap that moved focus away, the scanner needs the field back. */
  focusScan(): void {
    this.scan().focus();
  }
}
