import { ChangeDetectionStrategy, Component, inject, signal } from '@angular/core';
import { RouterLink } from '@angular/router';
import { AuthService, AppShellLayoutComponent, SimpleChartComponent, SimpleChartDatum } from '@greenland/his-shared';
import { ButtonModule } from 'primeng/button';
import { InventoryNavComponent } from '../shared/inventory-nav.component';
import { ItemService } from '../items/item.service';
import { LedgerService } from '../ledger/ledger.service';
import { CycleCountService } from '../cycle-counts/cycle-count.service';
import { PurchaseOrderService } from '../purchase-orders/purchase-order.service';

interface QuickLink {
  label: string;
  description: string;
  icon: string;
  routerLink: string;
}

const QUICK_LINKS: QuickLink[] = [
  { label: 'Items', description: 'Manage the item master.', icon: 'pi-box', routerLink: '/items' },
  {
    label: 'Purchase Orders',
    description: 'Create and track supplier orders.',
    icon: 'pi-shopping-cart',
    routerLink: '/purchase-orders',
  },
  {
    label: 'Warehouse Shortages',
    description: 'Items at or below reorder point.',
    icon: 'pi-exclamation-triangle',
    routerLink: '/warehouse-shortages',
  },
  {
    label: 'Cycle Counts',
    description: 'Plan and record physical stock counts.',
    icon: 'pi-list-check',
    routerLink: '/cycle-counts',
  },
  { label: 'Stock Overview', description: 'Balances across every item and warehouse.', icon: 'pi-chart-bar', routerLink: '/stock-overview' },
  { label: 'Ledger', description: 'Post and reverse inventory transactions.', icon: 'pi-book', routerLink: '/ledger' },
];

/**
 * A single landing page for any authenticated user with inventory-module access -- not a
 * per-role/persona dashboard (no separate "Warehouse Keeper" variant), matching the Phase 10 plan's
 * explicit sizing note that a full role-scoped dashboard system would be over-scoping. Gated only by
 * the existing route-level `module:inventory` permission guard, same as every other page here.
 *
 * KPI tiles are non-financial counts only (no cost/value figures) per the plan. Each tile is computed
 * from one page of its underlying cursor-paginated list endpoint (pageSize capped high enough to be
 * accurate at current data volumes) -- there is no dedicated aggregate-count endpoint for any of these
 * resources, the same documented limitation already called out for the Purchase Orders KPI bar in
 * doc.md's Known Gaps. If the catalog grows past a single page, these undercount until a real
 * aggregate endpoint is built.
 */
@Component({
  selector: 'his-inventory-dashboard-page',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [AppShellLayoutComponent, RouterLink, InventoryNavComponent, ButtonModule, SimpleChartComponent],
  template: `
    <gl-app-shell-layout>
      <div gl-sidebar-nav>
        <his-inventory-nav />
      </div>

      <div class="dashboard">
        <header class="dashboard__header">
          <div>
            <h1>Inventory Overview</h1>
            <p class="dashboard__subtitle">
              @if (username(); as username) {
                Welcome back, {{ username }}.
              } @else {
                Welcome back.
              }
            </p>
          </div>
        </header>

        @if (loadError()) {
          <div class="inventory-empty">
            <span class="inventory-empty__icon"><i class="pi pi-exclamation-triangle" aria-hidden="true"></i></span>
            <p class="inventory-empty__title">Some dashboard data couldn't be loaded</p>
            <p class="inventory-empty__subtitle">{{ loadError() }}</p>
            <p-button severity="secondary" [outlined]="true" label="Retry" (onClick)="load()" />
          </div>
        }

        <div class="inventory-kpi-grid">
          <div class="inventory-kpi-card">
            <span class="inventory-kpi-card__label">
              <span class="inventory-kpi-card__icon"><i class="pi pi-box" aria-hidden="true"></i></span>
              Active Items
            </span>
            <span class="inventory-kpi-card__value">{{ loading() ? '—' : activeItemCount() }}</span>
          </div>
          <div class="inventory-kpi-card inventory-kpi-card--danger">
            <span class="inventory-kpi-card__label">
              <span class="inventory-kpi-card__icon"><i class="pi pi-exclamation-triangle" aria-hidden="true"></i></span>
              Open Shortages
            </span>
            <span class="inventory-kpi-card__value">{{ loading() ? '—' : shortageCount() }}</span>
          </div>
          <div class="inventory-kpi-card inventory-kpi-card--warning">
            <span class="inventory-kpi-card__label">
              <span class="inventory-kpi-card__icon"><i class="pi pi-list-check" aria-hidden="true"></i></span>
              Pending Cycle Counts
            </span>
            <span class="inventory-kpi-card__value">{{ loading() ? '—' : pendingCycleCountCount() }}</span>
          </div>
          <div class="inventory-kpi-card">
            <span class="inventory-kpi-card__label">
              <span class="inventory-kpi-card__icon"><i class="pi pi-shopping-cart" aria-hidden="true"></i></span>
              POs Awaiting Approval
            </span>
            <span class="inventory-kpi-card__value">{{ loading() ? '—' : posAwaitingApprovalCount() }}</span>
          </div>
        </div>

        <div class="dashboard__section-title">Items per Category</div>

        <div class="dashboard__chart-card">
          <p class="dashboard__chart-note">
            Chart integration proof-of-concept (Phase 20) -- real active item counts per category, from the item list
            already loaded above. Full dashboard charts (consumption trends, top consumed items, stock movement) land
            in Phase 21.
          </p>
          @if (!loading() && itemsPerCategory().length > 0) {
            <div class="dashboard__chart-canvas-wrap">
              <gl-simple-chart type="bar" [data]="itemsPerCategory()" label="Active Items" ariaLabel="Active items per category" />
            </div>
          } @else if (!loading()) {
            <p class="dashboard__chart-note">No active items yet to chart.</p>
          }
        </div>

        <div class="dashboard__section-title">Quick Links</div>

        <div class="dashboard__links-grid">
          @for (link of quickLinks; track link.routerLink) {
            <a class="dashboard__link-card" [routerLink]="link.routerLink">
              <span class="dashboard__link-icon"><i [class]="'pi ' + link.icon" aria-hidden="true"></i></span>
              <span class="dashboard__link-label">{{ link.label }}</span>
              <span class="dashboard__link-description">{{ link.description }}</span>
            </a>
          }
        </div>
      </div>
    </gl-app-shell-layout>
  `,
  styleUrl: './dashboard.page.scss',
})
export class DashboardPage {
  private readonly authService = inject(AuthService);
  private readonly itemService = inject(ItemService);
  private readonly ledgerService = inject(LedgerService);
  private readonly cycleCountService = inject(CycleCountService);
  private readonly purchaseOrderService = inject(PurchaseOrderService);

  protected readonly quickLinks = QUICK_LINKS;

  protected readonly loading = signal(true);
  protected readonly loadError = signal<string | null>(null);
  protected readonly activeItemCount = signal(0);
  protected readonly itemsPerCategory = signal<SimpleChartDatum[]>([]);
  protected readonly shortageCount = signal(0);
  protected readonly pendingCycleCountCount = signal(0);
  protected readonly posAwaitingApprovalCount = signal(0);

  protected readonly username = signal<string | null>(this.authService.currentUser()?.username ?? null);

  constructor() {
    this.load();
  }

  protected load(): void {
    this.loading.set(true);
    this.loadError.set(null);

    let failures = 0;
    const finish = () => {
      this.loading.set(false);
      if (failures > 0) {
        this.loadError.set('One or more KPI tiles may be showing stale or partial data.');
      }
    };

    let remaining = 4;
    const done = () => {
      remaining -= 1;
      if (remaining === 0) {
        finish();
      }
    };

    this.itemService.list(null, null, 200).subscribe({
      next: (page) => {
        const activeItems = page.items.filter((item) => item.isActive);
        this.activeItemCount.set(activeItems.length);

        const countsByCategory = new Map<string, number>();
        for (const item of activeItems) {
          countsByCategory.set(item.categoryName, (countsByCategory.get(item.categoryName) ?? 0) + 1);
        }
        this.itemsPerCategory.set(
          Array.from(countsByCategory.entries())
            .map(([label, value]) => ({ label, value }))
            .sort((a, b) => b.value - a.value),
        );

        done();
      },
      error: () => {
        failures += 1;
        done();
      },
    });

    this.ledgerService.getWarehouseShortages(null, null).subscribe({
      next: (report) => {
        this.shortageCount.set(report.summary.totalRows);
        done();
      },
      error: () => {
        failures += 1;
        done();
      },
    });

    this.cycleCountService.list(null, 'Planned', null, null).subscribe({
      next: (planned) => {
        this.cycleCountService.list(null, 'InProgress', null, null).subscribe({
          next: (inProgress) => {
            this.pendingCycleCountCount.set(planned.items.length + inProgress.items.length);
            done();
          },
          error: () => {
            failures += 1;
            done();
          },
        });
      },
      error: () => {
        failures += 1;
        done();
      },
    });

    this.purchaseOrderService.list('Submitted', null).subscribe({
      next: (page) => {
        this.posAwaitingApprovalCount.set(page.items.length);
        done();
      },
      error: () => {
        failures += 1;
        done();
      },
    });
  }
}
