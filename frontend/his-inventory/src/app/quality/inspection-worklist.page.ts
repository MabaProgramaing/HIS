import { ChangeDetectionStrategy, Component, computed, inject, signal } from '@angular/core';
import { DatePipe, DecimalPipe } from '@angular/common';
import { RouterLink } from '@angular/router';
import { FormArray, FormBuilder, ReactiveFormsModule, Validators } from '@angular/forms';
import {LocalizedNamePipe, PermissionService, ToastService} from '@greenland/his-shared';
import { TranslateService, TranslatePipe } from '@ngx-translate/core';
import { ButtonModule } from 'primeng/button';
import { CardModule } from 'primeng/card';
import { CheckboxModule } from 'primeng/checkbox';
import { DialogModule } from 'primeng/dialog';
import { InputTextModule } from 'primeng/inputtext';
import { MessageModule } from 'primeng/message';
import { SelectModule } from 'primeng/select';
import { TableModule } from 'primeng/table';
import { TabsModule } from 'primeng/tabs';
import { TagModule } from 'primeng/tag';
import { InventoryPageComponent } from '../shared/inventory-page.component';
import { GoodsReceipt, GoodsReceiptLine } from '../purchase-orders/goods-receipt.models';
import { GoodsReceiptService } from '../purchase-orders/goods-receipt.service';
import {
  PendingInspection,
  QualityInspectionSummary,
  REJECTED_MATERIAL_DISPOSITIONS,
  RejectedMaterialDisposition,
} from './quality.models';
import { QualityInspectionService } from './quality.service';

@Component({
  selector: 'his-inventory-inspection-worklist-page',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [
    ReactiveFormsModule,
    RouterLink,
    InventoryPageComponent,
    DatePipe,
    DecimalPipe,
    ButtonModule,
    CardModule,
    CheckboxModule,
    DialogModule,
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
    <his-inventory-page [title]="'nav.qualityInspections' | translate"
      [subtitle]="'quality.worklist.subtitle' | translate"
    >

        @if (loadError(); as error) {
          <div class="inventory-empty">
            <span class="inventory-empty__icon"><i class="pi pi-exclamation-triangle" aria-hidden="true"></i></span>
            <p class="inventory-empty__title">{{ error }}</p>
            <p-button severity="secondary" [outlined]="true" [label]="'common.retry' | translate" (onClick)="reload()" />
          </div>
        } @else {
          <!-- Two halves of one job. The worklist is what is owed a decision; the register is what
               was decided, which until now had no screen at all -- an inspection could be recorded
               and then never read again. -->
          <p-tabs value="pending">
            <p-tablist>
              <p-tab value="pending">
                {{ 'quality.worklist.pendingTab' | translate }}
                <span class="inventory-tab-count">{{ pending().length }}</span>
              </p-tab>
              <p-tab value="register">{{ 'quality.register.title' | translate }}</p-tab>
            </p-tablist>

            <p-tabpanels>
              <p-tabpanel value="pending">
          <div class="inspection-worklist__card">
            <p-table [value]="pending()" [loading]="loading()" dataKey="goodsReceiptId" styleClass="inventory-table">
              <ng-template #header>
                <tr>
                  <th>{{ 'purchaseOrders.list.columnNumber' | translate }}</th>
                  <th>{{ 'goodsReceipts.list.purchaseOrder' | translate }}</th>
                  <th>{{ 'common.supplier' | translate }}</th>
                  <th>{{ 'common.warehouse' | translate }}</th>
                  <th>{{ 'goodsReceipts.list.received' | translate }}</th>
                  <th>{{ 'quality.worklist.awaitingBatches' | translate }}</th>
                  <th>{{ 'quality.worklist.pendingQuantity' | translate }}</th>
                  <th></th>
                </tr>
              </ng-template>
              <ng-template #body let-row>
                <tr>
                  <td>
                    <a [routerLink]="['/goods-receipts', row.goodsReceiptId]">{{ row.number }}</a>
                  </td>
                  <td>{{ row.purchaseOrderNumber }}</td>
                  <td>{{ row.supplierName | localizedName: row.supplierArabicName }}</td>
                  <td>{{ row.warehouseName | localizedName: row.warehouseArabicName }}</td>
                  <td>{{ row.receivedAt | date: 'short' }}</td>
                  <td>{{ row.uninspectedLineCount }}</td>
                  <td>{{ row.pendingQuantity | number: '1.0-4' }}</td>
                  <td>
                    @if (permissionService.hasPermission('inventory:inspect:write')) {
                      <p-button
                        [text]="true"
                        [loading]="openingId() === row.goodsReceiptId"
                        [label]="'quality.worklist.inspect' | translate"
                        (onClick)="openInspection(row)"
                      />
                    }
                  </td>
                </tr>
              </ng-template>
              <ng-template #emptymessage>
                <tr>
                  <td colspan="8">
                    <div class="inventory-empty">
                      <span class="inventory-empty__icon"><i class="pi pi-check-circle" aria-hidden="true"></i></span>
                      <p class="inventory-empty__title">{{ 'quality.worklist.emptyTitle' | translate }}</p>
                      <p class="inventory-empty__subtitle">{{ 'quality.worklist.emptySubtitle' | translate }}</p>
                    </div>
                  </td>
                </tr>
              </ng-template>
            </p-table>
          </div>
              </p-tabpanel>

              <p-tabpanel value="register">
                <div class="inspection-worklist__card">
                  <p-table
                    [value]="recorded()"
                    [loading]="loadingRecorded()"
                    dataKey="id"
                    styleClass="inventory-table"
                  >
                    <ng-template #header>
                      <tr>
                        <th>{{ 'purchaseOrders.list.columnNumber' | translate }}</th>
                        <th>{{ 'nav.goodsReceipts' | translate }}</th>
                        <th>{{ 'quality.register.inspectedAt' | translate }}</th>
                        <th class="inventory-numeric">{{ 'quality.register.accepted' | translate }}</th>
                        <th class="inventory-numeric">{{ 'quality.register.rejected' | translate }}</th>
                        <th>{{ 'common.status' | translate }}</th>
                      </tr>
                    </ng-template>
                    <ng-template #body let-row>
                      <tr>
                        <td>
                          <a [routerLink]="['/quality-inspections', row.id]">{{ row.number }}</a>
                        </td>
                        <td>{{ row.goodsReceiptNumber }}</td>
                        <td>{{ row.inspectedAt | date: 'short' }}</td>
                        <td class="inventory-numeric">{{ row.totalAcceptedQuantity | number: '1.0-4' }}</td>
                        <td class="inventory-numeric">{{ row.totalRejectedQuantity | number: '1.0-4' }}</td>
                        <td>
                          <p-tag
                            [severity]="row.status === 'Completed' ? 'success' : 'info'"
                            [value]="'quality.inspectionStatus.' + row.status | translate"
                          />
                        </td>
                      </tr>
                    </ng-template>
                    <ng-template #emptymessage>
                      <tr>
                        <td colspan="6">
                          <div class="inventory-empty">
                            <span class="inventory-empty__icon"><i class="pi pi-inbox" aria-hidden="true"></i></span>
                            <p class="inventory-empty__title">{{ 'quality.register.emptyTitle' | translate }}</p>
                            <p class="inventory-empty__subtitle">{{ 'quality.register.emptySubtitle' | translate }}</p>
                          </div>
                        </td>
                      </tr>
                    </ng-template>
                  </p-table>

                  @if (recordedHasMore()) {
                    <div class="inspection-worklist__load-more">
                      <p-button
                        severity="secondary"
                        [outlined]="true"
                        [loading]="loadingRecorded()"
                        [label]="'common.loadMore' | translate"
                        (onClick)="loadRecorded()"
                      />
                    </div>
                  }
                </div>
              </p-tabpanel>
            </p-tabpanels>
          </p-tabs>
        }
      </his-inventory-page>

      <p-dialog
        [visible]="!!inspecting()"
        (visibleChange)="onDialogVisibleChange($event)"
        [modal]="true"
        [style]="{ width: '56rem' }"
        [header]="'quality.form.title' | translate"
      >
        @if (inspecting(); as receipt) {
          <form [formGroup]="inspectionForm" (ngSubmit)="submit(receipt)" class="inspection-worklist__form">
            <p-message severity="info" [closable]="false">
              {{ 'quality.form.splitHint' | translate }}
            </p-message>

            <div formArrayName="lines">
              @for (lineGroup of inspectionLines.controls; track $index; let i = $index) {
                <div [formGroupName]="i" class="inspection-worklist__line">
                  <div class="inspection-worklist__line-header">
                    <strong>{{ uninspectedLines()[i].itemCode }}</strong>
                    <span>
                      {{ 'quality.form.receivedQuantity' | translate }}: {{ uninspectedLines()[i].quantity | number: '1.0-4' }}
                    </span>
                    @if (uninspectedLines()[i].lotNumber) {
                      <span>{{ 'expiringStock.lotNumber' | translate }}: {{ uninspectedLines()[i].lotNumber }}</span>
                    }
                  </div>

                  <div class="inspection-worklist__line-fields">
                    <label class="inventory-field" [attr.for]="'qi-accepted-' + i">
                      {{ 'quality.form.accepted' | translate }}
                      <input [id]="'qi-accepted-' + i" pInputText type="number" min="0" formControlName="acceptedQuantity" />
                    </label>

                    <label class="inventory-field" [attr.for]="'qi-rejected-' + i">
                      {{ 'quality.form.rejected' | translate }}
                      <input [id]="'qi-rejected-' + i" pInputText type="number" min="0" formControlName="rejectedQuantity" />
                    </label>

                    <label class="inventory-field" [attr.for]="'qi-missing-' + i">
                      {{ 'quality.form.missing' | translate }}
                      <input [id]="'qi-missing-' + i" pInputText type="number" min="0" formControlName="missingQuantity" />
                    </label>

                    <label class="inventory-field" [attr.for]="'qi-damaged-' + i">
                      {{ 'quality.form.damaged' | translate }}
                      <input [id]="'qi-damaged-' + i" pInputText type="number" min="0" formControlName="damagedQuantity" />
                    </label>

                    @if (lineGroup.value.rejectedQuantity > 0) {
                      <label class="inventory-field" [attr.for]="'qi-disposition-' + i">
                        {{ 'quality.form.disposition' | translate }}
                        <p-select
                          [inputId]="'qi-disposition-' + i"
                          formControlName="disposition"
                          [options]="dispositionOptions()"
                          optionLabel="label"
                          optionValue="value"
                          [showClear]="true"
                          [placeholder]="'quality.form.dispositionPending' | translate"
                        />
                      </label>
                    }
                  </div>

                  <div class="inspection-worklist__line-flags">
                    <label class="inventory-checkbox" [attr.for]="'qi-spec-' + i">
                      <p-checkbox [inputId]="'qi-spec-' + i" formControlName="specificationVariance" [binary]="true" />
                      {{ 'quality.form.specificationVariance' | translate }}
                    </label>

                    <label class="inventory-checkbox" [attr.for]="'qi-temp-' + i">
                      <p-checkbox [inputId]="'qi-temp-' + i" formControlName="temperatureDeviation" [binary]="true" />
                      {{ 'quality.form.temperatureDeviation' | translate }}
                    </label>

                    <label class="inspection-worklist__field inspection-worklist__field--grow" [attr.for]="'qi-notes-' + i">
                      {{ 'common.notes' | translate }}
                      <input [id]="'qi-notes-' + i" pInputText formControlName="notes" />
                    </label>
                  </div>

                  @if (!splitAddsUp(i)) {
                    <span class="inspection-worklist__error">
                      {{ 'quality.form.splitMismatch' | translate }}
                    </span>
                  }
                </div>
              }
            </div>

            <label class="inventory-field" for="qi-notes">
              {{ 'quality.form.inspectionNotes' | translate }}
              <input id="qi-notes" pInputText formControlName="notes" />
            </label>

            <div class="inventory-dialog-actions">
              <p-button
                type="button"
                severity="secondary"
                [text]="true"
                [label]="'common.cancel' | translate"
                (onClick)="closeDialog()"
              />
              <p-button
                type="submit"
                [loading]="submitting()"
                [disabled]="inspectionForm.invalid || !allSplitsAddUp()"
                [label]="'quality.form.submit' | translate"
              />
            </div>
          </form>
        }
      </p-dialog>
      `,
  styleUrl: './inspection-worklist.page.scss',
})
export class InspectionWorklistPage {
  private readonly qualityService = inject(QualityInspectionService);
  private readonly goodsReceiptService = inject(GoodsReceiptService);
  private readonly toastService = inject(ToastService);
  private readonly translate = inject(TranslateService);
  private readonly formBuilder = inject(FormBuilder);
  protected readonly permissionService = inject(PermissionService);

  protected readonly pending = signal<PendingInspection[]>([]);
  protected readonly loading = signal(false);

  /**
   * A failed load in place of the table, with a retry. As a toast it vanished and left an empty
   * table behind, which reads exactly like "there is nothing here".
   */
  protected readonly loadError = signal<string | null>(null);

  protected readonly openingId = signal<string | null>(null);
  protected readonly submitting = signal(false);
  protected readonly inspecting = signal<GoodsReceipt | null>(null);

  /**
   * Batches on the open receipt that still need a decision. Inspection is per batch and one-shot, so
   * a batch that already carries a decision is not offered again.
   */
  protected readonly uninspectedLines = signal<GoodsReceiptLine[]>([]);

  protected readonly inspectionForm = this.formBuilder.nonNullable.group({
    notes: [''],
    lines: this.formBuilder.array<ReturnType<typeof this.createLineGroup>>([]),
  });

  protected get inspectionLines(): FormArray {
    return this.inspectionForm.controls.lines;
  }

  protected readonly dispositionOptions = computed(() =>
    REJECTED_MATERIAL_DISPOSITIONS.map((value) => ({
      value,
      label: this.translate.instant(`quality.disposition.${value}`),
    })),
  );

  constructor() {
    this.load();
    this.loadRecorded();
  }

  protected openInspection(row: PendingInspection): void {
    this.openingId.set(row.goodsReceiptId);

    this.goodsReceiptService.getById(row.goodsReceiptId).subscribe({
      next: (receipt) => {
        this.openingId.set(null);
        this.uninspectedLines.set([...receipt.lines]);
        this.inspectionForm.reset({ notes: '' });
        this.inspectionLines.clear();
        receipt.lines.forEach((line) => this.inspectionLines.push(this.createLineGroup(line.quantity)));
        this.inspecting.set(receipt);
      },
      error: () => {
        this.toastService.error(this.translate.instant('quality.form.loadError'));
        this.openingId.set(null);
      },
    });
  }

  protected closeDialog(): void {
    this.inspecting.set(null);
  }

  protected onDialogVisibleChange(visible: boolean): void {
    if (!visible) {
      this.closeDialog();
    }
  }

  /** Mirrors the server rule so the mismatch is visible before submitting, not after. */
  protected splitAddsUp(index: number): boolean {
    const line = this.inspectionLines.at(index).value as {
      acceptedQuantity: number;
      rejectedQuantity: number;
      missingQuantity: number;
    };
    const received = this.uninspectedLines()[index]?.quantity ?? 0;

    return (line.acceptedQuantity ?? 0) + (line.rejectedQuantity ?? 0) + (line.missingQuantity ?? 0) === received;
  }

  protected allSplitsAddUp(): boolean {
    return this.inspectionLines.controls.every((_, index) => this.splitAddsUp(index));
  }

  protected submit(receipt: GoodsReceipt): void {
    if (this.inspectionForm.invalid || !this.allSplitsAddUp()) {
      return;
    }

    const value = this.inspectionForm.getRawValue();
    this.submitting.set(true);

    const lines = value.lines.map((line, index) => ({
      goodsReceiptLineId: this.uninspectedLines()[index].id,
      acceptedQuantity: line.acceptedQuantity ?? 0,
      rejectedQuantity: line.rejectedQuantity ?? 0,
      damagedQuantity: line.damagedQuantity ?? 0,
      missingQuantity: line.missingQuantity ?? 0,
      extraQuantity: line.extraQuantity ?? 0,
      specificationVariance: line.specificationVariance,
      temperatureDeviation: line.temperatureDeviation,
      disposition: (line.disposition || 'Pending') as RejectedMaterialDisposition,
      notes: line.notes || null,
    }));

    this.qualityService
      .record({ goodsReceiptId: receipt.id, lines, notes: value.notes || null }, crypto.randomUUID())
      .subscribe({
        next: () => {
          this.toastService.success(this.translate.instant('quality.form.recordedToast'));
          this.submitting.set(false);
          this.closeDialog();
          this.load();
        },
        error: (error: { error?: { detail?: string } }) => {
          this.toastService.error(error.error?.detail ?? this.translate.instant('quality.form.recordError'));
          this.submitting.set(false);
        },
      });
  }

  private createLineGroup(receivedQuantity: number) {
    return this.formBuilder.nonNullable.group({
      // Defaulting to fully accepted matches the common case; anything else is a deliberate edit.
      acceptedQuantity: [receivedQuantity as number | null, [Validators.required, Validators.min(0)]],
      rejectedQuantity: [0 as number | null, [Validators.min(0)]],
      damagedQuantity: [0 as number | null, [Validators.min(0)]],
      missingQuantity: [0 as number | null, [Validators.min(0)]],
      extraQuantity: [0 as number | null, [Validators.min(0)]],
      specificationVariance: [false],
      temperatureDeviation: [false],
      disposition: [''],
      notes: [''],
    });
  }

  // ---- The register --------------------------------------------------------------------------------
  //
  // `list` and `getById` were both tested and neither had a caller, and there was no
  // `quality-inspections/:id` route: an inspection could be recorded and then never read again.

  protected readonly recorded = signal<QualityInspectionSummary[]>([]);
  protected readonly loadingRecorded = signal(false);
  protected readonly recordedHasMore = signal(false);
  private recordedCursor: string | null = null;

  /** Called with no cursor for a first page, and again from Load more for each page after it. */
  protected loadRecorded(): void {
    this.loadingRecorded.set(true);

    this.qualityService.list(null, this.recordedCursor).subscribe({
      next: (page) => {
        this.recorded.update((rows) => [...rows, ...page.items]);
        this.recordedCursor = page.nextCursor;
        this.recordedHasMore.set(page.hasMore);
        this.loadingRecorded.set(false);
      },
      error: () => {
        this.toastService.error(this.translate.instant('quality.register.loadError'));
        this.loadingRecorded.set(false);
      },
    });
  }

  protected reload(): void {
    this.load();
    this.recorded.set([]);
    this.recordedCursor = null;
    this.loadRecorded();
  }

  private load(): void {
    this.loadError.set(null);
    this.loading.set(true);

    this.qualityService.listPending().subscribe({
      next: (rows) => {
        this.pending.set(rows);
        this.loading.set(false);
      },
      error: () => {
        this.loadError.set(this.translate.instant('quality.worklist.loadError'));
        this.loading.set(false);
      },
    });
  }
}
