import { ChangeDetectionStrategy, Component, computed, inject, signal } from '@angular/core';
import { Router, RouterLink } from '@angular/router';
import {LanguageService, LocalizedNamePipe, PermissionService} from '@greenland/his-shared';
import { FormsModule } from '@angular/forms';
import { TranslateService, TranslatePipe } from '@ngx-translate/core';
import { ButtonModule } from 'primeng/button';
import { IconFieldModule } from 'primeng/iconfield';
import { InputIconModule } from 'primeng/inputicon';
import { InputTextModule } from 'primeng/inputtext';
import { MultiSelectModule } from 'primeng/multiselect';
import { TableModule } from 'primeng/table';
import { TagModule } from 'primeng/tag';
import { InventoryPageComponent } from '../shared/inventory-page.component';
import { InventoryListPageComponent } from '../shared/inventory-list-page.component';
import { ListExportRequest } from '../shared/list-export.service';
import { ClickableRowDirective } from '../shared/clickable-row.directive';
import { AdjustStockDrawerComponent } from '../shared/adjust-stock-drawer.component';
import { WarehouseService } from '../warehouses/warehouse.service';
import { Warehouse } from '../warehouses/warehouse.models';
import { Item, ItemTag } from './item.models';
import { ItemService } from './item.service';

@Component({
  selector: 'his-inventory-item-list-page',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [
    ClickableRowDirective,
    AdjustStockDrawerComponent,
    FormsModule,
    RouterLink,
    InventoryPageComponent,
    InventoryListPageComponent,
    ButtonModule,
    InputTextModule,
    IconFieldModule,
    InputIconModule,
    MultiSelectModule,
    TableModule,
    TagModule,
    TranslatePipe,
    LocalizedNamePipe,
  ],
  template: `
    <his-inventory-page [title]="'items.list.title' | translate"
      [subtitle]="'items.list.subtitle' | translate"
    >
      @if (permissionService.hasPermission('inventory:items:write')) {
            <p-button
          actions icon="pi pi-plus" [label]="'items.list.newButton' | translate" routerLink="/items/new" />
          }

      <his-inventory-list-page
        [loading]="loading()"
        [resultCount]="items().length"
        [hasMore]="hasMore()"
        [error]="loadError()"
        [filterSummary]="filterSummary()"
        [exportRequest]="exportRequest()"
        (loadMore)="loadMore()"
        (retry)="reload()"
        (clearFilters)="clearFilters()"
      >
        <ng-container filters>
          <p-iconfield class="item-list__search">
            <p-inputicon styleClass="pi pi-search" />
            <input
              pInputText
              type="text"
              [placeholder]="'items.list.searchPlaceholder' | translate"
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
            [placeholder]="'items.list.tagFilterPlaceholder' | translate"
            [filter]="true"
            [ngModel]="selectedTagIds()"
            (ngModelChange)="onTagFilterChange($event)"
          >
            <ng-template #item let-option>{{ option.name | localizedName: option.arabicName }}</ng-template>
          </p-multiselect>
        </ng-container>

        <p-table
            [value]="items()"
            [loading]="loading()"
            dataKey="id"
            styleClass="inventory-table"
            [rowHover]="true"
          >
            <ng-template #header>
              <tr>
                <th>{{ 'items.list.columnCode' | translate }}</th>
                <th>{{ 'items.list.columnName' | translate }}</th>
                <th>{{ 'items.list.columnCategory' | translate }}</th>
                <th>{{ 'items.list.columnUom' | translate }}</th>
                <th>{{ 'items.list.columnTags' | translate }}</th>
                <th>{{ 'common.status' | translate }}</th>
                <th></th>
              </tr>
            </ng-template>
            <ng-template #body let-item>
              <tr (click)="open(item)" hisInventoryClickableRow (rowActivate)="open(item)" class="item-list__row">
                <td class="item-list__code">{{ item.code }}</td>
                <td>
                  <div [class.gl-rtl-field]="isArabic()">{{ item.name | localizedName: item.arabicName }}</div>
                  @if (item.barcode || secondaryName(item)) {
                    <div class="item-list__meta">
                      @if (item.barcode) {
                        <span>{{ 'items.list.barcodeLabel' | translate }} {{ item.barcode }}</span>
                      }
                      @if (item.barcode && secondaryName(item)) {
                        <span aria-hidden="true"> &middot; </span>
                      }
                      @if (secondaryName(item); as secondary) {
                        <span [class.gl-rtl-field]="!isArabic()">{{ secondary }}</span>
                      }
                    </div>
                  }
                </td>
                <td>{{ item.categoryName | localizedName: item.categoryArabicName }}</td>
                <td>{{ item.baseUomCode }}</td>
                <td>
                  @if (item.tags.length > 0) {
                    <div class="item-list__tags">
                      @for (tag of item.tags; track tag.id) {
                        <p-tag severity="info" [value]="tag.name | localizedName: tag.arabicName" />
                      }
                    </div>
                  } @else {
                    <span class="item-list__no-tags">{{ 'items.list.noTags' | translate }}</span>
                  }
                </td>
                <td>
                  <p-tag
                    [severity]="item.isActive ? 'success' : 'secondary'"
                    [value]="item.isActive ? ('common.active' | translate) : ('common.inactive' | translate)"
                  />
                </td>
                <td>
                  <p-button
                    severity="secondary"
                    [text]="true"
                    size="small"
                    icon="pi pi-pencil"
                    [label]="'items.list.edit' | translate"
                    (onClick)="editFrom(item, $event)"
                  />
                  <p-button
                    severity="secondary"
                    [text]="true"
                    size="small"
                    icon="pi pi-sliders-h"
                    [label]="'items.list.adjustStock' | translate"
                    (onClick)="adjustStock(item, $event)"
                  />
                </td>
              </tr>
            </ng-template>
            <ng-template #emptymessage>
              <tr>
                <td colspan="7">
                  <div class="inventory-empty">
                    <span class="inventory-empty__icon"><i class="pi pi-inbox" aria-hidden="true"></i></span>
                    <p class="inventory-empty__title">{{ 'items.list.emptyTitle' | translate }}</p>
                    <p class="inventory-empty__subtitle">{{ 'items.list.emptySubtitle' | translate }}</p>
                  </div>
                </td>
              </tr>
            </ng-template>
        </p-table>
      </his-inventory-list-page>
    </his-inventory-page>

    <his-inventory-adjust-stock-drawer
      [(visible)]="adjustDrawerOpen"
      [item]="adjustTarget()"
      [warehouses]="warehouseOptions()"
      (posted)="onAdjustmentPosted()"
    />
  `,
  styleUrl: './item-list.page.scss',
})
export class ItemListPage {
  private readonly itemService = inject(ItemService);
  private readonly warehouseService = inject(WarehouseService);
  private readonly router = inject(Router);
  private readonly translate = inject(TranslateService);
  private readonly languageService = inject(LanguageService);
  protected readonly permissionService = inject(PermissionService);

  protected readonly isArabic = computed(() => this.languageService.language() === 'ar');

  /** The name shown as a secondary line: the one the primary line isn't already showing. */
  protected secondaryName(item: Item): string | null {
    if (!item.arabicName) {
      return null;
    }
    return this.isArabic() ? item.name : item.arabicName;
  }

  protected readonly items = signal<Item[]>([]);
  protected readonly tags = signal<ItemTag[]>([]);
  protected readonly search = signal('');
  protected readonly selectedTagIds = signal<string[]>([]);
  protected readonly loading = signal(false);
  protected readonly hasMore = signal(false);

  /**
   * Set when a load fails, so the list can say so in place of the table. Previously this was a
   * toast: it vanished after a few seconds and left an empty table behind, which reads exactly like
   * "this warehouse has no items" -- the one meaning it must never be confused with.
   */
  protected readonly loadError = signal<string | null>(null);

  private nextCursor: string | null = null;
  private searchDebounce: ReturnType<typeof setTimeout> | undefined;

  /** The same list and filters the page loads, for the frame's Export CSV. */
  protected readonly exportRequest = computed<ListExportRequest>(() => ({
    path: '/inventory/items',
    name: 'items',
    params: { search: this.search() || undefined, tagIds: this.selectedTagIds().length ? this.selectedTagIds() : undefined },
  }));

  constructor() {
    this.itemService.listTags().subscribe((tags) => this.tags.set(tags));

    // Loaded up front rather than when the drawer opens: the adjustment is meant to feel immediate,
    // and a select that populates a beat late invites picking the wrong warehouse.
    this.warehouseService.list().subscribe((warehouses: Warehouse[]) =>
      this.warehouseOptions.set(warehouses.map((w) => ({ label: `${w.code} — ${w.name}`, value: w.id }))),
    );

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

  /** A row opens the item's 360 (HIS-064); editing the master data is its own button. */
  protected open(item: Item): void {
    this.router.navigate(['/items', item.id, '360']);
  }

  protected edit(item: Item): void {
    this.router.navigate(['/items', item.id]);
  }

  protected editFrom(item: Item, event: Event): void {
    event.stopPropagation();
    this.edit(item);
  }

  /**
   * Opens the adjustment beside the list instead of navigating to /ledger. Stock corrections come
   * in runs -- someone walks a shelf fixing what they find -- and the old round trip threw away the
   * scroll position, the filters and the place in the list on every single one.
   */
  protected adjustStock(item: Item, event: Event): void {
    event.stopPropagation();
    this.adjustTarget.set({ id: item.id, code: item.code, name: item.name });
    this.adjustDrawerOpen.set(true);
  }

  protected onAdjustmentPosted(): void {
    // The quantities on screen are now stale for the adjusted row, so re-read the current page.
    this.load(true);
  }

  protected readonly adjustDrawerOpen = signal(false);
  protected readonly adjustTarget = signal<{ id: string; code: string; name: string } | null>(null);
  protected readonly warehouseOptions = signal<{ label: string; value: string }[]>([]);

  /**
   * What is currently narrowing the list, in words. Shown as chips beside the result count so a
   * short list is explicable at a glance rather than only by re-reading every control.
   */
  protected readonly filterSummary = computed(() => {
    const chips: string[] = [];

    if (this.search()) {
      chips.push(`${this.translate.instant('common.search')}: ${this.search()}`);
    }

    const tagCount = this.selectedTagIds().length;
    if (tagCount > 0) {
      chips.push(`${this.translate.instant('items.list.tagFilterPlaceholder')} (${tagCount})`);
    }

    return chips;
  });

  protected clearFilters(): void {
    this.search.set('');
    this.selectedTagIds.set([]);
    this.load(true);
  }

  protected reload(): void {
    this.load(true);
  }

  private load(reset: boolean): void {
    if (reset) {
      this.nextCursor = null;
      this.items.set([]);
    }

    this.loading.set(true);
    this.loadError.set(null);

    this.itemService.list(this.search() || null, this.nextCursor, 20, this.selectedTagIds()).subscribe({
      next: (page) => {
        this.items.update((current) => [...current, ...page.items]);
        this.nextCursor = page.nextCursor;
        this.hasMore.set(page.hasMore);
        this.loading.set(false);
      },
      error: () => {
        // Rendered in place of the table by the list template, with a retry, rather than thrown at
        // a toast that leaves the screen looking like an empty catalogue.
        this.loadError.set(this.translate.instant('items.list.loadError'));
        this.loading.set(false);
      },
    });
  }
}
