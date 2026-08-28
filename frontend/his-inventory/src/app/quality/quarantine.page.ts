import { ChangeDetectionStrategy, Component, inject, signal } from '@angular/core';
import { DecimalPipe } from '@angular/common';
import { FormBuilder, FormsModule, ReactiveFormsModule, Validators } from '@angular/forms';
import { AppShellLayoutComponent, LocalizedNamePipe, PermissionService, ToastService } from '@greenland/his-shared';
import { TranslateService, TranslatePipe } from '@ngx-translate/core';
import { ButtonModule } from 'primeng/button';
import { CheckboxModule } from 'primeng/checkbox';
import { DialogModule } from 'primeng/dialog';
import { InputTextModule } from 'primeng/inputtext';
import { MessageModule } from 'primeng/message';
import { TableModule } from 'primeng/table';
import { TagModule } from 'primeng/tag';
import { InventoryNavComponent } from '../shared/inventory-nav.component';
import { QuarantinedStock } from './quality.models';
import { QuarantineService } from './quality.service';

@Component({
  selector: 'his-inventory-quarantine-page',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [
    AppShellLayoutComponent,
    FormsModule,
    ReactiveFormsModule,
    InventoryNavComponent,
    DecimalPipe,
    ButtonModule,
    CheckboxModule,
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

      <div class="quarantine">
        <header class="quarantine__header">
          <div>
            <h1>{{ 'nav.quarantine' | translate }}</h1>
            <p class="quarantine__subtitle">{{ 'quality.quarantine.subtitle' | translate }}</p>
          </div>
        </header>

        <div class="quarantine__filters">
          <label class="quarantine__toggle" for="quarantine-include-rejected">
            <p-checkbox
              inputId="quarantine-include-rejected"
              [binary]="true"
              [ngModel]="includeRejected()"
              (ngModelChange)="onIncludeRejectedChange($event)"
            />
            {{ 'quality.quarantine.includeRejected' | translate }}
          </label>
        </div>

        <div class="quarantine__card">
          <p-table [value]="rows()" [loading]="loading()" styleClass="inventory-table">
            <ng-template #header>
              <tr>
                <th>{{ 'common.item' | translate }}</th>
                <th>{{ 'common.warehouse' | translate }}</th>
                <th>{{ 'expiringStock.lotNumber' | translate }}</th>
                <th>{{ 'expiringStock.expiryDate' | translate }}</th>
                <th>{{ 'common.status' | translate }}</th>
                <th>{{ 'common.quantity' | translate }}</th>
                <th></th>
              </tr>
            </ng-template>
            <ng-template #body let-row>
              <tr>
                <td>{{ row.itemCode }} — {{ row.itemName | localizedName: row.itemArabicName }}</td>
                <td>{{ row.warehouseName | localizedName: row.warehouseArabicName }}</td>
                <td>{{ row.lotNumber || '—' }}</td>
                <td>{{ row.expiryDate || '—' }}</td>
                <td>
                  <p-tag
                    [severity]="row.stockStatus === 'Quarantine' ? 'warn' : 'danger'"
                    [value]="'stockStatus.' + row.stockStatus | translate"
                  />
                </td>
                <td>{{ row.quantity | number: '1.0-4' }}</td>
                <td>
                  @if (permissionService.hasPermission('inventory:quarantine:release')) {
                    <p-button
                      [text]="true"
                      [label]="'quality.quarantine.release' | translate"
                      (onClick)="openRelease(row)"
                    />
                  }
                </td>
              </tr>
            </ng-template>
            <ng-template #emptymessage>
              <tr>
                <td colspan="7">
                  <div class="inventory-empty">
                    <span class="inventory-empty__icon"><i class="pi pi-check-circle" aria-hidden="true"></i></span>
                    <p class="inventory-empty__title">{{ 'quality.quarantine.emptyTitle' | translate }}</p>
                    <p class="inventory-empty__subtitle">{{ 'quality.quarantine.emptySubtitle' | translate }}</p>
                  </div>
                </td>
              </tr>
            </ng-template>
          </p-table>
        </div>
      </div>

      <p-dialog
        [visible]="!!releasing()"
        (visibleChange)="onDialogVisibleChange($event)"
        [modal]="true"
        [style]="{ width: '30rem' }"
        [header]="'quality.quarantine.releaseDialogTitle' | translate"
      >
        @if (releasing(); as row) {
          <form [formGroup]="releaseForm" (ngSubmit)="submitRelease(row)" class="quarantine__form">
            <p-message severity="warn" [closable]="false">
              {{ 'quality.quarantine.releaseWarning' | translate }}
            </p-message>

            <p class="quarantine__release-target">
              {{ row.itemCode }} — {{ row.itemName | localizedName: row.itemArabicName }}
              ({{ 'quality.quarantine.held' | translate }}: {{ row.quantity | number: '1.0-4' }})
            </p>

            <label class="quarantine__field" for="quarantine-quantity">
              {{ 'common.quantity' | translate }}
              <input id="quarantine-quantity" pInputText type="number" min="0" [max]="row.quantity" formControlName="quantity" />
            </label>

            <label class="quarantine__field" for="quarantine-reason">
              {{ 'quality.quarantine.reason' | translate }}
              <input id="quarantine-reason" pInputText formControlName="reason" />
            </label>

            <div class="quarantine__dialog-actions">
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
                [disabled]="releaseForm.invalid"
                [label]="'quality.quarantine.release' | translate"
              />
            </div>
          </form>
        }
      </p-dialog>
    </gl-app-shell-layout>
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

  protected submitRelease(row: QuarantinedStock): void {
    if (this.releaseForm.invalid) {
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
