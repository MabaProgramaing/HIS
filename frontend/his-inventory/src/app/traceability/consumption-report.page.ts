import { ChangeDetectionStrategy, Component, computed, inject, signal } from '@angular/core';
import { DatePipe, DecimalPipe } from '@angular/common';
import { RouterLink } from '@angular/router';
import { FormBuilder, FormsModule, ReactiveFormsModule, Validators } from '@angular/forms';
import {
  DataTableCellDirective, DataTableComponent, LocalizedNamePipe, PermissionService, ToastService,
  type DataTableColumn, type DataTableRowAction,
} from '@greenland/his-shared';
import { TranslateService, TranslatePipe } from '@ngx-translate/core';
import { ButtonModule } from 'primeng/button';
import { CheckboxModule } from 'primeng/checkbox';
import { InputTextModule } from 'primeng/inputtext';
import { MessageModule } from 'primeng/message';
import { TagModule } from 'primeng/tag';
import { InventoryFormDialogComponent } from '../shared/inventory-form-dialog.component';
import { InventoryPageComponent } from '../shared/inventory-page.component';
import { PatientConsumption } from './traceability.models';
import { TraceabilityService } from './traceability.service';

@Component({
  selector: 'his-inventory-consumption-report-page',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [
    FormsModule,
    ReactiveFormsModule,
    RouterLink,
    InventoryPageComponent,
    InventoryFormDialogComponent,
    DecimalPipe,
    ButtonModule,
    CheckboxModule,
    InputTextModule,
    MessageModule,
    TagModule,
    TranslatePipe,
    DataTableCellDirective,
    DataTableComponent,
  ],
  // DatePipe/LocalizedNamePipe are also used from the `columns()` cell callbacks (not just the template).
  providers: [DatePipe, LocalizedNamePipe],
  template: `
    <his-inventory-page [title]="'nav.consumptionReport' | translate"
      [subtitle]="'consumption.subtitle' | translate"
    >
      <a routerLink="/trace" class="consumption-report__trace-link">{{ 'consumption.openTrace' | translate }}</a>

        <p-message severity="info" [closable]="false">
          {{ 'consumption.identifiersOnlyNotice' | translate }}
        </p-message>

        <gl-data-table
          [items]="rows()"
          [columns]="columns()"
          [loading]="loading()"
          [lazy]="false"
          [rowKey]="'id'"
          [searchable]="true"
          [search]="patientFilter()"
          (searchChange)="onPatientFilterChange($event)"
          [rowActions]="rowActions()"
        >
          <ng-template glCell="quantity" let-row>{{ row.quantity | number: '1.0-4' }}</ng-template>
          <ng-template glCell="status" let-row>
            <p-tag
              [severity]="row.status === 'Reversed' ? 'secondary' : 'success'"
              [value]="'consumption.statusValue.' + row.status | translate"
            />
            @if (row.reversalReason) {
              <div class="consumption-report__reason">{{ row.reversalReason }}</div>
            }
          </ng-template>
        </gl-data-table>

        @if (hasMore()) {
          <div class="consumption-report__load-more">
            <p-button
              severity="secondary"
              [outlined]="true"
              [loading]="loading()"
              [label]="'items.list.loadMore' | translate"
              (onClick)="loadMore()"
            />
          </div>
        }
      </his-inventory-page>

      <his-inventory-form-dialog
        [visible]="!!reversing()"
        (visibleChange)="onReverseDialogVisibleChange($event)"
        [header]="'consumption.reverseDialogTitle' | translate"
        [saving]="submitting()"
        [submitDisabled]="reverseForm.invalid"
        [submitLabel]="'consumption.reverse' | translate"
        (submitted)="submitReverse()"
        (cancelled)="closeReverseDialog()"
      >
        @if (reversing(); as row) {
          <div [formGroup]="reverseForm" class="consumption-report__form">
            <p class="consumption-report__target">
              {{ row.itemCode }} &times; {{ row.quantity | number: '1.0-4' }}
            </p>

            <label class="inventory-field" for="reverse-reason">
              {{ 'requisitions58.reason' | translate }}
              <input id="reverse-reason" pInputText formControlName="reason" [placeholder]="'common.reasonPlaceholder' | translate" />
            </label>

            <label class="inventory-checkbox" for="reverse-return">
              <p-checkbox inputId="reverse-return" formControlName="returnToStock" [binary]="true" />
              {{ 'consumption.returnToStock' | translate }}
            </label>

            <p-message severity="warn" [closable]="false">
              {{ 'consumption.returnToStockHint' | translate }}
            </p-message>
          </div>
        }
      </his-inventory-form-dialog>
      `,
  styleUrl: './consumption-report.page.scss',
})
export class ConsumptionReportPage {
  private readonly traceabilityService = inject(TraceabilityService);
  private readonly toastService = inject(ToastService);
  private readonly translate = inject(TranslateService);
  private readonly formBuilder = inject(FormBuilder);
  private readonly datePipe = inject(DatePipe);
  private readonly localizedName = inject(LocalizedNamePipe);
  protected readonly permissionService = inject(PermissionService);

  protected readonly rows = signal<PatientConsumption[]>([]);
  protected readonly patientFilter = signal('');
  protected readonly loading = signal(false);
  protected readonly hasMore = signal(false);
  protected readonly submitting = signal(false);
  protected readonly reversing = signal<PatientConsumption | null>(null);

  protected readonly reverseForm = this.formBuilder.nonNullable.group({
    reason: ['', [Validators.required, Validators.maxLength(512)]],
    // Defaults to false: assuming stock comes back is the dangerous default, since it silently
    // re-creates quantity that may have been discarded.
    returnToStock: [false],
  });

  private nextCursor: string | null = null;

  protected readonly columns = computed<DataTableColumn<PatientConsumption>[]>(() => {
    this.translate.currentLang();
    return [
      {
        key: 'item',
        header: this.translate.instant('common.item'),
        alwaysVisible: true,
        cell: (row) => `${row.itemCode} — ${this.localizedName.transform(row.itemName, row.itemArabicName)}`,
      },
      { key: 'lotNumber', header: this.translate.instant('expiringStock.lotNumber'), cell: (row) => row.lotNumber || '—' },
      { key: 'quantity', header: this.translate.instant('common.quantity'), exportable: false },
      {
        key: 'warehouse',
        header: this.translate.instant('common.warehouse'),
        cell: (row) => this.localizedName.transform(row.sourceWarehouseName, row.sourceWarehouseArabicName),
      },
      { key: 'patient', header: this.translate.instant('consumption.patient'), cell: (row) => row.patientId || '—' },
      { key: 'source', header: this.translate.instant('consumption.source'), cell: (row) => this.translate.instant('consumption.sourceValue.' + row.source) },
      { key: 'consumedAt', header: this.translate.instant('consumption.consumedAt'), cell: (row) => this.datePipe.transform(row.consumedAt, 'short') ?? '' },
      { key: 'status', header: this.translate.instant('common.status'), exportable: false },
    ];
  });

  protected readonly rowActions = computed<DataTableRowAction<PatientConsumption>[]>(() => {
    this.translate.currentLang();
    return [
      {
        icon: 'pi pi-replay',
        label: this.translate.instant('consumption.reverse'),
        visible: (row) => row.status === 'Recorded' && this.permissionService.hasPermission('inventory:integration:consume'),
        onClick: (row) => this.openReverse(row),
      },
    ];
  });

  constructor() {
    this.load(true);
  }

  protected onPatientFilterChange(value: string): void {
    this.patientFilter.set(value);
    this.load(true);
  }

  protected loadMore(): void {
    this.load(false);
  }

  protected openReverse(row: PatientConsumption): void {
    this.reverseForm.reset({ reason: '', returnToStock: false });
    this.reversing.set(row);
  }

  protected closeReverseDialog(): void {
    this.reversing.set(null);
  }

  protected onReverseDialogVisibleChange(visible: boolean): void {
    if (!visible) {
      this.closeReverseDialog();
    }
  }

  protected submitReverse(): void {
    const row = this.reversing();

    if (!row || this.reverseForm.invalid) {
      return;
    }

    const value = this.reverseForm.getRawValue();
    this.submitting.set(true);

    this.traceabilityService
      .reverse(row.id, { reason: value.reason, returnToStock: value.returnToStock, messageId: null }, crypto.randomUUID())
      .subscribe({
        next: () => {
          this.toastService.success(this.translate.instant('consumption.reversedToast'));
          this.submitting.set(false);
          this.closeReverseDialog();
          this.load(true);
        },
        error: (error: { error?: { detail?: string } }) => {
          this.toastService.error(error.error?.detail ?? this.translate.instant('consumption.reverseError'));
          this.submitting.set(false);
        },
      });
  }

  private load(reset: boolean): void {
    if (reset) {
      this.nextCursor = null;
      this.rows.set([]);
    }

    this.loading.set(true);

    const patientId = this.patientFilter().trim() || null;

    this.traceabilityService.listConsumption(this.nextCursor, { patientId }).subscribe({
      next: (page) => {
        this.rows.update((current) => [...current, ...page.items]);
        this.nextCursor = page.nextCursor;
        this.hasMore.set(page.hasMore);
        this.loading.set(false);
      },
      error: () => {
        this.toastService.error(this.translate.instant('consumption.loadError'));
        this.loading.set(false);
      },
    });
  }
}
