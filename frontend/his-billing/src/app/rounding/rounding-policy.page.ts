import { ChangeDetectionStrategy, Component, computed, inject, signal } from '@angular/core';
import { FormsModule } from '@angular/forms';
import { TranslatePipe, TranslateService } from '@ngx-translate/core';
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
  { value: null, label: 'rounding.cash.none' },
  { value: 0.01, label: '0.01' },
  { value: 0.05, label: '0.05' },
  { value: 0.1, label: '0.10' },
  { value: 0.25, label: '0.25' },
  { value: 0.5, label: '0.50' },
  { value: 1, label: '1.00' },
];

type RuleKey = 'price' | 'line' | 'invoice' | 'tax' | 'exchangeRate';

const METHODS: { value: RoundingMethod; label: string }[] = [
  { value: 'HalfEven', label: 'rounding.method.HalfEven' },
  { value: 'HalfAwayFromZero', label: 'rounding.method.HalfAwayFromZero' },
  { value: 'TowardZero', label: 'rounding.method.TowardZero' },
  { value: 'AwayFromZero', label: 'rounding.method.AwayFromZero' },
];

const RULES: { key: RuleKey; label: string; hint: string; maxDecimals: number }[] = [
  { key: 'price', label: 'rounding.rule.price', hint: 'rounding.rule.priceHint', maxDecimals: 4 },
  { key: 'line', label: 'rounding.rule.line', hint: 'rounding.rule.lineHint', maxDecimals: 4 },
  { key: 'invoice', label: 'rounding.rule.invoice', hint: 'rounding.rule.invoiceHint', maxDecimals: 4 },
  { key: 'tax', label: 'rounding.rule.tax', hint: 'rounding.rule.taxHint', maxDecimals: 4 },
  { key: 'exchangeRate', label: 'rounding.rule.exchangeRate', hint: 'rounding.rule.exchangeRateHint', maxDecimals: 8 },
];

/**
 * The Rounding Engine's rules (spec §94). Each figure pricing, tax and currency conversion produce is rounded by
 * one of these; the defaults reproduce the figures from before rounding was configurable.
 */
@Component({
  selector: 'his-billing-rounding-policy-page',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [AppShellLayoutComponent, FormsModule, BillingNavComponent, ButtonModule, CardModule, InputTextModule, SelectModule, TableModule, TagModule, TranslatePipe],
  template: `
    <gl-app-shell-layout>
      <div gl-sidebar-nav>
        <his-billing-nav />
      </div>

      <div class="rnd-page">
        <header class="rnd-page__header">
          <div>
            <h1>{{ 'rounding.title' | translate }}</h1>
            <p class="rnd-page__subtitle">
              {{ 'rounding.subtitle' | translate }}
            </p>
          </div>
          @if (policy(); as p) {
            <p-tag [severity]="p.isConfigured ? 'info' : 'secondary'" [value]="(p.isConfigured ? 'rounding.configured' : 'rounding.systemDefaults') | translate" />
          }
        </header>

        @if (policy(); as p) {
          <p-card>
            <p-table [value]="rules" styleClass="billing-table">
              <ng-template #header>
                <tr>
                  <th>{{ 'rounding.col.figure' | translate }}</th>
                  <th>{{ 'rounding.col.appliesTo' | translate }}</th>
                  <th>{{ 'rounding.col.decimals' | translate }}</th>
                  <th>{{ 'rounding.col.method' | translate }}</th>
                </tr>
              </ng-template>
              <ng-template #body let-rule>
                <tr>
                  <td>{{ rule.label | translate }}</td>
                  <td class="rnd-page__hint">{{ rule.hint | translate }}</td>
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
                      [attr.aria-label]="'rounding.decimalsAria' | translate: { figure: (rule.label | translate) }"
                    />
                  </td>
                  <td>
                    <p-select
                      [options]="methods()"
                      optionLabel="label"
                      optionValue="value"
                      [disabled]="!canWrite()"
                      [ngModel]="ruleOf(p, rule.key).method"
                      (ngModelChange)="setMethod(rule.key, $event)"
                      [ariaLabel]="'rounding.methodAria' | translate: { figure: (rule.label | translate) }"
                    />
                  </td>
                </tr>
              </ng-template>
              <ng-template #footer>
                <tr>
                  <td>{{ 'rounding.currencyConversion' | translate }}</td>
                  <td class="rnd-page__hint">{{ 'rounding.currencyConversionHint' | translate }}</td>
                  <td>{{ 'rounding.currencysOwn' | translate }}</td>
                  <td>
                    <p-select
                      [options]="methods()"
                      optionLabel="label"
                      optionValue="value"
                      [disabled]="!canWrite()"
                      [ngModel]="p.currencyMethod"
                      (ngModelChange)="setCurrencyMethod($event)"
                      [ariaLabel]="'rounding.currencyConversionMethod' | translate"
                    />
                  </td>
                </tr>
                <tr>
                  <td>{{ 'rounding.cashRounding' | translate }}</td>
                  <td class="rnd-page__hint">
                    {{ 'rounding.cashRoundingHint' | translate }}
                  </td>
                  <td>{{ 'rounding.increment' | translate }}</td>
                  <td>
                    <p-select
                      [options]="cashIncrements()"
                      optionLabel="label"
                      optionValue="value"
                      [disabled]="!canWrite()"
                      [ngModel]="p.cashRoundingIncrement"
                      (ngModelChange)="setCashIncrement($event)"
                      [ariaLabel]="'rounding.cashRoundingIncrement' | translate"
                    />
                  </td>
                </tr>
              </ng-template>
            </p-table>

            @if (canWrite()) {
              <div class="rnd-page__actions">
                <p-button [label]="'rounding.saveRules' | translate" [loading]="saving()" [disabled]="!valid()" (onClick)="save()" />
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
  private readonly translate = inject(TranslateService);

  protected readonly methods = computed(() => {
    this.translate.currentLang();
    return METHODS.map((m) => ({ ...m, label: this.translate.instant(m.label) }));
  });
  protected readonly cashIncrements = computed(() => {
    this.translate.currentLang();
    return CASH_INCREMENTS.map((c) => (c.value === null ? { ...c, label: this.translate.instant(c.label) } : c));
  });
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
        this.toast.success(this.translate.instant('rounding.saved'));
        this.saving.set(false);
        this.load();
      },
      error: (err) => {
        this.toast.error(err?.error?.detail ?? this.translate.instant('rounding.saveFailed'));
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
