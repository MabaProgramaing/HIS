import { ChangeDetectionStrategy, Component, computed, inject, signal } from '@angular/core';
import { FormsModule } from '@angular/forms';
import { ApiClient, AppShellLayoutComponent, AuthService, ToastService } from '@greenland/his-shared';
import { ButtonModule } from 'primeng/button';
import { CardModule } from 'primeng/card';
import { InputTextModule } from 'primeng/inputtext';
import { SelectModule } from 'primeng/select';
import { TableModule } from 'primeng/table';
import { TagModule } from 'primeng/tag';
import { BillingNavComponent } from '../shared/billing-nav.component';

type RoundingMethod = 'HalfEven' | 'HalfAwayFromZero' | 'TowardZero' | 'AwayFromZero';

interface RoundingRule {
  decimals: number;
  method: RoundingMethod;
}

interface RoundingPolicy {
  price: RoundingRule;
  line: RoundingRule;
  invoice: RoundingRule;
  tax: RoundingRule;
  exchangeRate: RoundingRule;
  currencyMethod: RoundingMethod;
  isConfigured: boolean;
  /** The smallest coin cash is counted in; null when cash is paid to the cent. */
  cashRoundingIncrement: number | null;
}

const CASH_INCREMENTS: { value: number | null; label: string }[] = [
  { value: null, label: 'No cash rounding' },
  { value: 0.01, label: '0.01' },
  { value: 0.05, label: '0.05' },
  { value: 0.1, label: '0.10' },
  { value: 0.25, label: '0.25' },
  { value: 0.5, label: '0.50' },
  { value: 1, label: '1.00' },
];

type RuleKey = 'price' | 'line' | 'invoice' | 'tax' | 'exchangeRate';

const METHODS: { value: RoundingMethod; label: string }[] = [
  { value: 'HalfEven', label: 'Half to even (banker’s)' },
  { value: 'HalfAwayFromZero', label: 'Half away from zero' },
  { value: 'TowardZero', label: 'Truncate (toward zero)' },
  { value: 'AwayFromZero', label: 'Always up (away from zero)' },
];

const RULES: { key: RuleKey; label: string; hint: string; maxDecimals: number }[] = [
  { key: 'price', label: 'Price', hint: 'Quantity x unit price on each line.', maxDecimals: 4 },
  { key: 'line', label: 'Line', hint: 'Percentage discounts worked out on a line.', maxDecimals: 4 },
  { key: 'invoice', label: 'Invoice', hint: 'An invoice-wide discount and its share on each line.', maxDecimals: 4 },
  { key: 'tax', label: 'Tax', hint: 'Each tax component on a line, and the tax transactions recorded for it.', maxDecimals: 4 },
  { key: 'exchangeRate', label: 'Exchange rate', hint: 'A rate as it is recorded.', maxDecimals: 8 },
];

/**
 * The Rounding Engine's rules (spec §94). Each figure pricing, tax and currency conversion produce is rounded by
 * one of these; the defaults reproduce the figures from before rounding was configurable.
 */
@Component({
  selector: 'his-billing-rounding-policy-page',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [AppShellLayoutComponent, FormsModule, BillingNavComponent, ButtonModule, CardModule, InputTextModule, SelectModule, TableModule, TagModule],
  template: `
    <gl-app-shell-layout>
      <div gl-sidebar-nav>
        <his-billing-nav />
      </div>

      <div class="rnd-page">
        <header class="rnd-page__header">
          <div>
            <h1>Rounding Rules</h1>
            <p class="rnd-page__subtitle">
              How every figure is rounded (spec §94). Money is stored to 4 decimals, rates to 8. Draft invoices priced under
              earlier rules are refused at posting and must be recreated.
            </p>
          </div>
          @if (policy(); as p) {
            <p-tag [severity]="p.isConfigured ? 'info' : 'secondary'" [value]="p.isConfigured ? 'Configured' : 'System defaults'" />
          }
        </header>

        @if (policy(); as p) {
          <p-card>
            <p-table [value]="rules" styleClass="billing-table">
              <ng-template #header>
                <tr>
                  <th>Figure</th>
                  <th>Applies to</th>
                  <th>Decimals</th>
                  <th>Method</th>
                </tr>
              </ng-template>
              <ng-template #body let-rule>
                <tr>
                  <td>{{ rule.label }}</td>
                  <td class="rnd-page__hint">{{ rule.hint }}</td>
                  <td>
                    <input
                      pInputText
                      type="number"
                      min="0"
                      [max]="rule.maxDecimals"
                      class="rnd-page__decimals"
                      [disabled]="!canWrite()"
                      [ngModel]="ruleOf(p, rule.key).decimals"
                      (ngModelChange)="setDecimals(rule.key, $event)"
                      [attr.aria-label]="rule.label + ' decimals'"
                    />
                  </td>
                  <td>
                    <p-select
                      [options]="methods"
                      optionLabel="label"
                      optionValue="value"
                      [disabled]="!canWrite()"
                      [ngModel]="ruleOf(p, rule.key).method"
                      (ngModelChange)="setMethod(rule.key, $event)"
                      [ariaLabel]="rule.label + ' method'"
                    />
                  </td>
                </tr>
              </ng-template>
              <ng-template #footer>
                <tr>
                  <td>Currency conversion</td>
                  <td class="rnd-page__hint">An amount converted into a currency, at that currency's own decimal places.</td>
                  <td>Currency's</td>
                  <td>
                    <p-select
                      [options]="methods"
                      optionLabel="label"
                      optionValue="value"
                      [disabled]="!canWrite()"
                      [ngModel]="p.currencyMethod"
                      (ngModelChange)="setCurrencyMethod($event)"
                      ariaLabel="Currency conversion method"
                    />
                  </td>
                </tr>
                <tr>
                  <td>Cash rounding</td>
                  <td class="rnd-page__hint">
                    The smallest coin cash is counted in. A cash payment marked for rounding settles an invoice that is off by less than
                    this; the difference goes to the "CashRoundingDifference" posting rule's accounts.
                  </td>
                  <td>Increment</td>
                  <td>
                    <p-select
                      [options]="cashIncrements"
                      optionLabel="label"
                      optionValue="value"
                      [disabled]="!canWrite()"
                      [ngModel]="p.cashRoundingIncrement"
                      (ngModelChange)="setCashIncrement($event)"
                      ariaLabel="Cash rounding increment"
                    />
                  </td>
                </tr>
              </ng-template>
            </p-table>

            @if (canWrite()) {
              <div class="rnd-page__actions">
                <p-button label="Save Rules" [loading]="saving()" [disabled]="!valid()" (onClick)="save()" />
              </div>
            }
          </p-card>
        }
      </div>
    </gl-app-shell-layout>
  `,
  styleUrl: './rounding-policy.page.scss',
})
export class RoundingPolicyPage {
  private readonly api = inject(ApiClient);
  private readonly toast = inject(ToastService);
  private readonly auth = inject(AuthService);

  protected readonly methods = METHODS;
  protected readonly cashIncrements = CASH_INCREMENTS;
  protected readonly rules = RULES;
  protected readonly policy = signal<RoundingPolicy | null>(null);
  protected readonly saving = signal(false);
  protected readonly canWrite = computed(() => this.auth.currentUser()?.permissions.includes('billing:rounding-policy:write') ?? false);
  protected readonly valid = computed(() => {
    const p = this.policy();
    return !!p && RULES.every((r) => Number.isInteger(p[r.key].decimals) && p[r.key].decimals >= 0 && p[r.key].decimals <= r.maxDecimals);
  });

  constructor() {
    this.load();
  }

  protected ruleOf(p: RoundingPolicy, key: RuleKey): RoundingRule {
    return p[key];
  }

  protected setDecimals(key: RuleKey, value: number | string): void {
    this.update((p) => ({ ...p, [key]: { ...p[key], decimals: Number(value) } }));
  }

  protected setMethod(key: RuleKey, method: RoundingMethod): void {
    this.update((p) => ({ ...p, [key]: { ...p[key], method } }));
  }

  protected setCurrencyMethod(method: RoundingMethod): void {
    this.update((p) => ({ ...p, currencyMethod: method }));
  }

  protected setCashIncrement(increment: number | null): void {
    this.update((p) => ({ ...p, cashRoundingIncrement: increment }));
  }

  protected save(): void {
    const p = this.policy();

    if (!p) {
      return;
    }

    this.saving.set(true);
    const { isConfigured: _ignored, ...request } = p;

    this.api.put<void>('/billing/rounding-policy', request).subscribe({
      next: () => {
        this.toast.success('Rounding rules saved.');
        this.saving.set(false);
        this.load();
      },
      error: (err) => {
        this.toast.error(err?.error?.detail ?? 'Failed to save the rounding rules.');
        this.saving.set(false);
      },
    });
  }

  private update(change: (p: RoundingPolicy) => RoundingPolicy): void {
    const p = this.policy();

    if (p) {
      this.policy.set(change(p));
    }
  }

  private load(): void {
    this.api.get<RoundingPolicy>('/billing/rounding-policy').subscribe((p) => this.policy.set(p));
  }
}
