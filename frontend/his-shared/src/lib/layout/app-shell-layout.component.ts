import { ChangeDetectionStrategy, Component, DestroyRef, HostListener, Input, computed, inject, signal } from '@angular/core';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { NavigationEnd, Router, RouterLink, RouterLinkActive } from '@angular/router';
import { filter } from 'rxjs';
import { UpperCasePipe } from '@angular/common';
import { ButtonModule } from 'primeng/button';
import { TooltipModule } from 'primeng/tooltip';
import { TranslateService } from '@ngx-translate/core';
import { AuthService } from '../auth/auth.service';
import { ApiConfigService } from '../config/api-config.service';
import { ToastContainerComponent } from '../ui/toast/toast-container.component';
import { ConfirmDialogComponent } from '../ui/confirm-dialog/confirm-dialog.component';
import { LanguageService } from '../services/language/language.service';
import { ThemeService } from '../services/theme/theme.service';
import { DensityService } from '../services/theme/density.service';
import { UserPreferencesService } from '../services/theme/user-preferences.service';
import { CommandPaletteComponent } from '../ui/command-palette/command-palette.component';
import { CommandPaletteService } from '../ui/command-palette/command-palette.service';
import { NotificationBellComponent } from '../ui/notifications/notification-bell.component';
import { ReportToolbarComponent } from '../ui/reports/report-toolbar.component';
import { LogoComponent } from '../ui/logo/logo.component';
import { WelcomeBannerComponent } from './welcome-banner.component';
import { UserCardComponent } from './user-card.component';
import { PageTabsHost } from './page-tabs';

@Component({
  selector: 'gl-app-shell-layout',
  changeDetection: ChangeDetectionStrategy.OnPush,
  // Not viewProviders: the module menu that fills the tabs is projected content, and only
  // providers reach it.
  providers: [PageTabsHost],
  imports: [
    RouterLink,
    RouterLinkActive,
    UpperCasePipe,
    ButtonModule,
    TooltipModule,
    ToastContainerComponent,
    ConfirmDialogComponent,
    CommandPaletteComponent,
    NotificationBellComponent,
    ReportToolbarComponent,
    LogoComponent,
    WelcomeBannerComponent,
    UserCardComponent,
  ],
  template: `
    <div class="gl-shell">
      <!-- Small screens: the menu is an off-canvas panel; tapping the dimmed page closes it. -->
      @if (menuOpen()) {
        <div class="gl-shell__backdrop" aria-hidden="true" (click)="menuOpen.set(false)"></div>
      }

      <aside id="gl-shell-sidebar" class="gl-shell__sidebar" [class.gl-shell__sidebar--open]="menuOpen()">
        <a class="gl-shell__brand" [href]="apiConfig.shellUrl" [title]="launcherLabel()">
          <gl-logo [size]="40" />
        </a>

        <gl-welcome-banner />

        <nav class="gl-shell__nav">
          <ng-content select="[gl-sidebar-nav]" />
        </nav>

        <div class="gl-shell__account">
          <gl-user-card [securityUrl]="securityUrl" />
        </div>
      </aside>

      <div class="gl-shell__column">
        <header class="gl-shell__header">
          <button
            type="button"
            class="gl-shell__menu-toggle"
            aria-controls="gl-shell-sidebar"
            [attr.aria-expanded]="menuOpen()"
            [attr.aria-label]="menuLabel()"
            (click)="menuOpen.set(!menuOpen())"
          >
            <i class="pi" [class.pi-bars]="!menuOpen()" [class.pi-times]="menuOpen()" aria-hidden="true"></i>
          </button>
          @if (palette.enabled()) {
            <button type="button" class="gl-shell__search" [attr.aria-label]="searchAriaLabel()" (click)="palette.open()">
              <i class="pi pi-search" aria-hidden="true"></i>
              <span class="gl-shell__search-placeholder">{{ searchPlaceholder() }}</span>
              <kbd class="gl-shell__search-kbd">Ctrl K</kbd>
            </button>
          }
          <span class="gl-shell__module">{{ apiConfig.moduleCode | uppercase }}</span>

          <div class="gl-shell__tools">
            @if (authService.currentUser()) {
              <gl-report-toolbar />
              <gl-notification-bell [settingsRoute]="notificationSettingsRoute" />
            }
            @if (showThemeToggle) {
              <p-button
                icon="pi {{ themeIcon() }}"
                severity="secondary"
                [text]="true"
                [rounded]="true"
                [attr.aria-label]="switchThemeAriaLabel()"
                [pTooltip]="themeTooltip()"
                tooltipPosition="bottom"
                (onClick)="themeService.toggle()"
              />
              <p-button
                icon="pi {{ densityService.density() === 'compact' ? 'pi-align-justify' : 'pi-bars' }}"
                severity="secondary"
                [text]="true"
                [rounded]="true"
                [attr.aria-label]="switchDensityAriaLabel()"
                [attr.aria-pressed]="densityService.density() === 'compact'"
                [pTooltip]="densityTooltip()"
                tooltipPosition="bottom"
                (onClick)="densityService.toggle()"
              />
            }
            <p-button
              [label]="languageService.language() === 'ar' ? 'English' : 'عربي'"
              severity="secondary"
              [text]="true"
              [attr.aria-label]="switchLanguageAriaLabel()"
              [pTooltip]="languageTooltip()"
              tooltipPosition="bottom"
              (onClick)="languageService.toggle()"
            />
            @if (authService.currentUser()) {
              <span class="gl-shell__divider" aria-hidden="true"></span>
              <gl-user-card variant="compact" [securityUrl]="securityUrl" />
            }
          </div>
        </header>

        <main class="gl-shell__main">
          @if (pageTabs.tabs().length > 0) {
            <nav class="gl-shell__tabs">
              @for (tab of pageTabs.tabs(); track tab.routerLink) {
                <a
                  class="gl-shell__tab"
                  [routerLink]="tab.routerLink"
                  routerLinkActive="gl-shell__tab--active"
                  ariaCurrentWhenActive="page"
                >
                  <i class="pi {{ tab.icon }}" aria-hidden="true"></i>
                  <span>{{ tab.label }}</span>
                </a>
              }
            </nav>
          }
          <ng-content />
        </main>
      </div>
    </div>

    <gl-toast-container />
    <gl-confirm-dialog />
    @if (palette.enabled()) {
      <gl-command-palette />
    }
  `,
  styleUrl: './app-shell-layout.component.scss',
})
export class AppShellLayoutComponent {
  // On by default since HIS-070: every module app shares the token set, the dark overrides and the
  // density tokens, so the theme and density controls belong to the shell rather than to an app's
  // own rollout. An app can still hide them.
  @Input() showThemeToggle = true;

  /** Where the bell's gear goes (HIS-066); every app mounts the shared preferences page here by default. */
  @Input() notificationSettingsRoute = '/notification-settings';

  protected readonly authService = inject(AuthService);
  protected readonly apiConfig = inject(ApiConfigService);
  protected readonly languageService = inject(LanguageService);
  protected readonly themeService = inject(ThemeService);
  protected readonly densityService = inject(DensityService);
  // The palette (HIS-063) is drawn only for an app that registered provideCommandPalette.
  protected readonly palette = inject(CommandPaletteService);
  protected readonly pageTabs = inject(PageTabsHost);
  private readonly router = inject(Router);
  private readonly destroyRef = inject(DestroyRef);

  /** The off-canvas menu on small screens; ignored (always shown) on wide ones. */
  protected readonly menuOpen = signal(false);

  @HostListener('document:keydown.escape')
  protected closeMenu(): void {
    this.menuOpen.set(false);
  }

  constructor() {
    // Theme and density follow the signed-in user (HIS-070); the service is idempotent, so every
    // shell instance may say so.
    inject(UserPreferencesService).start();

    // The reports hub's "print" (HIS-069) opens a report with ?print=1: once the navigation has
    // landed, give the page a moment to load its data and open the print dialog on it.
    this.router.events
      .pipe(filter((e): e is NavigationEnd => e instanceof NavigationEnd), takeUntilDestroyed(this.destroyRef))
      .subscribe((e) => {
        // Picking a page from the off-canvas menu takes you there; the menu gets out of the way.
        this.menuOpen.set(false);

        if (/[?&]print=1(&|$)/.test(e.urlAfterRedirects)) {
          setTimeout(() => window.print(), 1200);
        }
      });
  }
  private readonly translate = inject(TranslateService);

  // Falls back to the previous hardcoded string when the host app's own i18n catalog
  // doesn't define the key yet (this component is shared across every module app) --
  // apps that haven't added these "common.*" keys see exactly the old text, not a raw key.
  private translateOrFallback(key: string, fallback: string): string {
    this.translate.currentLang();
    const translated = this.translate.instant(key);
    return translated === key ? fallback : translated;
  }

  protected readonly menuLabel = computed(() => this.translateOrFallback('common.menu', 'Menu'));
  protected readonly launcherLabel = computed(() => this.translateOrFallback('common.backToLauncher', 'Back to app launcher'));
  protected readonly searchPlaceholder = computed(() =>
    this.translateOrFallback('common.searchPatientsOrVisitors', 'Search patients, visitors or commands...'),
  );
  protected readonly switchLanguageAriaLabel = computed(() =>
    this.translateOrFallback('common.switchLanguage', 'Switch language'),
  );
  protected readonly languageTooltip = computed(() => {
    const isArabic = this.languageService.language() === 'ar';
    return isArabic
      ? this.translateOrFallback('common.switchToEnglish', 'Switch to English (LTR)')
      : this.translateOrFallback('common.switchToArabic', 'التبديل إلى العربية (RTL)');
  });
  protected readonly searchAriaLabel = computed(() => this.translateOrFallback('palette.openAria', 'Search and commands (Ctrl+K)'));
  protected readonly searchTooltip = computed(() => this.translateOrFallback('palette.openTooltip', 'Search (Ctrl+K)'));
  protected readonly switchThemeAriaLabel = computed(() =>
    this.translateOrFallback('common.switchTheme', 'Switch theme'),
  );
  // The button shows the *preference* (a monitor for "follow the system"), and its tooltip names
  // the next stop of the cycle so a click is never a surprise.
  protected readonly themeIcon = computed(() => {
    switch (this.themeService.preference()) {
      case 'system': return 'pi-desktop';
      case 'light': return 'pi-sun';
      default: return 'pi-moon';
    }
  });
  protected readonly themeTooltip = computed(() => {
    switch (this.themeService.preference()) {
      case 'system': return this.translateOrFallback('common.switchToLightMode', 'Following the system — switch to light mode');
      case 'light': return this.translateOrFallback('common.switchToDarkMode', 'Switch to dark mode');
      default: return this.translateOrFallback('common.switchToSystemTheme', 'Follow the system theme');
    }
  });
  protected readonly switchDensityAriaLabel = computed(() =>
    this.translateOrFallback('common.switchDensity', 'Switch density'),
  );
  protected readonly densityTooltip = computed(() =>
    this.densityService.density() === 'compact'
      ? this.translateOrFallback('common.switchToComfortable', 'Switch to comfortable spacing')
      : this.translateOrFallback('common.switchToCompact', 'Switch to compact spacing'),
  );

  /** Security & sessions is a shell page; from a module app it is reached through the shell's URL. */
  protected get securityUrl(): string {
    return `${this.apiConfig.shellUrl.replace(/\/$/, '')}/security`;
  }
}
