import { ChangeDetectionStrategy, Component } from '@angular/core';
import { ModuleNavComponent, ModuleNavItem } from '@greenland/his-shared';

@Component({
  selector: 'his-inventory-nav',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [ModuleNavComponent],
  template: `<gl-module-nav [items]="items" />`,
})
export class InventoryNavComponent {
  protected readonly items: ModuleNavItem[] = [
    { label: 'Dashboard', icon: 'pi-home', routerLink: '/dashboard' },
    { label: 'Items', icon: 'pi-box', routerLink: '/items' },
    { label: 'Categories & UOM', icon: 'pi-tags', routerLink: '/item-master-data' },
    { label: 'Warehouses', icon: 'pi-warehouse', routerLink: '/warehouses' },
    { label: 'Suppliers', icon: 'pi-truck', routerLink: '/suppliers' },
    { label: 'Purchase Orders', icon: 'pi-shopping-cart', routerLink: '/purchase-orders' },
    { label: 'Goods Receipts', icon: 'pi-inbox', routerLink: '/goods-receipts' },
    { label: 'Warehouse Transfers', icon: 'pi-arrow-right-arrow-left', routerLink: '/warehouse-transfers' },
    { label: 'Cycle Counts', icon: 'pi-list-check', routerLink: '/cycle-counts' },
    { label: 'Issues', icon: 'pi-arrow-up-right', routerLink: '/issues' },
    { label: 'Stock Overview', icon: 'pi-chart-bar', routerLink: '/stock-overview' },
    { label: 'Warehouse Shortages', icon: 'pi-exclamation-triangle', routerLink: '/warehouse-shortages' },
    { label: 'Expiring Stock', icon: 'pi-calendar-times', routerLink: '/expiring-stock' },
    { label: 'Stock Valuation', icon: 'pi-wallet', routerLink: '/stock-valuation' },
    { label: 'Ledger', icon: 'pi-book', routerLink: '/ledger' },
    { label: 'Activity Log', icon: 'pi-history', routerLink: '/audit-log' },
  ];
}
