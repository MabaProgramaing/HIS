import { ChangeDetectionStrategy, Component, computed, inject, signal } from '@angular/core';
import { FormBuilder, ReactiveFormsModule, Validators } from '@angular/forms';
import { AppShellLayoutComponent, DataTableComponent, ToastService, localDateKey, type DataTableColumn } from '@greenland/his-shared';
import { ButtonModule } from 'primeng/button';
import { DialogModule } from 'primeng/dialog';
import { InputTextModule } from 'primeng/inputtext';
import { SelectModule } from 'primeng/select';
import { TranslatePipe, TranslateService } from '@ngx-translate/core';
import { Currency } from '../currencies/currency.models';
import { CurrencyService } from '../currencies/currency.service';
import { BillingNavComponent } from '../shared/billing-nav.component';
import { ExchangeRate } from './exchange-rate.models';
import { ExchangeRateService } from './exchange-rate.service';

const ISO_DATE_PATTERN = /^\d{4}-\d{2}-\d{2}$/;

function today(): string {
  return localDateKey();
}

@Component({
  selector: 'his-billing-exchange-rate-list-page',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [
    AppShellLayoutComponent,
    DialogModule,
    ReactiveFormsModule,
    BillingNavComponent,
    ButtonModule,
    DataTableComponent,
    InputTextModule,
    SelectModule,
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
            <form [formGroup]="form" (ngSubmit)="save()" class="rate-page__form">
              <label class="rate-page__field">
                {{ 'common.currency' | translate }} <span class="rate-page__required" aria-hidden="true">*</span>
                <p-select formControlName="currencyCode" [options]="nonBaseCurrencies()" optionLabel="code" optionValue="code" [placeholder]="'exchangeRates.selectCurrency' | translate" />
              </label>
              <label class="rate-page__field">
                {{ 'exchangeRates.rateLabel' | translate }} <span class="rate-page__required" aria-hidden="true">*</span>
                <input pInputText type="number" min="0.00000001" step="0.00000001" formControlName="rate" />
              </label>
              <label class="rate-page__field">
                {{ 'exchangeRates.effectiveDate' | translate }} <span class="rate-page__required" aria-hidden="true">*</span>
                <input pInputText formControlName="effectiveDate" placeholder="YYYY-MM-DD" />
              </label>
              <div class="rate-page__form-actions">
                <p-button type="submit" [loading]="creating()" [disabled]="form.invalid" [label]="'exchangeRates.addRate' | translate" />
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
  private readonly formBuilder = inject(FormBuilder);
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

  protected readonly form = this.formBuilder.nonNullable.group({
    currencyCode: [null as string | null, Validators.required],
    rate: [0, [Validators.required, Validators.min(0.00000001)]],
    effectiveDate: [today(), [Validators.required, Validators.pattern(ISO_DATE_PATTERN)]],
  });

  constructor() {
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
