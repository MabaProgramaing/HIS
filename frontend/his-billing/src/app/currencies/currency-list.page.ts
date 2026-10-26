import { ChangeDetectionStrategy, Component, computed, inject, signal } from '@angular/core';
import { FormsModule, Validators } from '@angular/forms';
import {
  AppShellLayoutComponent, ConfirmDialogService, DataTableCellDirective, DataTableComponent, DataTableFiltersDirective,
  ToastService, type DataTableColumn,
} from '@greenland/his-shared';
import type { FieldDefinition, FormDefinition } from '@greenland/forms';
import { DynamicFormComponent, FieldRegistryService, buildFormGroup, registerDefaultFields, trackFormInstanceState } from '@greenland/forms';
import { ButtonModule } from 'primeng/button';
import { CheckboxModule } from 'primeng/checkbox';
import { DialogModule } from 'primeng/dialog';
import { InputTextModule } from 'primeng/inputtext';
import { TagModule } from 'primeng/tag';
import { TranslatePipe, TranslateService } from '@ngx-translate/core';
import { BillingNavComponent } from '../shared/billing-nav.component';
import { Currency } from './currency.models';
import { CurrencyService } from './currency.service';

@Component({
  selector: 'his-billing-currency-list-page',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [
    AppShellLayoutComponent,
    DialogModule,
    DynamicFormComponent,
    FormsModule,
    BillingNavComponent,
    ButtonModule,
    CheckboxModule,
    InputTextModule,
    DataTableCellDirective,
    DataTableComponent,
    DataTableFiltersDirective,
    TagModule,
    TranslatePipe,
  ],
  template: `
    <gl-app-shell-layout>
      <div gl-sidebar-nav>
        <his-billing-nav />
      </div>

      <div class="currency-page">
        <p-dialog [header]="'currencies.newCurrency' | translate" [modal]="true" [(visible)]="saveCurrencyDialogOpen" [style]="{ width: 'min(40rem, 95vw)' }">
          <form class="currency-page__form" (ngSubmit)="saveCurrency()">
            <pf-dynamic-form [definition]="currencyDefinition()" [form]="currencyForm" />
            <div class="currency-page__form-actions">
              <p-button type="submit" [loading]="creatingCurrency()" [disabled]="!currencyFormState.valid()" [label]="'currencies.addCurrency' | translate" />
            </div>
          </form>
        </p-dialog>

        <gl-data-table
          [items]="currencies()"
          [columns]="columns()"
          [lazy]="false"
          [rowKey]="'id'"
          [title]="'currencies.title' | translate"
          [description]="'currencies.subtitle' | translate"
          [showFiltersButton]="true"
          [activeFilterSummary]="activeFilterSummary()"
          (clearFilters)="showInactive.set(false); loadCurrencies()"
          [rowActions]="rowActions()"
        >
          <p-button toolbar-actions [label]="'currencies.newCurrency' | translate" icon="pi pi-plus" (onClick)="saveCurrencyDialogOpen.set(true)" />
          <ng-template glFilters>
            <label class="currency-page__toggle" for="currency-show-inactive">
              <p-checkbox
                inputId="currency-show-inactive"
                [ngModel]="showInactive()"
                (ngModelChange)="showInactive.set($event); loadCurrencies()"
                [binary]="true"
                [ngModelOptions]="{ standalone: true }"
              />
              {{ 'common.showInactive' | translate }}
            </label>
          </ng-template>
          <ng-template glCell="base" let-currency>
            @if (currency.isBaseCurrency) {
              <p-tag severity="info" [value]="'currencies.base' | translate" />
            }
          </ng-template>
          <ng-template glCell="status" let-currency>
            <p-tag [severity]="currency.isActive ? 'success' : 'secondary'" [value]="(currency.isActive ? 'common.active' : 'common.inactive') | translate" />
          </ng-template>
        </gl-data-table>
      </div>
    </gl-app-shell-layout>
  `,
  styleUrl: './currency-list.page.scss',
})
export class CurrencyListPage {
  private readonly currencyService = inject(CurrencyService);
  private readonly toastService = inject(ToastService);
  private readonly confirmDialogService = inject(ConfirmDialogService);
  private readonly translate = inject(TranslateService);

  protected readonly saveCurrencyDialogOpen = signal(false);
  protected readonly currencies = signal<Currency[]>([]);
  protected readonly creatingCurrency = signal(false);
  protected readonly showInactive = signal(false);

  private static readonly CURRENCY_FIELDS: readonly FieldDefinition[] = [
    { key: 'code', fieldType: 'text', required: true, validators: [Validators.minLength(3), Validators.maxLength(3)], props: { maxLength: 3 } },
    { key: 'name', fieldType: 'text', required: true },
    { key: 'symbol', fieldType: 'text', required: true },
    { key: 'decimalPlaces', fieldType: 'number', required: true, validators: [Validators.min(0), Validators.max(6)] },
    { key: 'isBaseCurrency', fieldType: 'checkbox' },
  ];

  protected readonly currencyForm = buildFormGroup({ id: 'currency', fields: CurrencyListPage.CURRENCY_FIELDS }, { decimalPlaces: 2, isBaseCurrency: false });
  protected readonly currencyFormState = trackFormInstanceState(this.currencyForm);

  protected readonly currencyDefinition = computed<FormDefinition>(() => {
    this.translate.currentLang();
    return {
      id: 'currency',
      fields: [
        { ...CurrencyListPage.CURRENCY_FIELDS[0], label: this.translate.instant('currencies.codeIso'), props: { ...CurrencyListPage.CURRENCY_FIELDS[0].props, placeholder: 'USD' } },
        { ...CurrencyListPage.CURRENCY_FIELDS[1], label: this.translate.instant('common.name'), props: { placeholder: this.translate.instant('currencies.namePlaceholder') } },
        { ...CurrencyListPage.CURRENCY_FIELDS[2], label: this.translate.instant('currencies.symbol'), props: { placeholder: '$' } },
        { ...CurrencyListPage.CURRENCY_FIELDS[3], label: this.translate.instant('currencies.decimalPlaces') },
        { ...CurrencyListPage.CURRENCY_FIELDS[4], label: this.translate.instant('currencies.baseCurrency') },
      ],
    };
  });

  protected readonly activeFilterSummary = computed(() => (this.showInactive() ? [this.translate.instant('common.showInactive')] : []));

  protected readonly columns = computed<DataTableColumn<Currency>[]>(() => {
    this.translate.currentLang();
    return [
      { key: 'code', header: this.translate.instant('common.code'), alwaysVisible: true, cell: (row) => row.code },
      { key: 'name', header: this.translate.instant('common.name'), cell: (row) => row.name },
      { key: 'symbol', header: this.translate.instant('currencies.symbol'), cell: (row) => row.symbol },
      { key: 'decimalPlaces', header: this.translate.instant('currencies.decimals'), cell: (row) => String(row.decimalPlaces) },
      { key: 'base', header: this.translate.instant('currencies.base'), exportable: false },
      { key: 'status', header: this.translate.instant('common.status'), exportable: false },
    ];
  });

  protected readonly rowActions = computed(() => {
    this.translate.currentLang();
    return [
      {
        icon: 'pi pi-sync',
        label: this.translate.instant('common.activate'),
        visible: (row: Currency) => !row.isActive,
        onClick: (row: Currency) => this.toggleCurrencyActive(row),
      },
      {
        icon: 'pi pi-ban',
        label: this.translate.instant('common.deactivate'),
        severity: 'danger' as const,
        visible: (row: Currency) => row.isActive,
        onClick: (row: Currency) => this.toggleCurrencyActive(row),
      },
    ];
  });

  constructor() {
    registerDefaultFields(inject(FieldRegistryService));
    this.loadCurrencies();
  }

  protected saveCurrency(): void {
    if (this.currencyForm.invalid) {
      return;
    }

    const value = this.currencyForm.getRawValue();
    this.creatingCurrency.set(true);

    this.currencyService.create(value, crypto.randomUUID()).subscribe({
      next: () => {
        this.saveCurrencyDialogOpen.set(false);
        this.toastService.success(this.translate.instant('currencies.toast.created'));
        this.currencyForm.reset({ decimalPlaces: 2, isBaseCurrency: false });
        this.creatingCurrency.set(false);
        this.loadCurrencies();
      },
      error: () => {
        this.toastService.error(this.translate.instant('currencies.toast.createFailed'));
        this.creatingCurrency.set(false);
      },
    });
  }

  protected async toggleCurrencyActive(currency: Currency): Promise<void> {
    const nextActive = !currency.isActive;

    if (!nextActive) {
      const confirmed = await this.confirmDialogService.confirm({
        title: this.translate.instant('currencies.confirmDeactivate.title'),
        message: this.translate.instant('currencies.confirmDeactivate.message', { name: currency.name }),
        confirmLabel: this.translate.instant('common.deactivate'),
        variant: 'danger',
      });

      if (!confirmed) {
        return;
      }
    }

    this.currencyService.setActive(currency.id, nextActive).subscribe({
      next: () => {
        this.toastService.success(this.translate.instant(nextActive ? 'currencies.toast.activated' : 'currencies.toast.deactivated'));
        this.loadCurrencies();
      },
      error: () => this.toastService.error(this.translate.instant('currencies.toast.statusFailed')),
    });
  }

  protected loadCurrencies(): void {
    this.currencyService.list(this.showInactive()).subscribe((currencies) => this.currencies.set(currencies));
  }
}
