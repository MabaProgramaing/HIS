import { ChangeDetectionStrategy, Component, computed, inject, signal } from '@angular/core';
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
import { SkeletonModule } from 'primeng/skeleton';
import { TabsModule } from 'primeng/tabs';
import { TagModule } from 'primeng/tag';
import { InventoryPageComponent } from '../shared/inventory-page.component';
import { InventoryDetailPageComponent } from '../shared/inventory-detail-page.component';
import { RecordActionsComponent } from '../shared/record-actions.component';
import { RecordActions } from '../shared/record-actions';
import {
  DepartmentRequisition,
  DepartmentRequisitionLine,
  DepartmentRequisitionStatus,
} from './distribution.models';
import { DepartmentRequisitionService, PickingService } from './distribution.service';

type TagSeverity = 'success' | 'info' | 'warn' | 'danger' | 'secondary';

const STATUS_SEVERITY: Record<DepartmentRequisitionStatus, TagSeverity> = {
  Draft: 'secondary',
  Requested: 'info',
  PendingExternalApproval: 'warn',
  Approved: 'info',
  Picking: 'info',
  Issued: 'info',
  InTransit: 'warn',
  Received: 'success',
  Closed: 'success',
  Rejected: 'danger',
  Cancelled: 'secondary',
};

@Component({
  selector: 'his-inventory-requisition-detail-page',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [
    ReactiveFormsModule,
    RouterLink,
    InventoryPageComponent,
    InventoryDetailPageComponent,
    RecordActionsComponent,
    SkeletonModule,
    TabsModule,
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
      @if (loading()) {
        <div class="inventory-skeleton" aria-busy="true">
          <p-skeleton height="2rem" width="18rem" />
          <p-skeleton height="4rem" />
          <p-skeleton height="20rem" />
        </div>
      } @else if (requisition(); as requisition) {
        <his-inventory-detail-page
          [title]="requisition.number"
          backLink="/department-requisitions"
          [backLabel]="'nav.departmentRequisitions' | translate"
        >
          <span detail-subtitle>
            {{ requisition.requestingWarehouseName | localizedName: requisition.requestingWarehouseArabicName }}
            &larr;
            {{ requisition.supplyingWarehouseName | localizedName: requisition.supplyingWarehouseArabicName }}
          </span>

          <p-tag
            detail-status
            [severity]="severity(requisition.status)"
            [value]="'requisitions58.statusValue.' + requisition.status | translate"
          />

          <his-inventory-record-actions detail-actions [actions]="actions()" />

          <ng-container detail-facts>
            <div class="inventory-facts__item">
              <span class="inventory-facts__label">{{ 'requisitions58.priority' | translate }}</span>
              <span class="inventory-facts__value">
                {{ 'requisitions58.priorityValue.' + requisition.priority | translate }}
              </span>
            </div>
            <div class="inventory-facts__item">
              <span class="inventory-facts__label">{{ 'requisitions58.neededBy' | translate }}</span>
              <span class="inventory-facts__value">{{ requisition.neededByDate || '&mdash;' }}</span>
            </div>
            <div class="inventory-facts__item">
              <span class="inventory-facts__label">{{ 'requisitions58.destination' | translate }}</span>
              <span class="inventory-facts__value">{{ requisition.destinationLocationName || '&mdash;' }}</span>
            </div>
            <div class="inventory-facts__item">
              <span class="inventory-facts__label">{{ 'requisitions58.costCentre' | translate }}</span>
              <span class="inventory-facts__value">{{ requisition.costCenterReference || '&mdash;' }}</span>
            </div>
            <div class="inventory-facts__item">
              <span class="inventory-facts__label">{{ 'requisitions58.requestedBy' | translate }}</span>
              <span class="inventory-facts__value">{{ requisition.requestedByUserName || '&mdash;' }}</span>
            </div>
          </ng-container>

          <ng-container detail-banners>
            @if (requisition.status === 'InTransit') {
              <p-message severity="warn" [closable]="false">{{ 'requisitions58.inTransitNotice' | translate }}</p-message>
            }

            @if (requisition.hasBackorder) {
              <p-message severity="warn" [closable]="false">{{ 'requisitions58.backorderNotice' | translate }}</p-message>
            }

            @if (requisition.closureExplanation) {
              <p-message severity="info" [closable]="false">
                {{ 'requisitions58.closureExplanation' | translate }}: {{ requisition.closureExplanation }}
              </p-message>
            }
          </ng-container>

          <p-tabs value="lines">
            <p-tablist>
              <p-tab value="lines">
                {{ 'requisitions58.linesHeader' | translate }}
                <span class="inventory-tab-count">{{ requisition.lines.length }}</span>
              </p-tab>
              <p-tab value="custody">{{ 'requisitions58.custodyHeader' | translate }}</p-tab>
            </p-tablist>

            <p-tabpanels>
              <p-tabpanel value="lines">
                <p-table [value]="requisition.lines" dataKey="id" styleClass="inventory-table">
                  <ng-template #header>
                    <tr>
                      <th>{{ 'common.item' | translate }}</th>
                      <th class="inventory-numeric">{{ 'requisitions58.requested' | translate }}</th>
                      <th class="inventory-numeric">{{ 'requisitions58.issued' | translate }}</th>
                      <th class="inventory-numeric">{{ 'requisitions58.unfulfilled' | translate }}</th>
                      <th class="inventory-numeric">{{ 'requisitions58.outstanding' | translate }}</th>
                      <th class="inventory-numeric">{{ 'requisitions58.availableAtSupplier' | translate }}</th>
                      <th></th>
                    </tr>
                  </ng-template>
                  <ng-template #body let-line>
                    <tr>
                      <td>
                        <div class="inventory-identity">
                          <span class="inventory-identity__primary">{{ line.itemCode }}</span>
                          <span class="inventory-identity__secondary">{{ line.itemName | localizedName: line.itemArabicName }}</span>
                        </div>
                      </td>
                      <td class="inventory-numeric">{{ line.requestedQuantity | number: '1.0-4' }}</td>
                      <td class="inventory-numeric">{{ line.issuedQuantity | number: '1.0-4' }}</td>
                      <td class="inventory-numeric">
                        {{ line.unfulfilledQuantity | number: '1.0-4' }}
                        @if (line.unfulfilledReason) {
                          <div class="requisition-detail__reason">{{ line.unfulfilledReason }}</div>
                        }
                      </td>
                      <td class="inventory-numeric">
                        @if (line.outstandingQuantity > 0) {
                          <p-tag severity="warn" [value]="line.outstandingQuantity" />
                        } @else {
                          &mdash;
                        }
                      </td>
                      <td class="inventory-numeric">{{ line.availableAtSupplier | number: '1.0-4' }}</td>
                      <td>
                        @if (
                          line.outstandingQuantity > 0 &&
                          permissionService.hasPermission('inventory:department-requisitions:write')
                        ) {
                          <p-button
                            [text]="true"
                            [label]="'requisitions58.writeOff' | translate"
                            (onClick)="openWriteOff(line)"
                          />
                        }
                      </td>
                    </tr>
                  </ng-template>
                </p-table>
              </p-tabpanel>

              <p-tabpanel value="custody">
                <dl class="inventory-facts inventory-facts--stacked">
                  <div class="inventory-facts__item">
                    <dt class="inventory-facts__label">{{ 'requisitions58.issuedBy' | translate }}</dt>
                    <dd class="inventory-facts__value">{{ requisition.issuedByUserName || '&mdash;' }}</dd>
                  </div>
                  <div class="inventory-facts__item">
                    <dt class="inventory-facts__label">{{ 'requisitions58.issuedAt' | translate }}</dt>
                    <dd class="inventory-facts__value">
                      {{ requisition.issuedAt ? (requisition.issuedAt | date: 'medium') : '&mdash;' }}
                    </dd>
                  </div>
                  <div class="inventory-facts__item">
                    <dt class="inventory-facts__label">{{ 'requisitions58.receivedBy' | translate }}</dt>
                    <dd class="inventory-facts__value">{{ requisition.receivedByUserName || '&mdash;' }}</dd>
                  </div>
                  <div class="inventory-facts__item">
                    <dt class="inventory-facts__label">{{ 'requisitions58.receivedAt' | translate }}</dt>
                    <dd class="inventory-facts__value">
                      {{ requisition.receivedAt ? (requisition.receivedAt | date: 'medium') : '&mdash;' }}
                    </dd>
                  </div>
                  <div class="inventory-facts__item">
                    <dt class="inventory-facts__label">{{ 'common.notes' | translate }}</dt>
                    <dd class="inventory-facts__value">{{ requisition.notes || '&mdash;' }}</dd>
                  </div>
                </dl>
              </p-tabpanel>
            </p-tabpanels>
          </p-tabs>
        </his-inventory-detail-page>
      } @else {
        <div class="inventory-empty">
          <p class="inventory-empty__title">{{ 'requisitions58.notFound' | translate }}</p>
          <a routerLink="/department-requisitions">{{ 'nav.departmentRequisitions' | translate }}</a>
        </div>
      }

      <p-dialog
        [visible]="!!writingOff()"
        (visibleChange)="onWriteOffDialogVisibleChange($event)"
        [modal]="true"
        [style]="{ width: '30rem' }"
        [header]="'requisitions58.writeOffDialogTitle' | translate"
      >
        @if (writingOff(); as line) {
          <form [formGroup]="writeOffForm" (ngSubmit)="submitWriteOff(line)" class="requisition-detail__form">
            <p-message severity="info" [closable]="false">
              {{ 'requisitions58.writeOffHint' | translate }}
            </p-message>

            <p class="requisition-detail__write-off-target">
              {{ line.itemCode }} ({{ 'requisitions58.outstanding' | translate }}:
              {{ line.outstandingQuantity | number: '1.0-4' }})
            </p>

            <label class="inventory-field" for="write-off-quantity">
              {{ 'common.quantity' | translate }}
              <input
                id="write-off-quantity"
                pInputText
                type="number"
                min="0"
                [max]="line.outstandingQuantity"
                formControlName="quantity"
              />
            </label>

            <label class="inventory-field" for="write-off-reason">
              {{ 'requisitions58.reason' | translate }}
              <input id="write-off-reason" pInputText formControlName="reason" />
            </label>

            <div class="inventory-dialog-actions">
              <p-button
                type="button"
                severity="secondary"
                [text]="true"
                [label]="'common.cancel' | translate"
                (onClick)="closeWriteOffDialog()"
              />
              <p-button
                type="submit"
                [loading]="acting()"
                [disabled]="writeOffForm.invalid"
                [label]="'requisitions58.writeOff' | translate"
              />
            </div>
          </form>
        }
      </p-dialog>

      <p-dialog
        [visible]="closing()"
        (visibleChange)="onCloseDialogVisibleChange($event)"
        [modal]="true"
        [style]="{ width: '30rem' }"
        [header]="'requisitions58.closeDialogTitle' | translate"
      >
        <form [formGroup]="closeForm" (ngSubmit)="submitClose()" class="requisition-detail__form">
          @if (requisition()?.hasBackorder) {
            <p-message severity="warn" [closable]="false">
              {{ 'requisitions58.closeExplanationRequired' | translate }}
            </p-message>
          }

          <label class="inventory-field" for="close-explanation">
            {{ 'requisitions58.closureExplanation' | translate }}
            <input id="close-explanation" pInputText formControlName="explanation" />
          </label>

          <div class="inventory-dialog-actions">
            <p-button
              type="button"
              severity="secondary"
              [text]="true"
              [label]="'common.cancel' | translate"
              (onClick)="closeCloseDialog()"
            />
            <p-button type="submit" [loading]="acting()" [label]="'requisitions58.close' | translate" />
          </div>
        </form>
      </p-dialog>
    </his-inventory-page>
  `,
  styleUrl: './requisition-detail.page.scss',
})
export class RequisitionDetailPage {
  private readonly requisitionService = inject(DepartmentRequisitionService);
  private readonly pickingService = inject(PickingService);
  private readonly route = inject(ActivatedRoute);
  private readonly router = inject(Router);
  private readonly toastService = inject(ToastService);
  private readonly confirmDialogService = inject(ConfirmDialogService);
  private readonly translate = inject(TranslateService);
  private readonly formBuilder = inject(FormBuilder);
  protected readonly permissionService = inject(PermissionService);

  protected readonly requisition = signal<DepartmentRequisition | null>(null);
  protected readonly loading = signal(true);
  protected readonly acting = signal(false);
  protected readonly writingOff = signal<DepartmentRequisitionLine | null>(null);
  protected readonly closing = signal(false);

  protected readonly writeOffForm = this.formBuilder.nonNullable.group({
    quantity: [0 as number | null, [Validators.required, Validators.min(0.0001)]],
    reason: ['', [Validators.required, Validators.maxLength(512)]],
  });

  protected readonly closeForm = this.formBuilder.nonNullable.group({
    explanation: [''],
  });

  constructor() {
    const id = this.route.snapshot.paramMap.get('id');

    if (id) {
      this.load(id);
    } else {
      this.loading.set(false);
    }
  }

  /**
   * Requested -> Approved -> InTransit -> Received -> Closed, one move per stop. Rejecting is the
   * exception at the approval fork, so it goes to the overflow instead of standing beside Approve.
   */
  protected readonly actions = computed<RecordActions>(() => {
    const requisition = this.requisition();

    if (!requisition) {
      return { primary: null, overflow: [] };
    }

    const busy = this.acting();

    if (
      requisition.status === 'Requested' &&
      this.permissionService.hasPermission('inventory:department-requisitions:approve')
    ) {
      return {
        primary: { labelKey: 'requisitions58.approve', busy, run: () => this.approve(requisition, true) },
        overflow: [
          {
            label: this.translate.instant('requisitions58.reject'),
            icon: 'pi pi-ban',
            styleClass: 'inventory-menu-item--danger',
            command: () => this.approve(requisition, false),
          },
        ],
      };
    }

    if (requisition.status === 'Approved' && this.permissionService.hasPermission('inventory:picking:write')) {
      return {
        primary: { labelKey: 'requisitions58.generatePickList', busy, run: () => this.generatePickList(requisition) },
        overflow: [],
      };
    }

    if (requisition.status === 'InTransit' && this.permissionService.hasPermission('inventory:transfers:receive')) {
      return {
        primary: { labelKey: 'requisitions58.confirmReceipt', busy, run: () => this.confirmReceipt(requisition) },
        overflow: [],
      };
    }

    if (
      this.canClose(requisition) &&
      this.permissionService.hasPermission('inventory:department-requisitions:write')
    ) {
      return {
        primary: null,
        secondary: { labelKey: 'requisitions58.close', busy, run: () => this.openClose() },
        overflow: [],
      };
    }

    return { primary: null, overflow: [] };
  });

  protected severity(status: DepartmentRequisitionStatus): TagSeverity {
    return STATUS_SEVERITY[status];
  }

  protected canClose(requisition: DepartmentRequisition): boolean {
    return requisition.status === 'Received' || requisition.status === 'InTransit';
  }

  protected approve(requisition: DepartmentRequisition, approved: boolean): void {
    this.acting.set(true);

    this.requisitionService.approve(requisition.id, approved, crypto.randomUUID()).subscribe({
      next: () => {
        this.toastService.success(this.translate.instant(approved ? 'requisitions58.approvedToast' : 'requisitions58.rejectedToast'));
        this.acting.set(false);
        this.load(requisition.id);
      },
      error: (error: { error?: { detail?: string } }) => {
        this.toastService.error(error.error?.detail ?? this.translate.instant('requisitions58.approveError'));
        this.acting.set(false);
      },
    });
  }

  protected generatePickList(requisition: DepartmentRequisition): void {
    this.acting.set(true);

    this.pickingService.generate(requisition.id, crypto.randomUUID()).subscribe({
      next: (created) => {
        this.acting.set(false);
        this.router.navigate(['/pick-lists', created.id]);
      },
      error: (error: { error?: { detail?: string } }) => {
        this.toastService.error(error.error?.detail ?? this.translate.instant('requisitions58.generatePickListError'));
        this.acting.set(false);
      },
    });
  }

  protected async confirmReceipt(requisition: DepartmentRequisition): Promise<void> {
    const confirmed = await this.confirmDialogService.confirm({
      title: this.translate.instant('requisitions58.confirmReceiptTitle'),
      message: this.translate.instant('requisitions58.confirmReceiptMessage'),
      confirmLabel: this.translate.instant('requisitions58.confirmReceipt'),
    });

    if (!confirmed) {
      return;
    }

    this.acting.set(true);

    this.requisitionService.confirmReceipt(requisition.id, crypto.randomUUID()).subscribe({
      next: () => {
        this.toastService.success(this.translate.instant('requisitions58.receiptConfirmedToast'));
        this.acting.set(false);
        this.load(requisition.id);
      },
      error: (error: { error?: { detail?: string } }) => {
        this.toastService.error(error.error?.detail ?? this.translate.instant('requisitions58.confirmReceiptError'));
        this.acting.set(false);
      },
    });
  }

  protected openWriteOff(line: DepartmentRequisitionLine): void {
    this.writeOffForm.reset({ quantity: line.outstandingQuantity, reason: '' });
    this.writingOff.set(line);
  }

  protected closeWriteOffDialog(): void {
    this.writingOff.set(null);
  }

  protected onWriteOffDialogVisibleChange(visible: boolean): void {
    if (!visible) {
      this.closeWriteOffDialog();
    }
  }

  protected submitWriteOff(line: DepartmentRequisitionLine): void {
    const requisition = this.requisition();

    if (!requisition || this.writeOffForm.invalid) {
      return;
    }

    const value = this.writeOffForm.getRawValue();
    this.acting.set(true);

    this.requisitionService
      .recordUnfulfilled(requisition.id, line.id, value.quantity ?? 0, value.reason, crypto.randomUUID())
      .subscribe({
        next: () => {
          this.toastService.success(this.translate.instant('requisitions58.wroteOffToast'));
          this.acting.set(false);
          this.closeWriteOffDialog();
          this.load(requisition.id);
        },
        error: (error: { error?: { detail?: string } }) => {
          this.toastService.error(error.error?.detail ?? this.translate.instant('requisitions58.writeOffError'));
          this.acting.set(false);
        },
      });
  }

  protected openClose(): void {
    this.closeForm.reset({ explanation: '' });
    this.closing.set(true);
  }

  protected closeCloseDialog(): void {
    this.closing.set(false);
  }

  protected onCloseDialogVisibleChange(visible: boolean): void {
    if (!visible) {
      this.closeCloseDialog();
    }
  }

  protected submitClose(): void {
    const requisition = this.requisition();

    if (!requisition) {
      return;
    }

    const value = this.closeForm.getRawValue();
    this.acting.set(true);

    this.requisitionService.close(requisition.id, value.explanation || null, crypto.randomUUID()).subscribe({
      next: () => {
        this.toastService.success(this.translate.instant('requisitions58.closedToast'));
        this.acting.set(false);
        this.closeCloseDialog();
        this.load(requisition.id);
      },
      error: (error: { error?: { detail?: string } }) => {
        this.toastService.error(error.error?.detail ?? this.translate.instant('requisitions58.closeError'));
        this.acting.set(false);
      },
    });
  }

  private load(id: string): void {
    this.loading.set(true);

    this.requisitionService.getById(id).subscribe({
      next: (requisition) => {
        this.requisition.set(requisition);
        this.loading.set(false);
      },
      error: () => {
        this.toastService.error(this.translate.instant('requisitions58.loadError'));
        this.requisition.set(null);
        this.loading.set(false);
      },
    });
  }
}
