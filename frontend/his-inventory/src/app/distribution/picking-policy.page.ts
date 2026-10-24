import { ChangeDetectionStrategy, Component, computed, inject, signal } from '@angular/core';
import { DatePipe, DecimalPipe } from '@angular/common';
import { FormBuilder, FormsModule, ReactiveFormsModule, Validators } from '@angular/forms';
import {ConfirmDialogService, LocalizedNamePipe, PermissionService, ToastService} from '@greenland/his-shared';
import { TranslateService, TranslatePipe } from '@ngx-translate/core';
import { Observable } from 'rxjs';
import { ButtonModule } from 'primeng/button';
import { CheckboxModule } from 'primeng/checkbox';
import { InputTextModule } from 'primeng/inputtext';
import { MessageModule } from 'primeng/message';
import { SelectModule } from 'primeng/select';
import { TableModule } from 'primeng/table';
import { TagModule } from 'primeng/tag';
import { InventoryFormDialogComponent } from '../shared/inventory-form-dialog.component';
import { InventoryPageComponent } from '../shared/inventory-page.component';
import { InventoryDrawerComponent } from '../shared/inventory-drawer.component';
import { Item, ItemCategory } from '../items/item.models';
import { ItemService } from '../items/item.service';
import { Warehouse } from '../warehouses/warehouse.models';
import { WarehouseService } from '../warehouses/warehouse.service';
import {
  PICKING_STRATEGIES,
  PickLotSuggestion,
  PickingStrategy,
  PickingStrategyPolicy,
} from './picking-policy.models';
import { PickingPolicyService } from './picking-policy.service';

@Component({
  selector: 'his-inventory-picking-policy-page',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [
    FormsModule,
    ReactiveFormsModule,
    InventoryPageComponent,
    InventoryFormDialogComponent,
    InventoryDrawerComponent,
    ButtonModule,
    CheckboxModule,
    InputTextModule,
    MessageModule,
    SelectModule,
    DecimalPipe,
    TableModule,
    TagModule,
    DatePipe,
    TranslatePipe,
    LocalizedNamePipe,
  ],
  template: `
    <his-inventory-page [title]="'nav.pickingPolicies' | translate"
      [subtitle]="'pickingPolicies.subtitle' | translate"
    >
      <p-button
        actions
        severity="secondary"
        [outlined]="true"
        [label]="'pickingPolicies.preview' | translate"
        (onClick)="openPreview()"
      />

      @if (permissionService.hasPermission('inventory:picking-policies:write')) {
        <p-button actions [label]="'pickingPolicies.create' | translate" (onClick)="openCreate()" />
      }

        <p-message severity="info" [closable]="false">
          {{ 'pickingPolicies.defaultHint' | translate }}
        </p-message>

        <div class="picking-policy__filters">
          <label class="inventory-checkbox" for="policy-include-inactive">
            <p-checkbox
              inputId="policy-include-inactive"
              [binary]="true"
              [ngModel]="includeInactive()"
              (ngModelChange)="onIncludeInactiveChange($event)"
            />
            {{ 'pickingPolicies.includeInactive' | translate }}
          </label>
        </div>

        <div class="picking-policy__card">
          <p-table [value]="policies()" [loading]="loading()" dataKey="id" styleClass="inventory-table">
            <ng-template #header>
              <tr>
                <th>{{ 'pickingPolicies.category' | translate }}</th>
                <th>{{ 'common.warehouse' | translate }}</th>
                <th>{{ 'pickingPolicies.strategy' | translate }}</th>
                <th>{{ 'pickingPolicies.minimumShelfLife' | translate }}</th>
                <th>{{ 'pickingPolicies.belowMinimum' | translate }}</th>
                <th>{{ 'common.status' | translate }}</th>
                <th></th>
              </tr>
            </ng-template>
            <ng-template #body let-row>
              <tr>
                <td>
                  @if (row.itemCategoryName) {
                    {{ row.itemCategoryName | localizedName: row.itemCategoryArabicName }}
                  } @else {
                    <span class="picking-policy__any">{{ 'pickingPolicies.anyCategory' | translate }}</span>
                  }
                </td>
                <td>
                  @if (row.warehouseName) {
                    {{ row.warehouseName | localizedName: row.warehouseArabicName }}
                  } @else {
                    <span class="picking-policy__any">{{ 'pickingPolicies.anyWarehouse' | translate }}</span>
                  }
                </td>
                <td>{{ 'pickingPolicies.strategyValue.' + row.strategy | translate }}</td>
                <td>
                  {{ row.minimumShelfLifeDays !== null ? row.minimumShelfLifeDays : '—' }}
                </td>
                <td>
                  <p-tag
                    [severity]="row.blockBelowMinimumShelfLife ? 'danger' : 'warn'"
                    [value]="(row.blockBelowMinimumShelfLife ? 'pickingPolicies.blocks' : 'pickingPolicies.warns') | translate"
                  />
                </td>
                <td>
                  <p-tag
                    [severity]="row.isActive ? 'success' : 'secondary'"
                    [value]="(row.isActive ? 'common.active' : 'common.inactive') | translate"
                  />
                </td>
                <td class="picking-policy__row-actions">
                  @if (row.isActive && permissionService.hasPermission('inventory:picking-policies:write')) {
                    <p-button [text]="true" [label]="'common.edit' | translate" (onClick)="openEdit(row)" />
                    <p-button
                      severity="danger"
                      [text]="true"
                      [label]="'pickingPolicies.deactivate' | translate"
                      (onClick)="deactivate(row)"
                    />
                  }
                </td>
              </tr>
            </ng-template>
            <ng-template #emptymessage>
              <tr>
                <td colspan="7">
                  <div class="inventory-empty">
                    <span class="inventory-empty__icon"><i class="pi pi-sort-amount-down" aria-hidden="true"></i></span>
                    <p class="inventory-empty__title">{{ 'pickingPolicies.emptyTitle' | translate }}</p>
                    <p class="inventory-empty__subtitle">{{ 'pickingPolicies.emptySubtitle' | translate }}</p>
                  </div>
                </td>
              </tr>
            </ng-template>
          </p-table>
        </div>
      </his-inventory-page>

      <his-inventory-form-dialog
        [visible]="editing() !== null || creating()"
        (visibleChange)="onDialogVisibleChange($event)"
        [header]="(editing() ? 'pickingPolicies.editDialogTitle' : 'pickingPolicies.createDialogTitle') | translate"
        [saving]="submitting()"
        [submitDisabled]="policyForm.invalid"
        (submitted)="submit()"
        (cancelled)="closeDialog()"
      >
        <div [formGroup]="policyForm" class="picking-policy__form">
          @if (!editing()) {
            <label class="inventory-field" for="policy-category">
              {{ 'pickingPolicies.category' | translate }}
              <p-select
                inputId="policy-category"
                formControlName="itemCategoryId"
                [options]="categoryOptions()"
                optionLabel="label"
                optionValue="value"
                [showClear]="true"
                [placeholder]="'pickingPolicies.anyCategory' | translate"
              />
            </label>

            <label class="inventory-field" for="policy-warehouse">
              {{ 'common.warehouse' | translate }}
              <p-select
                inputId="policy-warehouse"
                formControlName="warehouseId"
                [options]="warehouseOptions()"
                optionLabel="label"
                optionValue="value"
                [showClear]="true"
                [placeholder]="'pickingPolicies.anyWarehouse' | translate"
              />
            </label>

            <p-message severity="info" [closable]="false">
              {{ 'pickingPolicies.scopeHint' | translate }}
            </p-message>
          }

          <label class="inventory-field" for="policy-strategy">
            {{ 'pickingPolicies.strategy' | translate }}
            <p-select
              inputId="policy-strategy"
              formControlName="strategy"
              [options]="strategyOptions()"
              optionLabel="label"
              optionValue="value"
            />
          </label>

          <label class="inventory-field" for="policy-shelf-life">
            {{ 'pickingPolicies.minimumShelfLifeDays' | translate }}
            <input id="policy-shelf-life" pInputText type="number" min="0" formControlName="minimumShelfLifeDays" />
          </label>

          <label class="inventory-checkbox" for="policy-block">
            <p-checkbox inputId="policy-block" formControlName="blockBelowMinimumShelfLife" [binary]="true" />
            {{ 'pickingPolicies.blockBelowMinimum' | translate }}
          </label>

          <label class="inventory-field" for="policy-notes">
            {{ 'common.notes' | translate }}
            <input id="policy-notes" pInputText formControlName="notes" [placeholder]="'common.notesPlaceholder' | translate" />
          </label>

        </div>
      </his-inventory-form-dialog>

      <!-- A policy is a rule about batches nobody can see the effect of until stock is picked.
           This asks the same endpoint the picker uses and shows the answer: which batches, in what
           order, and -- the part worth having -- which were passed over and why. Read-only, so it
           is a drawer rather than a form: nothing here changes anything. -->
      <his-inventory-drawer
        [(visible)]="previewOpen"
        [header]="'pickingPolicies.preview' | translate"
        [busy]="previewing()"
        width="min(44rem, 100vw)"
      >
        <p class="inventory-section-hint">{{ 'pickingPolicies.previewHint' | translate }}</p>

        <div [formGroup]="previewForm" class="picking-policy__preview-form">
          <label class="inventory-field" for="preview-item">
            {{ 'common.item' | translate }} <span aria-hidden="true">*</span>
            <p-select
              inputId="preview-item"
              formControlName="itemId"
              [placeholder]="'common.itemPlaceholder' | translate"
              [options]="itemOptions()"
              optionLabel="label"
              optionValue="value"
              [filter]="true"
              filterBy="label"
            />
          </label>

          <label class="inventory-field" for="preview-warehouse">
            {{ 'common.warehouse' | translate }} <span aria-hidden="true">*</span>
            <p-select
              inputId="preview-warehouse"
              formControlName="warehouseId"
              [placeholder]="'common.warehousePlaceholder' | translate"
              [options]="warehouseOptions()"
              optionLabel="label"
              optionValue="value"
            />
          </label>

          <label class="inventory-field" for="preview-quantity">
            {{ 'common.quantity' | translate }} <span aria-hidden="true">*</span>
            <input id="preview-quantity" pInputText type="number" min="0.0001" step="0.0001" formControlName="quantity" [placeholder]="'common.quantityPlaceholder' | translate" />
          </label>

          <label class="inventory-field" for="preview-shelf-life">
            {{ 'pickingPolicies.minimumShelfLifeDays' | translate }}
            <input id="preview-shelf-life" pInputText type="number" min="0" formControlName="minimumShelfLifeDays" />
          </label>

          <p-button
            [label]="'pickingPolicies.runPreview' | translate"
            [loading]="previewing()"
            [disabled]="previewForm.invalid"
            (onClick)="runPreview()"
          />
        </div>

        @if (preview(); as result) {
          <p-message [severity]="result.isShort ? 'warn' : 'success'" [closable]="false">
            {{
              (result.isShort ? 'pickingPolicies.previewShort' : 'pickingPolicies.previewCovered')
                | translate: { covered: result.coveredQuantity, requested: result.requestedQuantity }
            }}
          </p-message>

          <section class="inventory-section">
            <h2 class="inventory-section-title">
              {{ 'pickingPolicies.strategyValue.' + result.strategy | translate }}
            </h2>

            <p-table [value]="result.lots" dataKey="rank" styleClass="inventory-table">
              <ng-template #header>
                <tr>
                  <th>#</th>
                  <th>{{ 'expiringStock.lotNumber' | translate }}</th>
                  <th>{{ 'expiringStock.expiryDate' | translate }}</th>
                  <th class="inventory-numeric">{{ 'common.quantity' | translate }}</th>
                  <th class="inventory-numeric">{{ 'pickingPolicies.remainingShelfLife' | translate }}</th>
                </tr>
              </ng-template>
              <ng-template #body let-lot>
                <tr>
                  <td>{{ lot.rank }}</td>
                  <td class="inventory-identifier">{{ lot.lotNumber || '&mdash;' }}</td>
                  <td>{{ lot.expiryDate ? (lot.expiryDate | date: 'yyyy-MM-dd') : '&mdash;' }}</td>
                  <td class="inventory-numeric">{{ lot.availableQuantity | number: '1.0-4' }}</td>
                  <td class="inventory-numeric">
                    @if (lot.remainingShelfLifeDays !== null) {
                      {{ lot.remainingShelfLifeDays }}
                      @if (lot.belowMinimumShelfLife) {
                        <p-tag severity="warn" [value]="'pickingPolicies.belowMinimum' | translate" />
                      }
                    } @else {
                      &mdash;
                    }
                  </td>
                </tr>
              </ng-template>
              <ng-template #emptymessage>
                <tr>
                  <td colspan="5">
                    <p class="inventory-section-hint">{{ 'pickingPolicies.previewNoLots' | translate }}</p>
                  </td>
                </tr>
              </ng-template>
            </p-table>
          </section>

          <!-- The passed-over batches are the reason to run this at all: "why did it not take the
               one expiring first" has an answer, and it is here. -->
          @if (result.ineligible.length) {
            <section class="inventory-section">
              <h2 class="inventory-section-title">{{ 'pickingPolicies.previewIneligible' | translate }}</h2>

              <p-table [value]="result.ineligible" styleClass="inventory-table">
                <ng-template #header>
                  <tr>
                    <th>{{ 'expiringStock.lotNumber' | translate }}</th>
                    <th>{{ 'expiringStock.expiryDate' | translate }}</th>
                    <th class="inventory-numeric">{{ 'common.quantity' | translate }}</th>
                    <th>{{ 'pickingPolicies.previewReason' | translate }}</th>
                  </tr>
                </ng-template>
                <ng-template #body let-lot>
                  <tr>
                    <td class="inventory-identifier">{{ lot.lotNumber || '&mdash;' }}</td>
                    <td>{{ lot.expiryDate ? (lot.expiryDate | date: 'yyyy-MM-dd') : '&mdash;' }}</td>
                    <td class="inventory-numeric">{{ lot.availableQuantity | number: '1.0-4' }}</td>
                    <td>{{ 'pickingPolicies.ineligibleReason.' + lot.reason | translate }}</td>
                  </tr>
                </ng-template>
              </p-table>
            </section>
          }
        }
      </his-inventory-drawer>
      `,
  styleUrl: './picking-policy.page.scss',
})
export class PickingPolicyPage {
  private readonly policyService = inject(PickingPolicyService);
  private readonly itemService = inject(ItemService);
  private readonly warehouseService = inject(WarehouseService);
  private readonly toastService = inject(ToastService);
  private readonly confirmDialogService = inject(ConfirmDialogService);
  private readonly translate = inject(TranslateService);
  private readonly formBuilder = inject(FormBuilder);
  protected readonly permissionService = inject(PermissionService);

  protected readonly policies = signal<PickingStrategyPolicy[]>([]);
  protected readonly categories = signal<ItemCategory[]>([]);
  protected readonly warehouses = signal<Warehouse[]>([]);

  protected readonly loading = signal(false);
  protected readonly submitting = signal(false);
  protected readonly includeInactive = signal(false);
  protected readonly creating = signal(false);
  protected readonly editing = signal<PickingStrategyPolicy | null>(null);

  protected readonly policyForm = this.formBuilder.nonNullable.group({
    itemCategoryId: [null as string | null],
    warehouseId: [null as string | null],
    strategy: ['Fefo' as PickingStrategy, [Validators.required]],
    minimumShelfLifeDays: [null as number | null, [Validators.min(0)]],
    blockBelowMinimumShelfLife: [false],
    notes: [''],
  });

  protected readonly strategyOptions = computed(() =>
    PICKING_STRATEGIES.map((value) => ({ value, label: this.translate.instant(`pickingPolicies.strategyValue.${value}`) })),
  );

  protected readonly categoryOptions = computed(() =>
    this.categories().map((category) => ({ value: category.id, label: category.name })),
  );

  protected readonly warehouseOptions = computed(() =>
    this.warehouses().map((warehouse) => ({ value: warehouse.id, label: warehouse.name })),
  );

  // ---- Preview -----------------------------------------------------------------------------------
  //
  // `suggest` had a tested endpoint and no caller, which left the whole feature unverifiable from
  // the UI: a policy could be written and nobody could see what it would do until stock was actually
  // picked under it.

  protected readonly previewOpen = signal(false);
  protected readonly previewing = signal(false);
  protected readonly preview = signal<PickLotSuggestion | null>(null);
  protected readonly items = signal<Item[]>([]);

  protected readonly previewForm = this.formBuilder.nonNullable.group({
    itemId: ['', Validators.required],
    warehouseId: ['', Validators.required],
    quantity: [1 as number | null, [Validators.required, Validators.min(0.0001)]],
    minimumShelfLifeDays: [null as number | null, [Validators.min(0)]],
  });

  protected readonly itemOptions = computed(() =>
    this.items().map((item) => ({ value: item.id, label: `${item.code} — ${item.name}` })),
  );

  protected openPreview(): void {
    // The last answer belongs to the last question; keeping it would make a stale table look current.
    this.preview.set(null);
    this.previewOpen.set(true);

    if (!this.items().length) {
      this.itemService.list(null, null).subscribe((page) => this.items.set([...page.items]));
    }
  }

  protected runPreview(): void {
    if (this.previewForm.invalid) {
      return;
    }

    const value = this.previewForm.getRawValue();

    this.previewing.set(true);

    this.policyService
      .suggest(value.itemId, value.warehouseId, Number(value.quantity), value.minimumShelfLifeDays)
      .subscribe({
        next: (result) => {
          this.preview.set(result);
          this.previewing.set(false);
        },
        error: (error: { error?: { detail?: string } }) => {
          this.toastService.error(error.error?.detail ?? this.translate.instant('pickingPolicies.previewError'));
          this.preview.set(null);
          this.previewing.set(false);
        },
      });
  }

  constructor() {
    this.load();
    this.itemService.listCategories().subscribe((categories) => this.categories.set([...categories]));
    this.warehouseService.list().subscribe((warehouses) => this.warehouses.set([...warehouses]));
  }

  protected onIncludeInactiveChange(value: boolean): void {
    this.includeInactive.set(value);
    this.load();
  }

  protected openCreate(): void {
    this.policyForm.reset({
      itemCategoryId: null,
      warehouseId: null,
      strategy: 'Fefo',
      minimumShelfLifeDays: null,
      blockBelowMinimumShelfLife: false,
      notes: '',
    });
    this.editing.set(null);
    this.creating.set(true);
  }

  /** Scope is fixed at creation, so the edit form hides the category and warehouse controls. */
  protected openEdit(policy: PickingStrategyPolicy): void {
    this.policyForm.reset({
      itemCategoryId: policy.itemCategoryId,
      warehouseId: policy.warehouseId,
      strategy: policy.strategy,
      minimumShelfLifeDays: policy.minimumShelfLifeDays,
      blockBelowMinimumShelfLife: policy.blockBelowMinimumShelfLife,
      notes: policy.notes ?? '',
    });
    this.creating.set(false);
    this.editing.set(policy);
  }

  protected closeDialog(): void {
    this.creating.set(false);
    this.editing.set(null);
  }

  protected onDialogVisibleChange(visible: boolean): void {
    if (!visible) {
      this.closeDialog();
    }
  }

  protected submit(): void {
    if (this.policyForm.invalid) {
      return;
    }

    const value = this.policyForm.getRawValue();
    const existing = this.editing();
    this.submitting.set(true);

    // Typed as unknown-valued: create returns the new id, update returns nothing, and only the
    // completion matters here.
    const request$: Observable<unknown> = existing
      ? this.policyService.update(existing.id, {
          strategy: value.strategy,
          minimumShelfLifeDays: value.minimumShelfLifeDays,
          blockBelowMinimumShelfLife: value.blockBelowMinimumShelfLife,
          notes: value.notes || null,
        })
      : this.policyService.create(
          {
            strategy: value.strategy,
            itemCategoryId: value.itemCategoryId,
            warehouseId: value.warehouseId,
            facilityId: null,
            minimumShelfLifeDays: value.minimumShelfLifeDays,
            blockBelowMinimumShelfLife: value.blockBelowMinimumShelfLife,
            notes: value.notes || null,
          },
          crypto.randomUUID(),
        );

    request$.subscribe({
      next: () => {
        this.toastService.success(this.translate.instant('pickingPolicies.savedToast'));
        this.submitting.set(false);
        this.closeDialog();
        this.load();
      },
      error: (error: { error?: { detail?: string } }) => {
        this.toastService.error(error.error?.detail ?? this.translate.instant('pickingPolicies.saveError'));
        this.submitting.set(false);
      },
    });
  }

  protected async deactivate(policy: PickingStrategyPolicy): Promise<void> {
    const confirmed = await this.confirmDialogService.confirm({
      title: this.translate.instant('pickingPolicies.deactivateConfirmTitle'),
      message: this.translate.instant('pickingPolicies.deactivateConfirmMessage'),
      confirmLabel: this.translate.instant('pickingPolicies.deactivate'),
      variant: 'danger',
    });

    if (!confirmed) {
      return;
    }

    this.policyService.deactivate(policy.id, crypto.randomUUID()).subscribe({
      next: () => {
        this.toastService.success(this.translate.instant('pickingPolicies.deactivatedToast'));
        this.load();
      },
      error: (error: { error?: { detail?: string } }) => {
        this.toastService.error(error.error?.detail ?? this.translate.instant('pickingPolicies.deactivateError'));
      },
    });
  }

  private load(): void {
    this.loading.set(true);

    this.policyService.list(this.includeInactive()).subscribe({
      next: (policies) => {
        this.policies.set(policies);
        this.loading.set(false);
      },
      error: () => {
        this.toastService.error(this.translate.instant('pickingPolicies.loadError'));
        this.loading.set(false);
      },
    });
  }
}
