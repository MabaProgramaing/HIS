import { DecimalPipe, DatePipe } from '@angular/common';
import { ChangeDetectionStrategy, Component, computed, inject, signal } from '@angular/core';
import { TranslatePipe, TranslateService } from '@ngx-translate/core';
import { FormBuilder, FormsModule, ReactiveFormsModule } from '@angular/forms';
import {
  AppShellLayoutComponent, AuthService, DataTableCellDirective, DataTableComponent, ToastService,
  type DataTableColumn, type DataTableRowAction,
} from '@greenland/his-shared';
import { ButtonModule } from 'primeng/button';
import { CardModule } from 'primeng/card';
import { CheckboxModule } from 'primeng/checkbox';
import { InputTextModule } from 'primeng/inputtext';
import { SelectModule } from 'primeng/select';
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
    DataTableCellDirective,
    DataTableComponent,
    DatePipe,
    DecimalPipe,
    FormsModule,
    InputTextModule,
    ReactiveFormsModule,
    SelectModule,
    TagModule,
    TranslatePipe,
  ],
  template: `
    <gl-app-shell-layout>
      <div gl-sidebar-nav>
        <his-billing-nav />
      </div>

      <div class="sc-page">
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

        @if (canManage()) {
          <p-card [header]="'salesControls.items.title' | translate">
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
          </p-card>
        }

        <gl-data-table
          [items]="itemControls()"
          [columns]="itemControlColumns()"
          [lazy]="false"
          [title]="'salesControls.items.title' | translate"
          [rowActions]="canManage() ? itemControlRowActions() : []"
        >
          <ng-template glCell="minimumPrice" let-c>
            {{ c.minimumPrice === null ? '--' : (c.minimumPrice | number: '1.2-4') }}
          </ng-template>
        </gl-data-table>

        <gl-data-table
          [items]="approvals()"
          [columns]="approvalColumns()"
          [lazy]="false"
          [title]="'salesControls.approvals.title' | translate"
        >
          <ng-template glCell="status" let-a>
            <p-tag [severity]="statusSeverity(a.status)" [value]="('salesControls.approvalStatus.' + a.status) | translate" />
          </ng-template>
          <ng-template glCell="requested" let-a> {{ a.requestedAt | date: 'yyyy-MM-dd HH:mm' }} {{ a.requestedBy }} </ng-template>
        </gl-data-table>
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

  protected readonly itemControlColumns = computed<DataTableColumn<ItemSalesControl>[]>(() => {
    this.translate.currentLang();
    return [
      { key: 'item', header: this.translate.instant('salesControls.items.item'), alwaysVisible: true, cell: (row) => `${row.itemCode} -- ${row.itemName}` },
      { key: 'minimumPrice', header: this.translate.instant('salesControls.items.minimumPrice'), exportable: false },
      { key: 'restricted', header: this.translate.instant('salesControls.items.restricted'), cell: (row) => this.translate.instant(row.isRestricted ? 'common.yes' : 'common.no') },
    ];
  });

  protected readonly itemControlRowActions = computed<DataTableRowAction<ItemSalesControl>[]>(() => {
    this.translate.currentLang();
    return [
      { icon: 'pi pi-pencil', label: this.translate.instant('common.edit'), onClick: (row) => this.edit(row) },
      { icon: 'pi pi-trash', label: this.translate.instant('common.remove'), severity: 'danger', onClick: (row) => this.remove(row) },
    ];
  });

  protected readonly approvalColumns = computed<DataTableColumn<SalesControlApproval>[]>(() => {
    this.translate.currentLang();
    return [
      { key: 'document', header: this.translate.instant('salesControls.approvals.document'), alwaysVisible: true, cell: (row) => row.documentNumber },
      { key: 'customer', header: this.translate.instant('common.customer'), cell: (row) => row.customerName },
      { key: 'amount', header: this.translate.instant('common.amount'), cell: (row) => row.documentAmount.toFixed(2) },
      { key: 'breaches', header: this.translate.instant('salesControls.approvals.breaches'), cell: (row) => row.breaches },
      { key: 'status', header: this.translate.instant('common.status'), exportable: false },
      { key: 'requested', header: this.translate.instant('salesControls.approvals.requested'), exportable: false },
    ];
  });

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
