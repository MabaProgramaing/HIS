import { ChangeDetectionStrategy, Component, computed, inject } from '@angular/core';
import { RouterLink } from '@angular/router';
import { AuthService } from '../auth/auth.service';
import { LogoComponent } from '../ui/logo/logo.component';
import { ModuleNavComponent, ModuleNavItem } from './module-nav.component';
import { UserCardComponent } from './user-card.component';
import { WelcomeBannerComponent } from './welcome-banner.component';

/**
 * Persistent chrome for every page inside the shell app once a user is signed in (launcher,
 * security, admin/*) -- one sidebar with nav + user info, instead of each page rebuilding its own
 * header/back-link. Sits as the component on the shell's authenticated parent route, with the
 * actual page rendered via <router-outlet> passed in as content. Toasts/confirm dialogs stay at
 * the app root (App component) since they must also cover the unauthenticated login/reset pages.
 */
@Component({
  selector: 'gl-shell-sidebar-layout',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [RouterLink, LogoComponent, ModuleNavComponent, WelcomeBannerComponent, UserCardComponent],
  template: `
    <div class="gl-shell-sidebar">
      <aside class="gl-shell-sidebar__nav">
        <a class="gl-shell-sidebar__brand" routerLink="/">
          <gl-logo [size]="50" />
        </a>

        <gl-welcome-banner />

        <div class="gl-shell-sidebar__links">
          <gl-module-nav [items]="navItems()" />
        </div>

        <div class="gl-shell-sidebar__user">
          <gl-user-card />
        </div>
      </aside>

      <main class="gl-shell-sidebar__main">
        <ng-content />
      </main>
    </div>
  `,
  styleUrl: './shell-sidebar-layout.component.scss',
})
export class ShellSidebarLayoutComponent {
  protected readonly authService = inject(AuthService);

  protected readonly navItems = computed<ModuleNavItem[]>(() => {
    const items: ModuleNavItem[] = [
      { label: 'Launcher', icon: 'pi-home', routerLink: '/', exact: true },
      { label: 'Security & sessions', icon: 'pi-lock', routerLink: '/security' },
    ];

    const isAdmin = (this.authService.currentUser()?.permissions ?? []).some((code) => code.startsWith('admin:'));

    if (isAdmin) {
      items.push({ label: 'Admin', icon: 'pi-shield', routerLink: '/admin' });
    }

    return items;
  });
}
