import { DecimalPipe, DatePipe } from '@angular/common';
import { ChangeDetectionStrategy, Component, computed, inject, signal } from '@angular/core';
import { TranslatePipe, TranslateService } from '@ngx-translate/core';
import { FormBuilder, FormsModule, ReactiveFormsModule } from '@angular/forms';
import { AppShellLayoutComponent, AuthService, ToastService } from '@greenland/his-shared';
import { ButtonModule } from 'primeng/button';
import { CardModule } from 'primeng/card';
import { CheckboxModule } from 'primeng/checkbox';
import { InputTextModule } from 'primeng/inputtext';
import { SelectModule } from 'primeng/select';
import { TableModule } from 'primeng/table';
import { TagModule } from 'primeng/tag';
import { ItemLookup, ItemLookupService } from '../price-lists/item-lookup.service';
import { BillingNavComponent } from '../shared/billing-nav.component';
import {
  ItemSalesControl,
  SALES_CONTROL_ACTION_OPTIONS,
  SalesControlAction,
  SalesControlApproval,
  SalesControlApprovalStatus,
  SalesControlService,
} from './sales-control.service';

function numberOrNull(value: unknown): number | null {
  return value === null || value === undefined || value === '' ? null : Number(value);
}

/**
 * Sales controls (spec §124-125): the margin floor, discount ceilings and loss-making rule for every sale, minimum prices
 * and restrictions per item, and the approvals that let a sales order or invoice past them.
 */
@Component({
  selector: 'his-billing-sales-control-page',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [
    AppShellLayoutComponent,
    BillingNavComponent,
    ButtonModule,
    CardModule,
    CheckboxModule,
    DatePipe,
    DecimalPipe,
    FormsModule,
    InputTextModule,
    ReactiveFormsModule,
    SelectModule,
    TableModule,
    TagModule,
    TranslatePipe,
  ],
  template: `
    <gl-app-shell-layout>
      <div gl-sidebar-nav>
        <his-billing-nav />
      </div>

      <div class="sc-page">
        <header class="sc-page__header">
          <div>
            <h1>{{ 'salesControls.title' | translate }}</h1>
            <p class="sc-page__subtitle">{{ 'salesControls.subtitle' | translate }}</p>
          </div>
        </header>

        <p-card [header]="'salesControls.policy.title' | translate">
          <form [formGroup]="policyForm" (ngSubmit)="savePolicy()" class="sc-page__form">
            <div class="sc-page__row">
              <label class="sc-page__field">
                {{ 'salesControls.policy.minimumMargin' | translate }}
                <input pInputText type="number" step="0.01" formControlName="minimumMarginPercent" [placeholder]="'salesControls.policy.noFloor' | translate" [readonly]="!canManage()" />
              </label>
              <label class="sc-page__field">
                {{ 'salesControls.policy.maximumDiscount' | translate }}
                <input pInputText type="number" step="0.01" min="0" max="100" formControlName="maximumDiscountPercent" [placeholder]="'salesControls.policy.noCeiling' | translate" [readonly]="!canManage()" />
              </label>
              <label class="sc-page__field">
                {{ 'salesControls.policy.manualDiscountApproval' | translate }}
                <input pInputText type="number" step="0.01" min="0" max="100" formControlName="manualDiscountApprovalPercent" [placeholder]="'salesControls.noneParen' | translate" [readonly]="!canManage()" />
              </label>
              <label class="sc-page__field">
                {{ 'salesControls.policy.whenBreached' | translate }}
                <p-select formControlName="action" [options]="actions()" optionLabel="label" optionValue="value" />
              </label>
            </div>
            <label class="sc-page__toggle">
              <p-checkbox formControlName="flagLossMakingSales" [binary]="true" inputId="sc-loss" />
              <span>{{ 'salesControls.policy.flagLoss' | translate }}</span>
            </label>
            @if (canManage()) {
              <div class="sc-page__actions">
                <p-button type="submit" [label]="'salesControls.policy.save' | translate" [loading]="savingPolicy()" />
              </div>
            }
          </form>
        </p-card>

        <p-card [header]="'salesControls.items.title' | translate">
          @if (canManage()) {
            <div class="sc-page__row">
              <label class="sc-page__field">
                {{ 'salesControls.items.item' | translate }}
                <p-select [options]="itemOptions()" optionLabel="label" optionValue="id" [filter]="true" filterBy="label" [placeholder]="'salesControls.items.selectItem' | translate" [ngModel]="itemId()" (ngModelChange)="itemId.set($event)" />
              </label>
              <label class="sc-page__field">
                {{ 'salesControls.items.minimumPriceBase' | translate }}
                <input pInputText type="number" min="0" step="0.01" [ngModel]="minimumPrice()" (ngModelChange)="minimumPrice.set($event)" [placeholder]="'salesControls.noneParen' | translate" />
              </label>
              <label class="sc-page__toggle">
                <p-checkbox [binary]="true" [ngModel]="restricted()" (ngModelChange)="restricted.set($event)" inputId="sc-restricted" />
                <span>{{ 'salesControls.items.restrictedItem' | translate }}</span>
              </label>
              <div class="sc-page__actions">
                <p-button [label]="'salesControls.items.save' | translate" severity="secondary" [disabled]="!itemId()" (onClick)="saveItem()" />
              </div>
            </div>
          }
          @if (itemControls().length === 0) {
            <p class="sc-page__muted">{{ 'salesControls.items.empty' | translate }}</p>
          } @else {
            <p-table [value]="itemControls()" styleClass="billing-table">
              <ng-template #header>
                <tr>
                  <th>{{ 'salesControls.items.item' | translate }}</th>
                  <th class="sc-page__num">{{ 'salesControls.items.minimumPrice' | translate }}</th>
                  <th>{{ 'salesControls.items.restricted' | translate }}</th>
                  <th></th>
                </tr>
              </ng-template>
              <ng-template #body let-c>
                <tr>
                  <td>{{ c.itemCode }} -- {{ c.itemName }}</td>
                  <td class="sc-page__num">{{ c.minimumPrice === null ? '--' : (c.minimumPrice | number: '1.2-4') }}</td>
                  <td>{{ (c.isRestricted ? 'common.yes' : 'common.no') | translate }}</td>
                  <td>
                    @if (canManage()) {
                      <p-button [text]="true" severity="secondary" [label]="'common.edit' | translate" (onClick)="edit(c)" />
                      <p-button [text]="true" severity="danger" [label]="'common.remove' | translate" (onClick)="remove(c)" />
                    }
                  </td>
                </tr>
              </ng-template>
            </p-table>
          }
        </p-card>

        <p-card [header]="'salesControls.approvals.title' | translate">
          @if (approvals().length === 0) {
            <p class="sc-page__muted">{{ 'salesControls.approvals.empty' | translate }}</p>
          } @else {
            <p-table [value]="approvals()" styleClass="billing-table">
              <ng-template #header>
                <tr>
                  <th>{{ 'salesControls.approvals.document' | translate }}</th>
                  <th>{{ 'common.customer' | translate }}</th>
                  <th class="sc-page__num">{{ 'common.amount' | translate }}</th>
                  <th>{{ 'salesControls.approvals.breaches' | translate }}</th>
                  <th>{{ 'common.status' | translate }}</th>
                  <th>{{ 'salesControls.approvals.requested' | translate }}</th>
                </tr>
              </ng-template>
              <ng-template #body let-a>
                <tr>
                  <td>{{ a.documentNumber }}</td>
                  <td>{{ a.customerName }}</td>
                  <td class="sc-page__num">{{ a.documentAmount | number: '1.2-2' }}</td>
                  <td class="sc-page__breaches">{{ a.breaches }}</td>
                  <td><p-tag [severity]="statusSeverity(a.status)" [value]="('salesControls.approvalStatus.' + a.status) | translate" /></td>
                  <td>{{ a.requestedAt | date: 'yyyy-MM-dd HH:mm' }} {{ a.requestedBy }}</td>
                </tr>
              </ng-template>
            </p-table>
          }
        </p-card>
      </div>
    </gl-app-shell-layout>
  `,
  styleUrl: './sales-control.page.scss',
})
export class SalesControlPage {
  private readonly service = inject(SalesControlService);
  private readonly itemLookup = inject(ItemLookupService);
  private readonly toast = inject(ToastService);
  private readonly translate = inject(TranslateService);
  private readonly auth = inject(AuthService);
  private readonly formBuilder = inject(FormBuilder);

  protected readonly actions = computed(() => {
    this.translate.currentLang();
    return SALES_CONTROL_ACTION_OPTIONS.map((o) => ({ value: o.value, label: this.translate.instant(`salesControls.action.${o.value}`) }));
  });
  protected readonly canManage = computed(() => this.auth.currentUser()?.permissions.includes('billing:sales-control:manage') ?? false);
  protected readonly itemControls = signal<ItemSalesControl[]>([]);
  protected readonly approvals = signal<SalesControlApproval[]>([]);
  protected readonly items = signal<ItemLookup[]>([]);
  protected readonly itemOptions = computed(() => this.items().map((i) => ({ id: i.id, label: `${i.code} -- ${i.name}` })));
  protected readonly itemId = signal<string | null>(null);
  protected readonly minimumPrice = signal<number | null>(null);
  protected readonly restricted = signal(false);
  protected readonly savingPolicy = signal(false);

  protected readonly policyForm = this.formBuilder.nonNullable.group({
    minimumMarginPercent: [null as number | null],
    maximumDiscountPercent: [null as number | null],
    manualDiscountApprovalPercent: [null as number | null],
    flagLossMakingSales: [false],
    action: ['RequireApproval' as SalesControlAction],
  });

  constructor() {
    this.service.policy().subscribe((p) => this.policyForm.reset(p));
    this.itemLookup.list().subscribe((page) => this.items.set(page.items));
    this.loadItems();
    this.service.approvals().subscribe((a) => this.approvals.set(a));
  }

  protected statusSeverity(status: SalesControlApprovalStatus): 'success' | 'warn' | 'danger' | 'secondary' {
    if (status === 'Approved') return 'success';
    if (status === 'Pending') return 'warn';
    if (status === 'Rejected') return 'danger';
    return 'secondary';
  }

  protected savePolicy(): void {
    const v = this.policyForm.getRawValue();
    this.savingPolicy.set(true);
    this.service
      .setPolicy({
        minimumMarginPercent: numberOrNull(v.minimumMarginPercent),
        maximumDiscountPercent: numberOrNull(v.maximumDiscountPercent),
        manualDiscountApprovalPercent: numberOrNull(v.manualDiscountApprovalPercent),
        flagLossMakingSales: v.flagLossMakingSales,
        action: v.action,
      })
      .subscribe({
        next: () => {
          this.toast.success(this.translate.instant('salesControls.policy.saved'));
          this.savingPolicy.set(false);
        },
        error: (err) => {
          this.toast.error(err?.error?.detail ?? this.translate.instant('salesControls.policy.saveFailed'));
          this.savingPolicy.set(false);
        },
      });
  }

  protected edit(control: ItemSalesControl): void {
    this.itemId.set(control.itemId);
    this.minimumPrice.set(control.minimumPrice);
    this.restricted.set(control.isRestricted);
  }

  protected saveItem(): void {
    const itemId = this.itemId();

    if (!itemId) {
      return;
    }

    this.service.setItem(itemId, numberOrNull(this.minimumPrice()), this.restricted()).subscribe({
      next: () => {
        this.toast.success(this.translate.instant('salesControls.items.saved'));
        this.itemId.set(null);
        this.minimumPrice.set(null);
        this.restricted.set(false);
        this.loadItems();
      },
      error: (err) => this.toast.error(err?.error?.detail ?? this.translate.instant('salesControls.items.saveFailed')),
    });
  }

  protected remove(control: ItemSalesControl): void {
    this.service.setItem(control.itemId, null, false).subscribe({
      next: () => {
        this.toast.success(this.translate.instant('salesControls.items.removed', { code: control.itemCode }));
        this.loadItems();
      },
      error: (err) => this.toast.error(err?.error?.detail ?? this.translate.instant('salesControls.items.removeFailed')),
    });
  }

  private loadItems(): void {
    this.service.items().subscribe((c) => this.itemControls.set(c));
  }
}
