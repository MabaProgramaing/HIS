import { ChangeDetectionStrategy, Component, inject, signal } from '@angular/core';
import { ActivatedRoute, RouterLink } from '@angular/router';
import { FormBuilder, ReactiveFormsModule, Validators } from '@angular/forms';
import { AppShellLayoutComponent, ConfirmDialogService, PermissionService, ToastService } from '@greenland/his-shared';
import { TranslateService, TranslatePipe } from '@ngx-translate/core';
import { ButtonModule } from 'primeng/button';
import { CardModule } from 'primeng/card';
import { CheckboxModule } from 'primeng/checkbox';
import { InputTextModule } from 'primeng/inputtext';
import { SelectModule } from 'primeng/select';
import { TableModule } from 'primeng/table';
import { TagModule } from 'primeng/tag';
import { InventoryNavComponent } from '../shared/inventory-nav.component';
import { Item } from '../items/item.models';
import { ItemService } from '../items/item.service';
import { SupplierItem } from './supplier-item.models';
import { SupplierService } from './supplier.service';

/** P50: the supplier's item catalog (spec §35) — part numbers, pack sizes, lead times, prices. */
@Component({
  selector: 'his-inventory-supplier-catalog-page',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [
    AppShellLayoutComponent,
    RouterLink,
    ReactiveFormsModule,
    InventoryNavComponent,
    ButtonModule,
    CardModule,
    CheckboxModule,
    InputTextModule,
    SelectModule,
    TableModule,
    TagModule,
    TranslatePipe,
  ],
  template: `
    <gl-app-shell-layout>
      <div gl-sidebar-nav>
        <his-inventory-nav />
      </div>

      <div class="supplier-catalog">
        <p-button
          severity="secondary"
          [text]="true"
          icon="pi pi-arrow-left"
          [label]="'nav.suppliers' | translate"
          routerLink="/suppliers"
        />
        <h1>{{ 'supplierItems.title' | translate }}</h1>

        @if (canWrite) {
          <p-card>
            <form [formGroup]="form" (ngSubmit)="add()" class="supplier-catalog__form">
              <label class="supplier-catalog__field" for="sc-item">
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
              <label class="supplier-catalog__field">
                {{ 'supplierItems.partNumber' | translate }}
                <input pInputText formControlName="supplierPartNumber" />
              </label>
              <label class="supplier-catalog__field">
                {{ 'supplierItems.packSize' | translate }}
                <input pInputText type="number" step="0.0001" formControlName="packSize" />
              </label>
              <label class="supplier-catalog__field">
                {{ 'supplierItems.leadTimeDays' | translate }}
                <input pInputText type="number" formControlName="leadTimeDays" />
              </label>
              <label class="supplier-catalog__field">
                {{ 'supplierItems.moq' | translate }}
                <input pInputText type="number" step="0.0001" formControlName="minimumOrderQuantity" />
              </label>
              <label class="supplier-catalog__field">
                {{ 'supplierItems.lastPrice' | translate }}
                <input pInputText type="number" step="0.0001" formControlName="lastPrice" />
              </label>
              <label class="supplier-catalog__field">
                {{ 'supplierItems.currency' | translate }}
                <input pInputText maxlength="3" formControlName="currency" />
              </label>
              <label class="supplier-catalog__checkbox" for="sc-preferred">
                <p-checkbox inputId="sc-preferred" formControlName="isPreferred" [binary]="true" />
                {{ 'supplierItems.preferred' | translate }}
              </label>
              <p-button type="submit" [disabled]="form.invalid" icon="pi pi-plus" [label]="'supplierItems.add' | translate" />
            </form>
          </p-card>
        }

        <p-card>
          <p-table [value]="catalog()" dataKey="id" styleClass="inventory-table">
            <ng-template #header>
              <tr>
                <th>{{ 'supplierItems.item' | translate }}</th>
                <th>{{ 'supplierItems.partNumber' | translate }}</th>
                <th>{{ 'supplierItems.packSize' | translate }}</th>
                <th>{{ 'supplierItems.leadTimeDays' | translate }}</th>
                <th>{{ 'supplierItems.moq' | translate }}</th>
                <th>{{ 'supplierItems.lastPrice' | translate }}</th>
                <th>{{ 'supplierItems.preferred' | translate }}</th>
                <th></th>
              </tr>
            </ng-template>
            <ng-template #body let-row>
              <tr>
                <td>{{ row.itemCode }} — {{ row.itemName }}</td>
                <td>{{ row.supplierPartNumber || '—' }}</td>
                <td>{{ row.packSize ?? '—' }}</td>
                <td>{{ row.leadTimeDays ?? '—' }}</td>
                <td>{{ row.minimumOrderQuantity ?? '—' }}</td>
                <td>{{ row.lastPrice !== null ? row.lastPrice + ' ' + (row.currency || '') : '—' }}</td>
                <td>
                  @if (row.isPreferred) {
                    <p-tag severity="success" [value]="'supplierItems.preferred' | translate" />
                  }
                </td>
                <td>
                  @if (canWrite) {
                    <p-button severity="danger" [text]="true" icon="pi pi-trash" (onClick)="remove(row)" />
                  }
                </td>
              </tr>
            </ng-template>
            <ng-template #emptymessage>
              <tr>
                <td colspan="8">
                  <div class="inventory-empty">
                    <span class="inventory-empty__icon"><i class="pi pi-truck" aria-hidden="true"></i></span>
                    <p class="inventory-empty__title">{{ 'supplierItems.emptyTitle' | translate }}</p>
                    <p class="inventory-empty__subtitle">{{ 'supplierItems.emptySubtitle' | translate }}</p>
                  </div>
                </td>
              </tr>
            </ng-template>
          </p-table>
        </p-card>
      </div>
    </gl-app-shell-layout>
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
