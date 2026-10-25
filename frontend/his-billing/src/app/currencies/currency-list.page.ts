import { ChangeDetectionStrategy, Component, computed, inject, signal } from '@angular/core';
import { FormBuilder, FormsModule, ReactiveFormsModule, Validators } from '@angular/forms';
import {
  AppShellLayoutComponent, ConfirmDialogService, DataTableCellDirective, DataTableComponent, DataTableFiltersDirective,
  ToastService, type DataTableColumn,
} from '@greenland/his-shared';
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
    FormsModule,
    ReactiveFormsModule,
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
          <form [formGroup]="currencyForm" (ngSubmit)="saveCurrency()" class="currency-page__form">
            <label class="currency-page__field">
              {{ 'currencies.codeIso' | translate }} <span class="currency-page__required" aria-hidden="true">*</span>
              <input pInputText formControlName="code" maxlength="3" placeholder="USD" />
            </label>
            <label class="currency-page__field">
              {{ 'common.name' | translate }} <span class="currency-page__required" aria-hidden="true">*</span>
              <input pInputText formControlName="name" [placeholder]="'currencies.namePlaceholder' | translate" />
            </label>
            <label class="currency-page__field">
              {{ 'currencies.symbol' | translate }} <span class="currency-page__required" aria-hidden="true">*</span>
              <input pInputText formControlName="symbol" placeholder="$" />
            </label>
            <label class="currency-page__field">
              {{ 'currencies.decimalPlaces' | translate }} <span class="currency-page__required" aria-hidden="true">*</span>
              <input pInputText type="number" min="0" max="6" formControlName="decimalPlaces" />
            </label>
            <label class="currency-page__checkbox">
              <p-checkbox formControlName="isBaseCurrency" [binary]="true" inputId="currency-base" />
              {{ 'currencies.baseCurrency' | translate }}
            </label>
            <div class="currency-page__form-actions">
              <p-button type="submit" [loading]="creatingCurrency()" [disabled]="currencyForm.invalid" [label]="'currencies.addCurrency' | translate" />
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
  private readonly formBuilder = inject(FormBuilder);
  private readonly translate = inject(TranslateService);

  protected readonly saveCurrencyDialogOpen = signal(false);
  protected readonly currencies = signal<Currency[]>([]);
  protected readonly creatingCurrency = signal(false);
  protected readonly showInactive = signal(false);

  protected readonly currencyForm = this.formBuilder.nonNullable.group({
    code: ['', [Validators.required, Validators.minLength(3), Validators.maxLength(3)]],
    name: ['', Validators.required],
    symbol: ['', Validators.required],
    decimalPlaces: [2, [Validators.required, Validators.min(0), Validators.max(6)]],
    isBaseCurrency: [false],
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
