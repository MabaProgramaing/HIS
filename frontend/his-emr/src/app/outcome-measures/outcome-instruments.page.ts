import { ChangeDetectionStrategy, Component, DestroyRef, computed, inject, signal } from '@angular/core';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { TranslatePipe, TranslateService } from '@ngx-translate/core';
import { AppShellLayoutComponent, ButtonComponent, PageHeaderComponent, ToastService } from '@greenland/his-shared';
import { EmrNavComponent } from '../shared/emr-nav.component';
import { OutcomeInstrumentEntry, bilingual, itemsOf } from './outcome-measure.models';
import { OutcomeMeasureService } from './outcome-measure.service';

/**
 * Which standardized outcome instruments the hospital offers. The instruments themselves are fixed (their
 * items and scoring are the published ones); a licensed instrument -- FIM -- starts off and is switched on
 * once the hospital has confirmed it holds the licence.
 */
@Component({
  selector: 'his-emr-outcome-instruments-page',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [AppShellLayoutComponent, ButtonComponent, PageHeaderComponent, EmrNavComponent, TranslatePipe],
  template: `
    <gl-app-shell-layout>
      <div gl-sidebar-nav>
        <his-emr-nav />
      </div>

      <div class="oi">
        <gl-page-header icon="pi-chart-bar" [title]="'emr.nav.outcomeInstruments' | translate" [subtitle]="'emr.om.settingsSubtitle' | translate" />

        @for (entry of instruments(); track entry.definition.code) {
          @let instrument = entry.definition;
          <section class="oi__card pf-card" [attr.data-instrument]="instrument.code">
            <div class="oi__text">
              <h2 class="oi__name">{{ name(entry) }}</h2>
              <p class="oi__muted">
                {{ 'emr.om.instrumentFacts' | translate: { items: itemCount(entry), min: instrument.min, max: instrument.max, version: instrument.version } }}
              </p>
              @if (instrument.requiresLicence) {
                <p class="oi__licence"><i class="pi pi-lock" aria-hidden="true"></i> {{ 'emr.om.licenceNote' | translate }}</p>
              }
              @if (instrument.notice) {
                <p class="oi__notice" dir="ltr">{{ instrument.notice }}</p>
              }
            </div>
            <div class="oi__state">
              <span class="oi__badge" [class.oi__badge--on]="entry.isActive">{{ (entry.isActive ? 'emr.om.on' : 'emr.om.offShort') | translate }}</span>
              <gl-button [variant]="entry.isActive ? 'secondary' : 'primary'" [disabled]="saving()" (pressed)="toggle(entry)">
                {{ (entry.isActive ? 'emr.om.switchOff' : 'emr.om.switchOn') | translate }}
              </gl-button>
            </div>
          </section>
        }
      </div>
    </gl-app-shell-layout>
  `,
  styles: `
    .oi { display: grid; gap: var(--gl-space-4); }
    .oi__card { display: flex; flex-flow: row wrap; align-items: center; justify-content: space-between; gap: 12px 24px; padding: 16px 20px; }
    .oi__text { display: grid; gap: 4px; flex: 1 1 320px; }
    .oi__name { margin: 0; font-size: 16px; }
    .oi__muted { margin: 0; color: var(--gl-color-text-muted); font-size: 13px; }
    .oi__licence { margin: 4px 0 0; padding: 6px 10px; border-radius: 8px; background: var(--gl-color-warning-bg); color: var(--gl-color-warning-fg); font-size: 13px; }
    .oi__notice { margin: 0; font-size: 11px; color: var(--gl-color-text-muted); }
    .oi__state { display: flex; align-items: center; gap: 12px; }
    .oi__badge { padding: 2px 10px; border-radius: 999px; font-size: 12px; font-weight: 600; background: var(--gl-color-danger-bg); color: var(--gl-color-danger-fg); }
    .oi__badge--on { background: var(--gl-color-success-bg); color: var(--gl-color-success-fg); }
  `,
})
export class OutcomeInstrumentsPage {
  private readonly service = inject(OutcomeMeasureService);
  private readonly toastService = inject(ToastService);
  private readonly translate = inject(TranslateService);
  private readonly destroyRef = inject(DestroyRef);

  protected readonly instruments = signal<OutcomeInstrumentEntry[]>([]);
  protected readonly saving = signal(false);
  private readonly arabic = computed(() => this.translate.currentLang() === 'ar');

  constructor() {
    this.load();
  }

  protected name(entry: OutcomeInstrumentEntry): string {
    return bilingual(this.arabic(), entry.definition.nameEn, entry.definition.nameAr);
  }

  protected itemCount(entry: OutcomeInstrumentEntry): number {
    return itemsOf(entry.definition).length;
  }

  protected toggle(entry: OutcomeInstrumentEntry): void {
    this.saving.set(true);
    this.service
      .setActive(entry.definition.code, !entry.isActive)
      .pipe(takeUntilDestroyed(this.destroyRef))
      .subscribe({
        next: () => {
          this.saving.set(false);
          this.toastService.success(this.translate.instant(entry.isActive ? 'emr.om.switchedOff' : 'emr.om.switchedOn', { instrument: entry.definition.shortName }));
          this.load();
        },
        error: (error: { message?: string }) => {
          this.saving.set(false);
          this.toastService.error(error?.message || this.translate.instant('emr.s.actionFailed'));
        },
      });
  }

  private load(): void {
    this.service
      .instruments()
      .pipe(takeUntilDestroyed(this.destroyRef))
      .subscribe({ next: (instruments) => this.instruments.set(instruments), error: () => this.instruments.set([]) });
  }
}
