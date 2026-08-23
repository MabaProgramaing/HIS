import { ChangeDetectionStrategy, Component } from '@angular/core';
import { RouterLink, RouterLinkActive } from '@angular/router';

@Component({
  selector: 'his-hr-nav',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [RouterLink, RouterLinkActive],
  template: `
    <nav class="hr-nav">
      <a class="hr-nav__link" routerLink="/organizations" routerLinkActive="hr-nav__link--active">
        <span class="hr-nav__icon" aria-hidden="true">🏢</span>
        <span class="hr-nav__label">Organizations</span>
      </a>
      <a class="hr-nav__link" routerLink="/facilities" routerLinkActive="hr-nav__link--active">
        <span class="hr-nav__icon" aria-hidden="true">🏥</span>
        <span class="hr-nav__label">Facilities</span>
      </a>
      <a class="hr-nav__link" routerLink="/org-units" routerLinkActive="hr-nav__link--active">
        <span class="hr-nav__icon" aria-hidden="true">🗂️</span>
        <span class="hr-nav__label">Org Units</span>
      </a>
      <a class="hr-nav__link" routerLink="/cost-centers" routerLinkActive="hr-nav__link--active">
        <span class="hr-nav__icon" aria-hidden="true">💰</span>
        <span class="hr-nav__label">Cost Centers</span>
      </a>
    </nav>
  `,
  styleUrl: './hr-nav.component.scss',
})
export class HrNavComponent {}
