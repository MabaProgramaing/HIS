import { TranslatePipe } from '@ngx-translate/core';
import { ChangeDetectionStrategy, Component, computed, input, output, signal } from '@angular/core';
import { ChartTab } from './chart-navigation';

export interface ChartNavTab {
  key: ChartTab;
  /** In the reading language. */
  label: string;
  /** The definition's English label, so "lab" finds Laboratory on an Arabic screen too. */
  englishLabel: string;
}

export interface ChartNavGroup {
  key: string;
  label: string;
  icon: string;
  tabs: ChartNavTab[];
}

/** A number beside a section; `attention` ones are also summed onto their group so a folded group still says so. */
export interface ChartNavBadge {
  count: number;
  attention: boolean;
}

interface NavItem extends ChartNavTab {
  groupLabel: string;
  badge: ChartNavBadge | null;
  favorite: boolean;
}

/**
 * The chart's section menu: a "go to" search over every area, the department's favourites, and the
 * grouped areas below them. A group is folded unless it holds the open section or the clinician
 * unfolded it, so the menu stays short without hiding anything -- the search and the favourites
 * reach any section in one step. On a narrow screen the whole menu folds behind one button that
 * names the open section.
 */
@Component({
  selector: 'his-emr-chart-section-nav',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [TranslatePipe],
  styleUrl: './chart-section-nav.component.scss',
  template: `
    <nav class="chart-nav" [attr.aria-label]="'emr.s.chartSections' | translate">
      <button
        type="button"
        class="chart-nav__toggle"
        [attr.aria-expanded]="menuOpen()"
        aria-controls="chart-nav-body"
        (click)="menuOpen.set(!menuOpen())"
      >
        <i class="pi pi-bars" aria-hidden="true"></i>
        <span class="chart-nav__toggle-label">
          <small>{{ 'emr.chart.sections' | translate }}</small>
          {{ activeLabel() }}
        </span>
        <i class="pi" [class.pi-chevron-down]="!menuOpen()" [class.pi-chevron-up]="menuOpen()" aria-hidden="true"></i>
      </button>

      <div id="chart-nav-body" class="chart-nav__body" [class.chart-nav__body--open]="menuOpen()">
        <label class="chart-nav__label" for="chart-nav-search">{{ 'emr.chart.jumpTo' | translate }}</label>
        <div class="chart-nav__search">
          <i class="pi pi-search" aria-hidden="true"></i>
          <input
            id="chart-nav-search"
            type="search"
            autocomplete="off"
            [value]="query()"
            [placeholder]="'emr.chart.jumpToPlaceholder' | translate"
            (input)="query.set($any($event.target).value)"
            (keydown.enter)="openFirstResult()"
            (keydown.escape)="query.set('')"
          />
        </div>

        @if (searching()) {
          <ul class="chart-nav__list" role="list">
            @for (item of results(); track item.key) {
              <li class="chart-nav__item" [class.chart-nav__item--active]="item.key === activeTab()">
                <button
                  type="button"
                  class="chart-nav__link"
                  [attr.aria-current]="item.key === activeTab() ? 'page' : null"
                  (click)="go(item.key)"
                >
                  <span class="chart-nav__text">
                    {{ item.label }}<small class="chart-nav__context"> · {{ item.groupLabel }}</small>
                  </span>
                  @if (item.badge; as badge) {
                    <span class="chart-nav__count" [class.chart-nav__count--attention]="badge.attention">{{ badge.count }}</span>
                  }
                </button>
              </li>
            } @empty {
              <li class="chart-nav__empty">{{ 'emr.chart.noSectionFound' | translate }}</li>
            }
          </ul>
        } @else {
          <section class="chart-nav__favorites" [attr.aria-label]="favoritesTitle()">
            <h2 class="chart-nav__favorites-title">
              <i class="pi pi-star-fill" aria-hidden="true"></i>{{ favoritesTitle() }}
            </h2>
            @if (favoriteItems().length > 0) {
              <ul class="chart-nav__list" role="list">
                @for (item of favoriteItems(); track item.key) {
                  <li class="chart-nav__item" [class.chart-nav__item--active]="item.key === activeTab()">
                    <button
                      type="button"
                      class="chart-nav__link"
                      [attr.aria-current]="item.key === activeTab() ? 'page' : null"
                      (click)="go(item.key)"
                    >
                      <span class="chart-nav__text">{{ item.label }}</span>
                      @if (item.badge; as badge) {
                        <span class="chart-nav__count" [class.chart-nav__count--attention]="badge.attention">{{ badge.count }}</span>
                      }
                    </button>
                  </li>
                }
              </ul>
            } @else {
              <p class="chart-nav__hint">{{ 'emr.chart.favoritesHint' | translate }}</p>
            }
          </section>

          @for (group of navGroups(); track group.key) {
            <div class="chart-nav__group">
              <button
                type="button"
                class="chart-nav__group-head"
                [attr.aria-expanded]="group.open"
                [attr.aria-controls]="'chart-nav-' + group.key"
                (click)="toggleGroup(group.key, group.open)"
              >
                <i class="pi {{ group.icon }} chart-nav__group-icon" aria-hidden="true"></i>
                <span class="chart-nav__group-label">{{ group.label }}</span>
                @if (group.attention > 0) {
                  <span
                    class="chart-nav__count chart-nav__count--attention"
                    [attr.title]="'emr.chart.needsAttention' | translate"
                    >{{ group.attention }}</span
                  >
                }
                <i class="pi pi-chevron-down chart-nav__chevron" [class.chart-nav__chevron--folded]="!group.open" aria-hidden="true"></i>
              </button>

              @if (group.open) {
                <ul class="chart-nav__list" role="list" [id]="'chart-nav-' + group.key">
                  @for (item of group.items; track item.key) {
                    <li class="chart-nav__item" [class.chart-nav__item--active]="item.key === activeTab()">
                      <button
                        type="button"
                        class="chart-nav__link"
                        [attr.aria-current]="item.key === activeTab() ? 'page' : null"
                        (click)="go(item.key)"
                      >
                        <span class="chart-nav__text">{{ item.label }}</span>
                        @if (item.badge; as badge) {
                          <span class="chart-nav__count" [class.chart-nav__count--attention]="badge.attention">{{ badge.count }}</span>
                        }
                      </button>
                      <button
                        type="button"
                        class="chart-nav__star"
                        [class.chart-nav__star--on]="item.favorite"
                        [attr.aria-pressed]="item.favorite"
                        [attr.aria-label]="(item.favorite ? 'emr.chart.removeFavorite' : 'emr.chart.addFavorite') | translate: { section: item.label }"
                        [attr.title]="(item.favorite ? 'emr.chart.removeFavorite' : 'emr.chart.addFavorite') | translate: { section: item.label }"
                        (click)="toggleFavorite.emit(item.key)"
                      >
                        <i class="pi" [class.pi-star-fill]="item.favorite" [class.pi-star]="!item.favorite" aria-hidden="true"></i>
                      </button>
                    </li>
                  }
                </ul>
              }
            </div>
          }
        }
      </div>
    </nav>
  `,
})
export class ChartSectionNavComponent {
  readonly groups = input.required<ChartNavGroup[]>();
  readonly activeTab = input.required<ChartTab>();
  readonly favorites = input<readonly ChartTab[]>([]);
  readonly favoritesTitle = input('');
  readonly badges = input<Partial<Record<ChartTab, ChartNavBadge>>>({});

  readonly openTab = output<ChartTab>();
  readonly toggleFavorite = output<ChartTab>();

  protected readonly query = signal('');
  /** Narrow screens only: whether the folded menu is showing. */
  protected readonly menuOpen = signal(false);
  /** Groups the clinician folded or unfolded by hand; the rest follow the open section. */
  private readonly expanded = signal<Record<string, boolean>>({});

  private readonly items = computed<NavItem[]>(() => {
    const favorites = new Set(this.favorites());
    const badges = this.badges();

    return this.groups().flatMap((group) =>
      group.tabs.map((tab) => ({
        ...tab,
        groupLabel: group.label,
        badge: badges[tab.key] ?? null,
        favorite: favorites.has(tab.key),
      })),
    );
  });

  protected readonly navGroups = computed(() => {
    const expanded = this.expanded();
    const items = this.items();

    return this.groups().map((group) => {
      const groupItems = items.filter((item) => group.tabs.some((tab) => tab.key === item.key));
      return {
        key: group.key,
        label: group.label,
        icon: group.icon,
        items: groupItems,
        open: expanded[group.key] ?? groupItems.some((item) => item.key === this.activeTab()),
        attention: groupItems.reduce((sum, item) => sum + (item.badge?.attention ? item.badge.count : 0), 0),
      };
    });
  });

  protected readonly favoriteItems = computed(() =>
    this.favorites()
      .map((key) => this.items().find((item) => item.key === key))
      .filter((item): item is NavItem => item !== undefined),
  );

  protected readonly activeLabel = computed(() => this.items().find((item) => item.key === this.activeTab())?.label ?? '');

  protected readonly searching = computed(() => normalise(this.query()) !== '');

  protected readonly results = computed(() => {
    const needle = normalise(this.query());
    return needle === ''
      ? []
      : this.items().filter((item) =>
          [item.label, item.englishLabel, item.groupLabel].some((text) => normalise(text).includes(needle)),
        );
  });

  protected go(tab: ChartTab): void {
    this.query.set('');
    this.menuOpen.set(false);
    this.openTab.emit(tab);
  }

  protected openFirstResult(): void {
    const first = this.results()[0];
    if (first) {
      this.go(first.key);
    }
  }

  protected toggleGroup(key: string, open: boolean): void {
    this.expanded.update((current) => ({ ...current, [key]: !open }));
  }
}

/**
 * Case- and spelling-tolerant match text: Arabic is typed with and without hamza, with taa marbuta
 * or haa, and with or without diacritics, and all of those must find the same section.
 */
function normalise(text: string): string {
  return text
    .trim()
    .toLowerCase()
    .replace(/[ً-ْـ]/g, '')
    .replace(/[أإآ]/g, 'ا')
    .replace(/ة/g, 'ه')
    .replace(/ى/g, 'ي');
}
