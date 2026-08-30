import { ChangeDetectionStrategy, Component, input, output } from '@angular/core';
import { RouterLink } from '@angular/router';
import { TranslatePipe } from '@ngx-translate/core';
import { ButtonModule } from 'primeng/button';
import { MessageModule } from 'primeng/message';

/**
 * The frame every create/edit screen shares: a way out, a title, the fields, and a footer that
 * stays reachable.
 *
 * The problem this fixes is specific. Inventory's eight form pages put Save and Cancel at the very
 * bottom of the document, after a line-items array that grows without limit -- a purchase order
 * with twenty lines pushes its own Save button several screens down, and the only way to submit is
 * to scroll past every line you just entered. Two of the eight also reverse the button order
 * relative to the other six, so the muscle memory a purchasing clerk builds on one screen is wrong
 * on the next.
 *
 * The footer here is sticky and the order is fixed: cancel on the leading edge, primary on the
 * trailing edge, matching where the eye finishes and matching the detail screens. It is one of the
 * few places a shadow is justified -- it genuinely floats above the content scrolling under it.
 *
 * Validation errors surface as a single message above the footer rather than a toast, because a
 * toast disappears while the person is still looking for the field it was talking about.
 */
@Component({
  selector: 'his-inventory-form-page',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [RouterLink, ButtonModule, MessageModule, TranslatePipe],
  template: `
    <header class="inventory-form__head">
      @if (backLink()) {
        <a class="inventory-form__back" [routerLink]="backLink()">
          <i class="pi pi-arrow-left" aria-hidden="true"></i>
          {{ backLabel() || ('common.back' | translate) }}
        </a>
      }

      <h1 class="inventory-form__title">{{ title() }}</h1>
      <p class="inventory-form__subtitle">{{ subtitle() }}<ng-content select="[subtitle]" /></p>
    </header>

    <div class="inventory-form__body">
      <ng-content />
    </div>

    <footer class="inventory-form__footer">
      @if (error()) {
        <p-message severity="error" [closable]="false">{{ error() }}</p-message>
      }

      <div class="inventory-form__footer-actions">
        <p-button
          type="button"
          severity="secondary"
          [text]="true"
          [label]="cancelLabel() || ('common.cancel' | translate)"
          (onClick)="cancelled.emit()"
        />

        <!-- Extra actions (Save as draft, and the like) sit between cancel and the primary so the
             primary keeps the trailing edge on every form in the module. -->
        <ng-content select="[secondary-actions]" />

        <p-button
          type="button"
          [loading]="saving()"
          [disabled]="submitDisabled()"
          [label]="submitLabel() || ('common.save' | translate)"
          (onClick)="submitted.emit()"
        />
      </div>
    </footer>
  `,
  styleUrl: './inventory-form-page.component.scss',
})
export class InventoryFormPageComponent {
  readonly title = input('');

  readonly subtitle = input<string | undefined>(undefined);

  readonly backLink = input<string | undefined>(undefined);

  readonly backLabel = input<string | undefined>(undefined);

  readonly submitLabel = input<string | undefined>(undefined);

  readonly cancelLabel = input<string | undefined>(undefined);

  readonly saving = input(false);

  readonly submitDisabled = input(false);

  /** A save failure, shown in the footer where the person's attention already is. */
  readonly error = input<string | null>(null);

  readonly cancelled = output<void>();

  /**
   * The footer sits outside the `<form>` so it can be sticky without the form becoming a
   * positioning context, and PrimeNG's button does not pass the native `form` attribute through to
   * the element it renders. So the page is asked to save directly rather than through implicit form
   * submission -- pressing Enter inside the form still submits it normally.
   */
  readonly submitted = output<void>();
}
