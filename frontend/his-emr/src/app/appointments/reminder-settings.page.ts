import { ChangeDetectionStrategy, Component, DestroyRef, computed, inject, signal } from '@angular/core';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { FormsModule } from '@angular/forms';
import { RouterLink } from '@angular/router';
import { TranslatePipe, TranslateService } from '@ngx-translate/core';
import { AppShellLayoutComponent, ButtonComponent, PageHeaderComponent, ToastService } from '@greenland/his-shared';
import { EmrNavComponent } from '../shared/emr-nav.component';
import { AppointmentService } from './appointment.service';
import { ReminderSettings, ReminderSettingsView } from './appointment.models';

type TemplateField = 'confirmationTemplateAr' | 'confirmationTemplateEn' | 'reminderTemplateAr' | 'reminderTemplateEn';

/** Sample values the live preview fills the templates with. */
const SAMPLE = {
  ar: { patient: 'محمد أحمد', date: 'الإثنين 05/10/2026', time: '09:30', doctor: 'Dr. Ahmad Hassan', department: 'العظام' },
  en: { patient: 'Mohammed Ahmad', date: 'Monday 05/10/2026', time: '09:30', doctor: 'Dr. Ahmad Hassan', department: 'Orthopedics' },
};

/**
 * Patient appointment reminders: whether they go out at all, on which channels, when (a confirmation
 * on booking, the day before, the same day) and outside which quiet hours, and their wording in both
 * languages -- with a live preview of the message a patient will actually receive.
 */
@Component({
  selector: 'his-emr-reminder-settings-page',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [AppShellLayoutComponent, ButtonComponent, PageHeaderComponent, EmrNavComponent, FormsModule, RouterLink, TranslatePipe],
  styleUrl: './reminder-settings.page.scss',
  template: `
    <gl-app-shell-layout>
      <div gl-sidebar-nav>
        <his-emr-nav />
      </div>

      <div class="rem">
        <gl-page-header icon="pi-bell" [title]="'emr.nav.appointmentReminders' | translate" [subtitle]="'emr.s.reminderSettingsSubtitle' | translate">
          <div gl-page-header-actions>
            <gl-button variant="secondary" routerLink="/appointments">{{ 'emr.nav.appointments' | translate }}</gl-button>
          </div>
        </gl-page-header>

        @if (form(); as f) {
          <!-- Master switch -->
          <section class="rem__card rem__master pf-card" [class.rem__master--on]="f.isEnabled">
            <div>
              <h2 class="rem__title">{{ 'emr.s.automaticReminders' | translate }}</h2>
              <p class="rem__muted">{{ (f.isEnabled ? 'emr.s.automaticRemindersOn' : 'emr.s.automaticRemindersOff') | translate }}</p>
            </div>
            <label class="rem__switch">
              <input type="checkbox" role="switch" [ngModel]="f.isEnabled" (ngModelChange)="patch({ isEnabled: $event })" />
              <span class="rem__switch-track" aria-hidden="true"></span>
            </label>
          </section>

          <!-- Channels -->
          <section class="rem__card pf-card">
            <h2 class="rem__title">{{ 'emr.s.channels' | translate }}</h2>
            <div class="rem__channels">
              <label class="rem__channel">
                <input type="checkbox" [ngModel]="f.smsEnabled" (ngModelChange)="patch({ smsEnabled: $event })" />
                <i class="pi pi-mobile" aria-hidden="true"></i>
                <span class="rem__channel-body">
                  <strong>{{ 'emr.s.reminderChannelSms' | translate }}</strong>
                  <span class="rem__badge" [class.rem__badge--ok]="view()?.smsConfigured">
                    {{ (view()?.smsConfigured ? 'emr.s.gatewayConnected' : 'emr.s.gatewayNotConnected') | translate }}
                  </span>
                </span>
              </label>
              <label class="rem__channel">
                <input type="checkbox" [ngModel]="f.emailEnabled" (ngModelChange)="patch({ emailEnabled: $event })" />
                <i class="pi pi-envelope" aria-hidden="true"></i>
                <span class="rem__channel-body">
                  <strong>{{ 'emr.s.reminderChannelEmail' | translate }}</strong>
                  <span class="rem__badge" [class.rem__badge--ok]="view()?.emailConfigured">
                    {{ (view()?.emailConfigured ? 'emr.s.gatewayConnected' : 'emr.s.gatewayNotConnected') | translate }}
                  </span>
                </span>
              </label>
              <div class="rem__channel rem__channel--static">
                <i class="pi pi-whatsapp" aria-hidden="true"></i>
                <span class="rem__channel-body">
                  <strong>{{ 'emr.s.reminderChannelWhatsApp' | translate }}</strong>
                  <span class="rem__badge rem__badge--ok">{{ 'emr.s.fromTheBoard' | translate }}</span>
                </span>
              </div>
            </div>
            @if (view(); as v) {
              @if (!v.smsConfigured && !v.emailConfigured) {
                <p class="rem__hint"><i class="pi pi-info-circle" aria-hidden="true"></i>{{ 'emr.s.noGatewayHint' | translate }}</p>
              }
            }
          </section>

          <!-- Timing -->
          <section class="rem__card pf-card">
            <h2 class="rem__title">{{ 'emr.s.whenToSend' | translate }}</h2>
            <div class="rem__timing">
              <label class="rem__check">
                <input type="checkbox" [ngModel]="f.sendConfirmation" (ngModelChange)="patch({ sendConfirmation: $event })" />
                {{ 'emr.s.sendConfirmationOnBooking' | translate }}
              </label>
              <div class="rem__check">
                <label class="rem__check">
                  <input type="checkbox" [ngModel]="f.sendDayBefore" (ngModelChange)="patch({ sendDayBefore: $event })" />
                  {{ 'emr.s.reminderBefore' | translate }}
                </label>
                <input type="number" class="rem__hours" min="2" max="72" [disabled]="!f.sendDayBefore" [attr.aria-label]="'emr.s.hoursBefore' | translate" [ngModel]="f.dayBeforeHours" (ngModelChange)="patch({ dayBeforeHours: +$event })" />
                <span>{{ 'emr.s.hoursBefore' | translate }}</span>
              </div>
              <div class="rem__check">
                <label class="rem__check">
                  <input type="checkbox" [ngModel]="f.sendSameDay" (ngModelChange)="patch({ sendSameDay: $event })" />
                  {{ 'emr.s.secondReminderBefore' | translate }}
                </label>
                <input type="number" class="rem__hours" min="1" max="12" [disabled]="!f.sendSameDay" [attr.aria-label]="'emr.s.hoursBefore' | translate" [ngModel]="f.sameDayHours" (ngModelChange)="patch({ sameDayHours: +$event })" />
                <span>{{ 'emr.s.hoursBefore' | translate }}</span>
              </div>
              <div class="rem__check">
                <span>{{ 'emr.s.quietHours' | translate }}</span>
                <input type="time" class="rem__time" [attr.aria-label]="'emr.s.quietFrom' | translate" [ngModel]="hhmm(f.quietFrom)" (ngModelChange)="setTime('quietFrom', $event)" />
                <span>–</span>
                <input type="time" class="rem__time" [attr.aria-label]="'emr.s.quietUntil' | translate" [ngModel]="hhmm(f.quietUntil)" (ngModelChange)="setTime('quietUntil', $event)" />
              </div>
            </div>
            @if (timingError()) {
              <p class="rem__error">{{ 'emr.s.sameDayMustBeLater' | translate }}</p>
            }
          </section>

          <!-- Wording -->
          <section class="rem__card pf-card">
            <h2 class="rem__title">{{ 'emr.s.messageWording' | translate }}</h2>
            <div class="rem__names">
              <label class="rem__field">
                <span class="rem__label">{{ 'emr.s.hospitalNameAr' | translate }}</span>
                <input class="rem__input" dir="rtl" maxlength="150" [ngModel]="f.hospitalNameAr" (ngModelChange)="patch({ hospitalNameAr: $event })" />
              </label>
              <label class="rem__field">
                <span class="rem__label">{{ 'emr.s.hospitalNameEn' | translate }}</span>
                <input class="rem__input" dir="ltr" maxlength="150" [ngModel]="f.hospitalNameEn" (ngModelChange)="patch({ hospitalNameEn: $event })" />
              </label>
            </div>

            <div class="rem__placeholders">
              <span class="rem__muted">{{ 'emr.s.placeholdersHint' | translate }}</span>
              @for (token of view()?.placeholders ?? []; track token) {
                <button type="button" class="rem__token" dir="ltr" [disabled]="!focused()" (mousedown)="$event.preventDefault()" (click)="insert(token)">{{ token }}</button>
              }
            </div>

            <div class="rem__templates">
              @for (t of templates; track t.field) {
                <div class="rem__template">
                  <label class="rem__field">
                    <span class="rem__label">{{ t.labelKey | translate }}</span>
                    <textarea
                      class="rem__input rem__textarea"
                      rows="3"
                      maxlength="600"
                      [attr.dir]="t.lang === 'ar' ? 'rtl' : 'ltr'"
                      [ngModel]="f[t.field]"
                      (ngModelChange)="patchTemplate(t.field, $event)"
                      (focus)="focused.set(t.field)"
                      #area
                      (select)="caret.set(area.selectionStart)"
                      (keyup)="caret.set(area.selectionStart)"
                      (click)="caret.set(area.selectionStart)"
                    ></textarea>
                  </label>
                  <div class="rem__preview" [attr.dir]="t.lang === 'ar' ? 'rtl' : 'ltr'">
                    <span class="rem__preview-label">{{ 'emr.s.preview' | translate }}</span>
                    {{ preview(f[t.field], t.lang) }}
                  </div>
                </div>
              }
            </div>
          </section>

          <footer class="rem__footer pf-card">
            <gl-button variant="secondary" [disabled]="!dirty() || saving()" (pressed)="reset()">{{ 'emr.s.discardChanges' | translate }}</gl-button>
            <gl-button [disabled]="!dirty() || !valid() || saving()" (pressed)="save()">{{ 'emr.s.save' | translate }}</gl-button>
          </footer>
        } @else {
          <p class="rem__muted">{{ 'emr.s.loading' | translate }}</p>
        }
      </div>
    </gl-app-shell-layout>
  `,
})
export class ReminderSettingsPage {
  private readonly appointmentService = inject(AppointmentService);
  private readonly toastService = inject(ToastService);
  private readonly translate = inject(TranslateService);
  private readonly destroyRef = inject(DestroyRef);

  protected readonly templates: { field: TemplateField; lang: 'ar' | 'en'; labelKey: string }[] = [
    { field: 'confirmationTemplateAr', lang: 'ar', labelKey: 'emr.s.confirmationTemplateAr' },
    { field: 'confirmationTemplateEn', lang: 'en', labelKey: 'emr.s.confirmationTemplateEn' },
    { field: 'reminderTemplateAr', lang: 'ar', labelKey: 'emr.s.reminderTemplateAr' },
    { field: 'reminderTemplateEn', lang: 'en', labelKey: 'emr.s.reminderTemplateEn' },
  ];

  protected readonly view = signal<ReminderSettingsView | null>(null);
  protected readonly form = signal<ReminderSettings | null>(null);
  protected readonly saving = signal(false);
  protected readonly focused = signal<TemplateField | null>(null);
  protected readonly caret = signal<number | null>(null);

  protected readonly dirty = computed(() => {
    const view = this.view();
    const form = this.form();
    return !!view && !!form && JSON.stringify(this.pick(view)) !== JSON.stringify(form);
  });

  protected readonly timingError = computed(() => {
    const f = this.form();
    return !!f && f.sendDayBefore && f.sendSameDay && f.sameDayHours >= f.dayBeforeHours;
  });

  protected readonly valid = computed(() => {
    const f = this.form();
    if (!f || this.timingError()) {
      return false;
    }
    const texts = [f.hospitalNameAr, f.hospitalNameEn, f.confirmationTemplateAr, f.confirmationTemplateEn, f.reminderTemplateAr, f.reminderTemplateEn];
    return (
      texts.every((t) => t.trim().length > 0) &&
      f.dayBeforeHours >= 2 &&
      f.dayBeforeHours <= 72 &&
      f.sameDayHours >= 1 &&
      f.sameDayHours <= 12
    );
  });

  constructor() {
    this.load();
  }

  protected hhmm(time: string): string {
    return time.slice(0, 5);
  }

  protected patch(change: Partial<ReminderSettings>): void {
    this.form.update((f) => (f ? { ...f, ...change } : f));
  }

  /** Time inputs give "HH:mm"; TimeOnly binds from "HH:mm:ss". A cleared input keeps the last value. */
  protected setTime(field: 'quietFrom' | 'quietUntil', value: string): void {
    if (/^\d{2}:\d{2}$/.test(value)) {
      this.patch({ [field]: `${value}:00` });
    }
  }

  protected patchTemplate(field: TemplateField, value: string): void {
    this.patch({ [field]: value } as Partial<ReminderSettings>);
  }

  /** Puts a placeholder at the caret of the template being edited (or at its end). */
  protected insert(token: string): void {
    const field = this.focused();
    const f = this.form();
    if (!field || !f) {
      return;
    }
    const text = f[field];
    const at = Math.min(this.caret() ?? text.length, text.length);
    this.patchTemplate(field, text.slice(0, at) + token + text.slice(at));
    this.caret.set(at + token.length);
  }

  protected preview(template: string, lang: 'ar' | 'en'): string {
    const f = this.form();
    const sample = SAMPLE[lang];
    return template
      .replaceAll('{patient}', sample.patient)
      .replaceAll('{date}', sample.date)
      .replaceAll('{time}', sample.time)
      .replaceAll('{doctor}', sample.doctor)
      .replaceAll('{department}', sample.department)
      .replaceAll('{hospital}', (lang === 'ar' ? f?.hospitalNameAr : f?.hospitalNameEn) ?? '');
  }

  protected reset(): void {
    const view = this.view();
    if (view) {
      this.form.set(this.pick(view));
    }
  }

  protected save(): void {
    const form = this.form();
    if (!form || !this.valid() || this.saving()) {
      return;
    }
    this.saving.set(true);
    this.appointmentService
      .updateReminderSettings(form)
      .pipe(takeUntilDestroyed(this.destroyRef))
      .subscribe({
        next: () => {
          this.saving.set(false);
          this.toastService.success(this.translate.instant('emr.s.reminderSettingsSaved'));
          this.load();
        },
        error: (error: { message?: string }) => {
          this.saving.set(false);
          this.toastService.error(error?.message || this.translate.instant('emr.s.actionFailed'));
        },
      });
  }

  private load(): void {
    this.appointmentService
      .reminderSettings()
      .pipe(takeUntilDestroyed(this.destroyRef))
      .subscribe({
        next: (view) => {
          this.view.set(view);
          this.form.set(this.pick(view));
        },
        error: () => this.toastService.error(this.translate.instant('emr.s.reminderSettingsLoadFailed')),
      });
  }

  /** The editable part of what the server returned, in a fixed key order so dirty-checking can compare. */
  private pick(v: ReminderSettings): ReminderSettings {
    return {
      isEnabled: v.isEnabled,
      smsEnabled: v.smsEnabled,
      emailEnabled: v.emailEnabled,
      sendConfirmation: v.sendConfirmation,
      sendDayBefore: v.sendDayBefore,
      dayBeforeHours: v.dayBeforeHours,
      sendSameDay: v.sendSameDay,
      sameDayHours: v.sameDayHours,
      quietFrom: v.quietFrom,
      quietUntil: v.quietUntil,
      hospitalNameAr: v.hospitalNameAr,
      hospitalNameEn: v.hospitalNameEn,
      confirmationTemplateAr: v.confirmationTemplateAr,
      confirmationTemplateEn: v.confirmationTemplateEn,
      reminderTemplateAr: v.reminderTemplateAr,
      reminderTemplateEn: v.reminderTemplateEn,
    };
  }
}
