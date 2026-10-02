import { ChangeDetectionStrategy, Component, computed, inject, input } from '@angular/core';
import { TranslateService } from '@ngx-translate/core';
import { MenuModule } from 'primeng/menu';
import { MenuItem } from 'primeng/api';
import { AuthService } from '../auth/auth.service';
import { CurrentProfileService } from '../auth/current-profile.service';
import { LanguageService } from '../services/language/language.service';
import { translateOrFallback } from './fallback-translate';

/**
 * The signed-in person, as the design draws them: an avatar, the name, the role underneath and a
 * chevron that opens their account menu (their profile and security, log out). Two variants share the
 * menu -- the pale card at the foot of the sidebar and the compact avatar + name in the top bar.
 */
@Component({
  selector: 'gl-user-card',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [MenuModule],
  template: `
    @if (authService.currentUser(); as user) {
      <button
        type="button"
        class="gl-user-card"
        [class.gl-user-card--compact]="variant() === 'compact'"
        aria-haspopup="menu"
        [attr.aria-label]="accountLabel()"
        (click)="menu.toggle($event)"
      >
        <span class="gl-user-card__avatar" aria-hidden="true">{{ initials(user.username) }}</span>
        <span class="gl-user-card__text">
          <span class="gl-user-card__name">{{ displayName(user.username) }}</span>
          @if (variant() === 'card' && role()) {
            <span class="gl-user-card__role">{{ role() }}</span>
          }
        </span>
        <i
          class="gl-user-card__chevron pi"
          [class.pi-chevron-down]="variant() === 'compact'"
          [class.pi-chevron-right]="variant() === 'card' && !rtl()"
          [class.pi-chevron-left]="variant() === 'card' && rtl()"
          aria-hidden="true"
        ></i>
      </button>
      <p-menu #menu [model]="menuItems()" [popup]="true" appendTo="body" [style]="{ fontFamily: 'var(--gl-font-family)', fontSize: 'var(--gl-font-size-sm)' }" />
    }
  `,
  styleUrl: './user-card.component.scss',
})
export class UserCardComponent {
  readonly variant = input<'card' | 'compact'>('card');
  /** Where "Security & sessions" lives: the shell's own route, or the shell's URL from a module app. */
  readonly securityUrl = input('/security');
  /** Adds an English/Arabic switch to the account menu, for chrome whose top bar has none. */
  readonly languageSwitch = input(false);

  protected readonly authService = inject(AuthService);
  private readonly profileService = inject(CurrentProfileService);
  private readonly translate = inject(TranslateService);
  private readonly languageService = inject(LanguageService);

  protected readonly rtl = computed(() => this.languageService.language() === 'ar');

  /** The first role, which is the one a person is known by on the ward; roles are stored title-cased. */
  protected readonly role = computed(() => this.profileService.profile()?.roles[0] ?? null);

  protected readonly accountLabel = computed(() =>
    translateOrFallback(this.translate, 'common.accountMenu', { en: 'Account menu', ar: 'قائمة الحساب' }),
  );

  protected readonly menuItems = computed<MenuItem[]>(() => [
    // The language switch rides in the account menu where the top bar has no room for it (the
    // shell's Figma top bar draws only the theme switch, the bell and the user).
    ...(this.languageSwitch()
      ? [
          {
            label: this.languageService.language() === 'ar' ? 'English' : 'العربية',
            icon: 'pi pi-language',
            command: () => this.languageService.toggle(),
          },
        ]
      : []),
    {
      // The user's profile is their account page -- password, passkeys, MFA and sessions -- so the
      // card is the one place to reach it, rather than a separate "Profile" link in every module menu.
      label: translateOrFallback(this.translate, 'common.myProfile', { en: 'My profile & security', ar: 'ملفي الشخصي والأمان' }),
      icon: 'pi pi-user',
      url: this.securityUrl(),
    },
    { separator: true },
    {
      label: translateOrFallback(this.translate, 'common.logOut', { en: 'Log out', ar: 'تسجيل الخروج' }),
      icon: 'pi pi-sign-out',
      command: () => this.logout(),
    },
  ]);

  /** Usernames are "ahmad.hassan"-style handles; the chrome reads them as a name. */
  protected displayName(username: string): string {
    return username
      .split(/[._\s-]+/)
      .filter(Boolean)
      .map((part) => part.charAt(0).toUpperCase() + part.slice(1))
      .join(' ');
  }

  protected initials(username: string): string {
    const parts = username.split(/[._\s-]+/).filter(Boolean);
    return ((parts[0]?.charAt(0) ?? '') + (parts[1]?.charAt(0) ?? parts[0]?.charAt(1) ?? '')).toUpperCase();
  }

  private logout(): void {
    this.authService.logout().subscribe(() => this.authService.redirectToLogin());
  }
}
