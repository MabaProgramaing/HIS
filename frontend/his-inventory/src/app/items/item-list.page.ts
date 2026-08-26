import { ChangeDetectionStrategy, Component, inject, signal } from '@angular/core';
import { Router, RouterLink } from '@angular/router';
import { AppShellLayoutComponent, PermissionService, ToastService } from '@greenland/his-shared';
import { FormsModule } from '@angular/forms';
import { ButtonModule } from 'primeng/button';
import { IconFieldModule } from 'primeng/iconfield';
import { InputIconModule } from 'primeng/inputicon';
import { InputTextModule } from 'primeng/inputtext';
import { MultiSelectModule } from 'primeng/multiselect';
import { TableModule } from 'primeng/table';
import { TagModule } from 'primeng/tag';
import { InventoryNavComponent } from '../shared/inventory-nav.component';
import { Item, ItemTag } from './item.models';
import { ItemService } from './item.service';

@Component({
  selector: 'his-inventory-item-list-page',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [
    AppShellLayoutComponent,
    FormsModule,
    RouterLink,
    InventoryNavComponent,
    ButtonModule,
    InputTextModule,
    IconFieldModule,
    InputIconModule,
    MultiSelectModule,
    TableModule,
    TagModule,
  ],
  template: `
    <gl-app-shell-layout>
      <div gl-sidebar-nav>
        <his-inventory-nav />
      </div>

      <div class="item-list">
        <header class="item-list__header">
          <div>
            <h1>Items</h1>
            <p class="item-list__subtitle">Manage the item master used across warehouses and purchase orders.</p>
          </div>
          @if (permissionService.hasPermission('inventory:items:write')) {
            <p-button icon="pi pi-plus" label="New Item" routerLink="/items/new" />
          }
        </header>

        <div class="item-list__toolbar">
          <p-iconfield class="item-list__search">
            <p-inputicon styleClass="pi pi-search" />
            <input
              pInputText
              type="text"
              placeholder="Search by code or name..."
              [ngModel]="search()"
              (ngModelChange)="onSearchChange($event)"
            />
          </p-iconfield>

          <p-multiselect
            class="item-list__tag-filter"
            [options]="tags()"
            optionLabel="name"
            optionValue="id"
            display="chip"
            placeholder="Filter by tag"
            [filter]="true"
            [ngModel]="selectedTagIds()"
            (ngModelChange)="onTagFilterChange($event)"
          />
        </div>

        <div class="item-list__card">
          <p-table
            [value]="items()"
            [loading]="loading()"
            dataKey="id"
            styleClass="inventory-table"
            [rowHover]="true"
          >
            <ng-template #header>
              <tr>
                <th>Code</th>
                <th>Name</th>
                <th>Category</th>
                <th>UOM</th>
                <th>Tags</th>
                <th>Status</th>
                <th></th>
              </tr>
            </ng-template>
            <ng-template #body let-item>
              <tr (click)="edit(item)" class="item-list__row">
                <td class="item-list__code">{{ item.code }}</td>
                <td>
                  <div>{{ item.name }}</div>
                  @if (item.barcode || item.arabicName) {
                    <div class="item-list__meta">
                      @if (item.barcode) {
                        <span>Barcode: {{ item.barcode }}</span>
                      }
                      @if (item.barcode && item.arabicName) {
                        <span aria-hidden="true"> &middot; </span>
                      }
                      @if (item.arabicName) {
                        <span class="gl-rtl-field">{{ item.arabicName }}</span>
                      }
                    </div>
                  }
                </td>
                <td>{{ item.categoryName }}</td>
                <td>{{ item.baseUomCode }}</td>
                <td>
                  @if (item.tags.length > 0) {
                    <div class="item-list__tags">
                      @for (tag of item.tags; track tag.id) {
                        <span class="inventory-badge inventory-badge--info">{{ tag.name }}</span>
                      }
                    </div>
                  } @else {
                    <span class="item-list__no-tags">—</span>
                  }
                </td>
                <td>
                  <p-tag [severity]="item.isActive ? 'success' : 'secondary'" [value]="item.isActive ? 'Active' : 'Inactive'" />
                </td>
                <td>
                  <p-button
                    severity="secondary"
                    [text]="true"
                    size="small"
                    icon="pi pi-sliders-h"
                    label="Adjust Stock"
                    (onClick)="adjustStock(item, $event)"
                  />
                </td>
              </tr>
            </ng-template>
            <ng-template #emptymessage>
              <tr>
                <td colspan="7">
                  <div class="item-list__empty">
                    <span class="inventory-empty__icon"><i class="pi pi-inbox" aria-hidden="true"></i></span>
                    <p class="inventory-empty__title">No items found</p>
                    <p class="inventory-empty__subtitle">Try a different search, or create a new item to get started.</p>
                  </div>
                </td>
              </tr>
            </ng-template>
          </p-table>
        </div>

        @if (hasMore()) {
          <div class="item-list__load-more">
            <p-button
              severity="secondary"
              [outlined]="true"
              [loading]="loading()"
              label="Load more"
              (onClick)="loadMore()"
            />
          </div>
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
  protected readonly permissionService = inject(PermissionService);

  protected readonly items = signal<Item[]>([]);
  protected readonly tags = signal<ItemTag[]>([]);
  protected readonly search = signal('');
  protected readonly selectedTagIds = signal<string[]>([]);
  protected readonly loading = signal(false);
  protected readonly hasMore = signal(false);

  private nextCursor: string | null = null;
  private searchDebounce: ReturnType<typeof setTimeout> | undefined;

  constructor() {
    this.itemService.listTags().subscribe((tags) => this.tags.set(tags));
    this.load(true);
  }

  protected onSearchChange(value: string): void {
    this.search.set(value);
    clearTimeout(this.searchDebounce);
    this.searchDebounce = setTimeout(() => this.load(true), 300);
  }

  protected onTagFilterChange(tagIds: string[]): void {
    this.selectedTagIds.set(tagIds);
    this.load(true);
  }

  protected loadMore(): void {
    this.load(false);
  }

  protected edit(item: Item): void {
    this.router.navigate(['/items', item.id]);
  }

  protected adjustStock(item: Item, event: Event): void {
    event.stopPropagation();
    this.router.navigate(['/ledger'], { queryParams: { itemId: item.id } });
  }

  private load(reset: boolean): void {
    if (reset) {
      this.nextCursor = null;
      this.items.set([]);
    }

    this.loading.set(true);

    this.itemService.list(this.search() || null, this.nextCursor, 20, this.selectedTagIds()).subscribe({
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
