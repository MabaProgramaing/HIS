import { ChangeDetectionStrategy, Component, computed, inject, signal } from '@angular/core';
import { DatePipe, DecimalPipe } from '@angular/common';
import { ActivatedRoute, RouterLink } from '@angular/router';
import { FormArray, FormBuilder, ReactiveFormsModule, Validators } from '@angular/forms';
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
import { SelectModule } from 'primeng/select';
import { TableModule } from 'primeng/table';
import { TagModule } from 'primeng/tag';
import { InventoryNavComponent } from '../shared/inventory-nav.component';
import {
  StockTransfer,
  StockTransferLine,
  StockTransferStatus,
  TRANSFER_DISCREPANCY_RESOLUTIONS,
  TransferDiscrepancyResolution,
} from './distribution.models';
import { StockTransferService } from './distribution.service';

type TagSeverity = 'success' | 'info' | 'warn' | 'danger' | 'secondary';

const STATUS_SEVERITY: Record<StockTransferStatus, TagSeverity> = {
  Draft: 'secondary',
  Requested: 'info',
  PendingExternalApproval: 'warn',
  Approved: 'info',
  Picked: 'info',
  Dispatched: 'warn',
  InTransit: 'warn',
  Received: 'success',
  Closed: 'success',
  Rejected: 'danger',
  Cancelled: 'secondary',
};

@Component({
  selector: 'his-inventory-transfer-detail-page',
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
    SelectModule,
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

      <div class="transfer-detail">
        @if (loading()) {
          <p>{{ 'common.loading' | translate }}</p>
        } @else if (transfer(); as transfer) {
          <header class="transfer-detail__header">
            <div>
              <a routerLink="/stock-transfers" class="transfer-detail__back">{{ 'nav.stockTransfers' | translate }}</a>
              <h1>{{ transfer.number }}</h1>
              <p class="transfer-detail__subtitle">
                {{ transfer.sourceWarehouseName | localizedName: transfer.sourceWarehouseArabicName }}
                &rarr;
                {{ transfer.destinationWarehouseName | localizedName: transfer.destinationWarehouseArabicName }}
              </p>
            </div>

            <div class="transfer-detail__header-actions">
              <p-tag [severity]="severity(transfer.status)" [value]="'transfers58.statusValue.' + transfer.status | translate" />

              @if (transfer.status === 'Requested' && permissionService.hasPermission('inventory:transfers:approve')) {
                <p-button [loading]="acting()" [label]="'transfers58.approve' | translate" (onClick)="approve(transfer, true)" />
                <p-button
                  severity="danger"
                  [outlined]="true"
                  [loading]="acting()"
                  [label]="'transfers58.reject' | translate"
                  (onClick)="approve(transfer, false)"
                />
              }

              @if (canDispatch(transfer) && permissionService.hasPermission('inventory:transfers:write')) {
                <p-button [loading]="acting()" [label]="'transfers58.dispatch' | translate" (onClick)="openDispatch(transfer)" />
              }

              @if (transfer.status === 'InTransit' && permissionService.hasPermission('inventory:transfers:receive')) {
                <p-button [loading]="acting()" [label]="'transfers58.receive' | translate" (onClick)="openReceive(transfer)" />
              }

              @if (transfer.status === 'Received' && permissionService.hasPermission('inventory:transfers:write')) {
                <p-button
                  severity="secondary"
                  [outlined]="true"
                  [loading]="acting()"
                  [label]="'transfers58.close' | translate"
                  (onClick)="close(transfer)"
                />
              }
            </div>
          </header>

          @if (transfer.status === 'InTransit') {
            <p-message severity="warn" [closable]="false">
              {{ 'transfers58.inTransitNotice' | translate }}
            </p-message>
          }

          @if (transfer.hasDiscrepancy) {
            <p-message severity="error" [closable]="false">
              {{ 'transfers58.discrepancyNotice' | translate }}
            </p-message>
          }

          <p-card [header]="'transfers58.custodyHeader' | translate">
            <dl class="transfer-detail__meta">
              <dt>{{ 'transfers58.dispatchedBy' | translate }}</dt>
              <dd>{{ transfer.dispatchedByUserName || '—' }}</dd>

              <dt>{{ 'transfers58.dispatchedAt' | translate }}</dt>
              <dd>{{ transfer.dispatchedAt ? (transfer.dispatchedAt | date: 'medium') : '—' }}</dd>

              <dt>{{ 'transfers58.receivedBy' | translate }}</dt>
              <dd>{{ transfer.receivedByUserName || '—' }}</dd>

              <dt>{{ 'transfers58.receivedAt' | translate }}</dt>
              <dd>{{ transfer.receivedAt ? (transfer.receivedAt | date: 'medium') : '—' }}</dd>

              <dt>{{ 'warehouseTransfers.detail.reference' | translate }}</dt>
              <dd>{{ transfer.referenceNumber || '—' }}</dd>
            </dl>
          </p-card>

          <p-card [header]="'transfers58.linesHeader' | translate">
            <p-table [value]="transfer.lines" dataKey="id" styleClass="inventory-table">
              <ng-template #header>
                <tr>
                  <th>{{ 'common.item' | translate }}</th>
                  <th>{{ 'common.quantity' | translate }}</th>
                  <th>{{ 'transfers58.dispatched' | translate }}</th>
                  <th>{{ 'transfers58.received' | translate }}</th>
                  <th>{{ 'transfers58.variance' | translate }}</th>
                  <th>{{ 'transfers58.resolution' | translate }}</th>
                  <th></th>
                </tr>
              </ng-template>
              <ng-template #body let-line>
                <tr>
                  <td>{{ line.itemCode }} — {{ line.itemName | localizedName: line.itemArabicName }}</td>
                  <td>{{ line.quantity | number: '1.0-4' }}</td>
                  <td>{{ line.dispatchedQuantity | number: '1.0-4' }}</td>
                  <td>{{ line.receivedQuantity | number: '1.0-4' }}</td>
                  <td>
                    @if (line.hasDiscrepancy) {
                      <p-tag severity="danger" [value]="line.varianceQuantity" />
                    } @else {
                      —
                    }
                  </td>
                  <td>
                    @if (line.hasDiscrepancy) {
                      {{ 'transfers58.resolutionValue.' + line.discrepancyResolution | translate }}
                      @if (line.discrepancyNote) {
                        <div class="transfer-detail__reason">{{ line.discrepancyNote }}</div>
                      }
                    } @else {
                      —
                    }
                  </td>
                  <td>
                    @if (line.hasDiscrepancy && line.discrepancyResolution === 'Pending'
                          && permissionService.hasPermission('inventory:transfers:write')) {
                      <p-button [text]="true" [label]="'transfers58.resolve' | translate" (onClick)="openResolve(line)" />
                    }
                  </td>
                </tr>
              </ng-template>
            </p-table>
          </p-card>
        } @else {
          <p>{{ 'transfers58.notFound' | translate }}</p>
        }
      </div>

      <p-dialog
        [visible]="movementMode() !== null"
        (visibleChange)="onMovementDialogVisibleChange($event)"
        [modal]="true"
        [style]="{ width: '34rem' }"
        [header]="(movementMode() === 'dispatch' ? 'transfers58.dispatchDialogTitle' : 'transfers58.receiveDialogTitle') | translate"
      >
        @if (transfer(); as transfer) {
          <form [formGroup]="movementForm" (ngSubmit)="submitMovement(transfer)" class="transfer-detail__form">
            @if (movementMode() === 'receive') {
              <p-message severity="info" [closable]="false">
                {{ 'transfers58.receiveHint' | translate }}
              </p-message>
            }

            <div formArrayName="lines">
              @for (group of movementLines.controls; track $index; let i = $index) {
                <div [formGroupName]="i" class="transfer-detail__movement-line">
                  <span>{{ movementTargets()[i].itemCode }}</span>
                  <span class="transfer-detail__movement-hint">
                    {{ 'transfers58.maximum' | translate }}: {{ movementMaximum(i) | number: '1.0-4' }}
                  </span>
                  <input pInputText type="number" min="0" [max]="movementMaximum(i)" formControlName="quantity" />
                </div>
              }
            </div>

            <div class="transfer-detail__dialog-actions">
              <p-button
                type="button"
                severity="secondary"
                [text]="true"
                [label]="'common.cancel' | translate"
                (onClick)="closeMovementDialog()"
              />
              <p-button
                type="submit"
                [loading]="acting()"
                [disabled]="movementForm.invalid"
                [label]="(movementMode() === 'dispatch' ? 'transfers58.dispatch' : 'transfers58.receive') | translate"
              />
            </div>
          </form>
        }
      </p-dialog>

      <p-dialog
        [visible]="!!resolving()"
        (visibleChange)="onResolveDialogVisibleChange($event)"
        [modal]="true"
        [style]="{ width: '30rem' }"
        [header]="'transfers58.resolveDialogTitle' | translate"
      >
        @if (resolving(); as line) {
          <form [formGroup]="resolveForm" (ngSubmit)="submitResolve(line)" class="transfer-detail__form">
            <p class="transfer-detail__target">
              {{ line.itemCode }} ({{ 'transfers58.variance' | translate }}: {{ line.varianceQuantity | number: '1.0-4' }})
            </p>

            <label class="transfer-detail__field" for="resolve-resolution">
              {{ 'transfers58.resolution' | translate }}
              <p-select
                inputId="resolve-resolution"
                formControlName="resolution"
                [options]="resolutionOptions()"
                optionLabel="label"
                optionValue="value"
              />
            </label>

            <label class="transfer-detail__field" for="resolve-note">
              {{ 'common.notes' | translate }}
              <input id="resolve-note" pInputText formControlName="note" />
            </label>

            <div class="transfer-detail__dialog-actions">
              <p-button
                type="button"
                severity="secondary"
                [text]="true"
                [label]="'common.cancel' | translate"
                (onClick)="closeResolveDialog()"
              />
              <p-button type="submit" [loading]="acting()" [label]="'transfers58.resolve' | translate" />
            </div>
          </form>
        }
      </p-dialog>
    </gl-app-shell-layout>
  `,
  styleUrl: './transfer-detail.page.scss',
})
export class TransferDetailPage {
  private readonly transferService = inject(StockTransferService);
  private readonly route = inject(ActivatedRoute);
  private readonly toastService = inject(ToastService);
  private readonly confirmDialogService = inject(ConfirmDialogService);
  private readonly translate = inject(TranslateService);
  private readonly formBuilder = inject(FormBuilder);
  protected readonly permissionService = inject(PermissionService);

  protected readonly transfer = signal<StockTransfer | null>(null);
  protected readonly loading = signal(true);
  protected readonly acting = signal(false);
  protected readonly resolving = signal<StockTransferLine | null>(null);

  /** Dispatch and receive share one dialog: the only difference is the per-line ceiling. */
  protected readonly movementMode = signal<'dispatch' | 'receive' | null>(null);
  protected readonly movementTargets = signal<StockTransferLine[]>([]);

  protected readonly movementForm = this.formBuilder.nonNullable.group({
    lines: this.formBuilder.array<ReturnType<typeof this.createMovementLine>>([]),
  });

  protected readonly resolveForm = this.formBuilder.nonNullable.group({
    resolution: ['AcceptedShortage' as TransferDiscrepancyResolution, [Validators.required]],
    note: [''],
  });

  protected readonly resolutionOptions = computed(() =>
    TRANSFER_DISCREPANCY_RESOLUTIONS.map((value) => ({
      value,
      label: this.translate.instant(`transfers58.resolutionValue.${value}`),
    })),
  );

  protected get movementLines(): FormArray {
    return this.movementForm.controls.lines;
  }

  constructor() {
    const id = this.route.snapshot.paramMap.get('id');

    if (id) {
      this.load(id);
    } else {
      this.loading.set(false);
    }
  }

  protected severity(status: StockTransferStatus): TagSeverity {
    return STATUS_SEVERITY[status];
  }

  protected canDispatch(transfer: StockTransfer): boolean {
    return transfer.status === 'Approved' || transfer.status === 'Picked';
  }

  /** Dispatch is capped by what is left on the line; receive by what is actually in transit. */
  protected movementMaximum(index: number): number {
    const line = this.movementTargets()[index];

    if (!line) {
      return 0;
    }

    return this.movementMode() === 'dispatch'
      ? line.quantity - line.dispatchedQuantity
      : line.dispatchedQuantity - line.receivedQuantity;
  }

  protected approve(transfer: StockTransfer, approved: boolean): void {
    this.acting.set(true);

    this.transferService.approve(transfer.id, approved, crypto.randomUUID()).subscribe({
      next: () => {
        this.toastService.success(this.translate.instant(approved ? 'transfers58.approvedToast' : 'transfers58.rejectedToast'));
        this.acting.set(false);
        this.load(transfer.id);
      },
      error: (error: { error?: { detail?: string } }) => {
        this.toastService.error(error.error?.detail ?? this.translate.instant('transfers58.approveError'));
        this.acting.set(false);
      },
    });
  }

  protected openDispatch(transfer: StockTransfer): void {
    this.prepareMovement('dispatch', transfer.lines.filter((line) => line.quantity > line.dispatchedQuantity));
  }

  protected openReceive(transfer: StockTransfer): void {
    this.prepareMovement('receive', transfer.lines.filter((line) => line.dispatchedQuantity > line.receivedQuantity));
  }

  protected closeMovementDialog(): void {
    this.movementMode.set(null);
  }

  protected onMovementDialogVisibleChange(visible: boolean): void {
    if (!visible) {
      this.closeMovementDialog();
    }
  }

  protected submitMovement(transfer: StockTransfer): void {
    if (this.movementForm.invalid) {
      return;
    }

    const mode = this.movementMode();
    const targets = this.movementTargets();

    const lines = this.movementForm
      .getRawValue()
      .lines.map((line, index) => ({ lineId: targets[index].id, quantity: line.quantity ?? 0 }))
      .filter((line) => line.quantity > 0);

    if (lines.length === 0) {
      this.toastService.error(this.translate.instant('transfers58.nothingToMove'));
      return;
    }

    this.acting.set(true);

    const request$ =
      mode === 'dispatch'
        ? this.transferService.dispatch(transfer.id, lines, crypto.randomUUID())
        : this.transferService.receive(transfer.id, lines, crypto.randomUUID());

    request$.subscribe({
      next: () => {
        this.toastService.success(
          this.translate.instant(mode === 'dispatch' ? 'transfers58.dispatchedToast' : 'transfers58.receivedToast'),
        );
        this.acting.set(false);
        this.closeMovementDialog();
        this.load(transfer.id);
      },
      error: (error: { error?: { detail?: string } }) => {
        this.toastService.error(
          error.error?.detail ??
            this.translate.instant(mode === 'dispatch' ? 'transfers58.dispatchError' : 'transfers58.receiveError'),
        );
        this.acting.set(false);
      },
    });
  }

  protected openResolve(line: StockTransferLine): void {
    this.resolveForm.reset({ resolution: 'AcceptedShortage', note: '' });
    this.resolving.set(line);
  }

  protected closeResolveDialog(): void {
    this.resolving.set(null);
  }

  protected onResolveDialogVisibleChange(visible: boolean): void {
    if (!visible) {
      this.closeResolveDialog();
    }
  }

  protected submitResolve(line: StockTransferLine): void {
    const transfer = this.transfer();

    if (!transfer || this.resolveForm.invalid) {
      return;
    }

    const value = this.resolveForm.getRawValue();
    this.acting.set(true);

    this.transferService
      .resolveDiscrepancy(transfer.id, line.id, value.resolution, value.note || null, crypto.randomUUID())
      .subscribe({
        next: () => {
          this.toastService.success(this.translate.instant('transfers58.resolvedToast'));
          this.acting.set(false);
          this.closeResolveDialog();
          this.load(transfer.id);
        },
        error: (error: { error?: { detail?: string } }) => {
          this.toastService.error(error.error?.detail ?? this.translate.instant('transfers58.resolveError'));
          this.acting.set(false);
        },
      });
  }

  protected async close(transfer: StockTransfer): Promise<void> {
    const confirmed = await this.confirmDialogService.confirm({
      title: this.translate.instant('transfers58.closeConfirmTitle'),
      message: this.translate.instant('transfers58.closeConfirmMessage'),
      confirmLabel: this.translate.instant('transfers58.close'),
    });

    if (!confirmed) {
      return;
    }

    this.acting.set(true);

    this.transferService.close(transfer.id, crypto.randomUUID()).subscribe({
      next: () => {
        this.toastService.success(this.translate.instant('transfers58.closedToast'));
        this.acting.set(false);
        this.load(transfer.id);
      },
      error: (error: { error?: { detail?: string } }) => {
        this.toastService.error(error.error?.detail ?? this.translate.instant('transfers58.closeError'));
        this.acting.set(false);
      },
    });
  }

  private prepareMovement(mode: 'dispatch' | 'receive', lines: StockTransferLine[]): void {
    this.movementTargets.set(lines);
    this.movementLines.clear();

    lines.forEach((line) => {
      const maximum = mode === 'dispatch' ? line.quantity - line.dispatchedQuantity : line.dispatchedQuantity - line.receivedQuantity;
      this.movementLines.push(this.createMovementLine(maximum));
    });

    this.movementMode.set(mode);
  }

  private createMovementLine(defaultQuantity: number) {
    return this.formBuilder.nonNullable.group({
      quantity: [defaultQuantity as number | null, [Validators.min(0)]],
    });
  }

  private load(id: string): void {
    this.loading.set(true);

    this.transferService.getById(id).subscribe({
      next: (transfer) => {
        this.transfer.set(transfer);
        this.loading.set(false);
      },
      error: () => {
        this.toastService.error(this.translate.instant('transfers58.loadError'));
        this.transfer.set(null);
        this.loading.set(false);
      },
    });
  }
}
