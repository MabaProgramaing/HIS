import { ChangeDetectionStrategy, Component, inject, signal } from '@angular/core';
import { FormBuilder, FormsModule, ReactiveFormsModule, Validators } from '@angular/forms';
import { AppShellLayoutComponent, ConfirmDialogService, ToastService } from '@greenland/his-shared';
import { ButtonModule } from 'primeng/button';
import { CardModule } from 'primeng/card';
import { CheckboxModule } from 'primeng/checkbox';
import { DialogModule } from 'primeng/dialog';
import { InputTextModule } from 'primeng/inputtext';
import { TableModule } from 'primeng/table';
import { TagModule } from 'primeng/tag';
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
    CardModule,
    CheckboxModule,
    InputTextModule,
    TableModule,
    TagModule,
  ],
  template: `
    <gl-app-shell-layout>
      <div gl-sidebar-nav>
        <his-billing-nav />
      </div>

      <div class="currency-page">
        <header class="currency-page__header">
          <div>
            <h1>Currencies</h1>
            <p class="currency-page__subtitle">Currencies the system can transact and report in. Exactly one active currency is the base currency.</p>
          </div>
          <p-button label="New Currency" icon="pi pi-plus" (onClick)="saveCurrencyDialogOpen.set(true)" />
        </header>

        <div class="currency-page__grid">
          <p-dialog header="New Currency" [modal]="true" [(visible)]="saveCurrencyDialogOpen" [style]="{ width: 'min(40rem, 95vw)' }">
            <form [formGroup]="currencyForm" (ngSubmit)="saveCurrency()" class="currency-page__form">
              <label class="currency-page__field">
                Code (ISO 4217) <span class="currency-page__required" aria-hidden="true">*</span>
                <input pInputText formControlName="code" maxlength="3" placeholder="USD" />
              </label>
              <label class="currency-page__field">
                Name <span class="currency-page__required" aria-hidden="true">*</span>
                <input pInputText formControlName="name" placeholder="US Dollar" />
              </label>
              <label class="currency-page__field">
                Symbol <span class="currency-page__required" aria-hidden="true">*</span>
                <input pInputText formControlName="symbol" placeholder="$" />
              </label>
              <label class="currency-page__field">
                Decimal Places <span class="currency-page__required" aria-hidden="true">*</span>
                <input pInputText type="number" min="0" max="6" formControlName="decimalPlaces" />
              </label>
              <label class="currency-page__checkbox">
                <p-checkbox formControlName="isBaseCurrency" [binary]="true" inputId="currency-base" />
                Base currency
              </label>
              <div class="currency-page__form-actions">
                <p-button type="submit" [loading]="creatingCurrency()" [disabled]="currencyForm.invalid" label="Add Currency" />
              </div>
            </form>
          </p-dialog>

          <p-card>
            <ng-template #header>
              <div class="currency-page__card-header">
                <span class="currency-page__card-title">Currencies</span>
                <label class="currency-page__toggle" for="currency-show-inactive">
                  <p-checkbox
                    inputId="currency-show-inactive"
                    [ngModel]="showInactive()"
                    (ngModelChange)="toggleShowInactive()"
                    [binary]="true"
                    [ngModelOptions]="{ standalone: true }"
                  />
                  Show inactive
                </label>
              </div>
            </ng-template>

            @if (currencies().length === 0) {
              <div class="currency-page__empty">
                <span class="billing-empty__icon"><i class="pi pi-money-bill" aria-hidden="true"></i></span>
                <p class="billing-empty__title">No currencies yet</p>
                <p class="billing-empty__subtitle">Add the first currency using the button above -- typically your base currency.</p>
              </div>
            } @else {
              <p-table [value]="currencies()" dataKey="id" styleClass="billing-table">
                <ng-template #header>
                  <tr>
                    <th>Code</th>
                    <th>Name</th>
                    <th>Symbol</th>
                    <th>Decimals</th>
                    <th>Base</th>
                    <th>Status</th>
                    <th class="currency-page__actions-col">Actions</th>
                  </tr>
                </ng-template>
                <ng-template #body let-currency>
                  <tr>
                    <td class="currency-page__code">{{ currency.code }}</td>
                    <td>{{ currency.name }}</td>
                    <td>{{ currency.symbol }}</td>
                    <td>{{ currency.decimalPlaces }}</td>
                    <td>
                      @if (currency.isBaseCurrency) {
                        <p-tag severity="info" value="Base" />
                      }
                    </td>
                    <td><p-tag [severity]="currency.isActive ? 'success' : 'secondary'" [value]="currency.isActive ? 'Active' : 'Inactive'" /></td>
                    <td class="currency-page__actions-col">
                      <p-button
                        severity="secondary"
                        [text]="true"
                        [label]="currency.isActive ? 'Deactivate' : 'Activate'"
                        (onClick)="toggleCurrencyActive(currency)"
                      />
                    </td>
                  </tr>
                </ng-template>
              </p-table>
            }
          </p-card>
        </div>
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

  constructor() {
    this.loadCurrencies();
  }

  protected toggleShowInactive(): void {
    this.showInactive.update((value) => !value);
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
        this.toastService.success('Currency created.');
        this.currencyForm.reset({ decimalPlaces: 2, isBaseCurrency: false });
        this.creatingCurrency.set(false);
        this.loadCurrencies();
      },
      error: () => {
        this.toastService.error('Failed to create currency.');
        this.creatingCurrency.set(false);
      },
    });
  }

  protected async toggleCurrencyActive(currency: Currency): Promise<void> {
    const nextActive = !currency.isActive;

    if (!nextActive) {
      const confirmed = await this.confirmDialogService.confirm({
        title: 'Deactivate currency',
        message: `Deactivate "${currency.name}"? It will no longer appear in currency pickers.`,
        confirmLabel: 'Deactivate',
        variant: 'danger',
      });

      if (!confirmed) {
        return;
      }
    }

    this.currencyService.setActive(currency.id, nextActive).subscribe({
      next: () => {
        this.toastService.success(nextActive ? 'Currency activated.' : 'Currency deactivated.');
        this.loadCurrencies();
      },
      error: () => this.toastService.error('Failed to update currency status.'),
    });
  }

  private loadCurrencies(): void {
    this.currencyService.list(this.showInactive()).subscribe((currencies) => this.currencies.set(currencies));
  }
}
