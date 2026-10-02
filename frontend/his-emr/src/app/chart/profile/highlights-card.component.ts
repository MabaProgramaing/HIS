import {
  ChangeDetectionStrategy,
  Component,
  computed,
  inject,
  input,
  output,
} from '@angular/core';
import { TranslatePipe, TranslateService } from '@ngx-translate/core';
import { formatDay } from './profile-format';

/** One row of the highlights card: what it is, how many, the newest one, and where to read more. */
export interface HighlightRow {
  key: string;
  labelKey: string;
  icon: string;
  tone: 'danger' | 'info';
  count: number | null;
  detail: string | null;
  status: { labelKey: string; tone: 'success' | 'warning' | 'danger' } | null;
  at: string | null;
  tab: string;
}

/**
 * Profile card: one line each for active problems, the latest note, the latest result and open
 * referrals -- the four things a clinician checks before reading anything else (Figma "Clinical
 * Highlights"). Each line opens the area it summarises.
 */
@Component({
  selector: 'his-emr-highlights-card',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [TranslatePipe],
  template: `
    <section class="pf-card pf-card--rail">
      <header class="pf-card__head">
        <span class="pf-badge pf-badge--sm" aria-hidden="true"
          ><i class="pi pi-file-edit"></i
        ></span>
        <h2 class="pf-card__title pf-card__title--sm">
          {{ 'emr.s.clinicalHighlights' | translate }}
        </h2>
      </header>

      <ul class="hl" role="list">
        @for (row of rows(); track row.key) {
          <li>
            <button
              type="button"
              class="hl__row"
              (click)="openTab.emit(row.tab)"
            >
              <span
                class="pf-badge pf-badge--xs"
                [class.pf-badge--danger]="row.tone === 'danger'"
                aria-hidden="true"
              >
                <i class="pi {{ row.icon }}"></i>
              </span>
              <span class="hl__label">
                {{ row.labelKey | translate }}
                @if (row.count) {
                  <span class="hl__count">{{ row.count }}</span>
                }
              </span>
              <span class="hl__detail">
                {{ row.detail || ('emr.s.noneRecorded' | translate) }}
                @if (row.status; as status) {
                  <span
                    class="pf-pill pf-pill--xs pf-pill--{{ status.tone }}"
                    >{{ status.labelKey | translate }}</span
                  >
                }
              </span>
              <span class="hl__date">{{ formatDay(row.at, lang()) }}</span>
            </button>
          </li>
        }
      </ul>
    </section>
  `,
  styles: `
    .hl {
      margin: 0;
      padding: 0;
      list-style: none;

      li + li {
        border-top: 0.5px solid
          color-mix(in srgb, var(--gl-color-text) 20%, transparent);
      }
    }

    .hl__row {
      display: grid;
      grid-template-columns: 32px 110px minmax(0, 1fr) auto;
      align-items: center;
      gap: 10px;
      width: 100%;
      padding: 10px 0;
      border: 0;
      background: none;
      color: var(--gl-color-text);
      font: inherit;
      text-align: start;
      cursor: pointer;

      &:hover .hl__label {
        color: var(--gl-color-primary);
      }
    }

    .hl__label {
      display: inline-flex;
      align-items: center;
      gap: 8px;
      font-size: 12px;
      font-weight: 600;
    }

    .hl__count {
      display: inline-flex;
      align-items: center;
      justify-content: center;
      min-width: 16px;
      height: 16px;
      border-radius: 50%;
      background: var(--gl-color-danger-bg);
      color: var(--gl-color-danger-fg);
      font-size: 10px;
      font-weight: 500;
    }

    .hl__detail {
      display: inline-flex;
      flex-wrap: wrap;
      align-items: center;
      gap: 4px;
      min-width: 0;
      color: var(--gl-color-text-muted);
      font-size: 10px;
      font-weight: 500;
      line-height: 14px;
    }

    .hl__date {
      color: var(--gl-color-text-muted);
      font-size: 9px;
      white-space: nowrap;
    }
  `,
})
export class HighlightsCardComponent {
  readonly rows = input<readonly HighlightRow[]>([]);
  readonly openTab = output<string>();

  private readonly translate = inject(TranslateService);

  protected readonly formatDay = formatDay;
  protected readonly lang = computed(() => this.translate.currentLang());
}
