import { ChangeDetectionStrategy, Component, computed, inject } from '@angular/core';
import { RouterLink, RouterLinkActive } from '@angular/router';
import { AvatarModule } from 'primeng/avatar';
import { Ripple } from 'primeng/ripple';
import { AuthService } from '../auth/auth.service';
import { LogoComponent } from '../ui/logo/logo.component';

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
  imports: [RouterLink, RouterLinkActive, LogoComponent, AvatarModule, Ripple],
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

        <nav class="gl-shell-sidebar__links">
          <a pRipple class="gl-shell-sidebar__link" routerLink="/" routerLinkActive="gl-shell-sidebar__link--active" [routerLinkActiveOptions]="{ exact: true }">
            <span class="gl-shell-sidebar__link-icon" aria-hidden="true">⌂</span>
            Launcher
          </a>
          <a pRipple class="gl-shell-sidebar__link" routerLink="/security" routerLinkActive="gl-shell-sidebar__link--active">
            <span class="gl-shell-sidebar__link-icon" aria-hidden="true">🔒</span>
            Security &amp; sessions
          </a>
          @if (showAdminLink()) {
            <a pRipple class="gl-shell-sidebar__link" routerLink="/admin" routerLinkActive="gl-shell-sidebar__link--active">
              <span class="gl-shell-sidebar__link-icon" aria-hidden="true">🛡</span>
              Admin
            </a>
          }
        </nav>

        <div class="gl-shell-sidebar__user">
          @if (authService.currentUser(); as user) {
            <div class="gl-shell-sidebar__user-info">
              <p-avatar [label]="initials(user.username)" shape="circle" class="gl-shell-sidebar__user-avatar" />
              <span class="gl-shell-sidebar__user-name">{{ user.username }}</span>
            </div>
          }
          <button pRipple type="button" class="gl-shell-sidebar__logout" (click)="logout()">Log out</button>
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

  protected readonly showAdminLink = computed(() =>
    (this.authService.currentUser()?.permissions ?? []).some((code) => code.startsWith('admin:')),
  );

  protected initials(username: string): string {
    return username.slice(0, 2).toUpperCase();
  }

  protected logout(): void {
    this.authService.logout().subscribe(() => this.authService.redirectToLogin());
  }
}
