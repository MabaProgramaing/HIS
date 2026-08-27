import { ChangeDetectionStrategy, Component, input } from '@angular/core';
import { RouterLink, RouterLinkActive } from '@angular/router';
import { Ripple } from 'primeng/ripple';

export interface ModuleNavItem {
  label: string;
  /** PrimeIcons name, e.g. 'pi-box'. */
  icon: string;
  routerLink: string;
  /** Match the route exactly for the active state (use for '/' home links). */
  exact?: boolean;
  /** Optional section heading rendered above this item (start of a new group). */
  group?: string;
  /** Optional count badge (e.g. open alerts). Omitted entirely when 0/undefined -- never renders "0". */
  badge?: number;
}

/**
 * The one sidebar menu used by every module (shell, EMR, inventory, ...) so navigation looks and
 * behaves identically across the suite: same link anatomy, same active state, same PrimeIcons.
 * Colors come from --gl-module-nav-* custom properties so the same component works on the shell's
 * dark chrome and the modules' light sidebar without two implementations.
 */
@Component({
  selector: 'gl-module-nav',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [RouterLink, RouterLinkActive, Ripple],
  template: `
    <nav class="gl-module-nav">
      @for (item of items(); track item.routerLink) {
        @if (item.group) {
          <span class="gl-module-nav__group-title">{{ item.group }}</span>
        }
        <a
          pRipple
          class="gl-module-nav__link"
          [routerLink]="item.routerLink"
          routerLinkActive="gl-module-nav__link--active"
          [routerLinkActiveOptions]="{ exact: item.exact ?? false }"
        >
          <i class="gl-module-nav__icon pi {{ item.icon }}" aria-hidden="true"></i>
          <span class="gl-module-nav__label">{{ item.label }}</span>
          @if (item.badge) {
            <span class="gl-module-nav__badge">{{ item.badge }}</span>
          }
        </a>
      }
    </nav>
  `,
  styleUrl: './module-nav.component.scss',
})
export class ModuleNavComponent {
  readonly items = input.required<readonly ModuleNavItem[]>();
}
