import { ChangeDetectionStrategy, Component, DestroyRef, computed, inject, signal } from '@angular/core';
import { TranslateService } from '@ngx-translate/core';
import { LanguageService } from '../services/language/language.service';
import { translateOrFallback } from './fallback-translate';

/**
 * The navy "Welcome Back" block under the logo: a greeting and the current date and time in the
 * reader's language. The clock ticks once a minute, aligned to the minute, and stops with the view.
 */
@Component({
  selector: 'gl-welcome-banner',
  changeDetection: ChangeDetectionStrategy.OnPush,
  template: `
    <div class="gl-welcome-banner">
      <p class="gl-welcome-banner__greeting">{{ greeting() }} <span aria-hidden="true">👋</span></p>
      <p class="gl-welcome-banner__time"><time [attr.datetime]="now().toISOString()">{{ formatted() }}</time></p>
    </div>
  `,
  styleUrl: './welcome-banner.component.scss',
})
export class WelcomeBannerComponent {
  private readonly translate = inject(TranslateService);
  private readonly languageService = inject(LanguageService);

  protected readonly now = signal(new Date());

  protected readonly greeting = computed(() =>
    translateOrFallback(this.translate, 'common.welcomeBack', { en: 'Welcome Back', ar: 'مرحباً بعودتك' }),
  );

  protected readonly formatted = computed(() => {
    const locale = this.languageService.language() === 'ar' ? 'ar' : 'en-GB';
    const date = this.now();
    const weekday = new Intl.DateTimeFormat(locale, { weekday: 'long' }).format(date);
    const day = new Intl.DateTimeFormat(locale, { day: 'numeric', month: 'numeric', year: 'numeric' }).format(date);
    const time = new Intl.DateTimeFormat(locale, { hour: '2-digit', minute: '2-digit', hour12: true }).format(date);
    return `${weekday} ${day} ${time}`;
  });

  constructor() {
    const destroyRef = inject(DestroyRef);
    let interval: ReturnType<typeof setInterval> | undefined;
    const untilNextMinute = 60_000 - (Date.now() % 60_000);

    const timeout = setTimeout(() => {
      this.now.set(new Date());
      interval = setInterval(() => this.now.set(new Date()), 60_000);
    }, untilNextMinute);

    destroyRef.onDestroy(() => {
      clearTimeout(timeout);
      clearInterval(interval);
    });
  }
}
