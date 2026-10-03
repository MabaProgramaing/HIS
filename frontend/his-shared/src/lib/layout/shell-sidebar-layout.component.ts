import { ChangeDetectionStrategy, Component, computed, inject } from '@angular/core';
import { RouterLink } from '@angular/router';
import { AuthService } from '../auth/auth.service';
import { LanguageService } from '../services/language/language.service';
import { ThemeService } from '../services/theme/theme.service';
import { NotificationBellComponent } from '../ui/notifications/notification-bell.component';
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
  imports: [RouterLink, LogoComponent, ModuleNavComponent, WelcomeBannerComponent, UserCardComponent, NotificationBellComponent],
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
          <gl-user-card [languageSwitch]="true" />
        </div>
      </aside>

      <div class="gl-shell-sidebar__column">
        <header class="gl-shell-sidebar__header">
          <button
            type="button"
            class="gl-shell-sidebar__tool"
            [attr.aria-label]="themeLabel()"
            [title]="themeLabel()"
            (click)="themeService.toggle()"
          >
            <i class="pi" [class.pi-moon]="!dark()" [class.pi-sun]="dark()" aria-hidden="true"></i>
          </button>
          @if (authService.currentUser()) {
            <span class="gl-shell-sidebar__divider" aria-hidden="true"></span>
            <gl-notification-bell settingsRoute="" />
            <span class="gl-shell-sidebar__divider" aria-hidden="true"></span>
            <gl-user-card variant="compact" [languageSwitch]="true" />
          }
        </header>

        <main class="gl-shell-sidebar__main">
          <ng-content />
        </main>
      </div>
    </div>
  `,
  styleUrl: './shell-sidebar-layout.component.scss',
})
export class ShellSidebarLayoutComponent {
  protected readonly authService = inject(AuthService);
  protected readonly themeService = inject(ThemeService);
  private readonly languageService = inject(LanguageService);

  protected readonly dark = computed(() => this.themeService.theme() === 'dark');
  protected readonly themeLabel = computed(() => {
    const ar = this.languageService.language() === 'ar';
    return this.dark() ? (ar ? 'الوضع الفاتح' : 'Light mode') : ar ? 'الوضع الداكن' : 'Dark mode';
  });

  protected readonly navItems = computed<ModuleNavItem[]>(() => {
    const ar = this.languageService.language() === 'ar';
    const items: ModuleNavItem[] = [
      { label: ar ? 'الأنظمة' : 'Launcher', icon: 'pi-home', routerLink: '/', exact: true },
      { label: ar ? 'الأمان والجلسات' : 'Security & Sessions', icon: 'gl-pi-security', routerLink: '/security' },
    ];

    const isAdmin = (this.authService.currentUser()?.permissions ?? []).some((code) => code.startsWith('admin:'));

    if (isAdmin) {
      items.push({ label: ar ? 'الإدارة' : 'Admin', icon: 'gl-pi-admin', routerLink: '/admin' });
    }

    return items;
  });
}
