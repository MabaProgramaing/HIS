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
    CardModule,
    CheckboxModule,
    InputTextModule,
    TableModule,
    TagModule,
    TranslatePipe,
  ],
  template: `
    <gl-app-shell-layout>
      <div gl-sidebar-nav>
        <his-billing-nav />
      </div>

      <div class="currency-page">
        <header class="currency-page__header">
          <div>
            <h1>{{ 'currencies.title' | translate }}</h1>
            <p class="currency-page__subtitle">{{ 'currencies.subtitle' | translate }}</p>
          </div>
          <p-button [label]="'currencies.newCurrency' | translate" icon="pi pi-plus" (onClick)="saveCurrencyDialogOpen.set(true)" />
        </header>

        <div class="currency-page__grid">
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

          <p-card>
            <ng-template #header>
              <div class="currency-page__card-header">
                <span class="currency-page__card-title">{{ 'currencies.title' | translate }}</span>
                <label class="currency-page__toggle" for="currency-show-inactive">
                  <p-checkbox
                    inputId="currency-show-inactive"
                    [ngModel]="showInactive()"
                    (ngModelChange)="toggleShowInactive()"
                    [binary]="true"
                    [ngModelOptions]="{ standalone: true }"
                  />
                  {{ 'common.showInactive' | translate }}
                </label>
              </div>
            </ng-template>

            @if (currencies().length === 0) {
              <div class="currency-page__empty">
                <span class="billing-empty__icon"><i class="pi pi-money-bill" aria-hidden="true"></i></span>
                <p class="billing-empty__title">{{ 'currencies.emptyTitle' | translate }}</p>
                <p class="billing-empty__subtitle">{{ 'currencies.emptyHint' | translate }}</p>
              </div>
            } @else {
              <p-table [value]="currencies()" dataKey="id" styleClass="billing-table">
                <ng-template #header>
                  <tr>
                    <th>{{ 'common.code' | translate }}</th>
                    <th>{{ 'common.name' | translate }}</th>
                    <th>{{ 'currencies.symbol' | translate }}</th>
                    <th>{{ 'currencies.decimals' | translate }}</th>
                    <th>{{ 'currencies.base' | translate }}</th>
                    <th>{{ 'common.status' | translate }}</th>
                    <th class="currency-page__actions-col">{{ 'common.actions' | translate }}</th>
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
                        <p-tag severity="info" [value]="'currencies.base' | translate" />
                      }
                    </td>
                    <td><p-tag [severity]="currency.isActive ? 'success' : 'secondary'" [value]="(currency.isActive ? 'common.active' : 'common.inactive') | translate" /></td>
                    <td class="currency-page__actions-col">
                      <p-button
                        severity="secondary"
                        [text]="true"
                        [label]="(currency.isActive ? 'common.deactivate' : 'common.activate') | translate"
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

  private loadCurrencies(): void {
    this.currencyService.list(this.showInactive()).subscribe((currencies) => this.currencies.set(currencies));
  }
}
