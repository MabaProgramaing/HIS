import { ChangeDetectionStrategy, Component, computed, inject, input, signal } from '@angular/core';
import { NgTemplateOutlet } from '@angular/common';
import { toSignal } from '@angular/core/rxjs-interop';
import { NavigationEnd, Router, RouterLink, RouterLinkActive } from '@angular/router';
import { filter, map } from 'rxjs';
import { Ripple } from 'primeng/ripple';

export interface ModuleNavItem {
  label: string;
  /** PrimeIcons name, e.g. 'pi-box'. */
  icon: string;
  routerLink: string;
  /** Match the route exactly for the active state (use for '/' home links). */
  exact?: boolean;
  /** Section heading rendered above this item; starts a new collapsible section. */
  group?: string;
  /** Optional count badge (e.g. open alerts). Omitted entirely when 0/undefined -- never renders "0". */
  badge?: number;
}

interface ModuleNavSection {
  title: string;
  items: ModuleNavItem[];
}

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
 * A menu with no groups at all still renders as a plain list, exactly as before.
 */
@Component({
  selector: 'gl-module-nav',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [NgTemplateOutlet, RouterLink, RouterLinkActive, Ripple],
  template: `
    <nav class="gl-module-nav">
      @for (item of ungroupedItems(); track item.routerLink) {
        <ng-container [ngTemplateOutlet]="link" [ngTemplateOutletContext]="{ $implicit: item }" />
      }

      @for (section of sections(); track section.title; let index = $index) {
        <div class="gl-module-nav__section" [class.gl-module-nav__section--open]="isOpen(section, index)">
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
            <span class="gl-module-nav__group-label">{{ section.title }}</span>
            @if (!isOpen(section, index)) {
              <span class="gl-module-nav__group-count">{{ section.items.length }}</span>
            }
          </button>

          @if (isOpen(section, index)) {
            <div class="gl-module-nav__section-body">
              @for (item of section.items; track item.routerLink) {
                <ng-container [ngTemplateOutlet]="link" [ngTemplateOutletContext]="{ $implicit: item }" />
              }
            </div>
          }
        </div>
      }
    </nav>

    <ng-template #link let-item>
      <a
        pRipple
        class="gl-module-nav__link"
        [routerLink]="item.routerLink"
        routerLinkActive="gl-module-nav__link--active"
        [routerLinkActiveOptions]="{ exact: item.exact ?? false }"
      >
        <i class="gl-module-nav__icon pi {{ item.icon }}" aria-hidden="true"></i>
        <span class="gl-module-nav__label">{{ item.label }}</span>
        @if (item.badge) {
          <span class="gl-module-nav__badge">{{ item.badge }}</span>
        }
      </a>
    </ng-template>
  `,
  styleUrl: './module-nav.component.scss',
})
export class ModuleNavComponent {
  readonly items = input.required<readonly ModuleNavItem[]>();

  private readonly router = inject(Router);

  /** Sections the user has explicitly opened or closed, keyed by title; absent means "use the default". */
  private readonly overrides = signal<Record<string, boolean>>({});

  private readonly currentUrl = toSignal(
    this.router.events.pipe(
      filter((event): event is NavigationEnd => event instanceof NavigationEnd),
      map((event) => event.urlAfterRedirects),
    ),
    { initialValue: this.router.url },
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
        sections.push({ title: item.group, items: [item] });
      } else if (sections.length > 0) {
        sections[sections.length - 1].items.push(item);
      }
    }

    return sections;
  });

  protected isOpen(section: ModuleNavSection, index: number): boolean {
    const override = this.overrides()[section.title];

    if (override !== undefined) {
      return override;
    }

    return index === 0 || this.holdsCurrentPage(section);
  }

  protected toggle(section: ModuleNavSection, index: number): void {
    const open = this.isOpen(section, index);
    this.overrides.update((current) => ({ ...current, [section.title]: !open }));
  }

  private holdsCurrentPage(section: ModuleNavSection): boolean {
    const url = this.currentUrl().split('?')[0];

    return section.items.some((item) =>
      item.exact ? url === item.routerLink : url === item.routerLink || url.startsWith(`${item.routerLink}/`),
    );
  }
}
