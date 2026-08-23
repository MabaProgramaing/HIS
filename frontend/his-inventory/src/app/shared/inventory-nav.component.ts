import { ChangeDetectionStrategy, Component } from '@angular/core';
import { RouterLink, RouterLinkActive } from '@angular/router';

@Component({
  selector: 'his-inventory-nav',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [RouterLink, RouterLinkActive],
  template: `
    <nav class="inventory-nav">
      <a class="inventory-nav__link" routerLink="/items" routerLinkActive="inventory-nav__link--active">
        <span class="inventory-nav__icon" aria-hidden="true">📦</span>
        <span class="inventory-nav__label">Items</span>
      </a>
      <a class="inventory-nav__link" routerLink="/item-master-data" routerLinkActive="inventory-nav__link--active">
        <span class="inventory-nav__icon" aria-hidden="true">🏷️</span>
        <span class="inventory-nav__label">Categories &amp; UOM</span>
      </a>
      <a class="inventory-nav__link" routerLink="/warehouses" routerLinkActive="inventory-nav__link--active">
        <span class="inventory-nav__icon" aria-hidden="true">🏬</span>
        <span class="inventory-nav__label">Warehouses</span>
      </a>
      <a class="inventory-nav__link" routerLink="/suppliers" routerLinkActive="inventory-nav__link--active">
        <span class="inventory-nav__icon" aria-hidden="true">🚚</span>
        <span class="inventory-nav__label">Suppliers</span>
      </a>
      <a class="inventory-nav__link" routerLink="/purchase-orders" routerLinkActive="inventory-nav__link--active">
        <span class="inventory-nav__icon" aria-hidden="true">🧾</span>
        <span class="inventory-nav__label">Purchase Orders</span>
      </a>
      <a class="inventory-nav__link" routerLink="/ledger" routerLinkActive="inventory-nav__link--active">
        <span class="inventory-nav__icon" aria-hidden="true">📊</span>
        <span class="inventory-nav__label">Stock &amp; Ledger</span>
      </a>
    </nav>
  `,
  styleUrl: './inventory-nav.component.scss',
})
export class InventoryNavComponent {}
