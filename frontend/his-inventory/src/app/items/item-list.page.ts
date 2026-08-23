import { ChangeDetectionStrategy, Component, inject, signal } from '@angular/core';
import { Router, RouterLink } from '@angular/router';
import { AppShellLayoutComponent, ButtonComponent, InputComponent, ToastService } from '@greenland/his-shared';
import { FormsModule } from '@angular/forms';
import { EmptyStateComponent } from '../shared/empty-state.component';
import { InventoryNavComponent } from '../shared/inventory-nav.component';
import { StatusBadgeComponent } from '../shared/status-badge.component';
import { Item } from './item.models';
import { ItemService } from './item.service';

@Component({
  selector: 'his-inventory-item-list-page',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [
    AppShellLayoutComponent,
    ButtonComponent,
    InputComponent,
    FormsModule,
    RouterLink,
    InventoryNavComponent,
    EmptyStateComponent,
    StatusBadgeComponent,
  ],
  template: `
    <gl-app-shell-layout>
      <div gl-sidebar-nav>
        <his-inventory-nav />
      </div>

      <div class="item-list">
        <header class="item-list__header">
          <h1>Items</h1>
          <gl-button routerLink="/items/new">+ New Item</gl-button>
        </header>

        <div class="item-list__search">
          <gl-input
            label="Search"
            placeholder="Search by code or name..."
            [ngModel]="search()"
            (ngModelChange)="onSearchChange($event)"
          />
        </div>

        @if (!loading() && items().length === 0) {
          <his-inventory-empty-state
            icon="📦"
            title="No items found"
            subtitle="Try a different search, or create a new item to get started."
          />
        } @else {
          <div class="item-list__table-wrap">
            <table class="item-list__table">
              <thead>
                <tr>
                  <th>Code</th>
                  <th>Name</th>
                  <th>Category</th>
                  <th>UOM</th>
                  <th>Status</th>
                </tr>
              </thead>
              <tbody>
                @if (loading()) {
                  <tr><td colspan="5" class="item-list__loading">Loading...</td></tr>
                } @else {
                  @for (item of items(); track item.id) {
                    <tr (click)="edit(item)" class="item-list__row">
                      <td class="item-list__code">{{ item.code }}</td>
                      <td>{{ item.name }}</td>
                      <td>{{ item.categoryName }}</td>
                      <td>{{ item.baseUomCode }}</td>
                      <td><his-inventory-status-badge [isActive]="item.isActive" /></td>
                    </tr>
                  }
                }
              </tbody>
            </table>
          </div>

          @if (hasMore()) {
            <div class="item-list__load-more">
              <gl-button variant="secondary" [loading]="loading()" (pressed)="loadMore()">Load more</gl-button>
            </div>
          }
        }
      </div>
    </gl-app-shell-layout>
  `,
  styleUrl: './item-list.page.scss',
})
export class ItemListPage {
  private readonly itemService = inject(ItemService);
  private readonly toastService = inject(ToastService);
  private readonly router = inject(Router);

  protected readonly items = signal<Item[]>([]);
  protected readonly search = signal('');
  protected readonly loading = signal(false);
  protected readonly hasMore = signal(false);

  private nextCursor: string | null = null;
  private searchDebounce: ReturnType<typeof setTimeout> | undefined;

  constructor() {
    this.load(true);
  }

  protected onSearchChange(value: string): void {
    this.search.set(value);
    clearTimeout(this.searchDebounce);
    this.searchDebounce = setTimeout(() => this.load(true), 300);
  }

  protected loadMore(): void {
    this.load(false);
  }

  protected edit(item: Item): void {
    this.router.navigate(['/items', item.id]);
  }

  private load(reset: boolean): void {
    if (reset) {
      this.nextCursor = null;
      this.items.set([]);
    }

    this.loading.set(true);

    this.itemService.list(this.search() || null, this.nextCursor).subscribe({
      next: (page) => {
        this.items.update((current) => [...current, ...page.items]);
        this.nextCursor = page.nextCursor;
        this.hasMore.set(page.hasMore);
        this.loading.set(false);
      },
      error: () => {
        this.toastService.error('Failed to load items.');
        this.loading.set(false);
      },
    });
  }
}
