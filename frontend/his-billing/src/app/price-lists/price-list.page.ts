import { DecimalPipe } from '@angular/common';
import { ChangeDetectionStrategy, Component, inject, signal } from '@angular/core';
import { FormBuilder, FormsModule, ReactiveFormsModule, Validators } from '@angular/forms';
import { AppShellLayoutComponent, ToastService } from '@greenland/his-shared';
import { ButtonModule } from 'primeng/button';
import { CardModule } from 'primeng/card';
import { DialogModule } from 'primeng/dialog';
import { InputTextModule } from 'primeng/inputtext';
import { SelectModule } from 'primeng/select';
import { TableModule } from 'primeng/table';
import { TagModule } from 'primeng/tag';
import { Currency } from '../currencies/currency.models';
import { CurrencyService } from '../currencies/currency.service';
import { BillingNavComponent } from '../shared/billing-nav.component';
import { ItemLookup, ItemLookupService } from './item-lookup.service';
import { PriceList, PriceListLine, ResolvedItemPrice } from './price-list.models';
import { PriceListService } from './price-list.service';

function today(): string {
  return new Date().toISOString().slice(0, 10);
}

@Component({
  selector: 'his-billing-price-list-page',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [
    AppShellLayoutComponent,
    DecimalPipe,
    DialogModule,
    FormsModule,
    ReactiveFormsModule,
    BillingNavComponent,
    ButtonModule,
    CardModule,
    InputTextModule,
    SelectModule,
    TableModule,
    TagModule,
  ],
  template: `
    <gl-app-shell-layout>
      <div gl-sidebar-nav>
        <his-billing-nav />
      </div>

      <div class="pl-page">
        <header class="pl-page__header">
          <div>
            <h1>Price Lists</h1>
            <p class="pl-page__subtitle">Named per-currency pricing (Retail, Wholesale, VIP...) with per-item tiers by minimum quantity and effective date range (spec §17-18). Resolving a price picks the tier with the highest qualifying minimum quantity, then the most recently effective one among ties.</p>
          </div>
          <p-button label="New Price List" icon="pi pi-plus" (onClick)="createPriceListDialogOpen.set(true)" />
        </header>

        <p-dialog header="New Price List" [modal]="true" [(visible)]="createPriceListDialogOpen" [style]="{ width: 'min(40rem, 95vw)' }">
          <form [formGroup]="createForm" (ngSubmit)="createPriceList()" class="pl-page__form">
            <div class="pl-page__row">
              <label class="pl-page__field">
                Code <span class="pl-page__required" aria-hidden="true">*</span>
                <input pInputText formControlName="code" placeholder="RETAIL" />
              </label>
              <label class="pl-page__field">
                Name <span class="pl-page__required" aria-hidden="true">*</span>
                <input pInputText formControlName="name" placeholder="Retail Price List" />
              </label>
              <label class="pl-page__field">
                Currency <span class="pl-page__required" aria-hidden="true">*</span>
                <p-select formControlName="currencyId" [options]="currencies()" optionLabel="code" optionValue="id" placeholder="Select currency..." />
              </label>
            </div>
            <div class="pl-page__form-actions">
              <span></span>
              <p-button type="submit" [loading]="creating()" [disabled]="createForm.invalid" label="Create Price List" />
            </div>
          </form>
        </p-dialog>

        <p-card header="Price Lists">
          @if (priceLists().length === 0) {
            <div class="pl-page__empty">
              <span class="billing-empty__icon"><i class="pi pi-tags" aria-hidden="true"></i></span>
              <p class="billing-empty__title">No price lists yet</p>
              <p class="billing-empty__subtitle">Create one using the button above.</p>
            </div>
          } @else {
            <p-table [value]="priceLists()" dataKey="id" styleClass="billing-table" selectionMode="single" [(selection)]="selectedPriceList" (onRowSelect)="onSelectPriceList($event.data)">
              <ng-template #header>
                <tr>
                  <th>Code</th>
                  <th>Name</th>
                  <th>Currency</th>
                  <th>Status</th>
                  <th></th>
                </tr>
              </ng-template>
              <ng-template #body let-priceList>
                <tr [pSelectableRow]="priceList">
                  <td class="pl-page__code">{{ priceList.code }}</td>
                  <td>{{ priceList.name }}</td>
                  <td>{{ priceList.currencyCode }}</td>
                  <td><p-tag [severity]="priceList.isActive ? 'success' : 'danger'" [value]="priceList.isActive ? 'Active' : 'Inactive'" /></td>
                  <td>
                    @if (priceList.isActive) {
                      <p-button severity="secondary" [text]="true" label="Deactivate" (onClick)="toggleActive(priceList)" />
                    }
                  </td>
                </tr>
              </ng-template>
            </p-table>
          }
        </p-card>

        @if (selectedPriceList() !== null) {
          @if (selectedPriceList()!.isActive) {
            <div class="billing-actions-row">
              <p-button label="Add Pricing Tier" icon="pi pi-plus" (onClick)="addLineDialogOpen.set(true)" />
            </div>
            <p-dialog [header]="'Add Pricing Tier -- ' + selectedPriceList()!.code" [modal]="true" [(visible)]="addLineDialogOpen" [style]="{ width: 'min(40rem, 95vw)' }">
              <form [formGroup]="lineForm" (ngSubmit)="addLine()" class="pl-page__form">
                <div class="pl-page__row">
                  <label class="pl-page__field">
                    Item <span class="pl-page__required" aria-hidden="true">*</span>
                    <p-select formControlName="itemId" [options]="items()" optionLabel="code" optionValue="id" filter="true" filterBy="code,name" placeholder="Search item...">
                      <ng-template #selectedItem let-selected>{{ itemLabel(selected) }}</ng-template>
                      <ng-template #item let-option>{{ itemLabel(option) }}</ng-template>
                    </p-select>
                  </label>
                  <label class="pl-page__field">
                    Price <span class="pl-page__required" aria-hidden="true">*</span>
                    <input pInputText type="number" min="0.01" step="0.01" formControlName="price" />
                  </label>
                  <label class="pl-page__field">
                    Minimum Quantity
                    <input pInputText type="number" min="0" step="1" formControlName="minimumQuantity" />
                  </label>
                </div>
                <div class="pl-page__row">
                  <label class="pl-page__field">
                    Effective From <span class="pl-page__required" aria-hidden="true">*</span>
                    <input pInputText formControlName="effectiveFrom" placeholder="YYYY-MM-DD" />
                  </label>
                  <label class="pl-page__field">
                    Effective To
                    <input pInputText formControlName="effectiveTo" placeholder="YYYY-MM-DD" />
                  </label>
                </div>
                <div class="pl-page__form-actions">
                  <span></span>
                  <p-button type="submit" [loading]="addingLine()" [disabled]="lineForm.invalid" label="Add Tier" severity="secondary" />
                </div>
              </form>
            </p-dialog>
          }

          <p-card [header]="'Pricing Tiers -- ' + selectedPriceList()!.code">
            @if (lines().length === 0) {
              <div class="pl-page__empty">
                <span class="billing-empty__icon"><i class="pi pi-list" aria-hidden="true"></i></span>
                <p class="billing-empty__title">No pricing tiers yet</p>
              </div>
            } @else {
              <p-table [value]="lines()" dataKey="id" styleClass="billing-table">
                <ng-template #header>
                  <tr>
                    <th>Item</th>
                    <th class="pl-page__amount-col">Price</th>
                    <th class="pl-page__amount-col">Min Qty</th>
                    <th>Effective From</th>
                    <th>Effective To</th>
                  </tr>
                </ng-template>
                <ng-template #body let-line>
                  <tr>
                    <td class="pl-page__code">{{ line.itemCode }} -- {{ line.itemName }}</td>
                    <td class="pl-page__amount-col">{{ line.price | number: '1.2-2' }}</td>
                    <td class="pl-page__amount-col">{{ line.minimumQuantity | number: '1.0-2' }}</td>
                    <td>{{ line.effectiveFrom }}</td>
                    <td>{{ line.effectiveTo || '—' }}</td>
                  </tr>
                </ng-template>
              </p-table>
            }
          </p-card>

          <p-card [header]="'Resolve a Price -- ' + selectedPriceList()!.code">
            <form [formGroup]="resolveForm" (ngSubmit)="resolvePrice()" class="pl-page__form">
              <div class="pl-page__row">
                <label class="pl-page__field">
                  Item <span class="pl-page__required" aria-hidden="true">*</span>
                  <p-select formControlName="itemId" [options]="items()" optionLabel="code" optionValue="id" filter="true" filterBy="code,name" placeholder="Search item...">
                    <ng-template #selectedItem let-selected>{{ itemLabel(selected) }}</ng-template>
                    <ng-template #item let-option>{{ itemLabel(option) }}</ng-template>
                  </p-select>
                </label>
                <label class="pl-page__field">
                  Quantity <span class="pl-page__required" aria-hidden="true">*</span>
                  <input pInputText type="number" min="0.01" step="1" formControlName="quantity" />
                </label>
                <label class="pl-page__field">
                  As Of Date <span class="pl-page__required" aria-hidden="true">*</span>
                  <input pInputText formControlName="asOfDate" placeholder="YYYY-MM-DD" />
                </label>
              </div>
              <div class="pl-page__form-actions">
                @if (resolvedPrice() !== null) {
                  <span class="pl-page__resolved">Resolved price: <strong>{{ resolvedPrice()!.price | number: '1.2-2' }}</strong></span>
                } @else {
                  <span></span>
                }
                <p-button type="submit" [loading]="resolving()" [disabled]="resolveForm.invalid" label="Resolve Price" />
              </div>
            </form>
          </p-card>
        }
      </div>
    </gl-app-shell-layout>
  `,
  styleUrl: './price-list.page.scss',
})
export class PriceListPage {
  private readonly priceListService = inject(PriceListService);
  private readonly currencyService = inject(CurrencyService);
  private readonly itemLookupService = inject(ItemLookupService);
  private readonly toastService = inject(ToastService);
  private readonly formBuilder = inject(FormBuilder);

  protected readonly createPriceListDialogOpen = signal(false);
  protected readonly addLineDialogOpen = signal(false);
  protected readonly priceLists = signal<PriceList[]>([]);
  protected readonly currencies = signal<Currency[]>([]);
  protected readonly items = signal<ItemLookup[]>([]);
  protected readonly selectedPriceList = signal<PriceList | null>(null);
  protected readonly lines = signal<PriceListLine[]>([]);
  protected readonly resolvedPrice = signal<ResolvedItemPrice | null>(null);
  protected readonly creating = signal(false);
  protected readonly addingLine = signal(false);
  protected readonly resolving = signal(false);

  protected readonly createForm = this.formBuilder.nonNullable.group({
    code: ['', Validators.required],
    name: ['', Validators.required],
    currencyId: [null as string | null, Validators.required],
  });

  protected readonly lineForm = this.formBuilder.nonNullable.group({
    itemId: [null as string | null, Validators.required],
    price: [null as number | null, [Validators.required, Validators.min(0.01)]],
    minimumQuantity: [0, [Validators.required, Validators.min(0)]],
    effectiveFrom: [today(), Validators.required],
    effectiveTo: [''],
  });

  protected readonly resolveForm = this.formBuilder.nonNullable.group({
    itemId: [null as string | null, Validators.required],
    quantity: [1, [Validators.required, Validators.min(0.01)]],
    asOfDate: [today(), Validators.required],
  });

  constructor() {
    this.loadPriceLists();
    this.currencyService.list(false).subscribe((currencies) => this.currencies.set(currencies));
    this.itemLookupService.list().subscribe((page) => this.items.set(page.items));
  }

  protected itemLabel(item: ItemLookup | undefined): string {
    return item ? `${item.code} -- ${item.name}` : '';
  }

  protected onSelectPriceList(priceList: PriceList | PriceList[] | undefined): void {
    if (!priceList || Array.isArray(priceList)) {
      return;
    }

    this.selectedPriceList.set(priceList);
    this.resolvedPrice.set(null);
    this.loadLines(priceList.id);
  }

  protected toggleActive(priceList: PriceList): void {
    this.priceListService.setActive(priceList.id, false).subscribe({
      next: () => {
        this.toastService.success('Price list deactivated.');
        this.loadPriceLists();
      },
      error: (err) => this.toastService.error(err?.error?.detail ?? 'Failed to update price list.'),
    });
  }

  protected createPriceList(): void {
    if (this.createForm.invalid) {
      return;
    }

    const value = this.createForm.getRawValue();

    if (value.currencyId === null) {
      return;
    }

    this.creating.set(true);

    this.priceListService.create({ code: value.code, name: value.name, currencyId: value.currencyId }, crypto.randomUUID()).subscribe({
      next: () => {
        this.createPriceListDialogOpen.set(false);
        this.toastService.success('Price list created.');
        this.createForm.reset({ code: '', name: '', currencyId: null });
        this.creating.set(false);
        this.loadPriceLists();
      },
      error: (err) => {
        this.toastService.error(err?.error?.detail ?? 'Failed to create price list.');
        this.creating.set(false);
      },
    });
  }

  protected addLine(): void {
    const priceList = this.selectedPriceList();

    if (this.lineForm.invalid || priceList === null) {
      return;
    }

    const value = this.lineForm.getRawValue();

    if (value.itemId === null || value.price === null) {
      return;
    }

    this.addingLine.set(true);

    this.priceListService
      .addLine(priceList.id, { itemId: value.itemId, price: value.price, minimumQuantity: value.minimumQuantity, effectiveFrom: value.effectiveFrom, effectiveTo: value.effectiveTo || null }, crypto.randomUUID())
      .subscribe({
        next: () => {
          this.addLineDialogOpen.set(false);
          this.toastService.success('Pricing tier added.');
          this.lineForm.reset({ itemId: null, price: null, minimumQuantity: 0, effectiveFrom: today(), effectiveTo: '' });
          this.addingLine.set(false);
          this.loadLines(priceList.id);
        },
        error: (err) => {
          this.toastService.error(err?.error?.detail ?? 'Failed to add pricing tier.');
          this.addingLine.set(false);
        },
      });
  }

  protected resolvePrice(): void {
    const priceList = this.selectedPriceList();

    if (this.resolveForm.invalid || priceList === null) {
      return;
    }

    const value = this.resolveForm.getRawValue();

    if (value.itemId === null) {
      return;
    }

    this.resolving.set(true);
    this.resolvedPrice.set(null);

    this.priceListService.resolvePrice(priceList.id, value.itemId, value.quantity, value.asOfDate).subscribe({
      next: (resolved) => {
        this.resolvedPrice.set(resolved);
        this.resolving.set(false);
      },
      error: (err) => {
        this.toastService.error(err?.error?.detail ?? 'No price could be resolved for that item/quantity/date.');
        this.resolving.set(false);
      },
    });
  }

  private loadPriceLists(): void {
    this.priceListService.list(true).subscribe((priceLists) => {
      this.priceLists.set(priceLists);

      const selected = this.selectedPriceList();
      if (selected !== null) {
        const refreshed = priceLists.find((p) => p.id === selected.id) ?? null;
        this.selectedPriceList.set(refreshed);
      }
    });
  }

  private loadLines(priceListId: string): void {
    this.priceListService.listLines(priceListId).subscribe((lines) => this.lines.set(lines));
  }
}
