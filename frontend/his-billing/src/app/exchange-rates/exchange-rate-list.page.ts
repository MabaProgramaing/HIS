import { ChangeDetectionStrategy, Component, computed, inject, signal } from '@angular/core';
import { FormBuilder, ReactiveFormsModule, Validators } from '@angular/forms';
import { AppShellLayoutComponent, ToastService } from '@greenland/his-shared';
import { ButtonModule } from 'primeng/button';
import { CardModule } from 'primeng/card';
import { DialogModule } from 'primeng/dialog';
import { InputTextModule } from 'primeng/inputtext';
import { SelectModule } from 'primeng/select';
import { TableModule } from 'primeng/table';
import { Currency } from '../currencies/currency.models';
import { CurrencyService } from '../currencies/currency.service';
import { BillingNavComponent } from '../shared/billing-nav.component';
import { ExchangeRate } from './exchange-rate.models';
import { ExchangeRateService } from './exchange-rate.service';

const ISO_DATE_PATTERN = /^\d{4}-\d{2}-\d{2}$/;

function today(): string {
  return new Date().toISOString().slice(0, 10);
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
    CardModule,
    InputTextModule,
    SelectModule,
    TableModule,
  ],
  template: `
    <gl-app-shell-layout>
      <div gl-sidebar-nav>
        <his-billing-nav />
      </div>

      <div class="rate-page">
        <header class="rate-page__header">
          <div>
            <h1>Exchange Rates</h1>
            <p class="rate-page__subtitle">
              Units of the base currency one unit of another currency is worth. A Journal Entry line uses whichever rate is effective on or before its entry date.
            </p>
          </div>
          <p-button label="New Exchange Rate" icon="pi pi-plus" (onClick)="saveDialogOpen.set(true)" />
        </header>

        <div class="rate-page__grid">
          <p-dialog header="New Exchange Rate" [modal]="true" [(visible)]="saveDialogOpen" [style]="{ width: 'min(40rem, 95vw)' }">
            <p class="rate-page__hint">Rates are never edited -- to correct one, add a new rate with a later effective date.</p>
            <form [formGroup]="form" (ngSubmit)="save()" class="rate-page__form">
              <label class="rate-page__field">
                Currency <span class="rate-page__required" aria-hidden="true">*</span>
                <p-select formControlName="currencyCode" [options]="nonBaseCurrencies()" optionLabel="code" optionValue="code" placeholder="Select currency..." />
              </label>
              <label class="rate-page__field">
                Rate (per 1 unit, in base currency) <span class="rate-page__required" aria-hidden="true">*</span>
                <input pInputText type="number" min="0.00000001" step="0.00000001" formControlName="rate" />
              </label>
              <label class="rate-page__field">
                Effective Date <span class="rate-page__required" aria-hidden="true">*</span>
                <input pInputText formControlName="effectiveDate" placeholder="YYYY-MM-DD" />
              </label>
              <div class="rate-page__form-actions">
                <p-button type="submit" [loading]="creating()" [disabled]="form.invalid" label="Add Rate" />
              </div>
            </form>
          </p-dialog>

          <p-card header="Rates">
            @if (rates().length === 0) {
              <div class="rate-page__empty">
                <span class="billing-empty__icon"><i class="pi pi-percentage" aria-hidden="true"></i></span>
                <p class="billing-empty__title">No exchange rates yet</p>
                <p class="billing-empty__subtitle">Add one using the button above -- required before a non-base-currency journal entry line can be posted.</p>
              </div>
            } @else {
              <p-table [value]="rates()" dataKey="id" styleClass="billing-table">
                <ng-template #header>
                  <tr>
                    <th>Currency</th>
                    <th>Rate</th>
                    <th>Effective Date</th>
                    <th>Source</th>
                  </tr>
                </ng-template>
                <ng-template #body let-rate>
                  <tr>
                    <td class="rate-page__code">{{ rate.currencyCode }}</td>
                    <td>{{ rate.rate }}</td>
                    <td>{{ rate.effectiveDate }}</td>
                    <td>{{ rate.source }}</td>
                  </tr>
                </ng-template>
              </p-table>
            }
          </p-card>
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

  protected readonly saveDialogOpen = signal(false);
  protected readonly rates = signal<ExchangeRate[]>([]);
  protected readonly currencies = signal<Currency[]>([]);
  protected readonly creating = signal(false);

  protected readonly nonBaseCurrencies = computed(() => this.currencies().filter((c) => !c.isBaseCurrency));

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
          this.toastService.success('Exchange rate recorded.');
          this.form.reset({ rate: 0, effectiveDate: today() });
          this.creating.set(false);
          this.loadRates();
        },
        error: (err) => {
          this.toastService.error(err?.error?.detail ?? 'Failed to record exchange rate.');
          this.creating.set(false);
        },
      });
  }

  private loadRates(): void {
    this.exchangeRateService.list().subscribe((rates) => this.rates.set(rates));
  }
}
