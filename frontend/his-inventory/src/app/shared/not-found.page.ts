import { ChangeDetectionStrategy, Component, inject } from '@angular/core';
import { Location } from '@angular/common';
import { RouterLink } from '@angular/router';
import { TranslatePipe } from '@ngx-translate/core';
import { ButtonModule } from 'primeng/button';
import { InventoryPageComponent } from './inventory-page.component';

/**
 * What a wrong URL lands on.
 *
 * Without a `**` route the router matched nothing, rendered nothing, and left the module frame
 * holding an empty page -- indistinguishable from a screen that had failed to load. A mistyped or
 * stale link is the ordinary case here: a permission-guarded route the user no longer holds
 * redirects, but a link to a record someone deleted just misses.
 *
 * Back rather than a link to the dashboard alone, because most arrivals here come from following a
 * link rather than typing, and the useful move is to return to wherever that was.
 */
@Component({
  selector: 'his-inventory-not-found-page',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [RouterLink, InventoryPageComponent, ButtonModule, TranslatePipe],
  template: `
    <his-inventory-page bare>
      <div class="inventory-empty">
        <span class="inventory-empty__icon"><i class="pi pi-compass" aria-hidden="true"></i></span>
        <p class="inventory-empty__title">{{ 'common.pageNotFoundTitle' | translate }}</p>
        <p class="inventory-empty__subtitle">{{ 'common.pageNotFoundHint' | translate }}</p>

        <div class="inventory-empty__actions">
          <p-button
            severity="secondary"
            [outlined]="true"
            icon="pi pi-arrow-left"
            [label]="'common.back' | translate"
            (onClick)="goBack()"
          />
          <a routerLink="/dashboard">{{ 'nav.dashboard' | translate }}</a>
        </div>
      </div>
    </his-inventory-page>
  `,
})
export class NotFoundPage {
  private readonly location = inject(Location);

  protected goBack(): void {
    this.location.back();
  }
}
