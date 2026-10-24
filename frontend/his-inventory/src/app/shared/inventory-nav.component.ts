import { ChangeDetectionStrategy, Component, computed, inject } from '@angular/core';
import { ModuleNavComponent, ModuleNavItem, PageTab, PermissionService } from '@greenland/his-shared';
import { TranslateService } from '@ngx-translate/core';
import { INVENTORY_NAV_ROWS, InventoryNavEntry, InventoryNavRow, isFamily } from './inventory-nav.data';
import { NavBadgeKey, NavBadgeService } from './nav-badge.service';

/**
 * The inventory sidebar. The rows and the families they group live in `inventory-nav.data.ts`; this
 * turns them into what `gl-module-nav` renders -- translated, permission-filtered, badged.
 *
 * A family becomes one `ModuleNavItem` carrying the tabs the caller may open. Three things follow
 * from that and are each pinned by a test:
 *
 *  - a family whose every tab is filtered out renders no row at all, rather than a row that leads
 *    nowhere;
 *  - the row points at the first tab that *survived* filtering, so it can never open a page the
 *    route would then refuse;
 *  - a family carries the badge counts of its visible tabs, since the queue is still waiting even
 *    though the row no longer names it.
 *
 * Badges come from NavBadgeService, one endpoint polled once a minute for the whole app, so a count
 * is current rather than whatever it was at start-up, and the ~30 pages that render this nav do not
 * each fetch anything.
 *
 * Labels are resolved via TranslateService.instant() rather than the `| translate` pipe --
 * ModuleNavItem (shared with the other apps) takes a plain `label: string`, so the translation has
 * to happen here, in the `computed`, which re-runs whenever `currentLang` changes.
 */
@Component({
  selector: 'his-inventory-nav',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [ModuleNavComponent],
  template: `
    <gl-module-nav
      [items]="items()"
      [searchPlaceholder]="searchText().placeholder"
      [noResultsLabel]="searchText().noResults"
      [clearLabel]="searchText().clear"
    />
  `,
})
export class InventoryNavComponent {
  private readonly badges = inject(NavBadgeService);
  private readonly translate = inject(TranslateService);
  private readonly permissionService = inject(PermissionService);

  protected readonly searchText = computed(() => {
    this.translate.currentLang();
    return {
      placeholder: this.translate.instant('navSearch.placeholder'),
      noResults: this.translate.instant('navSearch.noResults'),
      clear: this.translate.instant('navSearch.clear'),
    };
  });

  protected readonly items = computed<ModuleNavItem[]>(() => {
    this.translate.currentLang();
    this.badges.counts();

    return INVENTORY_NAV_ROWS.map((row) => this.toItem(row)).filter(
      (item): item is ModuleNavItem => item !== undefined,
    );
  });

  constructor() {
    this.badges.ensurePolling();
  }

  private toItem(row: InventoryNavRow): ModuleNavItem | undefined {
    if (!isFamily(row)) {
      return this.granted(row) ? { ...this.toTab(row), badge: this.badgeFor([row]) } : undefined;
    }

    const visible = row.tabs.filter((tab) => this.granted(tab));

    if (visible.length === 0) {
      return undefined;
    }

    return {
      label: this.translate.instant(row.key),
      icon: row.icon,
      routerLink: visible[0].routerLink,
      tabs: visible.map((tab) => this.toTab(tab)),
      badge: this.badgeFor(visible),
    };
  }

  private granted(entry: InventoryNavEntry): boolean {
    return this.permissionService.hasPermission(entry.permission);
  }

  private toTab(entry: InventoryNavEntry): PageTab {
    return {
      label: this.translate.instant(entry.key),
      icon: entry.icon,
      routerLink: entry.routerLink,
    };
  }

  /**
   * The family's count is its visible tabs' counts added up, with each badge key counted once --
   * receipts awaiting inspection is the same queue whether it is reached from goods receipts or
   * from inspections, and adding it twice would claim twice the work.
   */
  private badgeFor(entries: readonly InventoryNavEntry[]): number | undefined {
    const keys = new Set<NavBadgeKey>();

    for (const entry of entries) {
      if (entry.badge) {
        keys.add(entry.badge);
      }
    }

    let total = 0;

    for (const key of keys) {
      total += this.badges.badge(key) ?? 0;
    }

    return total > 0 ? total : undefined;
  }
}
