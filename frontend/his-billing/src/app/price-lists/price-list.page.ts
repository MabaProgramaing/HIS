import { DecimalPipe } from '@angular/common';
import { ChangeDetectionStrategy, Component, computed, inject, signal } from '@angular/core';
import { FormsModule, Validators } from '@angular/forms';
import {
  AppShellLayoutComponent,
  DataTableCellDirective,
  DataTableComponent,
  ToastService,
  localDateKey,
  type DataTableColumn,
  type DataTableRowAction,
} from '@greenland/his-shared';
import type { FieldDefinition, FieldOption, FormDefinition } from '@greenland/forms';
import { DynamicFormComponent, FieldRegistryService, buildFormGroup, registerDefaultFields, trackFormInstanceState } from '@greenland/forms';
import { TranslatePipe, TranslateService } from '@ngx-translate/core';
import { ButtonModule } from 'primeng/button';
import { CardModule } from 'primeng/card';
import { DialogModule } from 'primeng/dialog';
import { SelectModule } from 'primeng/select';
import { TagModule } from 'primeng/tag';
import { Currency } from '../currencies/currency.models';
import { CurrencyService } from '../currencies/currency.service';
import { BillingNavComponent } from '../shared/billing-nav.component';
import { ItemLookup, ItemLookupService } from './item-lookup.service';
import { PriceList, PriceListLine, ResolvedItemPrice } from './price-list.models';
import { PriceListService } from './price-list.service';

function today(): string {
  return localDateKey();
}

@Component({
  selector: 'his-billing-price-list-page',
  changeDetection: ChangeDetectionStrategy.OnPush,
  // DecimalPipe is also injected directly for the tiers table's `tierColumns()` cell callback.
  providers: [DecimalPipe],
  imports: [
    AppShellLayoutComponent,
    DataTableCellDirective,
    DataTableComponent,
    DecimalPipe,
    DialogModule,
    DynamicFormComponent,
    FormsModule,
    BillingNavComponent,
    ButtonModule,
    CardModule,
    SelectModule,
    TagModule,
    TranslatePipe,
  ],
  template: `
    <gl-app-shell-layout>
      <div gl-sidebar-nav>
        <his-billing-nav />
      </div>

      <div class="pl-page">
        <p-dialog [header]="'priceLists.newPriceList' | translate" [modal]="true" [(visible)]="createPriceListDialogOpen" [style]="{ width: 'min(40rem, 95vw)' }">
          <form (ngSubmit)="createPriceList()" class="pl-page__form">
            <pf-dynamic-form [definition]="createDefinition()" [form]="createForm" />
            <div class="pl-page__form-actions">
              <span></span>
              <p-button type="submit" [loading]="creating()" [disabled]="!createFormState.valid()" [label]="'priceLists.form.create' | translate" />
            </div>
          </form>
        </p-dialog>

        <gl-data-table
          [items]="priceLists()"
          [columns]="priceListColumns()"
          [lazy]="false"
          [clickableRows]="true"
          [rowKey]="'id'"
          [title]="'priceLists.title' | translate"
          [description]="'priceLists.subtitle' | translate"
          [rowActions]="priceListRowActions()"
          (rowClick)="onSelectPriceList($event)"
        >
          <p-button toolbar-actions [label]="'priceLists.newPriceList' | translate" icon="pi pi-plus" (onClick)="createPriceListDialogOpen.set(true)" />
          <ng-template glCell="status" let-priceList>
            <p-tag [severity]="priceList.isActive ? 'success' : 'danger'" [value]="(priceList.isActive ? 'common.active' : 'common.inactive') | translate" />
          </ng-template>
        </gl-data-table>

        @if (selectedPriceList() !== null) {
          @if (selectedPriceList()!.isActive) {
            <div class="billing-actions-row">
              <p-button [label]="'priceLists.addTierFor' | translate: { code: selectedPriceList()!.code }" icon="pi pi-plus" (onClick)="addLineDialogOpen.set(true)" />
            </div>
            <p-dialog [header]="'priceLists.addTierFor' | translate: { code: selectedPriceList()!.code }" [modal]="true" [(visible)]="addLineDialogOpen" [style]="{ width: 'min(40rem, 95vw)' }">
              <form (ngSubmit)="addLine()" class="pl-page__form">
                <pf-dynamic-form [definition]="lineDefinition()" [form]="lineForm" />
                <div class="pl-page__form-actions">
                  <span></span>
                  <p-button type="submit" [loading]="addingLine()" [disabled]="!lineFormState.valid()" [label]="'priceLists.addTier' | translate" severity="secondary" />
                </div>
              </form>
            </p-dialog>
          }

          <gl-data-table
            [items]="lines()"
            [columns]="tierColumns()"
            [lazy]="false"
            [rowKey]="'id'"
            [title]="'priceLists.tiersFor' | translate: { code: selectedPriceList()!.code }"
          />

          <p-card [header]="'priceLists.resolveFor' | translate: { code: selectedPriceList()!.code }">
            <form (ngSubmit)="resolvePrice()" class="pl-page__form">
              <pf-dynamic-form [definition]="resolveDefinition()" [form]="resolveForm" />
              <div class="pl-page__form-actions">
                @if (resolvedPrice() !== null) {
                  <span class="pl-page__resolved">{{ 'priceLists.resolvedPrice' | translate }} <strong>{{ resolvedPrice()!.price | number: '1.2-2' }}</strong></span>
                } @else {
                  <span></span>
                }
                <p-button type="submit" [loading]="resolving()" [disabled]="!resolveFormState.valid()" [label]="'priceLists.resolvePrice' | translate" />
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
  private readonly translate = inject(TranslateService);
  private readonly decimalPipe = inject(DecimalPipe);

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

  protected readonly currencyOptions = computed<readonly FieldOption[]>(() => this.currencies().map((c) => ({ id: c.id, label: c.code })));
  protected readonly itemOptions = computed<readonly FieldOption[]>(() => this.items().map((i) => ({ id: i.id, label: this.itemLabel(i) })));

  private static readonly CREATE_FIELDS: readonly FieldDefinition[] = [
    { key: 'code', fieldType: 'text', required: true },
    { key: 'name', fieldType: 'text', required: true },
    { key: 'currencyId', fieldType: 'select', required: true },
  ];

  protected readonly createForm = buildFormGroup({ id: 'price-list-create', fields: PriceListPage.CREATE_FIELDS });
  protected readonly createFormState = trackFormInstanceState(this.createForm);

  protected readonly createDefinition = computed<FormDefinition>(() => {
    this.translate.currentLang();
    return {
      id: 'price-list-create',
      fields: [
        { ...PriceListPage.CREATE_FIELDS[0], label: this.translate.instant('common.code'), props: { placeholder: 'RETAIL' } },
        { ...PriceListPage.CREATE_FIELDS[1], label: this.translate.instant('common.name'), props: { placeholder: this.translate.instant('priceLists.form.namePlaceholder') } },
        { ...PriceListPage.CREATE_FIELDS[2], label: this.translate.instant('common.currency'), props: { options: this.currencyOptions(), placeholder: this.translate.instant('priceLists.form.selectCurrency') } },
      ],
    };
  });

  private static readonly LINE_FIELDS: readonly FieldDefinition[] = [
    { key: 'itemId', fieldType: 'select', required: true },
    { key: 'price', fieldType: 'number', required: true, validators: [Validators.min(0.01)] },
    { key: 'minimumQuantity', fieldType: 'number', required: true, validators: [Validators.min(0)] },
    { key: 'effectiveFrom', fieldType: 'date', required: true },
    { key: 'effectiveTo', fieldType: 'date' },
  ];

  protected readonly lineForm = buildFormGroup({ id: 'price-list-line', fields: PriceListPage.LINE_FIELDS }, { minimumQuantity: 0, effectiveFrom: today() });
  protected readonly lineFormState = trackFormInstanceState(this.lineForm);

  protected readonly lineDefinition = computed<FormDefinition>(() => {
    this.translate.currentLang();
    return {
      id: 'price-list-line',
      fields: [
        { ...PriceListPage.LINE_FIELDS[0], label: this.translate.instant('priceLists.item'), props: { options: this.itemOptions(), filter: true, placeholder: this.translate.instant('priceLists.searchItem') } },
        { ...PriceListPage.LINE_FIELDS[1], label: this.translate.instant('priceLists.price'), props: { min: 0.01, step: 0.01 } },
        { ...PriceListPage.LINE_FIELDS[2], label: this.translate.instant('priceLists.minimumQuantity'), props: { min: 0, step: 1 } },
        { ...PriceListPage.LINE_FIELDS[3], label: this.translate.instant('priceLists.effectiveFrom') },
        { ...PriceListPage.LINE_FIELDS[4], label: this.translate.instant('priceLists.effectiveTo') },
      ],
    };
  });

  private static readonly RESOLVE_FIELDS: readonly FieldDefinition[] = [
    { key: 'itemId', fieldType: 'select', required: true },
    { key: 'quantity', fieldType: 'number', required: true, validators: [Validators.min(0.01)] },
    { key: 'asOfDate', fieldType: 'date', required: true },
  ];

  protected readonly resolveForm = buildFormGroup({ id: 'price-list-resolve', fields: PriceListPage.RESOLVE_FIELDS }, { quantity: 1, asOfDate: today() });
  protected readonly resolveFormState = trackFormInstanceState(this.resolveForm);

  protected readonly resolveDefinition = computed<FormDefinition>(() => {
    this.translate.currentLang();
    return {
      id: 'price-list-resolve',
      fields: [
        { ...PriceListPage.RESOLVE_FIELDS[0], label: this.translate.instant('priceLists.item'), props: { options: this.itemOptions(), filter: true, placeholder: this.translate.instant('priceLists.searchItem') } },
        { ...PriceListPage.RESOLVE_FIELDS[1], label: this.translate.instant('priceLists.quantity'), props: { min: 0.01, step: 1 } },
        { ...PriceListPage.RESOLVE_FIELDS[2], label: this.translate.instant('priceLists.asOfDate') },
      ],
    };
  });

  protected readonly priceListColumns = computed<DataTableColumn<PriceList>[]>(() => {
    this.translate.currentLang();
    return [
      { key: 'code', header: this.translate.instant('common.code'), alwaysVisible: true },
      { key: 'name', header: this.translate.instant('common.name') },
      { key: 'currency', header: this.translate.instant('common.currency'), cell: (row) => row.currencyCode },
      { key: 'status', header: this.translate.instant('common.status'), exportable: false },
    ];
  });

  protected readonly priceListRowActions = computed<DataTableRowAction<PriceList>[]>(() => {
    this.translate.currentLang();
    return [
      {
        icon: 'pi pi-ban',
        label: this.translate.instant('common.deactivate'),
        severity: 'secondary',
        visible: (row) => row.isActive,
        onClick: (row) => this.toggleActive(row),
      },
    ];
  });

  protected readonly tierColumns = computed<DataTableColumn<PriceListLine>[]>(() => {
    this.translate.currentLang();
    return [
      { key: 'item', header: this.translate.instant('priceLists.item'), alwaysVisible: true, cell: (row) => `${row.itemCode} -- ${row.itemName}` },
      { key: 'price', header: this.translate.instant('priceLists.price'), cell: (row) => this.decimalPipe.transform(row.price, '1.2-2') ?? '' },
      { key: 'minQty', header: this.translate.instant('priceLists.minQty'), cell: (row) => this.decimalPipe.transform(row.minimumQuantity, '1.0-2') ?? '' },
      { key: 'effectiveFrom', header: this.translate.instant('priceLists.effectiveFrom'), cell: (row) => row.effectiveFrom },
      { key: 'effectiveTo', header: this.translate.instant('priceLists.effectiveTo'), cell: (row) => row.effectiveTo || '—' },
    ];
  });

  constructor() {
    registerDefaultFields(inject(FieldRegistryService));
    this.loadPriceLists();
    this.currencyService.list(false).subscribe((currencies) => this.currencies.set(currencies));
    this.itemLookupService.list().subscribe((page) => this.items.set(page.items));
  }

  protected itemLabel(item: ItemLookup | undefined): string {
    return item ? `${item.code} -- ${item.name}` : '';
  }

  protected onSelectPriceList(priceList: PriceList): void {
    this.selectedPriceList.set(priceList);
    this.resolvedPrice.set(null);
    this.loadLines(priceList.id);
  }

  protected toggleActive(priceList: PriceList): void {
    this.priceListService.setActive(priceList.id, false).subscribe({
      next: () => {
        this.toastService.success(this.translate.instant('priceLists.toast.deactivated'));
        this.loadPriceLists();
      },
      error: (err) => this.toastService.error(err?.error?.detail ?? this.translate.instant('priceLists.toast.updateFailed')),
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
        this.toastService.success(this.translate.instant('priceLists.toast.created'));
        this.createForm.reset({ code: '', name: '', currencyId: null });
        this.creating.set(false);
        this.loadPriceLists();
      },
      error: (err) => {
        this.toastService.error(err?.error?.detail ?? this.translate.instant('priceLists.toast.createFailed'));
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
          this.toastService.success(this.translate.instant('priceLists.toast.tierAdded'));
          this.lineForm.reset({ itemId: null, price: null, minimumQuantity: 0, effectiveFrom: today(), effectiveTo: '' });
          this.addingLine.set(false);
          this.loadLines(priceList.id);
        },
        error: (err) => {
          this.toastService.error(err?.error?.detail ?? this.translate.instant('priceLists.toast.tierAddFailed'));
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
        this.toastService.error(err?.error?.detail ?? this.translate.instant('priceLists.toast.resolveFailed'));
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
