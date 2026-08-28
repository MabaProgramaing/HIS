import { ChangeDetectionStrategy, Component, inject, signal } from '@angular/core';
import { DatePipe, DecimalPipe } from '@angular/common';
import { ActivatedRoute, Router, RouterLink } from '@angular/router';
import { FormBuilder, ReactiveFormsModule, Validators } from '@angular/forms';
import {
  AppShellLayoutComponent,
  ConfirmDialogService,
  LocalizedNamePipe,
  PermissionService,
  ToastService,
} from '@greenland/his-shared';
import { TranslateService, TranslatePipe } from '@ngx-translate/core';
import { ButtonModule } from 'primeng/button';
import { CardModule } from 'primeng/card';
import { DialogModule } from 'primeng/dialog';
import { InputTextModule } from 'primeng/inputtext';
import { MessageModule } from 'primeng/message';
import { TableModule } from 'primeng/table';
import { TagModule } from 'primeng/tag';
import { InventoryNavComponent } from '../shared/inventory-nav.component';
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
    AppShellLayoutComponent,
    ReactiveFormsModule,
    RouterLink,
    InventoryNavComponent,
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
    <gl-app-shell-layout>
      <div gl-sidebar-nav>
        <his-inventory-nav />
      </div>

      <div class="requisition-detail">
        @if (loading()) {
          <p>{{ 'common.loading' | translate }}</p>
        } @else if (requisition(); as requisition) {
          <header class="requisition-detail__header">
            <div>
              <a routerLink="/department-requisitions" class="requisition-detail__back">
                {{ 'nav.departmentRequisitions' | translate }}
              </a>
              <h1>{{ requisition.number }}</h1>
              <p class="requisition-detail__subtitle">
                {{ requisition.requestingWarehouseName | localizedName: requisition.requestingWarehouseArabicName }}
                &larr;
                {{ requisition.supplyingWarehouseName | localizedName: requisition.supplyingWarehouseArabicName }}
              </p>
            </div>

            <div class="requisition-detail__header-actions">
              <p-tag
                [severity]="severity(requisition.status)"
                [value]="'requisitions58.statusValue.' + requisition.status | translate"
              />

              @if (requisition.status === 'Requested' && permissionService.hasPermission('inventory:department-requisitions:approve')) {
                <p-button [loading]="acting()" [label]="'requisitions58.approve' | translate" (onClick)="approve(requisition, true)" />
                <p-button
                  severity="danger"
                  [outlined]="true"
                  [loading]="acting()"
                  [label]="'requisitions58.reject' | translate"
                  (onClick)="approve(requisition, false)"
                />
              }

              @if (requisition.status === 'Approved' && permissionService.hasPermission('inventory:picking:write')) {
                <p-button
                  [loading]="acting()"
                  [label]="'requisitions58.generatePickList' | translate"
                  (onClick)="generatePickList(requisition)"
                />
              }

              @if (requisition.status === 'InTransit' && permissionService.hasPermission('inventory:transfers:receive')) {
                <p-button
                  [loading]="acting()"
                  [label]="'requisitions58.confirmReceipt' | translate"
                  (onClick)="confirmReceipt(requisition)"
                />
              }

              @if (canClose(requisition) && permissionService.hasPermission('inventory:department-requisitions:write')) {
                <p-button
                  severity="secondary"
                  [outlined]="true"
                  [loading]="acting()"
                  [label]="'requisitions58.close' | translate"
                  (onClick)="openClose()"
                />
              }
            </div>
          </header>

          @if (requisition.status === 'InTransit') {
            <p-message severity="warn" [closable]="false">
              {{ 'requisitions58.inTransitNotice' | translate }}
            </p-message>
          }

          @if (requisition.hasBackorder) {
            <p-message severity="warn" [closable]="false">
              {{ 'requisitions58.backorderNotice' | translate }}
            </p-message>
          }

          <div class="requisition-detail__grid">
            <p-card [header]="'requisitions58.detailsHeader' | translate">
              <dl class="requisition-detail__meta">
                <dt>{{ 'requisitions58.priority' | translate }}</dt>
                <dd>{{ 'requisitions58.priorityValue.' + requisition.priority | translate }}</dd>

                <dt>{{ 'requisitions58.neededBy' | translate }}</dt>
                <dd>{{ requisition.neededByDate || '—' }}</dd>

                <dt>{{ 'requisitions58.costCentre' | translate }}</dt>
                <dd>{{ requisition.costCenterReference || '—' }}</dd>

                <dt>{{ 'requisitions58.destination' | translate }}</dt>
                <dd>{{ requisition.destinationLocationName || '—' }}</dd>

                <dt>{{ 'common.notes' | translate }}</dt>
                <dd>{{ requisition.notes || '—' }}</dd>
              </dl>
            </p-card>

            <p-card [header]="'requisitions58.custodyHeader' | translate">
              <dl class="requisition-detail__meta">
                <dt>{{ 'requisitions58.requestedBy' | translate }}</dt>
                <dd>{{ requisition.requestedByUserName || '—' }}</dd>

                <dt>{{ 'requisitions58.issuedBy' | translate }}</dt>
                <dd>{{ requisition.issuedByUserName || '—' }}</dd>

                <dt>{{ 'requisitions58.issuedAt' | translate }}</dt>
                <dd>{{ requisition.issuedAt ? (requisition.issuedAt | date: 'medium') : '—' }}</dd>

                <dt>{{ 'requisitions58.receivedBy' | translate }}</dt>
                <dd>{{ requisition.receivedByUserName || '—' }}</dd>

                <dt>{{ 'requisitions58.receivedAt' | translate }}</dt>
                <dd>{{ requisition.receivedAt ? (requisition.receivedAt | date: 'medium') : '—' }}</dd>

                <dt>{{ 'requisitions58.closureExplanation' | translate }}</dt>
                <dd>{{ requisition.closureExplanation || '—' }}</dd>
              </dl>
            </p-card>
          </div>

          <p-card [header]="'requisitions58.linesHeader' | translate">
            <p-table [value]="requisition.lines" dataKey="id" styleClass="inventory-table">
              <ng-template #header>
                <tr>
                  <th>{{ 'common.item' | translate }}</th>
                  <th>{{ 'requisitions58.requested' | translate }}</th>
                  <th>{{ 'requisitions58.issued' | translate }}</th>
                  <th>{{ 'requisitions58.unfulfilled' | translate }}</th>
                  <th>{{ 'requisitions58.outstanding' | translate }}</th>
                  <th>{{ 'requisitions58.availableAtSupplier' | translate }}</th>
                  <th></th>
                </tr>
              </ng-template>
              <ng-template #body let-line>
                <tr>
                  <td>{{ line.itemCode }} — {{ line.itemName | localizedName: line.itemArabicName }}</td>
                  <td>{{ line.requestedQuantity | number: '1.0-4' }}</td>
                  <td>{{ line.issuedQuantity | number: '1.0-4' }}</td>
                  <td>
                    {{ line.unfulfilledQuantity | number: '1.0-4' }}
                    @if (line.unfulfilledReason) {
                      <div class="requisition-detail__reason">{{ line.unfulfilledReason }}</div>
                    }
                  </td>
                  <td>
                    @if (line.outstandingQuantity > 0) {
                      <p-tag severity="warn" [value]="line.outstandingQuantity" />
                    } @else {
                      —
                    }
                  </td>
                  <td>{{ line.availableAtSupplier | number: '1.0-4' }}</td>
                  <td>
                    @if (line.outstandingQuantity > 0 && permissionService.hasPermission('inventory:department-requisitions:write')) {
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
          </p-card>
        } @else {
          <p>{{ 'requisitions58.notFound' | translate }}</p>
        }
      </div>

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

            <label class="requisition-detail__field" for="write-off-quantity">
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

            <label class="requisition-detail__field" for="write-off-reason">
              {{ 'requisitions58.reason' | translate }}
              <input id="write-off-reason" pInputText formControlName="reason" />
            </label>

            <div class="requisition-detail__dialog-actions">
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

          <label class="requisition-detail__field" for="close-explanation">
            {{ 'requisitions58.closureExplanation' | translate }}
            <input id="close-explanation" pInputText formControlName="explanation" />
          </label>

          <div class="requisition-detail__dialog-actions">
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
    </gl-app-shell-layout>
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
