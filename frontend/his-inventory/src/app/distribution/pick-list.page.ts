import { ChangeDetectionStrategy, Component, inject, signal } from '@angular/core';
import { DatePipe, DecimalPipe } from '@angular/common';
import { ActivatedRoute, Router, RouterLink } from '@angular/router';
import { FormBuilder, ReactiveFormsModule, Validators } from '@angular/forms';
import {ConfirmDialogService, LocalizedNamePipe, PermissionService, ToastService} from '@greenland/his-shared';
import { TranslateService, TranslatePipe } from '@ngx-translate/core';
import { ButtonModule } from 'primeng/button';
import { CardModule } from 'primeng/card';
import { DialogModule } from 'primeng/dialog';
import { InputTextModule } from 'primeng/inputtext';
import { MessageModule } from 'primeng/message';
import { TableModule } from 'primeng/table';
import { TagModule } from 'primeng/tag';
import { InventoryPageComponent } from '../shared/inventory-page.component';
import { ClickableRowDirective } from '../shared/clickable-row.directive';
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
    ClickableRowDirective,
    ReactiveFormsModule,
    RouterLink,
    InventoryPageComponent,
    DatePipe,
    DecimalPipe,
    ButtonModule,
    CardModule,
    DialogModule,
    InputTextModule,
    MessageModule,
    TableModule,
    TagModule,
    TranslatePipe,
    LocalizedNamePipe,
  ],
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
            <p-table [value]="pickList.lines" dataKey="id" styleClass="inventory-table">
              <ng-template #header>
                <tr>
                  <th>{{ 'common.item' | translate }}</th>
                  <th>{{ 'picking.requested' | translate }}</th>
                  <th>{{ 'picking.suggestedLot' | translate }}</th>
                  <th>{{ 'picking.pickedLot' | translate }}</th>
                  <th>{{ 'picking.picked' | translate }}</th>
                  <th>{{ 'common.status' | translate }}</th>
                  <th></th>
                </tr>
              </ng-template>
              <ng-template #body let-line>
                <tr>
                  <td>{{ line.itemCode }} — {{ line.itemName | localizedName: line.itemArabicName }}</td>
                  <td>{{ line.requestedQuantity | number: '1.0-4' }}</td>
                  <td>
                    {{ line.suggestedLotNumber || '—' }}
                    @if (line.suggestedExpiryDate) {
                      <div class="pick-list__expiry">{{ line.suggestedExpiryDate }}</div>
                    }
                  </td>
                  <td>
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
                  </td>
                  <td>{{ line.pickedQuantity | number: '1.0-4' }}</td>
                  <td>
                    <p-tag [severity]="lineSeverity(line.status)" [value]="'picking.lineStatus.' + line.status | translate" />
                  </td>
                  <td class="pick-list__row-actions">
                    @if (pickList.status !== 'Completed' && pickList.status !== 'Cancelled'
                          && permissionService.hasPermission('inventory:picking:write')) {
                      <p-button [text]="true" [label]="'picking.confirm' | translate" (onClick)="openConfirm(line)" />
                      <p-button
                        severity="danger"
                        [text]="true"
                        [label]="'picking.unavailable' | translate"
                        (onClick)="openUnavailable(line)"
                      />
                    }
                  </td>
                </tr>
              </ng-template>
            </p-table>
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
              <div class="pick-list__card">
                <p-table [value]="worklist()" [loading]="loading()" dataKey="id" styleClass="inventory-table" [rowHover]="true">
                  <ng-template #header>
                    <tr>
                      <th>{{ 'purchaseOrders.list.columnNumber' | translate }}</th>
                      <th>{{ 'nav.departmentRequisitions' | translate }}</th>
                      <th>{{ 'common.warehouse' | translate }}</th>
                      <th>{{ 'picking.lines' | translate }}</th>
                      <th>{{ 'picking.pending' | translate }}</th>
                      <th>{{ 'common.status' | translate }}</th>
                    </tr>
                  </ng-template>
                  <ng-template #body let-row>
                    <tr (click)="openPickList(row)" hisInventoryClickableRow (rowActivate)="openPickList(row)" class="pick-list__row">
                      <td>{{ row.number }}</td>
                      <td>{{ row.departmentRequisitionNumber }}</td>
                      <td>{{ row.supplyingWarehouseName | localizedName: row.supplyingWarehouseArabicName }}</td>
                      <td>{{ row.lineCount }}</td>
                      <td>{{ row.pendingLineCount }}</td>
                      <td>
                        <p-tag severity="info" [value]="'picking.statusValue.' + row.status | translate" />
                      </td>
                    </tr>
                  </ng-template>
                  <ng-template #emptymessage>
                    <tr>
                      <td colspan="6">
                        <div class="inventory-empty">
                          <span class="inventory-empty__icon"><i class="pi pi-check-circle" aria-hidden="true"></i></span>
                          <p class="inventory-empty__title">{{ 'picking.emptyTitle' | translate }}</p>
                          <p class="inventory-empty__subtitle">{{ 'picking.emptySubtitle' | translate }}</p>
                        </div>
                      </td>
                    </tr>
                  </ng-template>
                </p-table>
              </div>
            }
          </div>
        }
      </div>

      <p-dialog
        [visible]="!!confirming()"
        (visibleChange)="onConfirmDialogVisibleChange($event)"
        [modal]="true"
        [style]="{ width: '32rem' }"
        [header]="'picking.confirmDialogTitle' | translate"
      >
        @if (confirming(); as line) {
          <form [formGroup]="confirmForm" (ngSubmit)="submitConfirm(line)" class="pick-list__form">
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

            <div class="inventory-dialog-actions">
              <p-button
                type="button"
                severity="secondary"
                [text]="true"
                [label]="'common.cancel' | translate"
                (onClick)="closeConfirmDialog()"
              />
              <p-button
                type="submit"
                [loading]="acting()"
                [disabled]="confirmForm.invalid"
                [label]="'picking.confirm' | translate"
              />
            </div>
          </form>
        }
      </p-dialog>

      <p-dialog
        [visible]="!!markingUnavailable()"
        (visibleChange)="onUnavailableDialogVisibleChange($event)"
        [modal]="true"
        [style]="{ width: '28rem' }"
        [header]="'picking.unavailableDialogTitle' | translate"
      >
        @if (markingUnavailable(); as line) {
          <form [formGroup]="unavailableForm" (ngSubmit)="submitUnavailable(line)" class="pick-list__form">
            <p class="pick-list__target">{{ line.itemCode }}</p>

            <label class="inventory-field" for="unavailable-reason">
              {{ 'requisitions58.reason' | translate }}
              <input id="unavailable-reason" pInputText formControlName="reason" />
            </label>

            <div class="inventory-dialog-actions">
              <p-button
                type="button"
                severity="secondary"
                [text]="true"
                [label]="'common.cancel' | translate"
                (onClick)="closeUnavailableDialog()"
              />
              <p-button
                type="submit"
                [loading]="acting()"
                [disabled]="unavailableForm.invalid"
                [label]="'picking.unavailable' | translate"
              />
            </div>
          </form>
        }
      </p-dialog>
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
  protected readonly permissionService = inject(PermissionService);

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

  protected submitConfirm(line: PickLine): void {
    const pickList = this.pickList();

    if (!pickList || this.confirmForm.invalid) {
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

  protected submitUnavailable(line: PickLine): void {
    const pickList = this.pickList();

    if (!pickList || this.unavailableForm.invalid) {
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
