import { ChangeDetectionStrategy, Component, computed, inject, signal } from '@angular/core';
import { DatePipe, DecimalPipe } from '@angular/common';
import { FormBuilder, FormsModule, ReactiveFormsModule, Validators } from '@angular/forms';
import {
  AppShellLayoutComponent,
  ConfirmDialogService,
  LocalizedNamePipe,
  PermissionService,
  ToastService,
} from '@greenland/his-shared';
import { TranslateService, TranslatePipe } from '@ngx-translate/core';
import { ButtonModule } from 'primeng/button';
import { DialogModule } from 'primeng/dialog';
import { IconFieldModule } from 'primeng/iconfield';
import { InputIconModule } from 'primeng/inputicon';
import { InputTextModule } from 'primeng/inputtext';
import { MessageModule } from 'primeng/message';
import { SelectModule } from 'primeng/select';
import { TableModule } from 'primeng/table';
import { TabsModule } from 'primeng/tabs';
import { TagModule } from 'primeng/tag';
import { InventoryNavComponent } from '../shared/inventory-nav.component';
import { Item } from '../items/item.models';
import { ItemService } from '../items/item.service';
import { Supplier } from '../suppliers/supplier.models';
import { SupplierService } from '../suppliers/supplier.service';
import { Warehouse } from '../warehouses/warehouse.models';
import { WarehouseService } from '../warehouses/warehouse.service';
import {
  CONSIGNMENT_MODELS,
  CONSIGNMENT_STATUSES,
  CONSUMPTION_STATUSES,
  ConsignmentAgreement,
  ConsignmentAgreementLine,
  ConsignmentAgreementStatus,
  ConsignmentConsumption,
  ConsignmentModel,
  ConsignmentReplenishment,
  ConsumedConsignmentStatus,
} from './consignment.models';
import { ConsignmentService } from './consignment.service';

type TagSeverity = 'success' | 'info' | 'warn' | 'danger' | 'secondary';

const AGREEMENT_SEVERITY: Record<ConsignmentAgreementStatus, TagSeverity> = {
  Draft: 'secondary',
  Active: 'success',
  Suspended: 'warn',
  Expired: 'secondary',
  Terminated: 'secondary',
};

const CONSUMPTION_SEVERITY: Record<ConsumedConsignmentStatus, TagSeverity> = {
  PendingSettlement: 'warn',
  Invoiced: 'info',
  Settled: 'success',
  Disputed: 'danger',
};

@Component({
  selector: 'his-inventory-consignment-list-page',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [
    AppShellLayoutComponent,
    FormsModule,
    ReactiveFormsModule,
    InventoryNavComponent,
    DatePipe,
    DecimalPipe,
    ButtonModule,
    DialogModule,
    IconFieldModule,
    InputIconModule,
    InputTextModule,
    MessageModule,
    SelectModule,
    TableModule,
    TabsModule,
    TagModule,
    TranslatePipe,
    LocalizedNamePipe,
  ],
  template: `
    <gl-app-shell-layout>
      <div gl-sidebar-nav>
        <his-inventory-nav />
      </div>

      <div class="consignment">
        <header class="consignment__header">
          <div>
            <h1>{{ 'nav.consignment' | translate }}</h1>
            <p class="consignment__subtitle">{{ 'consignment.subtitle' | translate }}</p>
          </div>

          @if (permissionService.hasPermission('inventory:consignment:write')) {
            <p-button [label]="'consignment.create' | translate" (onClick)="openCreate()" />
          }
        </header>

        <p-tabs [value]="activeTab()" (valueChange)="onTabChange($event)">
          <p-tablist>
            <p-tab value="agreements">{{ 'consignment.agreements' | translate }}</p-tab>
            <p-tab value="consumptions">{{ 'consignment.consumptions' | translate }}</p-tab>
            <p-tab value="replenishment">{{ 'consignment.replenishment' | translate }}</p-tab>
          </p-tablist>

          <p-tabpanels>
            <p-tabpanel value="agreements">
              <div class="consignment__filters">
                <p-iconfield class="consignment__search">
                  <p-inputicon styleClass="pi pi-search" />
                  <input
                    pInputText
                    [placeholder]="'consignment.searchPlaceholder' | translate"
                    [ngModel]="search()"
                    (ngModelChange)="onSearchChange($event)"
                  />
                </p-iconfield>

                <p-select
                  [ngModel]="statusFilter()"
                  (ngModelChange)="onStatusFilterChange($event)"
                  [options]="statusOptions()"
                  optionLabel="label"
                  optionValue="value"
                  [showClear]="true"
                  [placeholder]="'consignment.allStatuses' | translate"
                />

                <p-select
                  [ngModel]="modelFilter()"
                  (ngModelChange)="onModelFilterChange($event)"
                  [options]="modelOptions()"
                  optionLabel="label"
                  optionValue="value"
                  [showClear]="true"
                  [placeholder]="'consignment.allModels' | translate"
                />
              </div>

              <div class="consignment__card">
                <p-table [value]="agreements()" [loading]="loading()" dataKey="id" styleClass="inventory-table">
                  <ng-template #header>
                    <tr>
                      <th>{{ 'purchaseOrders.list.columnNumber' | translate }}</th>
                      <th>{{ 'common.supplier' | translate }}</th>
                      <th>{{ 'consignment.model' | translate }}</th>
                      <th>{{ 'consignment.items' | translate }}</th>
                      <th>{{ 'common.status' | translate }}</th>
                      <th></th>
                    </tr>
                  </ng-template>
                  <ng-template #body let-row>
                    <tr>
                      <td>
                        {{ row.number }}
                        @if (row.externalReference) {
                          <span class="consignment__external">{{ row.externalReference }}</span>
                        }
                      </td>
                      <td>{{ row.supplierName | localizedName: row.supplierArabicName }}</td>
                      <td>{{ 'consignment.modelValue.' + row.model | translate }}</td>
                      <td>{{ row.lineCount }}</td>
                      <td>
                        <p-tag
                          [severity]="agreementSeverity(row.status)"
                          [value]="'consignment.statusValue.' + row.status | translate"
                        />
                      </td>
                      <td class="consignment__row-actions">
                        <p-button [text]="true" [label]="'consignment.heldStock' | translate" (onClick)="openLines(row)" />

                        @if (permissionService.hasPermission('inventory:consignment:write')) {
                          @if (row.status === 'Draft' || row.status === 'Suspended') {
                            <p-button [text]="true" [label]="'consignment.activate' | translate" (onClick)="activate(row)" />
                          }
                          @if (row.status === 'Active') {
                            <p-button
                              severity="secondary"
                              [text]="true"
                              [label]="'consignment.suspend' | translate"
                              (onClick)="suspend(row)"
                            />
                            <p-button
                              severity="danger"
                              [text]="true"
                              [label]="'consignment.terminate' | translate"
                              (onClick)="terminate(row)"
                            />
                          }
                        }
                      </td>
                    </tr>
                  </ng-template>
                  <ng-template #emptymessage>
                    <tr>
                      <td colspan="6">
                        <div class="inventory-empty">
                          <span class="inventory-empty__icon"><i class="pi pi-handshake" aria-hidden="true"></i></span>
                          <p class="inventory-empty__title">{{ 'consignment.emptyTitle' | translate }}</p>
                          <p class="inventory-empty__subtitle">{{ 'consignment.emptySubtitle' | translate }}</p>
                        </div>
                      </td>
                    </tr>
                  </ng-template>
                </p-table>
              </div>

              @if (hasMore()) {
                <div class="consignment__load-more">
                  <p-button
                    severity="secondary"
                    [outlined]="true"
                    [loading]="loading()"
                    [label]="'items.list.loadMore' | translate"
                    (onClick)="loadMore()"
                  />
                </div>
              }
            </p-tabpanel>

            <p-tabpanel value="consumptions">
              <div class="consignment__filters">
                <p-select
                  [ngModel]="consumptionStatusFilter()"
                  (ngModelChange)="onConsumptionStatusChange($event)"
                  [options]="consumptionStatusOptions()"
                  optionLabel="label"
                  optionValue="value"
                  [showClear]="true"
                  [placeholder]="'consignment.allStatuses' | translate"
                />
              </div>

              <p-message severity="info" [closable]="false">
                {{ 'consignment.consumptionHint' | translate }}
              </p-message>

              <div class="consignment__card">
                <p-table [value]="consumptions()" dataKey="id" styleClass="inventory-table">
                  <ng-template #header>
                    <tr>
                      <th>{{ 'common.item' | translate }}</th>
                      <th>{{ 'recalls.lotNumber' | translate }}</th>
                      <th>{{ 'common.quantity' | translate }}</th>
                      <th>{{ 'consignment.value' | translate }}</th>
                      <th>{{ 'recalls.consumedAt' | translate }}</th>
                      <th>{{ 'common.status' | translate }}</th>
                      <th></th>
                    </tr>
                  </ng-template>
                  <ng-template #body let-row>
                    <tr>
                      <td>{{ row.itemCode }} — {{ row.itemName | localizedName: row.itemArabicName }}</td>
                      <td>{{ row.lotNumber ?? '—' }}</td>
                      <td>{{ row.quantity | number: '1.0-4' }}</td>
                      <td>{{ row.totalValue | number: '1.2-2' }} {{ row.currencyCode }}</td>
                      <td>{{ row.consumedAt | date: 'short' }}</td>
                      <td>
                        <p-tag
                          [severity]="consumptionSeverity(row.status)"
                          [value]="'consignment.consumptionStatusValue.' + row.status | translate"
                        />
                      </td>
                      <td class="consignment__row-actions">
                        @if (permissionService.hasPermission('inventory:consignment:settle')) {
                          @if (row.status === 'PendingSettlement' || row.status === 'Disputed') {
                            <p-button [text]="true" [label]="'consignment.invoice' | translate" (onClick)="openInvoice(row)" />
                          }
                          @if (row.status === 'Invoiced') {
                            <p-button [text]="true" [label]="'consignment.settle' | translate" (onClick)="settle(row)" />
                          }
                          @if (row.status !== 'Settled' && row.status !== 'Disputed') {
                            <p-button
                              severity="danger"
                              [text]="true"
                              [label]="'consignment.dispute' | translate"
                              (onClick)="openDispute(row)"
                            />
                          }
                        }
                      </td>
                    </tr>
                  </ng-template>
                  <ng-template #emptymessage>
                    <tr>
                      <td colspan="7">
                        <div class="inventory-empty">
                          <p class="inventory-empty__title">{{ 'consignment.noConsumptions' | translate }}</p>
                        </div>
                      </td>
                    </tr>
                  </ng-template>
                </p-table>
              </div>
            </p-tabpanel>

            <p-tabpanel value="replenishment">
              <p-message severity="info" [closable]="false">
                {{ 'consignment.replenishmentHint' | translate }}
              </p-message>

              <div class="consignment__card">
                <p-table [value]="replenishment()" styleClass="inventory-table">
                  <ng-template #header>
                    <tr>
                      <th>{{ 'purchaseOrders.list.columnNumber' | translate }}</th>
                      <th>{{ 'common.item' | translate }}</th>
                      <th>{{ 'consignment.onShelf' | translate }}</th>
                      <th>{{ 'consignment.reorderPoint' | translate }}</th>
                      <th>{{ 'consignment.suggested' | translate }}</th>
                    </tr>
                  </ng-template>
                  <ng-template #body let-row>
                    <tr>
                      <td>{{ row.agreementNumber }}</td>
                      <td>{{ row.itemCode }} — {{ row.itemName }}</td>
                      <td>{{ row.quantityOnShelf | number: '1.0-4' }}</td>
                      <td>{{ row.reorderPoint ?? '—' }}</td>
                      <td><strong>{{ row.suggestedQuantity | number: '1.0-4' }}</strong></td>
                    </tr>
                  </ng-template>
                  <ng-template #emptymessage>
                    <tr>
                      <td colspan="5">
                        <div class="inventory-empty">
                          <p class="inventory-empty__title">{{ 'consignment.nothingToReplenish' | translate }}</p>
                        </div>
                      </td>
                    </tr>
                  </ng-template>
                </p-table>
              </div>
            </p-tabpanel>
          </p-tabpanels>
        </p-tabs>
      </div>

      <p-dialog
        [visible]="creating()"
        (visibleChange)="onCreateDialogVisibleChange($event)"
        [modal]="true"
        [style]="{ width: '34rem' }"
        [header]="'consignment.createDialogTitle' | translate"
      >
        <form [formGroup]="createForm" (ngSubmit)="submitCreate()" class="consignment__form">
          <label class="consignment__field" for="csg-supplier">
            {{ 'common.supplier' | translate }}
            <p-select
              inputId="csg-supplier"
              formControlName="supplierId"
              [options]="supplierOptions()"
              optionLabel="label"
              optionValue="value"
              [filter]="true"
              filterBy="label"
            />
          </label>

          <label class="consignment__field" for="csg-warehouse">
            {{ 'common.warehouse' | translate }}
            <p-select
              inputId="csg-warehouse"
              formControlName="warehouseId"
              [options]="warehouseOptions()"
              optionLabel="label"
              optionValue="value"
            />
          </label>

          <label class="consignment__field" for="csg-model">
            {{ 'consignment.model' | translate }}
            <p-select
              inputId="csg-model"
              formControlName="model"
              [options]="modelOptions()"
              optionLabel="label"
              optionValue="value"
            />
          </label>

          <label class="consignment__field" for="csg-from">
            {{ 'consignment.effectiveFrom' | translate }}
            <input id="csg-from" pInputText type="date" formControlName="effectiveFrom" />
          </label>

          <label class="consignment__field" for="csg-to">
            {{ 'consignment.effectiveTo' | translate }}
            <input id="csg-to" pInputText type="date" formControlName="effectiveTo" />
          </label>

          <label class="consignment__field" for="csg-settlement">
            {{ 'consignment.settlementDays' | translate }}
            <input id="csg-settlement" pInputText type="number" min="0" formControlName="settlementDays" />
          </label>

          <label class="consignment__field" for="csg-external">
            {{ 'recalls.externalReference' | translate }}
            <input id="csg-external" pInputText formControlName="externalReference" />
          </label>

          <p-message severity="info" [closable]="false">
            {{ 'consignment.createHint' | translate }}
          </p-message>

          <div class="consignment__dialog-actions">
            <p-button
              type="button"
              severity="secondary"
              [text]="true"
              [label]="'common.cancel' | translate"
              (onClick)="closeCreateDialog()"
            />
            <p-button
              type="submit"
              [loading]="submitting()"
              [disabled]="createForm.invalid"
              [label]="'consignment.create' | translate"
            />
          </div>
        </form>
      </p-dialog>

      <p-dialog
        [visible]="linesFor() !== null"
        (visibleChange)="onLinesDialogVisibleChange($event)"
        [modal]="true"
        [style]="{ width: '48rem' }"
        [header]="'consignment.heldStockDialogTitle' | translate"
      >
        <div class="consignment__lines">
          <p-message severity="info" [closable]="false">
            {{ 'consignment.heldStockHint' | translate }}
          </p-message>

          <p-table [value]="lines()" styleClass="inventory-table">
            <ng-template #header>
              <tr>
                <th>{{ 'common.item' | translate }}</th>
                <th>{{ 'consignment.unitPrice' | translate }}</th>
                <th>{{ 'consignment.onShelf' | translate }}</th>
                <th>{{ 'consignment.reorderPoint' | translate }}</th>
                <th>{{ 'consignment.target' | translate }}</th>
                <th></th>
              </tr>
            </ng-template>
            <ng-template #body let-line>
              <tr>
                <td>{{ line.itemCode }} — {{ line.itemName | localizedName: line.itemArabicName }}</td>
                <td>{{ line.unitPrice | number: '1.2-2' }} {{ line.currencyCode }}</td>
                <td>{{ line.quantityOnShelf | number: '1.0-4' }}</td>
                <td>{{ line.reorderPoint ?? '—' }}</td>
                <td>{{ line.targetQuantity ?? '—' }}</td>
                <td>
                  @if (permissionService.hasPermission('inventory:consignment:write')) {
                    <p-button
                      severity="danger"
                      [text]="true"
                      [label]="'common.remove' | translate"
                      (onClick)="removeLine(line)"
                    />
                  }
                </td>
              </tr>
            </ng-template>
            <ng-template #emptymessage>
              <tr>
                <td colspan="6">
                  <div class="inventory-empty">
                    <p class="inventory-empty__title">{{ 'consignment.noLines' | translate }}</p>
                  </div>
                </td>
              </tr>
            </ng-template>
          </p-table>

          @if (permissionService.hasPermission('inventory:consignment:write')) {
            <form [formGroup]="lineForm" (ngSubmit)="submitLine()" class="consignment__line-form">
              <p-select
                formControlName="itemId"
                [options]="itemOptions()"
                optionLabel="label"
                optionValue="value"
                [filter]="true"
                filterBy="label"
                [placeholder]="'common.item' | translate"
              />
              <input pInputText type="number" min="0" formControlName="unitPrice"
                     [placeholder]="'consignment.unitPrice' | translate" />
              <input pInputText formControlName="currencyCode"
                     [placeholder]="'consignment.currency' | translate" />
              <input pInputText type="number" min="0" formControlName="reorderPoint"
                     [placeholder]="'consignment.reorderPoint' | translate" />
              <input pInputText type="number" min="0" formControlName="targetQuantity"
                     [placeholder]="'consignment.target' | translate" />
              <p-button type="submit" [disabled]="lineForm.invalid" [label]="'consignment.addItem' | translate" />
            </form>
          }
        </div>
      </p-dialog>

      <p-dialog
        [visible]="invoicing() !== null"
        (visibleChange)="onInvoiceDialogVisibleChange($event)"
        [modal]="true"
        [style]="{ width: '26rem' }"
        [header]="'consignment.invoiceDialogTitle' | translate"
      >
        <form [formGroup]="invoiceForm" (ngSubmit)="submitInvoice()" class="consignment__form">
          <label class="consignment__field" for="csg-invoice-ref">
            {{ 'consignment.invoiceReference' | translate }}
            <input id="csg-invoice-ref" pInputText formControlName="supplierInvoiceReference" />
          </label>

          <div class="consignment__dialog-actions">
            <p-button
              type="button"
              severity="secondary"
              [text]="true"
              [label]="'common.cancel' | translate"
              (onClick)="closeInvoiceDialog()"
            />
            <p-button type="submit" [disabled]="invoiceForm.invalid" [label]="'consignment.invoice' | translate" />
          </div>
        </form>
      </p-dialog>

      <p-dialog
        [visible]="disputing() !== null"
        (visibleChange)="onDisputeDialogVisibleChange($event)"
        [modal]="true"
        [style]="{ width: '26rem' }"
        [header]="'consignment.disputeDialogTitle' | translate"
      >
        <form [formGroup]="disputeForm" (ngSubmit)="submitDispute()" class="consignment__form">
          <p-message severity="warn" [closable]="false">
            {{ 'consignment.disputeHint' | translate }}
          </p-message>

          <label class="consignment__field" for="csg-dispute-reason">
            {{ 'requisitions58.reason' | translate }}
            <input id="csg-dispute-reason" pInputText formControlName="reason" />
          </label>

          <div class="consignment__dialog-actions">
            <p-button
              type="button"
              severity="secondary"
              [text]="true"
              [label]="'common.cancel' | translate"
              (onClick)="closeDisputeDialog()"
            />
            <p-button
              type="submit"
              severity="danger"
              [disabled]="disputeForm.invalid"
              [label]="'consignment.dispute' | translate"
            />
          </div>
        </form>
      </p-dialog>
    </gl-app-shell-layout>
  `,
  styleUrl: './consignment-list.page.scss',
})
export class ConsignmentListPage {
  private readonly consignmentService = inject(ConsignmentService);
  private readonly itemService = inject(ItemService);
  private readonly supplierService = inject(SupplierService);
  private readonly warehouseService = inject(WarehouseService);
  private readonly toastService = inject(ToastService);
  private readonly confirmDialogService = inject(ConfirmDialogService);
  private readonly translate = inject(TranslateService);
  private readonly formBuilder = inject(FormBuilder);
  protected readonly permissionService = inject(PermissionService);

  protected readonly agreements = signal<ConsignmentAgreement[]>([]);
  protected readonly consumptions = signal<ConsignmentConsumption[]>([]);
  protected readonly replenishment = signal<ConsignmentReplenishment[]>([]);
  protected readonly lines = signal<ConsignmentAgreementLine[]>([]);
  protected readonly items = signal<Item[]>([]);
  protected readonly suppliers = signal<Supplier[]>([]);
  protected readonly warehouses = signal<Warehouse[]>([]);

  protected readonly activeTab = signal<string>('agreements');
  protected readonly search = signal('');
  protected readonly statusFilter = signal<ConsignmentAgreementStatus | null>(null);
  protected readonly modelFilter = signal<ConsignmentModel | null>(null);
  protected readonly consumptionStatusFilter = signal<ConsumedConsignmentStatus | null>(null);
  protected readonly loading = signal(false);
  protected readonly hasMore = signal(false);
  protected readonly submitting = signal(false);
  protected readonly creating = signal(false);
  protected readonly linesFor = signal<ConsignmentAgreement | null>(null);
  protected readonly invoicing = signal<ConsignmentConsumption | null>(null);
  protected readonly disputing = signal<ConsignmentConsumption | null>(null);

  protected readonly createForm = this.formBuilder.nonNullable.group({
    supplierId: ['', [Validators.required]],
    warehouseId: ['', [Validators.required]],
    model: ['Consignment' as ConsignmentModel, [Validators.required]],
    effectiveFrom: ['', [Validators.required]],
    effectiveTo: [''],
    settlementDays: [30 as number | null],
    externalReference: [''],
  });

  protected readonly lineForm = this.formBuilder.nonNullable.group({
    itemId: ['', [Validators.required]],
    unitPrice: [0 as number | null, [Validators.required, Validators.min(0)]],
    currencyCode: ['JOD', [Validators.required, Validators.maxLength(3)]],
    reorderPoint: [null as number | null],
    targetQuantity: [null as number | null],
  });

  protected readonly invoiceForm = this.formBuilder.nonNullable.group({
    supplierInvoiceReference: ['', [Validators.required]],
  });

  protected readonly disputeForm = this.formBuilder.nonNullable.group({
    reason: ['', [Validators.required]],
  });

  protected readonly modelOptions = computed(() =>
    CONSIGNMENT_MODELS.map((value) => ({ value, label: this.translate.instant(`consignment.modelValue.${value}`) })),
  );

  protected readonly statusOptions = computed(() =>
    CONSIGNMENT_STATUSES.map((value) => ({ value, label: this.translate.instant(`consignment.statusValue.${value}`) })),
  );

  protected readonly consumptionStatusOptions = computed(() =>
    CONSUMPTION_STATUSES.map((value) => ({
      value,
      label: this.translate.instant(`consignment.consumptionStatusValue.${value}`),
    })),
  );

  protected readonly itemOptions = computed(() =>
    this.items().map((item) => ({ value: item.id, label: `${item.code} — ${item.name}` })),
  );

  protected readonly supplierOptions = computed(() =>
    this.suppliers().map((supplier) => ({ value: supplier.id, label: supplier.name })),
  );

  protected readonly warehouseOptions = computed(() =>
    this.warehouses().map((warehouse) => ({ value: warehouse.id, label: warehouse.name })),
  );

  private nextCursor: string | null = null;
  private searchDebounce: number | undefined;

  constructor() {
    this.loadAgreements(true);
    this.itemService.list(null, null).subscribe((page) => this.items.set([...page.items]));
    this.warehouseService.list().subscribe((warehouses) => this.warehouses.set([...warehouses]));
    this.supplierService.list().subscribe((suppliers) => this.suppliers.set([...suppliers]));
  }

  protected agreementSeverity(status: ConsignmentAgreementStatus): TagSeverity {
    return AGREEMENT_SEVERITY[status];
  }

  protected consumptionSeverity(status: ConsumedConsignmentStatus): TagSeverity {
    return CONSUMPTION_SEVERITY[status];
  }

  protected onTabChange(value: string | number | undefined): void {
    const tab = String(value ?? 'agreements');
    this.activeTab.set(tab);

    if (tab === 'consumptions') {
      this.loadConsumptions();
    } else if (tab === 'replenishment') {
      this.loadReplenishment();
    }
  }

  protected onSearchChange(value: string): void {
    this.search.set(value);
    clearTimeout(this.searchDebounce);
    this.searchDebounce = window.setTimeout(() => this.loadAgreements(true), 300);
  }

  protected onStatusFilterChange(value: ConsignmentAgreementStatus | null): void {
    this.statusFilter.set(value);
    this.loadAgreements(true);
  }

  protected onModelFilterChange(value: ConsignmentModel | null): void {
    this.modelFilter.set(value);
    this.loadAgreements(true);
  }

  protected onConsumptionStatusChange(value: ConsumedConsignmentStatus | null): void {
    this.consumptionStatusFilter.set(value);
    this.loadConsumptions();
  }

  protected loadMore(): void {
    this.loadAgreements(false);
  }

  protected openCreate(): void {
    this.createForm.reset({
      supplierId: '',
      warehouseId: '',
      model: 'Consignment',
      effectiveFrom: new Date().toISOString().slice(0, 10),
      effectiveTo: '',
      settlementDays: 30,
      externalReference: '',
    });
    this.creating.set(true);
  }

  protected closeCreateDialog(): void {
    this.creating.set(false);
  }

  protected onCreateDialogVisibleChange(visible: boolean): void {
    if (!visible) {
      this.closeCreateDialog();
    }
  }

  protected submitCreate(): void {
    if (this.createForm.invalid) {
      return;
    }

    const value = this.createForm.getRawValue();
    this.submitting.set(true);

    this.consignmentService
      .createAgreement(
        {
          supplierId: value.supplierId,
          warehouseId: value.warehouseId,
          model: value.model,
          effectiveFrom: value.effectiveFrom,
          effectiveTo: value.effectiveTo || null,
          externalReference: value.externalReference || null,
          settlementDays: value.settlementDays,
          notes: null,
        },
        crypto.randomUUID(),
      )
      .subscribe({
        next: () => {
          this.toastService.success(this.translate.instant('consignment.createdToast'));
          this.submitting.set(false);
          this.closeCreateDialog();
          this.loadAgreements(true);
        },
        error: (error: { error?: { detail?: string } }) => {
          this.toastService.error(error.error?.detail ?? this.translate.instant('consignment.createError'));
          this.submitting.set(false);
        },
      });
  }

  protected openLines(row: ConsignmentAgreement): void {
    this.linesFor.set(row);
    this.lineForm.reset({ itemId: '', unitPrice: 0, currencyCode: 'JOD', reorderPoint: null, targetQuantity: null });
    this.refreshLines(row.id);
  }

  protected onLinesDialogVisibleChange(visible: boolean): void {
    if (!visible) {
      this.linesFor.set(null);
      this.lines.set([]);
    }
  }

  protected submitLine(): void {
    const agreement = this.linesFor();
    if (!agreement || this.lineForm.invalid) {
      return;
    }

    const value = this.lineForm.getRawValue();

    this.consignmentService
      .addLine(
        agreement.id,
        {
          itemId: value.itemId,
          unitPrice: value.unitPrice ?? 0,
          currencyCode: value.currencyCode,
          reorderPoint: value.reorderPoint,
          targetQuantity: value.targetQuantity,
        },
        crypto.randomUUID(),
      )
      .subscribe({
        next: () => {
          this.toastService.success(this.translate.instant('consignment.lineAddedToast'));
          this.lineForm.reset({ itemId: '', unitPrice: 0, currencyCode: 'JOD', reorderPoint: null, targetQuantity: null });
          this.refreshLines(agreement.id);
          this.loadAgreements(true);
        },
        error: (error: { error?: { detail?: string } }) => {
          this.toastService.error(error.error?.detail ?? this.translate.instant('consignment.lineError'));
        },
      });
  }

  protected removeLine(line: ConsignmentAgreementLine): void {
    const agreement = this.linesFor();
    if (!agreement) {
      return;
    }

    this.consignmentService.removeLine(agreement.id, line.id).subscribe({
      next: () => {
        this.refreshLines(agreement.id);
        this.loadAgreements(true);
      },
      error: (error: { error?: { detail?: string } }) => {
        this.toastService.error(error.error?.detail ?? this.translate.instant('consignment.lineError'));
      },
    });
  }

  protected activate(row: ConsignmentAgreement): void {
    this.act(
      this.consignmentService.activate(row.id, crypto.randomUUID()),
      'consignment.activatedToast',
      'consignment.activateError',
    );
  }

  protected suspend(row: ConsignmentAgreement): void {
    this.act(
      this.consignmentService.suspend(row.id, crypto.randomUUID()),
      'consignment.suspendedToast',
      'consignment.suspendError',
    );
  }

  protected async terminate(row: ConsignmentAgreement): Promise<void> {
    const confirmed = await this.confirmDialogService.confirm({
      title: this.translate.instant('consignment.terminateConfirmTitle'),
      message: this.translate.instant('consignment.terminateConfirmMessage'),
      confirmLabel: this.translate.instant('consignment.terminate'),
    });

    if (!confirmed) {
      return;
    }

    this.act(
      this.consignmentService.terminate(row.id, null, crypto.randomUUID()),
      'consignment.terminatedToast',
      'consignment.terminateError',
    );
  }

  protected openInvoice(row: ConsignmentConsumption): void {
    this.invoiceForm.reset({ supplierInvoiceReference: '' });
    this.invoicing.set(row);
  }

  protected closeInvoiceDialog(): void {
    this.invoicing.set(null);
  }

  protected onInvoiceDialogVisibleChange(visible: boolean): void {
    if (!visible) {
      this.closeInvoiceDialog();
    }
  }

  protected submitInvoice(): void {
    const row = this.invoicing();
    if (!row || this.invoiceForm.invalid) {
      return;
    }

    this.consignmentService
      .invoiceConsumption(row.id, this.invoiceForm.getRawValue().supplierInvoiceReference, crypto.randomUUID())
      .subscribe({
        next: () => {
          this.toastService.success(this.translate.instant('consignment.invoicedToast'));
          this.closeInvoiceDialog();
          this.loadConsumptions();
        },
        error: (error: { error?: { detail?: string } }) => {
          this.toastService.error(error.error?.detail ?? this.translate.instant('consignment.invoiceError'));
        },
      });
  }

  protected settle(row: ConsignmentConsumption): void {
    this.consignmentService.settleConsumption(row.id, crypto.randomUUID()).subscribe({
      next: () => {
        this.toastService.success(this.translate.instant('consignment.settledToast'));
        this.loadConsumptions();
      },
      error: (error: { error?: { detail?: string } }) => {
        this.toastService.error(error.error?.detail ?? this.translate.instant('consignment.settleError'));
      },
    });
  }

  protected openDispute(row: ConsignmentConsumption): void {
    this.disputeForm.reset({ reason: '' });
    this.disputing.set(row);
  }

  protected closeDisputeDialog(): void {
    this.disputing.set(null);
  }

  protected onDisputeDialogVisibleChange(visible: boolean): void {
    if (!visible) {
      this.closeDisputeDialog();
    }
  }

  protected submitDispute(): void {
    const row = this.disputing();
    if (!row || this.disputeForm.invalid) {
      return;
    }

    this.consignmentService
      .disputeConsumption(row.id, this.disputeForm.getRawValue().reason, crypto.randomUUID())
      .subscribe({
        next: () => {
          this.toastService.success(this.translate.instant('consignment.disputedToast'));
          this.closeDisputeDialog();
          this.loadConsumptions();
        },
        error: (error: { error?: { detail?: string } }) => {
          this.toastService.error(error.error?.detail ?? this.translate.instant('consignment.disputeError'));
        },
      });
  }

  private act(action: ReturnType<ConsignmentService['activate']>, successKey: string, errorKey: string): void {
    action.subscribe({
      next: () => {
        this.toastService.success(this.translate.instant(successKey));
        this.loadAgreements(true);
      },
      error: (error: { error?: { detail?: string } }) => {
        this.toastService.error(error.error?.detail ?? this.translate.instant(errorKey));
      },
    });
  }

  private refreshLines(agreementId: string): void {
    this.consignmentService.getAgreementLines(agreementId).subscribe({
      next: (lines) => this.lines.set([...lines]),
      error: () => this.toastService.error(this.translate.instant('consignment.loadError')),
    });
  }

  private loadConsumptions(): void {
    this.consignmentService.listConsumptions(null, null, this.consumptionStatusFilter()).subscribe({
      next: (page) => this.consumptions.set([...page.items]),
      error: () => this.toastService.error(this.translate.instant('consignment.loadError')),
    });
  }

  private loadReplenishment(): void {
    this.consignmentService.getReplenishment(null).subscribe({
      next: (rows) => this.replenishment.set([...rows]),
      error: () => this.toastService.error(this.translate.instant('consignment.loadError')),
    });
  }

  private loadAgreements(reset: boolean): void {
    if (reset) {
      this.nextCursor = null;
      this.agreements.set([]);
    }

    this.loading.set(true);

    this.consignmentService
      .listAgreements(this.search() || null, this.nextCursor, {
        status: this.statusFilter(),
        model: this.modelFilter(),
      })
      .subscribe({
        next: (page) => {
          this.agreements.update((current) => [...current, ...page.items]);
          this.nextCursor = page.nextCursor;
          this.hasMore.set(page.hasMore);
          this.loading.set(false);
        },
        error: () => {
          this.toastService.error(this.translate.instant('consignment.loadError'));
          this.loading.set(false);
        },
      });
  }
}
