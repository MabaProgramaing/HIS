import { ChangeDetectionStrategy, Component, computed, inject, signal } from '@angular/core';
import { DecimalPipe } from '@angular/common';
import { ActivatedRoute, Router, RouterLink } from '@angular/router';
import { FormBuilder, ReactiveFormsModule, Validators } from '@angular/forms';
import {
  ConfirmDialogService, DataTableCellDirective, DataTableComponent, LocalizedNamePipe, PermissionService, ToastService,
  type DataTableColumn, type DataTableRowAction,
} from '@greenland/his-shared';
import { TranslateService, TranslatePipe } from '@ngx-translate/core';
import { ButtonModule } from 'primeng/button';
import { CardModule } from 'primeng/card';
import { InputTextModule } from 'primeng/inputtext';
import { MessageModule } from 'primeng/message';
import { TagModule } from 'primeng/tag';
import { InventoryFormDialogComponent } from '../shared/inventory-form-dialog.component';
import { InventoryPageComponent } from '../shared/inventory-page.component';
import { PickLine, PickLineStatus, PickList, PickListSummary } from './distribution.models';
import { PickingService } from './distribution.service';

type TagSeverity = 'success' | 'info' | 'warn' | 'danger' | 'secondary';

const LINE_SEVERITY: Record<PickLineStatus, TagSeverity> = {
  Pending: 'secondary',
  Picked: 'success',
  PartiallyPicked: 'warn',
  Unavailable: 'danger',
};

@Component({
  selector: 'his-inventory-pick-list-page',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [
    ReactiveFormsModule,
    RouterLink,
    InventoryPageComponent,
    InventoryFormDialogComponent,
    DecimalPipe,
    ButtonModule,
    CardModule,
    DataTableCellDirective,
    DataTableComponent,
    InputTextModule,
    MessageModule,
    TagModule,
    TranslatePipe,
    LocalizedNamePipe,
  ],
  // DecimalPipe and LocalizedNamePipe are also used from the columns' cell callbacks.
  providers: [DecimalPipe, LocalizedNamePipe],
  template: `
    <his-inventory-page bare>
      <div class="pick-list">
        @if (pickList(); as pickList) {
          <header class="pick-list__header">
            <div>
              <a routerLink="/pick-lists" class="pick-list__back">{{ 'nav.picking' | translate }}</a>
              <h1>{{ pickList.number }}</h1>
              <p class="pick-list__subtitle">
                <a [routerLink]="['/department-requisitions', pickList.departmentRequisitionId]">
                  {{ pickList.departmentRequisitionNumber }}
                </a>
                &middot; {{ pickList.supplyingWarehouseName | localizedName: pickList.supplyingWarehouseArabicName }}
              </p>
            </div>

            <div class="pick-list__header-actions">
              <p-tag [severity]="listSeverity(pickList)" [value]="'picking.statusValue.' + pickList.status | translate" />

              @if (pickList.status !== 'Completed' && pickList.status !== 'Cancelled'
                    && permissionService.hasPermission('inventory:picking:write')) {
                <p-button
                  severity="secondary"
                  [outlined]="true"
                  icon="pi pi-barcode"
                  [label]="'scanner.openPick' | translate"
                  [routerLink]="['/pick-lists', pickList.id, 'scan']"
                />
              }

              @if (pickList.status !== 'Completed' && pickList.status !== 'Cancelled'
                    && permissionService.hasPermission('inventory:picking:issue')) {
                <p-button
                  [loading]="acting()"
                  [disabled]="!allLinesResolved(pickList)"
                  [label]="'picking.issue' | translate"
                  (onClick)="issue(pickList)"
                />
              }
            </div>
          </header>

          @if (!allLinesResolved(pickList) && pickList.status !== 'Completed') {
            <p-message severity="info" [closable]="false">
              {{ 'picking.resolveAllHint' | translate }}
            </p-message>
          }

          <p-card [header]="'picking.linesHeader' | translate">
            <gl-data-table
              [items]="pickList.lines"
              [columns]="lineColumns()"
              [lazy]="false"
              [rowKey]="'id'"
              [rowActions]="lineRowActions()"
            >
              <ng-template glCell="suggestedLot" let-line>
                {{ line.suggestedLotNumber || '—' }}
                @if (line.suggestedExpiryDate) {
                  <div class="pick-list__expiry">{{ line.suggestedExpiryDate }}</div>
                }
              </ng-template>
              <ng-template glCell="pickedLot" let-line>
                {{ line.pickedLotNumber || '—' }}
                @if (line.isLotOverride) {
                  <p-tag severity="warn" [value]="'picking.override' | translate" />
                }
                @if (line.overrideReason) {
                  <div class="pick-list__reason">{{ line.overrideReason }}</div>
                }
                @if (line.unavailableReason) {
                  <div class="pick-list__reason">{{ line.unavailableReason }}</div>
                }
              </ng-template>
              <ng-template glCell="status" let-line>
                <p-tag [severity]="lineSeverity(line.status)" [value]="'picking.lineStatus.' + line.status | translate" />
              </ng-template>
            </gl-data-table>
          </p-card>
        } @else if (loading()) {
          <p>{{ 'common.loading' | translate }}</p>
        } @else {
          <div class="pick-list__worklist">
            <header class="pick-list__header">
              <div>
                <h1>{{ 'nav.picking' | translate }}</h1>
                <p class="pick-list__subtitle">{{ 'picking.subtitle' | translate }}</p>
              </div>
            </header>

            @if (loadError(); as error) {
              <div class="inventory-empty">
                <span class="inventory-empty__icon"><i class="pi pi-exclamation-triangle" aria-hidden="true"></i></span>
                <p class="inventory-empty__title">{{ error }}</p>
                <p-button severity="secondary" [outlined]="true" [label]="'common.retry' | translate" (onClick)="reload()" />
              </div>
            } @else {
              <gl-data-table
                [items]="worklist()"
                [columns]="worklistColumns()"
                [loading]="loading()"
                [lazy]="false"
                [rowKey]="'id'"
                [clickableRows]="true"
                (rowClick)="openPickList($event)"
              >
                <ng-template glCell="status" let-row>
                  <p-tag severity="info" [value]="'picking.statusValue.' + row.status | translate" />
                </ng-template>
              </gl-data-table>
            }
          </div>
        }
      </div>

      <his-inventory-form-dialog
        [visible]="!!confirming()"
        (visibleChange)="onConfirmDialogVisibleChange($event)"
        [header]="'picking.confirmDialogTitle' | translate"
        [saving]="acting()"
        [submitDisabled]="confirmForm.invalid"
        [submitLabel]="'picking.confirm' | translate"
        (submitted)="submitConfirm()"
        (cancelled)="closeConfirmDialog()"
      >
        @if (confirming(); as line) {
          <div [formGroup]="confirmForm" class="pick-list__form">
            <p class="pick-list__target">
              {{ line.itemCode }} ({{ 'picking.requested' | translate }}: {{ line.requestedQuantity | number: '1.0-4' }})
            </p>

            @if (line.suggestedLotNumber) {
              <p-message severity="info" [closable]="false">
                {{ 'picking.suggestedHint' | translate: { lot: line.suggestedLotNumber } }}
              </p-message>
            }

            <label class="inventory-field" for="pick-quantity">
              {{ 'picking.picked' | translate }}
              <input
                id="pick-quantity"
                pInputText
                type="number"
                min="0"
                [max]="line.requestedQuantity"
                formControlName="pickedQuantity"
              />
            </label>

            <label class="inventory-field" for="pick-lot">
              {{ 'expiringStock.lotNumber' | translate }}
              <input id="pick-lot" pInputText formControlName="pickedLotNumber" />
            </label>

            <label class="inventory-field" for="pick-override-reason">
              {{ 'picking.overrideReason' | translate }}
              <input id="pick-override-reason" pInputText formControlName="overrideReason" />
            </label>

            <p-message severity="warn" [closable]="false">
              {{ 'picking.overrideHint' | translate }}
            </p-message>
          </div>
        }
      </his-inventory-form-dialog>

      <his-inventory-form-dialog
        [visible]="!!markingUnavailable()"
        (visibleChange)="onUnavailableDialogVisibleChange($event)"
        [header]="'picking.unavailableDialogTitle' | translate"
        [saving]="acting()"
        [submitDisabled]="unavailableForm.invalid"
        [submitLabel]="'picking.unavailable' | translate"
        (submitted)="submitUnavailable()"
        (cancelled)="closeUnavailableDialog()"
      >
        @if (markingUnavailable(); as line) {
          <div [formGroup]="unavailableForm" class="pick-list__form">
            <p class="pick-list__target">{{ line.itemCode }}</p>

            <label class="inventory-field" for="unavailable-reason">
              {{ 'requisitions58.reason' | translate }}
              <input id="unavailable-reason" pInputText formControlName="reason" [placeholder]="'common.reasonPlaceholder' | translate" />
            </label>
          </div>
        }
      </his-inventory-form-dialog>
    </his-inventory-page>
  `,
  styleUrl: './pick-list.page.scss',
})
export class PickListPage {
  private readonly pickingService = inject(PickingService);
  private readonly route = inject(ActivatedRoute);
  private readonly router = inject(Router);
  private readonly toastService = inject(ToastService);
  private readonly confirmDialogService = inject(ConfirmDialogService);
  private readonly translate = inject(TranslateService);
  private readonly formBuilder = inject(FormBuilder);
  private readonly decimalPipe = inject(DecimalPipe);
  private readonly localizedName = inject(LocalizedNamePipe);
  protected readonly permissionService = inject(PermissionService);

  protected readonly lineColumns = computed<DataTableColumn<PickLine>[]>(() => {
    this.translate.currentLang();
    return [
      {
        key: 'item',
        header: this.translate.instant('common.item'),
        alwaysVisible: true,
        cell: (row) => `${row.itemCode} — ${this.localizedName.transform(row.itemName, row.itemArabicName)}`,
      },
      { key: 'requested', header: this.translate.instant('picking.requested'), cell: (row) => this.decimalPipe.transform(row.requestedQuantity, '1.0-4') ?? '' },
      { key: 'suggestedLot', header: this.translate.instant('picking.suggestedLot') },
      { key: 'pickedLot', header: this.translate.instant('picking.pickedLot') },
      { key: 'picked', header: this.translate.instant('picking.picked'), cell: (row) => this.decimalPipe.transform(row.pickedQuantity, '1.0-4') ?? '' },
      { key: 'status', header: this.translate.instant('common.status') },
    ];
  });

  protected readonly lineRowActions = computed<DataTableRowAction<PickLine>[]>(() => {
    this.translate.currentLang();
    const pickList = this.pickList();
    const canAct =
      !!pickList &&
      pickList.status !== 'Completed' &&
      pickList.status !== 'Cancelled' &&
      this.permissionService.hasPermission('inventory:picking:write');

    return [
      { icon: 'pi pi-check', label: this.translate.instant('picking.confirm'), visible: () => canAct, onClick: (row) => this.openConfirm(row) },
      {
        icon: 'pi pi-ban',
        label: this.translate.instant('picking.unavailable'),
        severity: 'danger',
        visible: () => canAct,
        onClick: (row) => this.openUnavailable(row),
      },
    ];
  });

  protected readonly worklistColumns = computed<DataTableColumn<PickListSummary>[]>(() => {
    this.translate.currentLang();
    return [
      { key: 'number', header: this.translate.instant('purchaseOrders.list.columnNumber'), alwaysVisible: true },
      { key: 'departmentRequisitionNumber', header: this.translate.instant('nav.departmentRequisitions') },
      {
        key: 'warehouse',
        header: this.translate.instant('common.warehouse'),
        cell: (row) => this.localizedName.transform(row.supplyingWarehouseName, row.supplyingWarehouseArabicName),
      },
      { key: 'lineCount', header: this.translate.instant('picking.lines') },
      { key: 'pendingLineCount', header: this.translate.instant('picking.pending') },
      { key: 'status', header: this.translate.instant('common.status') },
    ];
  });

  protected readonly pickList = signal<PickList | null>(null);
  protected readonly worklist = signal<PickListSummary[]>([]);
  protected readonly loading = signal(true);

  /**
   * A failed load in place of the table, with a retry. As a toast it vanished and left an empty
   * table behind, which reads exactly like "there is nothing here".
   */
  protected readonly loadError = signal<string | null>(null);

  protected readonly acting = signal(false);
  protected readonly confirming = signal<PickLine | null>(null);
  protected readonly markingUnavailable = signal<PickLine | null>(null);

  protected readonly confirmForm = this.formBuilder.nonNullable.group({
    pickedQuantity: [0 as number | null, [Validators.required, Validators.min(0.0001)]],
    pickedLotNumber: [''],
    overrideReason: [''],
  });

  protected readonly unavailableForm = this.formBuilder.nonNullable.group({
    reason: ['', [Validators.required, Validators.maxLength(512)]],
  });

  constructor() {
    const id = this.route.snapshot.paramMap.get('id');

    if (id) {
      this.loadPickList(id);
    } else {
      this.loadWorklist();
    }
  }

  protected lineSeverity(status: PickLineStatus): TagSeverity {
    return LINE_SEVERITY[status];
  }

  protected listSeverity(pickList: PickList): TagSeverity {
    return pickList.status === 'Completed' ? 'success' : pickList.status === 'Cancelled' ? 'secondary' : 'info';
  }

  /** Issuing is blocked until nothing is still pending, mirroring the server's own rule. */
  protected allLinesResolved(pickList: PickList): boolean {
    return pickList.lines.every((line) => line.status !== 'Pending');
  }

  protected openPickList(row: PickListSummary): void {
    this.router.navigate(['/pick-lists', row.id]);
  }

  protected openConfirm(line: PickLine): void {
    this.confirmForm.reset({
      pickedQuantity: line.requestedQuantity,
      pickedLotNumber: line.suggestedLotNumber ?? '',
      overrideReason: '',
    });
    this.confirming.set(line);
  }

  protected closeConfirmDialog(): void {
    this.confirming.set(null);
  }

  protected onConfirmDialogVisibleChange(visible: boolean): void {
    if (!visible) {
      this.closeConfirmDialog();
    }
  }

  protected submitConfirm(): void {
    // The frame's submit sits outside the @if that names the line, so it is read from the signal.
    const line = this.confirming();
    const pickList = this.pickList();

    if (!line || !pickList || this.confirmForm.invalid) {
      return;
    }

    const value = this.confirmForm.getRawValue();
    this.acting.set(true);

    // Sending the suggested lot id back unchanged unless the picker typed a different lot number
    // keeps the server's override detection meaningful.
    const keptSuggestedLot = !value.pickedLotNumber || value.pickedLotNumber === line.suggestedLotNumber;

    this.pickingService
      .confirmPick(
        pickList.id,
        line.id,
        {
          pickedQuantity: value.pickedQuantity ?? 0,
          pickedStockLotId: keptSuggestedLot ? line.suggestedStockLotId : null,
          pickedLotNumber: value.pickedLotNumber || null,
          pickedExpiryDate: keptSuggestedLot ? line.suggestedExpiryDate : null,
          pickedLocationId: null,
          overrideReason: value.overrideReason || null,
        },
        crypto.randomUUID(),
      )
      .subscribe({
        next: () => {
          this.toastService.success(this.translate.instant('picking.confirmedToast'));
          this.acting.set(false);
          this.closeConfirmDialog();
          this.loadPickList(pickList.id);
        },
        error: (error: { error?: { detail?: string } }) => {
          this.toastService.error(error.error?.detail ?? this.translate.instant('picking.confirmError'));
          this.acting.set(false);
        },
      });
  }

  protected openUnavailable(line: PickLine): void {
    this.unavailableForm.reset({ reason: '' });
    this.markingUnavailable.set(line);
  }

  protected closeUnavailableDialog(): void {
    this.markingUnavailable.set(null);
  }

  protected onUnavailableDialogVisibleChange(visible: boolean): void {
    if (!visible) {
      this.closeUnavailableDialog();
    }
  }

  protected submitUnavailable(): void {
    const line = this.markingUnavailable();
    const pickList = this.pickList();

    if (!line || !pickList || this.unavailableForm.invalid) {
      return;
    }

    this.acting.set(true);

    this.pickingService
      .markUnavailable(pickList.id, line.id, this.unavailableForm.getRawValue().reason, crypto.randomUUID())
      .subscribe({
        next: () => {
          this.toastService.success(this.translate.instant('picking.markedUnavailableToast'));
          this.acting.set(false);
          this.closeUnavailableDialog();
          this.loadPickList(pickList.id);
        },
        error: (error: { error?: { detail?: string } }) => {
          this.toastService.error(error.error?.detail ?? this.translate.instant('picking.unavailableError'));
          this.acting.set(false);
        },
      });
  }

  protected async issue(pickList: PickList): Promise<void> {
    const confirmed = await this.confirmDialogService.confirm({
      title: this.translate.instant('picking.issueConfirmTitle'),
      message: this.translate.instant('picking.issueConfirmMessage'),
      confirmLabel: this.translate.instant('picking.issue'),
    });

    if (!confirmed) {
      return;
    }

    this.acting.set(true);

    this.pickingService.issue(pickList.id, crypto.randomUUID()).subscribe({
      next: () => {
        this.toastService.success(this.translate.instant('picking.issuedToast'));
        this.acting.set(false);
        this.loadPickList(pickList.id);
      },
      error: (error: { error?: { detail?: string } }) => {
        this.toastService.error(error.error?.detail ?? this.translate.instant('picking.issueError'));
        this.acting.set(false);
      },
    });
  }

  protected reload(): void {
    this.loadWorklist();
  }

  private loadPickList(id: string): void {
    this.loading.set(true);

    this.pickingService.getById(id).subscribe({
      next: (pickList) => {
        this.pickList.set(pickList);
        this.loading.set(false);
      },
      error: () => {
        this.toastService.error(this.translate.instant('picking.loadError'));
        this.pickList.set(null);
        this.loading.set(false);
      },
    });
  }

  private loadWorklist(): void {
    this.loadError.set(null);
    this.loading.set(true);

    this.pickingService.list().subscribe({
      next: (rows) => {
        this.worklist.set(rows);
        this.loading.set(false);
      },
      error: () => {
        this.loadError.set(this.translate.instant('picking.loadError'));
        this.loading.set(false);
      },
    });
  }
}
