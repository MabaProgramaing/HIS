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

export type RailTone =
  'success' | 'warning' | 'danger' | 'info' | 'neutral' | 'solid';

/** One bordered row of a profile rail list. */
export interface RailItem {
  id: string;
  title: string;
  detail: string | null;
  at: string | null;
  status: { label: string; tone: RailTone } | null;
  /** The chart area this row opens, when it is not the card's own. */
  tab?: string;
  /** PrimeIcons class for this row, when it is not the card's item icon. */
  icon?: string;
}

/**
 * The profile's right-rail list card -- Recent Tests & Imaging, Medications, Allergy -- one
 * component because the Figma draws all three the same way: a round icon, a title with an optional
 * add action, and bordered rows of name, detail and a status pill.
 */
@Component({
  selector: 'his-emr-rail-list-card',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [TranslatePipe],
  template: `
    <section class="pf-card pf-card--rail">
      <header class="pf-card__head">
        @if (danger()) {
          <i class="pi pi-exclamation-triangle rl__warn" aria-hidden="true"></i>
        } @else {
          <span class="pf-badge pf-badge--sm" aria-hidden="true"
            ><i class="pi {{ icon() }}"></i
          ></span>
        }
        <h2 class="pf-card__title pf-card__title--sm">
          {{ titleKey() | translate }}
        </h2>
        <span class="pf-card__end">
          @if (addKey(); as add) {
            <button
              type="button"
              class="pf-outline pf-outline--sm"
              (click)="openTab.emit(tab())"
            >
              <i class="pi pi-plus" aria-hidden="true"></i>{{ add | translate }}
            </button>
          } @else {
            <button type="button" class="pf-link" (click)="openTab.emit(tab())">
              {{ 'emr.s.viewAll' | translate }}
              <i class="pi pi-arrow-right" aria-hidden="true"></i>
            </button>
          }
        </span>
      </header>

      @if (items().length > 0) {
        <ul class="rl" role="list">
          @for (item of items(); track item.id) {
            <li>
              <button
                type="button"
                class="rl__row pf-tile"
                (click)="openTab.emit(item.tab ?? tab())"
              >
                <span
                  class="rl__icon"
                  [class.rl__icon--danger]="danger()"
                  aria-hidden="true"
                  ><i class="pi {{ item.icon ?? itemIcon() }}"></i
                ></span>
                <span class="rl__text">
                  <strong>{{ item.title }}</strong>
                  @if (item.detail || item.at) {
                    <small>
                      {{ item.detail }}
                      @if (item.detail && item.at) {
                        ·
                      }
                      {{ formatDay(item.at, lang()) }}
                    </small>
                  }
                </span>
                @if (item.status; as status) {
                  <span class="pf-pill pf-pill--{{ status.tone }}">{{
                    status.label
                  }}</span>
                }
              </button>
            </li>
          }
        </ul>
      } @else {
        <p class="pf-empty">{{ emptyKey() | translate }}</p>
      }
    </section>
  `,
  styles: `
    .rl__warn {
      color: var(--gl-color-danger);
      font-size: 20px;
    }

    .rl {
      display: flex;
      flex-direction: column;
      gap: 10px;
      margin: 0;
      padding: 0;
      list-style: none;
    }

    .rl__row {
      display: flex;
      align-items: center;
      gap: 16px;
      width: 100%;
      min-height: 61px;
      padding: 8px 10px 8px 14px;
      background: none;
      color: var(--gl-color-text);
      font: inherit;
      text-align: start;
      cursor: pointer;

      &:hover {
        background: var(--gl-color-accent-lighter);
      }
    }

    .rl__icon {
      display: inline-flex;
      flex: none;
      align-items: center;
      justify-content: center;
      width: 35px;
      height: 35px;
      border-radius: 50%;
      background: var(--gl-color-canvas);
      color: var(--gl-color-accent-strong);
      font-size: 17px;
    }

    .rl__icon--danger {
      background: var(--gl-color-danger-bg);
      color: var(--gl-color-danger);
    }

    .rl__text {
      display: flex;
      flex: 1;
      flex-direction: column;
      min-width: 0;
      line-height: 20px;

      strong {
        color: var(--gl-color-primary);
        font-size: 12px;
        font-weight: 600;
      }

      small {
        color: var(--gl-color-text-muted);
        font-size: 10px;
        font-weight: 500;
      }
    }
  `,
})
export class RailListCardComponent {
  readonly titleKey = input.required<string>();
  readonly icon = input('pi-list');
  readonly itemIcon = input('pi-circle');
  readonly items = input<readonly RailItem[]>([]);
  readonly emptyKey = input('emr.s.noneRecorded');
  readonly addKey = input<string | null>(null);
  readonly tab = input.required<string>();
  /** Draws the card in the allergy style: a red warning glyph and red item icons. */
  readonly danger = input(false);
  readonly openTab = output<string>();

  private readonly translate = inject(TranslateService);

  protected readonly formatDay = formatDay;
  protected readonly lang = computed(() => this.translate.currentLang());
}
