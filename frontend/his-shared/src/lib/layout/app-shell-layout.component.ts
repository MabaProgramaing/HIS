import { ChangeDetectionStrategy, Component, DestroyRef, Input, computed, inject } from '@angular/core';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { NavigationEnd, Router } from '@angular/router';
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

@Component({
  selector: 'gl-app-shell-layout',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [UpperCasePipe, ButtonModule, TooltipModule, ToastContainerComponent, ConfirmDialogComponent, CommandPaletteComponent, NotificationBellComponent, ReportToolbarComponent],
  template: `
    <div class="gl-shell">
      <header class="gl-shell__header">
        <a class="gl-shell__switcher" [href]="apiConfig.shellUrl" title="Back to app launcher">
          <i class="pi pi-home" aria-hidden="true"></i>
          GreenLand HIS
        </a>
        <span class="gl-shell__module">{{ apiConfig.moduleCode | uppercase }}</span>
        <div class="gl-shell__user">
          @if (palette.enabled()) {
            <p-button
              icon="pi pi-search"
              severity="secondary"
              [text]="true"
              size="small"
              [attr.aria-label]="searchAriaLabel()"
              [pTooltip]="searchTooltip()"
              (onClick)="palette.open()"
            />
          }
          @if (authService.currentUser()) {
            <gl-report-toolbar />
            <gl-notification-bell [settingsRoute]="notificationSettingsRoute" />
          }
          @if (showThemeToggle) {
            <p-button
              icon="pi {{ themeIcon() }}"
              severity="secondary"
              [text]="true"
              size="small"
              [attr.aria-label]="switchThemeAriaLabel()"
              [pTooltip]="themeTooltip()"
              (onClick)="themeService.toggle()"
            />
            <p-button
              icon="pi {{ densityService.density() === 'compact' ? 'pi-align-justify' : 'pi-bars' }}"
              severity="secondary"
              [text]="true"
              size="small"
              [attr.aria-label]="switchDensityAriaLabel()"
              [attr.aria-pressed]="densityService.density() === 'compact'"
              [pTooltip]="densityTooltip()"
              (onClick)="densityService.toggle()"
            />
          }
          <p-button
            [label]="languageService.language() === 'ar' ? 'English' : 'عربي'"
            icon="pi pi-language"
            severity="secondary"
            [text]="true"
            size="small"
            [attr.aria-label]="switchLanguageAriaLabel()"
            [pTooltip]="languageTooltip()"
            (onClick)="languageService.toggle()"
          />
          @if (authService.currentUser(); as user) {
            <span>{{ user.username }}</span>
            <p-button
              [label]="logOutLabel()"
              icon="pi pi-sign-out"
              severity="secondary"
              [outlined]="true"
              size="small"
              (onClick)="logout()"
            />
          }
        </div>
      </header>

      <div class="gl-shell__body">
        <nav class="gl-shell__sidebar">
          <ng-content select="[gl-sidebar-nav]" />
        </nav>

        <main class="gl-shell__main">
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
  private readonly router = inject(Router);
  private readonly destroyRef = inject(DestroyRef);

  constructor() {
    // Theme and density follow the signed-in user (HIS-070); the service is idempotent, so every
    // shell instance may say so.
    inject(UserPreferencesService).start();

    // The reports hub's "print" (HIS-069) opens a report with ?print=1: once the navigation has
    // landed, give the page a moment to load its data and open the print dialog on it.
    this.router.events
      .pipe(filter((e): e is NavigationEnd => e instanceof NavigationEnd), takeUntilDestroyed(this.destroyRef))
      .subscribe((e) => {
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

  protected readonly logOutLabel = computed(() => this.translateOrFallback('common.logOut', 'Log out'));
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

  protected logout(): void {
    this.authService.logout().subscribe(() => this.authService.redirectToLogin());
  }
}
