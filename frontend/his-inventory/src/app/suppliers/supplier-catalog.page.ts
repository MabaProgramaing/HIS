import { ChangeDetectionStrategy, Component, computed, inject, signal } from '@angular/core';
import { ActivatedRoute, RouterLink } from '@angular/router';
import { FormBuilder, ReactiveFormsModule, Validators } from '@angular/forms';
import {
  ConfirmDialogService,
  DataTableCellDirective,
  DataTableComponent,
  PermissionService,
  ToastService,
  type DataTableColumn,
} from '@greenland/his-shared';
import { TranslateService, TranslatePipe } from '@ngx-translate/core';
import { ButtonModule } from 'primeng/button';
import { CardModule } from 'primeng/card';
import { CheckboxModule } from 'primeng/checkbox';
import { InputTextModule } from 'primeng/inputtext';
import { SelectModule } from 'primeng/select';
import { TagModule } from 'primeng/tag';
import { InventoryPageComponent } from '../shared/inventory-page.component';
import { Item } from '../items/item.models';
import { ItemService } from '../items/item.service';
import { SupplierItem } from './supplier-item.models';
import { SupplierService } from './supplier.service';

/** P50: the supplier's item catalog (spec §35) — part numbers, pack sizes, lead times, prices. */
@Component({
  selector: 'his-inventory-supplier-catalog-page',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [
    RouterLink,
    ReactiveFormsModule,
    InventoryPageComponent,
    DataTableCellDirective,
    DataTableComponent,
    ButtonModule,
    CardModule,
    CheckboxModule,
    InputTextModule,
    SelectModule,
    TagModule,
    TranslatePipe,
  ],
  template: `
    <his-inventory-page bare>
      <div class="supplier-catalog">
        <p-button
          severity="secondary"
          [text]="true"
          icon="pi pi-arrow-left"
          [label]="'nav.suppliers' | translate"
          routerLink="/suppliers"
        />

        @if (canWrite) {
          <p-card>
            <form [formGroup]="form" (ngSubmit)="add()" class="supplier-catalog__form">
              <label class="inventory-field" for="sc-item">
                {{ 'supplierItems.item' | translate }}
                <p-select
                  inputId="sc-item"
                  formControlName="itemId"
                  [options]="items()"
                  optionLabel="code"
                  optionValue="id"
                  filter="true"
                  filterBy="code,name"
                  [placeholder]="'items.list.searchPlaceholder' | translate"
                />
              </label>
              <label class="inventory-field">
                {{ 'supplierItems.partNumber' | translate }}
                <input pInputText formControlName="supplierPartNumber" />
              </label>
              <label class="inventory-field">
                {{ 'supplierItems.packSize' | translate }}
                <input pInputText type="number" step="0.0001" formControlName="packSize" />
              </label>
              <label class="inventory-field">
                {{ 'supplierItems.leadTimeDays' | translate }}
                <input pInputText type="number" formControlName="leadTimeDays" />
              </label>
              <label class="inventory-field">
                {{ 'supplierItems.moq' | translate }}
                <input pInputText type="number" step="0.0001" formControlName="minimumOrderQuantity" />
              </label>
              <label class="inventory-field">
                {{ 'supplierItems.lastPrice' | translate }}
                <input pInputText type="number" step="0.0001" formControlName="lastPrice" />
              </label>
              <label class="inventory-field">
                {{ 'supplierItems.currency' | translate }}
                <input pInputText maxlength="3" formControlName="currency" />
              </label>
              <label class="inventory-checkbox" for="sc-preferred">
                <p-checkbox inputId="sc-preferred" formControlName="isPreferred" [binary]="true" />
                {{ 'supplierItems.preferred' | translate }}
              </label>
              <p-button type="submit" [disabled]="form.invalid" icon="pi pi-plus" [label]="'supplierItems.add' | translate" />
            </form>
          </p-card>
        }

        <gl-data-table
          [items]="catalog()"
          [columns]="columns()"
          [lazy]="false"
          [rowKey]="'id'"
          [title]="'supplierItems.title' | translate"
          [deletable]="canWrite"
          (delete)="remove($event)"
        >
          <ng-template glCell="preferred" let-row>
            @if (row.isPreferred) {
              <p-tag severity="success" [value]="'supplierItems.preferred' | translate" />
            }
          </ng-template>
        </gl-data-table>
      </div>
    </his-inventory-page>
  `,
})
export class SupplierCatalogPage {
  private readonly supplierService = inject(SupplierService);
  private readonly itemService = inject(ItemService);
  private readonly route = inject(ActivatedRoute);
  private readonly toastService = inject(ToastService);
  private readonly confirmDialogService = inject(ConfirmDialogService);
  private readonly translate = inject(TranslateService);
  private readonly formBuilder = inject(FormBuilder);
  private readonly permissionService = inject(PermissionService);

  protected readonly canWrite = this.permissionService.hasPermission('inventory:supplier-items:write');
  protected readonly catalog = signal<SupplierItem[]>([]);
  protected readonly items = signal<Item[]>([]);

  protected readonly columns = computed<DataTableColumn<SupplierItem>[]>(() => {
    this.translate.currentLang();
    return [
      { key: 'item', header: this.translate.instant('supplierItems.item'), alwaysVisible: true, cell: (row) => `${row.itemCode} — ${row.itemName}` },
      { key: 'partNumber', header: this.translate.instant('supplierItems.partNumber'), cell: (row) => row.supplierPartNumber || '—' },
      { key: 'packSize', header: this.translate.instant('supplierItems.packSize'), cell: (row) => (row.packSize ?? '—').toString() },
      { key: 'leadTimeDays', header: this.translate.instant('supplierItems.leadTimeDays'), cell: (row) => (row.leadTimeDays ?? '—').toString() },
      { key: 'moq', header: this.translate.instant('supplierItems.moq'), cell: (row) => (row.minimumOrderQuantity ?? '—').toString() },
      {
        key: 'lastPrice',
        header: this.translate.instant('supplierItems.lastPrice'),
        cell: (row) => (row.lastPrice !== null ? `${row.lastPrice} ${row.currency || ''}` : '—'),
      },
      { key: 'preferred', header: this.translate.instant('supplierItems.preferred'), exportable: false },
    ];
  });
  private readonly supplierId = this.route.snapshot.paramMap.get('id') ?? '';

  protected readonly form = this.formBuilder.nonNullable.group({
    itemId: [null as string | null, Validators.required],
    supplierPartNumber: [''],
    packSize: [null as number | null],
    leadTimeDays: [null as number | null],
    minimumOrderQuantity: [null as number | null],
    lastPrice: [null as number | null],
    currency: [''],
    isPreferred: [false],
  });

  constructor() {
    this.load();
    this.itemService.list(null, null).subscribe((page) => this.items.set([...page.items]));
  }

  private load(): void {
    this.supplierService.listCatalog(this.supplierId).subscribe((list) => this.catalog.set(list));
  }

  protected add(): void {
    if (this.form.invalid) {
      return;
    }
    const v = this.form.getRawValue();
    if (!v.itemId) {
      return;
    }
    this.supplierService
      .addCatalogItem(
        {
          supplierId: this.supplierId,
          itemId: v.itemId,
          supplierPartNumber: v.supplierPartNumber || null,
          packSize: v.packSize,
          leadTimeDays: v.leadTimeDays,
          minimumOrderQuantity: v.minimumOrderQuantity,
          lastPrice: v.lastPrice,
          currency: v.currency || null,
          isApproved: true,
          isPreferred: v.isPreferred,
        },
        crypto.randomUUID(),
      )
      .subscribe({
        next: () => {
          this.toastService.success(this.translate.instant('supplierItems.addedToast'));
          this.form.reset({ isPreferred: false });
          this.load();
        },
        error: () => this.toastService.error(this.translate.instant('supplierItems.saveError')),
      });
  }

  protected async remove(row: SupplierItem): Promise<void> {
    const confirmed = await this.confirmDialogService.confirm({
      title: this.translate.instant('supplierItems.removeConfirmTitle'),
      message: this.translate.instant('supplierItems.removeConfirmMessage'),
      confirmLabel: this.translate.instant('common.delete'),
      variant: 'danger',
    });
    if (!confirmed) {
      return;
    }
    this.supplierService.removeCatalogItem(row.id).subscribe({
      next: () => {
        this.toastService.success(this.translate.instant('supplierItems.removedToast'));
        this.load();
      },
      error: () => this.toastService.error(this.translate.instant('supplierItems.saveError')),
    });
  }
}
