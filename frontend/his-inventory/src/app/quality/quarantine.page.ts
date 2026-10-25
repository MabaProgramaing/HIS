import { ChangeDetectionStrategy, Component, computed, inject, signal } from '@angular/core';
import { DecimalPipe } from '@angular/common';
import { FormBuilder, FormsModule, ReactiveFormsModule, Validators } from '@angular/forms';
import {
  DataTableCellDirective, DataTableComponent, DataTableFiltersDirective, LocalizedNamePipe, PermissionService,
  StockCodePipe, ToastService, type DataTableColumn, type DataTableRowAction,
} from '@greenland/his-shared';
import { TranslateService, TranslatePipe } from '@ngx-translate/core';
import { CheckboxModule } from 'primeng/checkbox';
import { InputTextModule } from 'primeng/inputtext';
import { MessageModule } from 'primeng/message';
import { TagModule } from 'primeng/tag';
import { InventoryFormDialogComponent } from '../shared/inventory-form-dialog.component';
import { InventoryPageComponent } from '../shared/inventory-page.component';
import { QuarantinedStock } from './quality.models';
import { QuarantineService } from './quality.service';

@Component({
  selector: 'his-inventory-quarantine-page',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [
    FormsModule,
    ReactiveFormsModule,
    InventoryPageComponent,
    InventoryFormDialogComponent,
    DecimalPipe,
    CheckboxModule,
    InputTextModule,
    MessageModule,
    TagModule,
    TranslatePipe,
    LocalizedNamePipe,
    StockCodePipe,
    DataTableCellDirective,
    DataTableComponent,
    DataTableFiltersDirective,
  ],
  template: `
    <his-inventory-page [title]="'nav.quarantine' | translate"
      [subtitle]="'quality.quarantine.subtitle' | translate"
    >
        <gl-data-table
          [items]="rows()"
          [columns]="columns()"
          [loading]="loading()"
          [lazy]="false"
          [showFiltersButton]="true"
          [activeFilterSummary]="activeFilterSummary()"
          (clearFilters)="onIncludeRejectedChange(true)"
          [rowActions]="rowActions()"
        >
          <ng-template glFilters>
            <label class="inventory-checkbox" for="quarantine-include-rejected">
              <p-checkbox
                inputId="quarantine-include-rejected"
                [binary]="true"
                [ngModel]="includeRejected()"
                (ngModelChange)="onIncludeRejectedChange($event)"
              />
              {{ 'quality.quarantine.includeRejected' | translate }}
            </label>
          </ng-template>
          <ng-template glCell="item" let-row>
            {{ row.warehouseCode | glStockCode: row.itemCode }} —
            {{ row.itemName | localizedName: row.itemArabicName }}
          </ng-template>
          <ng-template glCell="warehouse" let-row>{{ row.warehouseName | localizedName: row.warehouseArabicName }}</ng-template>
          <ng-template glCell="status" let-row>
            <p-tag
              [severity]="row.stockStatus === 'Quarantine' ? 'warn' : 'danger'"
              [value]="'stockStatus.' + row.stockStatus | translate"
            />
          </ng-template>
          <ng-template glCell="quantity" let-row>{{ row.quantity | number: '1.0-4' }}</ng-template>
        </gl-data-table>
      </his-inventory-page>

      <his-inventory-form-dialog
        [visible]="!!releasing()"
        (visibleChange)="onDialogVisibleChange($event)"
        [header]="'quality.quarantine.releaseDialogTitle' | translate"
        [saving]="submitting()"
        [submitDisabled]="releaseForm.invalid"
        [submitLabel]="'quality.quarantine.release' | translate"
        (submitted)="submitRelease()"
        (cancelled)="closeDialog()"
      >
        @if (releasing(); as row) {
          <div [formGroup]="releaseForm" class="quarantine__form">
            <p-message severity="warn" [closable]="false">
              {{ 'quality.quarantine.releaseWarning' | translate }}
            </p-message>

            <p class="quarantine__release-target">
              {{ row.warehouseCode | glStockCode: row.itemCode }} —
              {{ row.itemName | localizedName: row.itemArabicName }}
              ({{ 'quality.quarantine.held' | translate }}: {{ row.quantity | number: '1.0-4' }})
            </p>

            <label class="inventory-field" for="quarantine-quantity">
              {{ 'common.quantity' | translate }}
              <input id="quarantine-quantity" pInputText type="number" min="0" [max]="row.quantity" formControlName="quantity" [placeholder]="'common.quantityPlaceholder' | translate" />
            </label>

            <label class="inventory-field" for="quarantine-reason">
              {{ 'quality.quarantine.reason' | translate }}
              <input id="quarantine-reason" pInputText formControlName="reason" [placeholder]="'common.reasonPlaceholder' | translate" />
            </label>

          </div>
        }
      </his-inventory-form-dialog>
      `,
  styleUrl: './quarantine.page.scss',
})
export class QuarantinePage {
  private readonly quarantineService = inject(QuarantineService);
  private readonly toastService = inject(ToastService);
  private readonly translate = inject(TranslateService);
  private readonly formBuilder = inject(FormBuilder);
  protected readonly permissionService = inject(PermissionService);

  protected readonly rows = signal<QuarantinedStock[]>([]);
  protected readonly loading = signal(false);
  protected readonly submitting = signal(false);
  protected readonly includeRejected = signal(true);
  protected readonly releasing = signal<QuarantinedStock | null>(null);

  protected readonly releaseForm = this.formBuilder.nonNullable.group({
    quantity: [0 as number | null, [Validators.required, Validators.min(0.0001)]],
    reason: [''],
  });

  protected readonly activeFilterSummary = computed(() =>
    this.includeRejected() ? [] : [this.translate.instant('quality.quarantine.includeRejected')]);

  protected readonly columns = computed<DataTableColumn<QuarantinedStock>[]>(() => {
    this.translate.currentLang();
    return [
      { key: 'item', header: this.translate.instant('common.item'), alwaysVisible: true },
      { key: 'warehouse', header: this.translate.instant('common.warehouse') },
      { key: 'lotNumber', header: this.translate.instant('expiringStock.lotNumber'), cell: (row) => row.lotNumber || '—' },
      { key: 'expiryDate', header: this.translate.instant('expiringStock.expiryDate'), cell: (row) => row.expiryDate || '—' },
      { key: 'status', header: this.translate.instant('common.status'), exportable: false },
      { key: 'quantity', header: this.translate.instant('common.quantity'), exportable: false },
    ];
  });

  protected readonly rowActions = computed<DataTableRowAction<QuarantinedStock>[]>(() => {
    this.translate.currentLang();
    return [
      {
        icon: 'pi pi-unlock',
        label: this.translate.instant('quality.quarantine.release'),
        visible: () => this.permissionService.hasPermission('inventory:quarantine:release'),
        onClick: (row) => this.openRelease(row),
      },
    ];
  });

  constructor() {
    this.load();
  }

  protected onIncludeRejectedChange(value: boolean): void {
    this.includeRejected.set(value);
    this.load();
  }

  protected openRelease(row: QuarantinedStock): void {
    this.releaseForm.reset({ quantity: row.quantity, reason: '' });
    this.releasing.set(row);
  }

  protected closeDialog(): void {
    this.releasing.set(null);
  }

  protected onDialogVisibleChange(visible: boolean): void {
    if (!visible) {
      this.closeDialog();
    }
  }

  protected submitRelease(): void {
    // The frame's submit sits outside the @if that names the row, so the row is read here.
    const row = this.releasing();

    if (!row || this.releaseForm.invalid) {
      return;
    }

    const value = this.releaseForm.getRawValue();
    this.submitting.set(true);

    this.quarantineService
      .release(
        {
          itemId: row.itemId,
          warehouseId: row.warehouseId,
          quantity: value.quantity ?? 0,
          stockLotId: row.stockLotId,
          locationId: row.locationId,
          fromStatus: row.stockStatus,
          reason: value.reason || null,
        },
        crypto.randomUUID(),
      )
      .subscribe({
        next: () => {
          this.toastService.success(this.translate.instant('quality.quarantine.releasedToast'));
          this.submitting.set(false);
          this.closeDialog();
          this.load();
        },
        error: (error: { error?: { detail?: string } }) => {
          this.toastService.error(error.error?.detail ?? this.translate.instant('quality.quarantine.releaseError'));
          this.submitting.set(false);
        },
      });
  }

  private load(): void {
    this.loading.set(true);

    this.quarantineService.list(null, this.includeRejected()).subscribe({
      next: (rows) => {
        this.rows.set(rows);
        this.loading.set(false);
      },
      error: () => {
        this.toastService.error(this.translate.instant('quality.quarantine.loadError'));
        this.loading.set(false);
      },
    });
  }
}
