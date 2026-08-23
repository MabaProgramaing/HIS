import { ChangeDetectionStrategy, Component } from '@angular/core';
import { RouterLink, RouterLinkActive } from '@angular/router';

@Component({
  selector: 'his-inventory-nav',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [RouterLink, RouterLinkActive],
  template: `
    <nav class="inventory-nav">
      <a routerLink="/items" routerLinkActive="inventory-nav__link--active">Items</a>
      <a routerLink="/item-master-data" routerLinkActive="inventory-nav__link--active">Categories &amp; UOM</a>
      <a routerLink="/warehouses" routerLinkActive="inventory-nav__link--active">Warehouses</a>
      <a routerLink="/suppliers" routerLinkActive="inventory-nav__link--active">Suppliers</a>
      <a routerLink="/purchase-orders" routerLinkActive="inventory-nav__link--active">Purchase Orders</a>
      <a routerLink="/ledger" routerLinkActive="inventory-nav__link--active">Stock &amp; Ledger</a>
    </nav>
  `,
})
export class InventoryNavComponent {}
