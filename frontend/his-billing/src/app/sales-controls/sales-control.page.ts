import { DecimalPipe, DatePipe } from '@angular/common';
import { ChangeDetectionStrategy, Component, computed, inject, signal } from '@angular/core';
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
  ],
  template: `
    <gl-app-shell-layout>
      <div gl-sidebar-nav>
        <his-billing-nav />
      </div>

      <div class="sc-page">
        <header class="sc-page__header">
          <div>
            <h1>Sales Controls</h1>
            <p class="sc-page__subtitle">
              Checked when a sales order is submitted or confirmed and when an invoice is posted. A document that sells below an item's minimum
              price or the margin floor, above a discount ceiling, at a loss, or sells a restricted item is warned about, blocked, or sent for
              approval, as set below. Rule-based discounts count toward the overall ceiling; only discounts typed in by hand count toward the
              manual threshold.
            </p>
          </div>
        </header>

        <p-card header="Policy">
          <form [formGroup]="policyForm" (ngSubmit)="savePolicy()" class="sc-page__form">
            <div class="sc-page__row">
              <label class="sc-page__field">
                Minimum gross margin %
                <input pInputText type="number" step="0.01" formControlName="minimumMarginPercent" placeholder="(no floor)" [readonly]="!canManage()" />
              </label>
              <label class="sc-page__field">
                Maximum discount %
                <input pInputText type="number" step="0.01" min="0" max="100" formControlName="maximumDiscountPercent" placeholder="(no ceiling)" [readonly]="!canManage()" />
              </label>
              <label class="sc-page__field">
                Manual discount needing approval above %
                <input pInputText type="number" step="0.01" min="0" max="100" formControlName="manualDiscountApprovalPercent" placeholder="(none)" [readonly]="!canManage()" />
              </label>
              <label class="sc-page__field">
                When breached
                <p-select formControlName="action" [options]="actions" optionLabel="label" optionValue="value" />
              </label>
            </div>
            <label class="sc-page__toggle">
              <p-checkbox formControlName="flagLossMakingSales" [binary]="true" inputId="sc-loss" />
              <span>Selling below cost is a breach, whatever the margin floor</span>
            </label>
            @if (canManage()) {
              <div class="sc-page__actions">
                <p-button type="submit" label="Save Policy" [loading]="savingPolicy()" />
              </div>
            }
          </form>
        </p-card>

        <p-card header="Item minimum prices and restrictions">
          @if (canManage()) {
            <div class="sc-page__row">
              <label class="sc-page__field">
                Item
                <p-select [options]="itemOptions()" optionLabel="label" optionValue="id" [filter]="true" filterBy="label" placeholder="Select item..." [ngModel]="itemId()" (ngModelChange)="itemId.set($event)" />
              </label>
              <label class="sc-page__field">
                Minimum price (base currency)
                <input pInputText type="number" min="0" step="0.01" [ngModel]="minimumPrice()" (ngModelChange)="minimumPrice.set($event)" placeholder="(none)" />
              </label>
              <label class="sc-page__toggle">
                <p-checkbox [binary]="true" [ngModel]="restricted()" (ngModelChange)="restricted.set($event)" inputId="sc-restricted" />
                <span>Restricted item</span>
              </label>
              <div class="sc-page__actions">
                <p-button label="Save Item Control" severity="secondary" [disabled]="!itemId()" (onClick)="saveItem()" />
              </div>
            </div>
          }
          @if (itemControls().length === 0) {
            <p class="sc-page__muted">No item has a minimum price or restriction.</p>
          } @else {
            <p-table [value]="itemControls()" styleClass="billing-table">
              <ng-template #header>
                <tr>
                  <th>Item</th>
                  <th class="sc-page__num">Minimum price</th>
                  <th>Restricted</th>
                  <th></th>
                </tr>
              </ng-template>
              <ng-template #body let-c>
                <tr>
                  <td>{{ c.itemCode }} -- {{ c.itemName }}</td>
                  <td class="sc-page__num">{{ c.minimumPrice === null ? '--' : (c.minimumPrice | number: '1.2-4') }}</td>
                  <td>{{ c.isRestricted ? 'Yes' : 'No' }}</td>
                  <td>
                    @if (canManage()) {
                      <p-button [text]="true" severity="secondary" label="Edit" (onClick)="edit(c)" />
                      <p-button [text]="true" severity="danger" label="Remove" (onClick)="remove(c)" />
                    }
                  </td>
                </tr>
              </ng-template>
            </p-table>
          }
        </p-card>

        <p-card header="Approvals">
          @if (approvals().length === 0) {
            <p class="sc-page__muted">No sales control approvals yet.</p>
          } @else {
            <p-table [value]="approvals()" styleClass="billing-table">
              <ng-template #header>
                <tr>
                  <th>Document</th>
                  <th>Customer</th>
                  <th class="sc-page__num">Amount</th>
                  <th>Breaches</th>
                  <th>Status</th>
                  <th>Requested</th>
                </tr>
              </ng-template>
              <ng-template #body let-a>
                <tr>
                  <td>{{ a.documentNumber }}</td>
                  <td>{{ a.customerName }}</td>
                  <td class="sc-page__num">{{ a.documentAmount | number: '1.2-2' }}</td>
                  <td class="sc-page__breaches">{{ a.breaches }}</td>
                  <td><p-tag [severity]="statusSeverity(a.status)" [value]="a.status" /></td>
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
  private readonly auth = inject(AuthService);
  private readonly formBuilder = inject(FormBuilder);

  protected readonly actions = SALES_CONTROL_ACTION_OPTIONS;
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
          this.toast.success('Sales control policy saved.');
          this.savingPolicy.set(false);
        },
        error: (err) => {
          this.toast.error(err?.error?.detail ?? 'Failed to save the policy.');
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
        this.toast.success('Item control saved.');
        this.itemId.set(null);
        this.minimumPrice.set(null);
        this.restricted.set(false);
        this.loadItems();
      },
      error: (err) => this.toast.error(err?.error?.detail ?? 'Failed to save the item control.'),
    });
  }

  protected remove(control: ItemSalesControl): void {
    this.service.setItem(control.itemId, null, false).subscribe({
      next: () => {
        this.toast.success(`${control.itemCode} no longer has sales controls.`);
        this.loadItems();
      },
      error: (err) => this.toast.error(err?.error?.detail ?? 'Failed to remove the item control.'),
    });
  }

  private loadItems(): void {
    this.service.items().subscribe((c) => this.itemControls.set(c));
  }
}
