import { ChangeDetectionStrategy, Component, computed, inject, signal } from '@angular/core';
import { DatePipe, DecimalPipe } from '@angular/common';
import { ActivatedRoute, RouterLink } from '@angular/router';
import { FormBuilder, ReactiveFormsModule, Validators } from '@angular/forms';
import {
  DataTableCellDirective, DataTableComponent, LocalizedNamePipe, PermissionService, ToastService,
  type DataTableColumn,
} from '@greenland/his-shared';
import { TranslateService, TranslatePipe } from '@ngx-translate/core';
import { MenuItem } from 'primeng/api';
import { SelectModule } from 'primeng/select';
import { SkeletonModule } from 'primeng/skeleton';
import { TagModule } from 'primeng/tag';
import { InventoryPageComponent } from '../shared/inventory-page.component';
import { InventoryDetailPageComponent } from '../shared/inventory-detail-page.component';
import { InventoryFormDialogComponent } from '../shared/inventory-form-dialog.component';
import { InventoryRowActionsComponent } from '../shared/inventory-row-actions.component';
import {
  QualityInspection,
  QualityInspectionLine,
  REJECTED_MATERIAL_DISPOSITIONS,
  RejectedMaterialDisposition,
} from './quality.models';
import { QualityInspectionService } from './quality.service';

/**
 * The inspection record, after the fact.
 *
 * An inspection could be recorded and then never read again: the list and get-by-id endpoints were
 * both tested and neither had a page, and there was no `quality-inspections/:id` route at all. For a
 * regulated hospital that is the wrong half of the feature to leave unreachable -- the inspection is
 * the evidence, and a rejection whose disposition can never be revisited is a dead end on paper that
 * someone then works around outside the system.
 */
@Component({
  selector: 'his-inventory-inspection-detail-page',
  changeDetection: ChangeDetectionStrategy.OnPush,
  // DecimalPipe is also injected directly for the lines table's `lineColumns()` cell callbacks.
  providers: [DecimalPipe],
  imports: [
    RouterLink,
    ReactiveFormsModule,
    InventoryPageComponent,
    InventoryDetailPageComponent,
    InventoryFormDialogComponent,
    InventoryRowActionsComponent,
    DataTableCellDirective,
    DataTableComponent,
    SkeletonModule,
    SelectModule,
    DatePipe,
    DecimalPipe,
    TagModule,
    TranslatePipe,
    LocalizedNamePipe,
  ],
  template: `
    <his-inventory-page bare>
      @if (loading()) {
        <div class="inventory-skeleton" aria-busy="true">
          <p-skeleton height="2rem" width="18rem" />
          <p-skeleton height="4rem" />
          <p-skeleton height="20rem" />
        </div>
      } @else if (inspection(); as inspection) {
        <his-inventory-detail-page
          [title]="inspection.number"
          backLink="/quality-inspections"
          [backLabel]="'nav.qualityInspections' | translate"
        >
          <span detail-subtitle>
            <a [routerLink]="['/goods-receipts', inspection.goodsReceiptId]">{{ inspection.goodsReceiptNumber }}</a>
          </span>

          <p-tag
            detail-status
            [severity]="inspection.status === 'Completed' ? 'success' : 'info'"
            [value]="'quality.inspectionStatus.' + inspection.status | translate"
          />

          <ng-container detail-facts>
            <div class="inventory-facts__item">
              <span class="inventory-facts__label">{{ 'quality.register.inspector' | translate }}</span>
              <span class="inventory-facts__value">{{ inspection.inspectorUserName || '&mdash;' }}</span>
            </div>
            <div class="inventory-facts__item">
              <span class="inventory-facts__label">{{ 'quality.register.inspectedAt' | translate }}</span>
              <span class="inventory-facts__value">{{ inspection.inspectedAt | date: 'medium' }}</span>
            </div>
            <div class="inventory-facts__item">
              <span class="inventory-facts__label">{{ 'quality.register.accepted' | translate }}</span>
              <span class="inventory-facts__value">{{ inspection.totalAcceptedQuantity | number: '1.0-4' }}</span>
            </div>
            <div class="inventory-facts__item">
              <span class="inventory-facts__label">{{ 'quality.register.rejected' | translate }}</span>
              <span class="inventory-facts__value">{{ inspection.totalRejectedQuantity | number: '1.0-4' }}</span>
            </div>
          </ng-container>

          <ng-container detail-banners>
            @if (inspection.notes) {
              <p class="inventory-section-hint">{{ inspection.notes }}</p>
            }
            @if (pendingDispositionCount(); as count) {
              <p class="inventory-section-hint">
                {{ 'quality.register.pendingDisposition' | translate: { count: count } }}
              </p>
            }
          </ng-container>

          <gl-data-table [items]="inspection.lines" [columns]="lineColumns()" [lazy]="false" [rowKey]="'id'">
            <ng-template glCell="item" let-line>
              <div class="inventory-identity">
                <span class="inventory-identity__primary">{{ line.itemCode }}</span>
                <span class="inventory-identity__secondary">
                  {{ line.itemName | localizedName: line.itemArabicName }}
                </span>
              </div>
            </ng-template>
            <ng-template glCell="disposition" let-line>
              @if (line.rejectedQuantity > 0) {
                <p-tag
                  [severity]="line.disposition === 'Pending' ? 'warn' : 'secondary'"
                  [value]="'quality.disposition.' + line.disposition | translate"
                />
              } @else {
                &mdash;
              }
            </ng-template>
            <ng-template glCell="actions" let-line>
              <his-inventory-row-actions
                [items]="lineActions(line)"
                [label]="'quality.register.lineActions' | translate: { item: line.itemCode }"
              />
            </ng-template>
          </gl-data-table>
        </his-inventory-detail-page>
      } @else {
        <div class="inventory-empty">
          <span class="inventory-empty__icon"><i class="pi pi-exclamation-triangle" aria-hidden="true"></i></span>
          <p class="inventory-empty__title">{{ 'quality.register.loadError' | translate }}</p>
          <a routerLink="/quality-inspections">{{ 'nav.qualityInspections' | translate }}</a>
        </div>
      }

      <!-- Deciding where rejected material goes does not move it: quarantined stock only leaves the
           Quarantine bucket when a supplier return ships it or a release puts it back. This records
           the decision so those two have something to act on. -->
      <his-inventory-form-dialog
        [visible]="dispositionTarget() !== null"
        (visibleChange)="!$event && dispositionTarget.set(null)"
        [header]="'quality.register.setDisposition' | translate"
        [saving]="saving()"
        [submitDisabled]="dispositionForm.invalid"
        [submitLabel]="'common.save' | translate"
        (submitted)="submitDisposition()"
      >
        <p class="inventory-section-hint">
          {{ dispositionTarget()?.itemCode }} &mdash;
          {{ 'quality.register.rejected' | translate }}: {{ dispositionTarget()?.rejectedQuantity }}
        </p>

        <div [formGroup]="dispositionForm" class="inventory-control-grid">
          <label class="inventory-field" for="disposition">
            {{ 'quality.register.disposition' | translate }} <span aria-hidden="true">*</span>
            <p-select
              inputId="disposition"
              formControlName="disposition"
              [options]="dispositionOptions()"
              optionLabel="label"
              optionValue="value"
            />
          </label>
        </div>

        <p class="inventory-section-hint">{{ 'quality.register.setDispositionHint' | translate }}</p>
      </his-inventory-form-dialog>
    </his-inventory-page>
  `,
})
export class InspectionDetailPage {
  private readonly qualityService = inject(QualityInspectionService);
  private readonly route = inject(ActivatedRoute);
  private readonly toastService = inject(ToastService);
  private readonly translate = inject(TranslateService);
  private readonly decimalPipe = inject(DecimalPipe);
  private readonly formBuilder = inject(FormBuilder);
  private readonly permissionService = inject(PermissionService);

  protected readonly inspection = signal<QualityInspection | null>(null);

  protected readonly lineColumns = computed<DataTableColumn<QualityInspectionLine>[]>(() => {
    this.translate.currentLang();
    return [
      { key: 'item', header: this.translate.instant('common.item'), alwaysVisible: true },
      { key: 'lotNumber', header: this.translate.instant('expiringStock.lotNumber'), cell: (row) => row.lotNumber || '—' },
      {
        key: 'received',
        header: this.translate.instant('goodsReceipts.list.received'),
        cell: (row) => this.decimalPipe.transform(row.receivedQuantity, '1.0-4') ?? '',
      },
      {
        key: 'accepted',
        header: this.translate.instant('quality.register.accepted'),
        cell: (row) => this.decimalPipe.transform(row.acceptedQuantity, '1.0-4') ?? '',
      },
      {
        key: 'rejected',
        header: this.translate.instant('quality.register.rejected'),
        cell: (row) => this.decimalPipe.transform(row.rejectedQuantity, '1.0-4') ?? '',
      },
      { key: 'outcome', header: this.translate.instant('quality.register.outcome'), cell: (row) => this.translate.instant('quality.outcome.' + row.outcome) },
      { key: 'disposition', header: this.translate.instant('quality.register.disposition'), exportable: false },
      { key: 'actions', header: '', exportable: false },
    ];
  });
  protected readonly loading = signal(true);
  protected readonly saving = signal(false);
  protected readonly dispositionTarget = signal<QualityInspectionLine | null>(null);

  private id = '';

  protected readonly dispositionForm = this.formBuilder.nonNullable.group({
    disposition: ['SupplierReturn' as RejectedMaterialDisposition, Validators.required],
  });

  /** Pending is the undecided state the command refuses, so it is not on the menu. */
  protected readonly dispositionOptions = computed(() =>
    REJECTED_MATERIAL_DISPOSITIONS.map((value) => ({
      value,
      label: this.translate.instant(`quality.disposition.${value}`),
    })),
  );

  /** What is still owed a decision, said once at the top rather than hunted for down the table. */
  protected readonly pendingDispositionCount = computed(
    () => this.inspection()?.lines.filter((l) => l.rejectedQuantity > 0 && l.disposition === 'Pending').length ?? 0,
  );

  constructor() {
    this.id = this.route.snapshot.paramMap.get('id') ?? '';

    if (this.id) {
      this.load();
    } else {
      this.loading.set(false);
    }
  }

  protected lineActions(line: QualityInspectionLine): MenuItem[] {
    // Nothing rejected, nothing to dispose of -- the domain says so too.
    if (line.rejectedQuantity <= 0 || !this.permissionService.hasPermission('inventory:inspect:write')) {
      return [];
    }

    return [
      {
        label: this.translate.instant('quality.register.setDisposition'),
        icon: 'pi pi-directions',
        command: () => this.startDisposition(line),
      },
    ];
  }

  protected startDisposition(line: QualityInspectionLine): void {
    this.dispositionForm.reset({
      disposition: line.disposition === 'Pending' ? 'SupplierReturn' : line.disposition,
    });

    this.dispositionTarget.set(line);
  }

  protected submitDisposition(): void {
    const line = this.dispositionTarget();

    if (!line || this.dispositionForm.invalid) {
      return;
    }

    this.saving.set(true);

    this.qualityService
      .setDisposition(
        this.id,
        line.id,
        { disposition: this.dispositionForm.getRawValue().disposition },
        crypto.randomUUID(),
      )
      .subscribe({
        next: () => {
          this.toastService.success(this.translate.instant('quality.register.dispositionSet'));
          this.saving.set(false);
          this.dispositionTarget.set(null);
          this.load();
        },
        error: (error: { error?: { detail?: string } }) => {
          this.toastService.error(error.error?.detail ?? this.translate.instant('quality.register.actionError'));
          this.saving.set(false);
        },
      });
  }

  private load(): void {
    this.loading.set(true);

    this.qualityService.getById(this.id).subscribe({
      next: (inspection) => {
        this.inspection.set(inspection);
        this.loading.set(false);
      },
      error: () => {
        this.toastService.error(this.translate.instant('quality.register.loadError'));
        this.inspection.set(null);
        this.loading.set(false);
      },
    });
  }
}
