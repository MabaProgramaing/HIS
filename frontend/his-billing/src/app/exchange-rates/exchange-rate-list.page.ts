import { ChangeDetectionStrategy, Component, computed, inject, signal } from '@angular/core';
import { FormsModule, Validators } from '@angular/forms';
import { AppShellLayoutComponent, DataTableComponent, ToastService, localDateKey, type DataTableColumn } from '@greenland/his-shared';
import type { FieldDefinition, FieldOption, FormDefinition } from '@greenland/forms';
import { DynamicFormComponent, FieldRegistryService, buildFormGroup, registerDefaultFields, trackFormInstanceState } from '@greenland/forms';
import { ButtonModule } from 'primeng/button';
import { DialogModule } from 'primeng/dialog';
import { TranslatePipe, TranslateService } from '@ngx-translate/core';
import { Currency } from '../currencies/currency.models';
import { CurrencyService } from '../currencies/currency.service';
import { BillingNavComponent } from '../shared/billing-nav.component';
import { ExchangeRate } from './exchange-rate.models';
import { ExchangeRateService } from './exchange-rate.service';

function today(): string {
  return localDateKey();
}

@Component({
  selector: 'his-billing-exchange-rate-list-page',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [
    AppShellLayoutComponent,
    DialogModule,
    DynamicFormComponent,
    FormsModule,
    BillingNavComponent,
    ButtonModule,
    DataTableComponent,
    TranslatePipe,
  ],
  template: `
    <gl-app-shell-layout>
      <div gl-sidebar-nav>
        <his-billing-nav />
      </div>

      <div class="rate-page">
        <div class="rate-page__grid">
          <p-dialog [header]="'exchangeRates.newRate' | translate" [modal]="true" [(visible)]="saveDialogOpen" [style]="{ width: 'min(40rem, 95vw)' }">
            <p class="rate-page__hint">{{ 'exchangeRates.hint' | translate }}</p>
            <form (ngSubmit)="save()" class="rate-page__form">
              <pf-dynamic-form [definition]="formDefinition()" [form]="form" />
              <div class="rate-page__form-actions">
                <p-button type="submit" [loading]="creating()" [disabled]="!formState.valid()" [label]="'exchangeRates.addRate' | translate" />
              </div>
            </form>
          </p-dialog>

          <gl-data-table
            [items]="rates()"
            [columns]="columns()"
            [lazy]="false"
            [rowKey]="'id'"
            [title]="'exchangeRates.title' | translate"
            [description]="'exchangeRates.subtitle' | translate"
          >
            <p-button toolbar-actions [label]="'exchangeRates.newRate' | translate" icon="pi pi-plus" (onClick)="saveDialogOpen.set(true)" />
          </gl-data-table>
        </div>
      </div>
    </gl-app-shell-layout>
  `,
  styleUrl: './exchange-rate-list.page.scss',
})
export class ExchangeRateListPage {
  private readonly exchangeRateService = inject(ExchangeRateService);
  private readonly currencyService = inject(CurrencyService);
  private readonly toastService = inject(ToastService);
  private readonly translate = inject(TranslateService);

  protected readonly saveDialogOpen = signal(false);
  protected readonly rates = signal<ExchangeRate[]>([]);
  protected readonly currencies = signal<Currency[]>([]);
  protected readonly creating = signal(false);

  protected readonly nonBaseCurrencies = computed(() => this.currencies().filter((c) => !c.isBaseCurrency));

  protected readonly columns = computed<DataTableColumn<ExchangeRate>[]>(() => {
    this.translate.currentLang();
    return [
      { key: 'currency', header: this.translate.instant('common.currency'), alwaysVisible: true, cell: (row) => row.currencyCode },
      { key: 'rate', header: this.translate.instant('exchangeRates.rate'), cell: (row) => String(row.rate) },
      { key: 'effectiveDate', header: this.translate.instant('exchangeRates.effectiveDate'), cell: (row) => row.effectiveDate },
      { key: 'source', header: this.translate.instant('exchangeRates.source'), cell: (row) => this.translate.instant('exchangeRates.sources.' + row.source) },
    ];
  });

  protected readonly currencyOptions = computed<readonly FieldOption[]>(() => this.nonBaseCurrencies().map((c) => ({ id: c.code, label: c.code })));

  private static readonly FIELDS: readonly FieldDefinition[] = [
    { key: 'currencyCode', fieldType: 'select', required: true },
    { key: 'rate', fieldType: 'number', required: true, validators: [Validators.min(0.00000001)] },
    { key: 'effectiveDate', fieldType: 'date', required: true },
  ];

  protected readonly form = buildFormGroup({ id: 'exchange-rate', fields: ExchangeRateListPage.FIELDS }, { rate: 0, effectiveDate: today() });
  protected readonly formState = trackFormInstanceState(this.form);

  protected readonly formDefinition = computed<FormDefinition>(() => {
    this.translate.currentLang();
    return {
      id: 'exchange-rate',
      fields: [
        { ...ExchangeRateListPage.FIELDS[0], label: this.translate.instant('common.currency'), props: { options: this.currencyOptions(), placeholder: this.translate.instant('exchangeRates.selectCurrency') } },
        { ...ExchangeRateListPage.FIELDS[1], label: this.translate.instant('exchangeRates.rateLabel'), props: { min: 0.00000001, step: 0.00000001 } },
        { ...ExchangeRateListPage.FIELDS[2], label: this.translate.instant('exchangeRates.effectiveDate') },
      ],
    };
  });

  constructor() {
    registerDefaultFields(inject(FieldRegistryService));
    this.loadRates();
    this.currencyService.list(false).subscribe((currencies) => this.currencies.set(currencies));
  }

  protected save(): void {
    if (this.form.invalid) {
      return;
    }

    const value = this.form.getRawValue();

    if (value.currencyCode === null) {
      return;
    }

    this.creating.set(true);

    this.exchangeRateService
      .create({ currencyCode: value.currencyCode, rate: value.rate, effectiveDate: value.effectiveDate, source: 'Manual' }, crypto.randomUUID())
      .subscribe({
        next: () => {
          this.saveDialogOpen.set(false);
          this.toastService.success(this.translate.instant('exchangeRates.toast.recorded'));
          this.form.reset({ rate: 0, effectiveDate: today() });
          this.creating.set(false);
          this.loadRates();
        },
        error: (err) => {
          this.toastService.error(err?.error?.detail ?? this.translate.instant('exchangeRates.toast.recordFailed'));
          this.creating.set(false);
        },
      });
  }

  private loadRates(): void {
    this.exchangeRateService.list().subscribe((rates) => this.rates.set(rates));
  }
}
