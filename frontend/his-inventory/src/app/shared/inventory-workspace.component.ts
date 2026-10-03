import { NgTemplateOutlet } from '@angular/common';
import {
  ChangeDetectionStrategy,
  Component,
  Directive,
  TemplateRef,
  computed,
  contentChildren,
  effect,
  inject,
  input,
  model,
  signal,
  untracked,
} from '@angular/core';
import { ActivatedRoute, Router } from '@angular/router';
import { PermissionService } from '@greenland/his-shared';
import { TranslatePipe } from '@ngx-translate/core';
import { TabsModule } from 'primeng/tabs';

/** One tab in a workspace: its key in the URL, its label, and who is allowed to see it. */
export interface WorkspaceTab {
  /** The `?tab=` value and the `p-tab`/`p-tabpanel` value. Stable -- it appears in saved links. */
  readonly key: string;
  /** i18n key for the tab label. */
  readonly labelKey: string;
  /**
   * Permission required to see the tab at all. Omitted means always visible.
   *
   * This is load-bearing rather than cosmetic. Consolidating several routes into one workspace
   * means the route guard can only check the *coarsest* permission (`inventory:items:read`), while
   * the pages being absorbed each carried their own (`inventory:barcodes:read`,
   * `inventory:rfid:read`, `inventory:parlevels:read`, `inventory:cost:view`). Without a per-tab
   * check, merging the routes would quietly widen read access.
   */
  readonly permission?: string;
}

/**
 * The body of one tab, kept as a template so the workspace decides when to render it.
 *
 *   <ng-template hisInventoryWorkspaceTab="lots"> ... </ng-template>
 *
 * It has to be a template rather than projected content: PrimeNG's `p-tab`/`p-tabpanel` reach their
 * parent with a non-optional `inject(forwardRef(() => Tabs))`, and element-injector lookup follows
 * the template a node is *declared* in, not where it is projected. A `<p-tabpanel>` written in a
 * page and content-projected into this component would therefore fail to find the `p-tabs` that
 * lives in *this* template and throw. Templates carry no injector requirement, so the panels are
 * declared here and the page supplies only the contents.
 */
@Directive({ selector: 'ng-template[hisInventoryWorkspaceTab]' })
export class InventoryWorkspaceTabDirective {
  /** Which entry in the workspace's `tabs` this body belongs to. */
  readonly key = input.required<string>({ alias: 'hisInventoryWorkspaceTab' });

  readonly template = inject<TemplateRef<unknown>>(TemplateRef);
}

/**
 * Reads a tab key out of a URL value, falling back when it is absent or unrecognised.
 *
 * Replaces the per-page `parseTab` helpers: a stale bookmark or a hand-edited query string must
 * land on a real tab rather than an empty panel.
 */
export function parseWorkspaceTab<K extends string>(
  value: string | null | undefined,
  keys: readonly K[],
  fallback: K,
): K {
  return keys.includes(value as K) ? (value as K) : fallback;
}

/**
 * The tabbed shell for Inventory screens that are one subject seen from several angles -- an item,
 * a barcode console, a replenishment plan -- instead of a route per angle.
 *
 * Why a shared shell rather than `p-tabs` per page: the audit found 41 files using `p-tabs` in
 * three different ways -- URL-synced with a signal, uncontrolled with no state at all, and a tab
 * strip used as navigation with no panels. They disagree about whether a tab is addressable, what
 * happens to a deep link naming a tab the user may not see, and whether leaving a tab throws its
 * data away. Those answers are made once, here:
 *
 * - **Tabs are addressable.** The active tab round-trips through `?tab=` (configurable via
 *   `queryParam`) with `replaceUrl`, so a tab is linkable and the back button is not filled with
 *   one entry per click.
 * - **A tab the user may not see does not exist.** `visibleTabs` filters on permission, and a deep
 *   link to a filtered-out tab resolves to the first tab the user *can* see rather than rendering
 *   an empty panel.
 * - **A visited tab stays rendered.** Once shown, a tab's body stays in the DOM, so returning to it
 *   does not refetch. The EMR patient chart's `@switch` destroys the outgoing tab and pays for the
 *   data again on every revisit; this does not. There is no client cache in this codebase to lean
 *   on instead (`PharmacyStockService`'s 15-second dedupe is the only one), so the memo lives here.
 */
@Component({
  selector: 'his-inventory-workspace',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [NgTemplateOutlet, TabsModule, TranslatePipe],
  template: `
    <div class="inventory-workspace">
      <div class="inventory-workspace__header">
        <ng-content select="[workspace-header]" />
      </div>

      <p-tabs [value]="resolvedTab()" (valueChange)="onTabChange($event)">
        <p-tablist>
          @for (tab of visibleTabs(); track tab.key) {
            <p-tab [value]="tab.key">{{ tab.labelKey | translate }}</p-tab>
          }
        </p-tablist>

        <p-tabpanels>
          @for (tab of visibleTabs(); track tab.key) {
            <p-tabpanel [value]="tab.key">
              @if (hasBeenOpened(tab.key)) {
                <ng-container [ngTemplateOutlet]="bodyFor(tab.key)" />
              }
            </p-tabpanel>
          }
        </p-tabpanels>
      </p-tabs>
    </div>
  `,
  styleUrl: './inventory-workspace.component.scss',
})
export class InventoryWorkspaceComponent {
  private readonly router = inject(Router);
  private readonly route = inject(ActivatedRoute);
  private readonly permissionService = inject(PermissionService);

  readonly tabs = input.required<readonly WorkspaceTab[]>();

  /**
   * Two-way, so a page can both set the tab (a KPI tile that jumps to the lots) and read which one
   * is open, without wiring an event by hand.
   */
  readonly activeTab = model<string>('');

  /** The query-string key the active tab is written to. */
  readonly queryParam = input('tab');

  /** Off for a workspace inside a dialog or drawer, where the URL should not move. */
  readonly syncUrl = input(true);

  private readonly bodies = contentChildren(InventoryWorkspaceTabDirective);

  /** Keys whose body has been rendered at least once; they stay rendered. */
  private readonly opened = signal<ReadonlySet<string>>(new Set<string>());

  /** The first run carries the tab the page read out of the URL, so it must not write it back. */
  private initialised = false;

  protected readonly visibleTabs = computed<readonly WorkspaceTab[]>(() =>
    this.tabs().filter((tab) => !tab.permission || this.permissionService.hasPermission(tab.permission)),
  );

  /** The tab actually shown: the requested one when the user may see it, else the first they may. */
  protected readonly resolvedTab = computed<string>(() => {
    const visible = this.visibleTabs();
    const requested = this.activeTab();
    return visible.some((tab) => tab.key === requested) ? requested : (visible[0]?.key ?? '');
  });

  constructor() {
    effect(() => {
      const key = this.resolvedTab();

      if (!key) return;

      untracked(() => {
        if (!this.opened().has(key)) {
          this.opened.update((seen) => new Set(seen).add(key));
        }

        // Skip the first settled tab: it came from the URL, and writing it straight back would add
        // a history entry (and a `?tab=` the page never asked for) on every load.
        if (!this.initialised) {
          this.initialised = true;
          return;
        }

        this.writeTabToUrl(key);
      });
    });
  }

  /** Switches tab from the page -- a KPI tile, a cross-link, a "fix this" button in another tab. */
  selectTab(key: string): void {
    const visible = this.visibleTabs();
    const next = visible.some((tab) => tab.key === key) ? key : visible[0]?.key;

    if (next) this.activeTab.set(next);
  }

  protected onTabChange(value: string | number | undefined): void {
    this.selectTab(String(value ?? ''));
  }

  protected hasBeenOpened(key: string): boolean {
    return this.opened().has(key);
  }

  protected bodyFor(key: string): TemplateRef<unknown> | null {
    return this.bodies().find((body) => body.key() === key)?.template ?? null;
  }

  private writeTabToUrl(key: string): void {
    if (!this.syncUrl()) return;

    void this.router.navigate([], {
      relativeTo: this.route,
      queryParams: { [this.queryParam()]: key },
      queryParamsHandling: 'merge',
      replaceUrl: true,
    });
  }
}
