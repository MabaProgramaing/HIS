import { ChangeDetectionStrategy, Component, input, output } from '@angular/core';
import { RouterLink } from '@angular/router';
import { TranslatePipe } from '@ngx-translate/core';
import { ButtonModule } from 'primeng/button';

/**
 * The head of a record screen: back link, title, status, one primary action, and the facts.
 *
 * Detail pages were the weakest archetype in the module. `purchase-order-detail` runs to a thousand
 * lines with six tables, three definition lists and an embedded form, and -- the part that actually
 * hurts -- *two* action bars three hundred lines apart, so half its workflow is invisible unless
 * you scroll. Around eight detail pages render Submit, Approve, Cancel and Void as equal-weight
 * peers, with the destructive one sitting beside the constructive one.
 *
 * The shape this imposes answers a record's questions in order: what is this, is it alright, what
 * do I do next, and only then what is inside it.
 *
 * The action model is the point, and it is deliberately restrictive:
 *
 * - **One primary.** Computed from the record's current status, so a Draft offers Submit and an
 *   Approved order offers Receive -- never both at once. Rendering every reachable transition
 *   simultaneously is what made the old pages unreadable.
 * - **At most one secondary**, outlined, for the common non-destructive sibling.
 * - **Everything else in the overflow menu**, destructive last, behind a confirmation.
 *
 * Loading and not-found are handled here too, because pages were rendering a bare `<p>Loading…</p>`
 * that shifted the layout when data arrived, and a bare `<p>Not found</p>` with no way back.
 */
@Component({
  selector: 'his-inventory-detail-page',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [RouterLink, ButtonModule, TranslatePipe],
  template: `
    <header class="inventory-detail__head">
      @if (backLink()) {
        <a class="inventory-detail__back" [routerLink]="backLink()">
          <i class="pi pi-arrow-left" aria-hidden="true"></i>
          {{ backLabel() || ('common.back' | translate) }}
        </a>
      }

      <div class="inventory-detail__title-row">
        <div class="inventory-detail__identity">
          <h1 class="inventory-detail__title">{{ title() }}</h1>
          <!-- Either a plain string or projected content: a receipt's subtitle carries a link to
               the order behind it, which an interpolated input cannot express. The paragraph is
               always rendered so the projection slot exists; it is spaced with a top margin rather
               than the parent's gap so that a page passing neither leaves no hole. -->
          <p class="inventory-detail__subtitle">{{ subtitle() }}<ng-content select="[detail-subtitle]" /></p>
        </div>

        <!-- Status sits beside the title, not in the facts below: "is this alright" is the second
             question a record has to answer and it should not need a scan to find. -->
        <div class="inventory-detail__status">
          <ng-content select="[detail-status]" />
        </div>

        <div class="inventory-detail__actions">
          <ng-content select="[detail-actions]" />
        </div>
      </div>

      <div class="inventory-detail__facts">
        <ng-content select="[detail-facts]" />
      </div>
    </header>

    <ng-content select="[detail-banners]" />

    <ng-content />
  `,
  styleUrl: './inventory-detail-page.component.scss',
})
export class InventoryDetailPageComponent {
  /** The record's own name -- usually its number, which is why detail pages load before titling. */
  readonly title = input('');

  readonly subtitle = input<string | undefined>(undefined);

  /** Where "back" goes. Omitted when the page was reached without a list behind it. */
  readonly backLink = input<string | undefined>(undefined);

  readonly backLabel = input<string | undefined>(undefined);

  readonly closed = output<void>();
}
