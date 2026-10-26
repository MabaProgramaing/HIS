import { ChangeDetectionStrategy, Component, computed, inject, input, output } from '@angular/core';
import { TranslatePipe, TranslateService } from '@ngx-translate/core';
import { OutcomeInstrumentEntry, OutcomeMeasure, bandByCode, bilingual, compare } from '../../outcome-measures/outcome-measure.models';

interface OutcomeRow {
  code: string;
  name: string;
  value: string;
  band: string | null;
  tone: string | null;
  change: string | null;
  improved: boolean | null;
}

/**
 * Profile card: the latest score of each rehabilitation outcome measure, with its interpretation in colour and
 * the change since admission -- how the patient is doing functionally, at a glance.
 */
@Component({
  selector: 'his-emr-outcomes-card',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [TranslatePipe],
  template: `
    <section class="pf-card pf-card--rail">
      <header class="pf-card__head">
        <span class="pf-badge pf-badge--sm" aria-hidden="true"><i class="pi pi-chart-bar"></i></span>
        <h2 class="pf-card__title pf-card__title--sm">{{ 'emr.om.cardTitle' | translate }}</h2>
        <span class="pf-card__end">
          <button type="button" class="pf-link" (click)="openTab.emit('outcomeMeasures')">
            {{ 'emr.s.viewAll' | translate }}
            <i class="pi pi-arrow-right" aria-hidden="true"></i>
          </button>
        </span>
      </header>

      @if (rows().length > 0) {
        <ul class="oc">
          @for (row of rows(); track row.code) {
            <li class="oc__row">
              <span class="oc__name">{{ row.name }}</span>
              <span class="oc__value" dir="ltr">{{ row.value }}</span>
              @if (row.change) {
                <span class="oc__change" [class.oc__change--up]="row.improved === true" [class.oc__change--down]="row.improved === false" dir="ltr">{{ row.change }}</span>
              }
              @if (row.band) {
                <span class="oc__band" [class]="'oc__band oc__band--' + row.tone">{{ row.band }}</span>
              }
            </li>
          }
        </ul>
      } @else {
        <p class="pf-empty">{{ 'emr.om.noneRecorded' | translate }}</p>
      }
    </section>
  `,
  styles: `
    .oc { display: grid; gap: 8px; margin: 0; padding: 0; list-style: none; }
    .oc__row { display: flex; flex-wrap: wrap; align-items: center; gap: 6px 8px; font-size: 13px; }
    .oc__name { font-weight: 700; min-width: 56px; }
    .oc__value { font-weight: 600; }
    .oc__change { font-size: 12px; color: var(--gl-color-text-muted); }
    .oc__change--up { color: var(--gl-color-success-fg); }
    .oc__change--down { color: var(--gl-color-danger-fg); }
    .oc__band { padding: 1px 8px; border-radius: 999px; font-size: 11px; font-weight: 600; }
    .oc__band--good { background: var(--gl-color-success-bg); color: var(--gl-color-success-fg); }
    .oc__band--caution { background: var(--gl-color-warning-bg); color: var(--gl-color-warning-fg); }
    .oc__band--danger { background: var(--gl-color-danger-bg); color: var(--gl-color-danger-fg); }
  `,
})
export class OutcomesCardComponent {
  private readonly translate = inject(TranslateService);

  readonly instruments = input<readonly OutcomeInstrumentEntry[]>([]);
  readonly measures = input<readonly OutcomeMeasure[]>([]);
  readonly openTab = output<string>();

  protected readonly rows = computed<OutcomeRow[]>(() => {
    const arabic = this.translate.currentLang() === 'ar';
    const measures = [...this.measures()];

    return this.instruments().flatMap(({ definition }) => {
      const latest = measures.find((m) => m.instrumentCode === definition.code && !m.enteredInErrorAt);
      if (!latest) {
        return [];
      }

      const band = bandByCode(definition, latest.bandCode);
      const comparison = compare(definition, measures);
      const unit = definition.kind === 'Timed' ? ' s' : ` / ${definition.max}`;
      // A profile (Modified Ashworth) has no total: say how many muscle groups were graded.
      const value =
        latest.total === null
          ? this.translate.instant('emr.om.gradedCount', { count: latest.responses.length })
          : `${latest.total}${unit}`;
      return [
        {
          code: definition.code,
          name: definition.shortName,
          value,
          band: band ? bilingual(arabic, band.labelEn, band.labelAr) : null,
          tone: band ? band.tone.toLowerCase() : null,
          change: comparison && comparison.change !== null ? `${comparison.change > 0 ? '+' : ''}${comparison.change}` : null,
          improved: comparison?.improved ?? null,
        },
      ];
    });
  });
}
