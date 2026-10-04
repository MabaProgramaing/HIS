import {
  ChangeDetectionStrategy,
  Component,
  computed,
  effect,
  inject,
  input,
  signal,
} from '@angular/core';
import { NgTemplateOutlet } from '@angular/common';
import { toSignal } from '@angular/core/rxjs-interop';
import { NavigationEnd, Router, RouterLink } from '@angular/router';
import { filter, map } from 'rxjs';
import { Ripple } from 'primeng/ripple';
import { PageTab, PageTabsHost } from './page-tabs';

export interface ModuleNavItem {
  label: string;
  /** PrimeIcons name, e.g. 'pi-box'. */
  icon: string;
  /** In-app route; also the item's identity in the menu, so keep it unique even when `href` is set. */
  routerLink: string;
  /**
   * A page in another app on the same origin (each module is its own SPA, so the router cannot reach it),
   * e.g. the shell's account page from a module menu. When set, the link is a plain navigation to this URL
   * and `routerLink` only identifies the item.
   */
  href?: string;
  /** Match the route exactly for the active state (use for '/' home links). */
  exact?: boolean;
  /** Section heading rendered above this item; starts a new collapsible section. */
  group?: string;
  /**
   * Draws this item's section heading as a top-level menu entry -- this icon, the section name at
   * link size, and a trailing chevron (the Figma sidebar's "Reports ▾") -- instead of a small-caps
   * heading. Only read on the item that starts a group.
   */
  groupIcon?: string;
  /** Optional count badge (e.g. open alerts). Omitted entirely when 0/undefined -- never renders "0". */
  badge?: number;
  /**
   * Pages this one link stands for, drawn as a tab bar across the top of whichever of them is open,
   * so a family of related screens costs the sidebar one row instead of one each. routerLink is where
   * the link itself goes, normally the first tab.
   */
  tabs?: readonly PageTab[];
}

interface ModuleNavSection {
  title: string;
  icon: string | null;
  items: ModuleNavItem[];
}

/** Below this many links the menu fits on screen, and a search box would be furniture rather than help. */
const SEARCH_THRESHOLD = 8;

/**
 * The one sidebar menu used by every module (shell, EMR, inventory, ...) so navigation looks and
 * behaves identically across the suite: same link anatomy, same active state, same PrimeIcons.
 * Colors come from --gl-module-nav-* custom properties so the same component works on the shell's
 * dark chrome and the modules' light sidebar without two implementations.
 *
 * Sections collapse. Some modules carry a hundred links, and a wall of them is not a menu -- so a
 * group is a header you can close, and only the first one is open to begin with. The section holding
 * the page you are actually on also opens, because a menu that hides where you are standing is worse
 * than no menu; that is in addition to the first section, never instead of it. Opening or closing a
 * section is remembered for as long as the app is loaded and deliberately not persisted, so every
 * visit starts from the same predictable shape.
 *
 * Collapsing helps you scan; it does not help you find. So a long menu also gets a search box, which
 * looks across every section at once -- including closed ones -- and matches the section names too,
 * so typing a group name brings up the whole group. Enter opens the first match, which turns the
 * menu into type-to-jump for the modules where scrolling to a link is the slow part. Arabic is
 * normalised on both sides of the comparison so the alef and yaa spellings a user actually types
 * still find the entry.
 *
 * A menu with no groups at all still renders as a plain list, exactly as before.
 *
 * A link can also stand for several pages (its tabs): it lights up on any of them, the search still
 * finds each one by its own name, and the shell layout draws them as a tab bar over the page.
 */
@Component({
  selector: 'gl-module-nav',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [NgTemplateOutlet, RouterLink, Ripple],
  template: `
    <nav class="gl-module-nav">
      @if (showSearch()) {
        <div class="gl-module-nav__search">
          <i
            class="gl-module-nav__search-icon pi pi-search"
            aria-hidden="true"
          ></i>
          <input
            #search
            type="text"
            class="gl-module-nav__search-input"
            autocomplete="off"
            [attr.aria-label]="searchPlaceholder()"
            [placeholder]="searchPlaceholder()"
            [value]="query()"
            (input)="setQuery(search.value)"
            (keydown.enter)="openFirstMatch()"
            (keydown.escape)="clearSearch()"
          />
          @if (query()) {
            <button
              type="button"
              class="gl-module-nav__search-clear"
              [attr.aria-label]="clearLabel()"
              (click)="clearSearch(); search.focus()"
            >
              <i class="pi pi-times" aria-hidden="true"></i>
            </button>
          }
        </div>
      }

      @if (query()) {
        @if (matchCount() === 0) {
          <p class="gl-module-nav__no-results">{{ noResultsLabel() }}</p>
        }

        @for (item of matchingUngrouped(); track item.routerLink) {
          <ng-container
            [ngTemplateOutlet]="link"
            [ngTemplateOutletContext]="{ $implicit: item }"
          />
        }

        @for (section of matchingSections(); track section.title) {
          <div class="gl-module-nav__section gl-module-nav__section--found">
            <span
              class="gl-module-nav__group-title gl-module-nav__group-title--static"
            >
              <span class="gl-module-nav__group-label">{{
                section.title
              }}</span>
            </span>
            <div class="gl-module-nav__section-body">
              @for (item of section.items; track item.routerLink) {
                <ng-container
                  [ngTemplateOutlet]="link"
                  [ngTemplateOutletContext]="{ $implicit: item }"
                />
              }
            </div>
          </div>
        }
      } @else {
        @for (item of ungroupedItems(); track item.routerLink) {
          <ng-container
            [ngTemplateOutlet]="link"
            [ngTemplateOutletContext]="{ $implicit: item }"
          />
        }

        @for (section of sections(); track section.title; let index = $index) {
          <div
            class="gl-module-nav__section"
            [class.gl-module-nav__section--open]="isOpen(section, index)"
          >
            @if (section.icon) {
              <button
                type="button"
                pRipple
                class="gl-module-nav__link gl-module-nav__dropdown"
                [class.gl-module-nav__dropdown--current]="
                  holdsCurrentPage(section)
                "
                [attr.aria-expanded]="isOpen(section, index)"
                (click)="toggle(section, index)"
              >
                <i
                  class="gl-module-nav__icon pi {{ section.icon }}"
                  aria-hidden="true"
                ></i>
                <span class="gl-module-nav__label">{{ section.title }}</span>
                <i
                  class="gl-module-nav__dropdown-chevron pi pi-chevron-down"
                  aria-hidden="true"
                ></i>
              </button>
            } @else {
              <button
                type="button"
                class="gl-module-nav__group-title"
                [attr.aria-expanded]="isOpen(section, index)"
                (click)="toggle(section, index)"
              >
                <i
                  class="gl-module-nav__chevron pi"
                  [class.pi-chevron-down]="isOpen(section, index)"
                  [class.pi-chevron-right]="!isOpen(section, index)"
                  aria-hidden="true"
                ></i>
                <span class="gl-module-nav__group-label">{{
                  section.title
                }}</span>
                @if (!isOpen(section, index)) {
                  <span class="gl-module-nav__group-count">{{
                    section.items.length
                  }}</span>
                }
              </button>
            }

            @if (isOpen(section, index)) {
              <div class="gl-module-nav__section-body">
                @for (item of section.items; track item.routerLink) {
                  <ng-container
                    [ngTemplateOutlet]="link"
                    [ngTemplateOutletContext]="{ $implicit: item }"
                  />
                }
              </div>
            }
          </div>
        }
      }
    </nav>

    <ng-template #link let-item>
      @if (item.href) {
        <a pRipple class="gl-module-nav__link" [href]="item.href">
          <ng-container
            [ngTemplateOutlet]="linkBody"
            [ngTemplateOutletContext]="{ $implicit: item }"
          />
        </a>
      } @else {
        <a
          pRipple
          class="gl-module-nav__link"
          [routerLink]="item.routerLink"
          [class.gl-module-nav__link--active]="isActive(item)"
          [attr.aria-current]="isActive(item) ? 'page' : null"
        >
          <ng-container
            [ngTemplateOutlet]="linkBody"
            [ngTemplateOutletContext]="{ $implicit: item }"
          />
        </a>
      }
    </ng-template>

    <ng-template #linkBody let-item>
      <i class="gl-module-nav__icon pi {{ item.icon }}" aria-hidden="true"></i>
      <span class="gl-module-nav__label">{{ item.label }}</span>
      @if (item.badge) {
        <span class="gl-module-nav__badge">{{ item.badge }}</span>
      }
    </ng-template>
  `,
  styleUrl: './module-nav.component.scss',
})
export class ModuleNavComponent {
  readonly items = input.required<readonly ModuleNavItem[]>();

  /** Modules that translate their menu pass a translated string; the default keeps English-only menus working. */
  readonly searchPlaceholder = input('Search the menu…');
  readonly noResultsLabel = input('Nothing in the menu matches.');
  readonly clearLabel = input('Clear search');
  /**
   * Whether the first section starts open. A menu of small-caps groups wants it (the first group is
   * the module's front door); a menu whose groups are dropdown entries wants them all closed until
   * clicked, the way the Figma sidebar draws them.
   */
  readonly openFirstSection = input(true);
  /** Null shows the search box once the menu is long enough to need it; true/false force it. */
  readonly searchable = input<boolean | null>(null);

  private readonly router = inject(Router);
  private readonly pageTabs = inject(PageTabsHost, { optional: true });

  protected readonly query = signal('');

  /** Sections the user has explicitly opened or closed, keyed by title; absent means "use the default". */
  private readonly overrides = signal<Record<string, boolean>>({});

  private readonly currentUrl = toSignal(
    this.router.events.pipe(
      filter((event): event is NavigationEnd => event instanceof NavigationEnd),
      map((event) => event.urlAfterRedirects),
    ),
    { initialValue: this.router.url },
  );

  private readonly currentPath = computed(
    () => this.currentUrl().split(/[?#]/)[0],
  );

  /** The tabs show on the pages they name, not on the forms and details opened from them. */
  private readonly currentTabs = computed(() => {
    const path = this.currentPath();

    return (
      this.items().find((item) =>
        item.tabs?.some((tab) => tab.routerLink === path),
      )?.tabs ?? []
    );
  });

  constructor() {
    effect(() => this.pageTabs?.tabs.set(this.currentTabs()));
  }

  protected readonly showSearch = computed(
    () => this.searchable() ?? this.items().length >= SEARCH_THRESHOLD,
  );

  /** Items declared before the first group heading; they sit above the sections and never collapse. */
  protected readonly ungroupedItems = computed(() => {
    const items = this.items();
    const firstGrouped = items.findIndex((item) => item.group);

    return firstGrouped === -1 ? [...items] : items.slice(0, firstGrouped);
  });

  protected readonly sections = computed<ModuleNavSection[]>(() => {
    const sections: ModuleNavSection[] = [];

    for (const item of this.items()) {
      if (item.group) {
        sections.push({
          title: item.group,
          icon: item.groupIcon ?? null,
          items: [item],
        });
      } else if (sections.length > 0) {
        sections[sections.length - 1].items.push(item);
      }
    }

    return sections;
  });

  protected readonly matchingUngrouped = computed(() =>
    searchItems(this.ungroupedItems(), normalize(this.query())),
  );

  /** Sections keep their heading while searching, so a match still says which part of the module it lives in. */
  protected readonly matchingSections = computed<ModuleNavSection[]>(() => {
    const needle = normalize(this.query());

    return this.sections()
      .map((section) => ({
        title: section.title,
        icon: section.icon,
        // A section whose own name matches shows everything under it -- typing a group name is a
        // legitimate way to ask for the group.
        items: normalize(section.title).includes(needle)
          ? section.items
          : searchItems(section.items, needle),
      }))
      .filter((section) => section.items.length > 0);
  });

  protected readonly matchCount = computed(
    () =>
      this.matchingUngrouped().length +
      this.matchingSections().reduce(
        (total, section) => total + section.items.length,
        0,
      ),
  );

  protected setQuery(value: string): void {
    this.query.set(value);
  }

  protected clearSearch(): void {
    this.query.set('');
  }

  /** Enter on the search box goes to the first result, so a long menu becomes type-to-jump. */
  protected openFirstMatch(): void {
    if (!this.query()) {
      return;
    }

    const first =
      this.matchingUngrouped()[0] ?? this.matchingSections()[0]?.items[0];

    if (first) {
      this.clearSearch();

      if (first.href) {
        window.location.assign(first.href);
      } else {
        void this.router.navigateByUrl(first.routerLink);
      }
    }
  }

  protected isOpen(section: ModuleNavSection, index: number): boolean {
    const override = this.overrides()[section.title];

    if (override !== undefined) {
      return override;
    }

    return (
      (index === 0 && this.openFirstSection()) || this.holdsCurrentPage(section)
    );
  }

  protected toggle(section: ModuleNavSection, index: number): void {
    const open = this.isOpen(section, index);
    this.overrides.update((current) => ({
      ...current,
      [section.title]: !open,
    }));
  }

  protected isActive(item: ModuleNavItem): boolean {
    const path = this.currentPath();

    return item.tabs
      ? item.tabs.some((tab) => isUnder(path, tab.routerLink))
      : item.exact
        ? path === item.routerLink
        : isUnder(path, item.routerLink);
  }

  protected holdsCurrentPage(section: ModuleNavSection): boolean {
    return section.items.some((item) => this.isActive(item));
  }
}

function isUnder(path: string, routerLink: string): boolean {
  return path === routerLink || path.startsWith(`${routerLink}/`);
}

/**
 * A link that stands for several pages matches on its own name, or else turns into the pages whose
 * names match -- searching "payslips" should land on payslips, not on the payroll link above it.
 */
function searchItems(
  items: readonly ModuleNavItem[],
  needle: string,
): ModuleNavItem[] {
  return items.flatMap((item) => {
    if (normalize(item.label).includes(needle)) {
      return [item];
    }

    return (item.tabs ?? []).filter((tab) =>
      normalize(tab.label).includes(needle),
    );
  });
}

const ARABIC_DIACRITICS = /[ؐ-ًؚ-ٰٟۖ-ۭـ]/g;

/**
 * Folds the spelling differences that stop a search from matching: case and accents in Latin text,
 * and in Arabic the alef and yaa variants, the taa marbuta, plus the diacritics and tatweel a user
 * never types but a label may carry.
 */
function normalize(value: string): string {
  return value
    .trim()
    .toLowerCase()
    .normalize('NFKD')
    .replace(/[̀-ͯ]/g, '')
    .replace(ARABIC_DIACRITICS, '')
    .replace(/[آأإٱ]/g, 'ا')
    .replace(/ى/g, 'ي')
    .replace(/ة/g, 'ه');
}
