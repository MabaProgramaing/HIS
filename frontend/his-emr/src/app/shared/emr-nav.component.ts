import { ChangeDetectionStrategy, Component } from '@angular/core';
import { RouterLink, RouterLinkActive } from '@angular/router';

@Component({
  selector: 'his-emr-nav',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [RouterLink, RouterLinkActive],
  template: `
    <nav class="emr-nav">
      <a routerLink="/patients" routerLinkActive="emr-nav__link--active">Patients</a>
    </nav>
  `,
})
export class EmrNavComponent {}
