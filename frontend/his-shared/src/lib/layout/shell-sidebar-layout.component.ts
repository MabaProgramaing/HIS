import { ChangeDetectionStrategy, Component, computed, inject } from '@angular/core';
import { RouterLink } from '@angular/router';
import { AvatarModule } from 'primeng/avatar';
import { ButtonModule } from 'primeng/button';
import { AuthService } from '../auth/auth.service';
import { LogoComponent } from '../ui/logo/logo.component';
import { ModuleNavComponent, ModuleNavItem } from './module-nav.component';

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
  imports: [RouterLink, LogoComponent, AvatarModule, ButtonModule, ModuleNavComponent],
  template: `
    <div class="gl-shell-sidebar">
      <aside class="gl-shell-sidebar__nav">
        <a class="gl-shell-sidebar__brand" routerLink="/">
          <gl-logo [size]="34" [showWordmark]="false" />
          <span class="gl-shell-sidebar__brand-text">
            <span class="gl-shell-sidebar__brand-primary">GreenLand</span>
            <span class="gl-shell-sidebar__brand-secondary">HIS</span>
          </span>
        </a>

        <div class="gl-shell-sidebar__links">
          <gl-module-nav [items]="navItems()" />
        </div>

        <div class="gl-shell-sidebar__user">
          @if (authService.currentUser(); as user) {
            <div class="gl-shell-sidebar__user-info">
              <p-avatar [label]="initials(user.username)" shape="circle" class="gl-shell-sidebar__user-avatar" />
              <span class="gl-shell-sidebar__user-name">{{ user.username }}</span>
            </div>
          }
          <p-button
            label="Log out"
            icon="pi pi-sign-out"
            severity="secondary"
            [outlined]="true"
            size="small"
            class="gl-shell-sidebar__logout"
            [fluid]="true"
            (onClick)="logout()"
          />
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

  protected initials(username: string): string {
    return username.slice(0, 2).toUpperCase();
  }

  protected logout(): void {
    this.authService.logout().subscribe(() => this.authService.redirectToLogin());
  }
}
