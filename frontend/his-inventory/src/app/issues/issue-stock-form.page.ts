import { ChangeDetectionStrategy, Component, computed, inject, signal } from '@angular/core';
import { Router, RouterLink } from '@angular/router';
import { FormBuilder, ReactiveFormsModule, Validators } from '@angular/forms';
import { AppShellLayoutComponent, LanguageService, PermissionService, ToastService } from '@greenland/his-shared';
import { TranslateService, TranslatePipe } from '@ngx-translate/core';
import { ButtonModule } from 'primeng/button';
import { DatePickerModule } from 'primeng/datepicker';
import { InputTextModule } from 'primeng/inputtext';
import { SelectModule } from 'primeng/select';
import { InventoryNavComponent } from '../shared/inventory-nav.component';
import { Item } from '../items/item.models';
import { ItemService } from '../items/item.service';
import { Warehouse } from '../warehouses/warehouse.models';
import { WarehouseService } from '../warehouses/warehouse.service';
import { LedgerService } from '../ledger/ledger.service';

/**
 * A purpose-built alternative to the generic "Post Transaction" dialog on the Stock & Ledger page,
 * specifically for issuing stock out to a department/requester. Posts through the same
 * PostInventoryTransactionCommand (Type hardcoded to 'Issue') -- there is no separate issue command,
 * since the generic command already carries every field an issue needs. What's different here is the
 * UX: item/warehouse/quantity plus a structured "Department" destination and "Reason" framed for a
 * store-keeper's actual task instead of a generic reason-code form, with the current on-hand balance
 * shown inline before submit.
 *
 * "Who consumed what/where/when/by whom": item, quantity, and source warehouse are captured via the
 * fields above; destination department is captured structurally via destinationWarehouseId (a real FK
 * to a DepartmentalStore-type warehouse, filterable/reportable -- see issues-list.page.ts), with the
 * free-text "Notes" field kept as an optional secondary fallback for anything the structured picker
 * can't express. Lot/expiry are captured when the item requires tracking, so a specific batch's
 * consumption can be traced the same way receipts already can.
 */
@Component({
  selector: 'his-inventory-issue-stock-form-page',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [
    AppShellLayoutComponent,
    RouterLink,
    ReactiveFormsModule,
    InventoryNavComponent,
    ButtonModule,
    DatePickerModule,
    InputTextModule,
    SelectModule,
    TranslatePipe,
  ],
  template: `
    <gl-app-shell-layout>
      <div gl-sidebar-nav>
        <his-inventory-nav />
      </div>

      <div class="issue-stock-form">
        <header class="issue-stock-form__header">
          <div>
            <h1>{{ 'issues.form.title' | translate }}</h1>
            <p class="issue-stock-form__subtitle">
              {{ 'issues.form.subtitle' | translate }}
            </p>
          </div>
          <a class="issue-stock-form__back" routerLink="/issues">
            <i class="pi pi-arrow-left" aria-hidden="true"></i>
            {{ 'issues.form.backToIssues' | translate }}
          </a>
        </header>

        <form [formGroup]="form" (ngSubmit)="submit()" class="issue-stock-form__card">
          <label class="issue-stock-form__field" for="issue-item-select">
            <span class="issue-stock-form__label">{{ 'common.item' | translate }} <span class="issue-stock-form__required" aria-hidden="true">*</span></span>
            <p-select
              inputId="issue-item-select"
              [formControl]="form.controls.itemId"
              [options]="items()"
              optionLabel="code"
              optionValue="id"
              filter="true"
              filterBy="code,name"
              [placeholder]="'issues.form.searchItemPlaceholder' | translate"
              (onChange)="onItemOrWarehouseChange()"
            >
              <ng-template #selectedItem let-selected>{{ itemLabel(selected) }}</ng-template>
              <ng-template #item let-option>{{ itemLabel(option) }}</ng-template>
            </p-select>
          </label>

          <label class="issue-stock-form__field" for="issue-warehouse-select">
            <span class="issue-stock-form__label">
              {{ 'issues.form.fromWarehouse' | translate }} <span class="issue-stock-form__required" aria-hidden="true">*</span>
            </span>
            <p-select
              inputId="issue-warehouse-select"
              [formControl]="form.controls.warehouseId"
              [options]="warehouses()"
              optionLabel="code"
              optionValue="id"
              filter="true"
              filterBy="code,name"
              [placeholder]="'cycleCounts.form.warehousePlaceholder' | translate"
              (onChange)="onItemOrWarehouseChange()"
            >
              <ng-template #selectedItem let-selected>{{ warehouseLabel(selected) }}</ng-template>
              <ng-template #item let-option>{{ warehouseLabel(option) }}</ng-template>
            </p-select>
          </label>

          @if (balance() !== null) {
            <p class="issue-stock-form__balance">
              <i class="pi pi-box" aria-hidden="true"></i>
              {{ balance() }} {{ 'issues.form.currentlyOnHand' | translate }}
            </p>
          }

          <label class="issue-stock-form__field">
            <span class="issue-stock-form__label">{{ 'common.quantity' | translate }} <span class="issue-stock-form__required" aria-hidden="true">*</span></span>
            <input pInputText type="number" [formControl]="form.controls.quantity" min="0.0001" step="any" />
          </label>

          <label class="issue-stock-form__field" for="issue-department-select">
            <span class="issue-stock-form__label">
              {{ 'issues.form.department' | translate }} <span class="issue-stock-form__required" aria-hidden="true">*</span>
            </span>
            <p-select
              inputId="issue-department-select"
              [formControl]="form.controls.destinationWarehouseId"
              [options]="departmentWarehouses()"
              optionLabel="code"
              optionValue="id"
              filter="true"
              filterBy="code,name"
              [placeholder]="'issues.form.departmentPlaceholder' | translate"
            >
              <ng-template #selectedItem let-selected>{{ warehouseLabel(selected) }}</ng-template>
              <ng-template #item let-option>{{ warehouseLabel(option) }}</ng-template>
            </p-select>
          </label>

          @if (showLotField()) {
            <label class="issue-stock-form__field">
              <span class="issue-stock-form__label">
                {{ 'issues.form.lotNumber' | translate }} <span class="issue-stock-form__required" aria-hidden="true">*</span>
              </span>
              <input pInputText [formControl]="form.controls.lotNumber" [placeholder]="'issues.form.lotNumberPlaceholder' | translate" />
            </label>
          }

          @if (showExpiryField()) {
            <label class="issue-stock-form__field" for="issue-expiry-date">
              <span class="issue-stock-form__label">
                {{ 'issues.form.expiryDate' | translate }} <span class="issue-stock-form__required" aria-hidden="true">*</span>
              </span>
              <p-datepicker inputId="issue-expiry-date" [formControl]="form.controls.expiryDate" dateFormat="yy-mm-dd" />
            </label>
          }

          <label class="issue-stock-form__field">
            <span class="issue-stock-form__label">{{ 'issues.form.reason' | translate }}</span>
            <input pInputText [formControl]="form.controls.reasonCode" [placeholder]="'issues.form.reasonPlaceholder' | translate" />
          </label>

          <label class="issue-stock-form__field">
            <span class="issue-stock-form__label">{{ 'cycleCounts.form.notes' | translate }}</span>
            <input
              pInputText
              [formControl]="form.controls.notes"
              [placeholder]="'issues.form.notesPlaceholder' | translate"
            />
          </label>

          <div class="issue-stock-form__actions">
            <p-button type="button" severity="secondary" [text]="true" [label]="'common.cancel' | translate" routerLink="/issues" [disabled]="posting()" />
            @if (permissionService.hasPermission('inventory:ledger:write')) {
              <p-button type="submit" [label]="'issues.form.issueStock' | translate" icon="pi pi-arrow-up-right" [loading]="posting()" [disabled]="form.invalid" />
            }
          </div>
        </form>
      </div>
    </gl-app-shell-layout>
  `,
  styleUrl: './issue-stock-form.page.scss',
})
export class IssueStockFormPage {
  private readonly itemService = inject(ItemService);
  private readonly warehouseService = inject(WarehouseService);
  private readonly ledgerService = inject(LedgerService);
  private readonly toastService = inject(ToastService);
  private readonly formBuilder = inject(FormBuilder);
  private readonly router = inject(Router);
  private readonly translate = inject(TranslateService);
  private readonly languageService = inject(LanguageService);

  /** Picks the Arabic name in Arabic mode, falling back to the English name. */
  protected localizedName(entity: { name: string; arabicName?: string | null }): string {
    return this.languageService.language() === 'ar' && entity.arabicName ? entity.arabicName : entity.name;
  }
  protected readonly permissionService = inject(PermissionService);

  protected readonly items = signal<Item[]>([]);
  protected readonly warehouses = signal<Warehouse[]>([]);
  protected readonly balance = signal<number | null>(null);
  protected readonly posting = signal(false);

  protected readonly departmentWarehouses = computed(() =>
    this.warehouses().filter((warehouse) => warehouse.type === 'DepartmentalStore'),
  );

  protected readonly form = this.formBuilder.nonNullable.group({
    itemId: this.formBuilder.control<string | null>(null, Validators.required),
    warehouseId: this.formBuilder.control<string | null>(null, Validators.required),
    quantity: [0, [Validators.required, Validators.min(0.0001)]],
    destinationWarehouseId: this.formBuilder.control<string | null>(null, Validators.required),
    reasonCode: [''],
    notes: [''],
    lotNumber: [''],
    expiryDate: this.formBuilder.control<Date | null>(null),
  });

  protected readonly selectedItem = computed(() => {
    const itemId = this.form.controls.itemId.value;
    return this.items().find((item) => item.id === itemId) ?? null;
  });

  protected readonly showLotField = computed(() => !!this.selectedItem()?.lotTrackingRequired);
  protected readonly showExpiryField = computed(() => !!this.selectedItem()?.expiryTrackingRequired);

  constructor() {
    this.itemService.list(null, null).subscribe((page) => this.items.set([...page.items]));
    this.warehouseService.list().subscribe((warehouses) => this.warehouses.set(warehouses));
  }

  protected itemLabel(item: Item | undefined): string {
    return item ? `${item.code} — ${this.localizedName(item)}` : '';
  }

  protected warehouseLabel(warehouse: Warehouse | undefined): string {
    return warehouse ? `${warehouse.code} — ${this.localizedName(warehouse)}` : '';
  }

  protected onItemOrWarehouseChange(): void {
    const itemId = this.form.controls.itemId.value;
    const warehouseId = this.form.controls.warehouseId.value;

    if (!itemId || !warehouseId) {
      this.balance.set(null);
      return;
    }

    this.ledgerService.getBalance(itemId, warehouseId).subscribe((balance) => this.balance.set(balance.quantityOnHand));
  }

  private toDateOnlyString(date: Date): string {
    const year = date.getFullYear();
    const month = String(date.getMonth() + 1).padStart(2, '0');
    const day = String(date.getDate()).padStart(2, '0');
    return `${year}-${month}-${day}`;
  }

  protected submit(): void {
    if (this.form.invalid) {
      return;
    }

    const value = this.form.getRawValue();
    const itemId = value.itemId;
    const warehouseId = value.warehouseId;

    if (!itemId || !warehouseId) {
      return;
    }

    if (this.showLotField() && !value.lotNumber.trim()) {
      this.toastService.error(this.translate.instant('issues.form.lotRequiredError'));
      return;
    }

    if (this.showExpiryField() && !value.expiryDate) {
      this.toastService.error(this.translate.instant('issues.form.expiryRequiredError'));
      return;
    }

    this.posting.set(true);

    this.ledgerService
      .postTransaction(
        {
          type: 'Issue',
          itemId,
          warehouseId,
          quantity: value.quantity,
          locationId: null,
          referenceNumber: value.notes || null,
          reasonCode: value.reasonCode || null,
          lotNumber: value.lotNumber || null,
          expiryDate: value.expiryDate ? this.toDateOnlyString(value.expiryDate) : null,
          destinationWarehouseId: value.destinationWarehouseId,
        },
        crypto.randomUUID(),
      )
      .subscribe({
        next: () => {
          this.toastService.success(this.translate.instant('issues.form.issuedToast'));
          this.posting.set(false);
          this.router.navigate(['/issues']);
        },
        error: (error: { error?: { detail?: string } }) => {
          this.toastService.error(error.error?.detail ?? this.translate.instant('issues.form.issueError'));
          this.posting.set(false);
        },
      });
  }
}
