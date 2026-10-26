import { DecimalPipe, DatePipe } from '@angular/common';
import { ChangeDetectionStrategy, Component, computed, effect, inject, signal } from '@angular/core';
import { TranslatePipe, TranslateService } from '@ngx-translate/core';
import { FormsModule, Validators } from '@angular/forms';
import {
  AppShellLayoutComponent, AuthService, DataTableCellDirective, DataTableComponent, ToastService,
  type DataTableColumn, type DataTableRowAction,
} from '@greenland/his-shared';
import type { FieldDefinition, FieldOption, FormDefinition } from '@greenland/forms';
import { DynamicFormComponent, FieldRegistryService, buildFormGroup, registerDefaultFields } from '@greenland/forms';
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
    DynamicFormComponent,
    FormsModule,
    InputTextModule,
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
          <form class="sc-page__form" (ngSubmit)="savePolicy()">
            <pf-dynamic-form [definition]="policyDefinition()" [form]="policyForm" />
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

  protected readonly actions = computed(() => {
    this.translate.currentLang();
    return SALES_CONTROL_ACTION_OPTIONS.map((o) => ({ value: o.value, label: this.translate.instant(`salesControls.action.${o.value}`) }));
  });
  protected readonly actionOptions = computed<readonly FieldOption[]>(() => this.actions().map((a) => ({ id: a.value, label: a.label })));
  protected readonly canManage = computed(() => this.auth.currentUser()?.permissions.includes('billing:sales-control:manage') ?? false);
  protected readonly itemControls = signal<ItemSalesControl[]>([]);
  protected readonly approvals = signal<SalesControlApproval[]>([]);
  protected readonly items = signal<ItemLookup[]>([]);
  protected readonly itemOptions = computed(() => this.items().map((i) => ({ id: i.id, label: `${i.code} -- ${i.name}` })));
  protected readonly itemId = signal<string | null>(null);
  protected readonly minimumPrice = signal<number | null>(null);
  protected readonly restricted = signal(false);
  protected readonly savingPolicy = signal(false);

  private static readonly POLICY_FIELDS: readonly FieldDefinition[] = [
    { key: 'minimumMarginPercent', fieldType: 'number' },
    { key: 'maximumDiscountPercent', fieldType: 'number', validators: [Validators.min(0), Validators.max(100)] },
    { key: 'manualDiscountApprovalPercent', fieldType: 'number', validators: [Validators.min(0), Validators.max(100)] },
    { key: 'action', fieldType: 'select' },
    { key: 'flagLossMakingSales', fieldType: 'checkbox' },
  ];

  protected readonly policyForm = buildFormGroup({ id: 'sales-control-policy', fields: SalesControlPage.POLICY_FIELDS }, { action: 'RequireApproval', flagLossMakingSales: false });

  protected readonly policyDefinition = computed<FormDefinition>(() => {
    this.translate.currentLang();
    return {
      id: 'sales-control-policy',
      fields: [
        { ...SalesControlPage.POLICY_FIELDS[0], label: this.translate.instant('salesControls.policy.minimumMargin'), props: { placeholder: this.translate.instant('salesControls.policy.noFloor') } },
        { ...SalesControlPage.POLICY_FIELDS[1], label: this.translate.instant('salesControls.policy.maximumDiscount'), props: { placeholder: this.translate.instant('salesControls.policy.noCeiling') } },
        { ...SalesControlPage.POLICY_FIELDS[2], label: this.translate.instant('salesControls.policy.manualDiscountApproval'), props: { placeholder: this.translate.instant('salesControls.noneParen') } },
        { ...SalesControlPage.POLICY_FIELDS[3], label: this.translate.instant('salesControls.policy.whenBreached'), props: { options: this.actionOptions() } },
        { ...SalesControlPage.POLICY_FIELDS[4], label: this.translate.instant('salesControls.policy.flagLoss') },
      ],
    };
  });

  constructor() {
    registerDefaultFields(inject(FieldRegistryService));
    this.service.policy().subscribe((p) => this.policyForm.reset(p));
    this.itemLookup.list().subscribe((page) => this.items.set(page.items));
    this.loadItems();
    this.service.approvals().subscribe((a) => this.approvals.set(a));

    // Non-managers never had a submit path for this form (the button itself is hidden for them) --
    // disabling the whole form for them is more consistent than the original's partial readonly
    // (which only covered 3 of the 5 fields) and achieves the same practical outcome.
    effect(() => {
      if (this.canManage()) {
        this.policyForm.enable();
      } else {
        this.policyForm.disable();
      }
    });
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
