import { ChangeDetectionStrategy, Component, computed, inject, signal } from '@angular/core';
import { DatePipe, DecimalPipe } from '@angular/common';
import { FormBuilder, ReactiveFormsModule, Validators } from '@angular/forms';
import { ActivatedRoute, RouterLink } from '@angular/router';
import {
  AppShellLayoutComponent,
  LocalizedNamePipe,
  PermissionService,
  ToastService,
} from '@greenland/his-shared';
import { TranslateService, TranslatePipe } from '@ngx-translate/core';
import { ButtonModule } from 'primeng/button';
import { InputTextModule } from 'primeng/inputtext';
import { SelectModule } from 'primeng/select';
import { TableModule } from 'primeng/table';
import { TagModule } from 'primeng/tag';
import { InventoryNavComponent } from '../shared/inventory-nav.component';
import { Item } from '../items/item.models';
import { ItemService } from '../items/item.service';
import {
  ConsignmentAgreement,
  ConsignmentAgreementLine,
  ConsignmentAgreementStatus,
} from './consignment.models';
import { ConsignmentService } from './consignment.service';

type TagSeverity = 'success' | 'info' | 'warn' | 'danger' | 'secondary';

const STATUS_SEVERITY: Record<ConsignmentAgreementStatus, TagSeverity> = {
  Draft: 'secondary',
  Active: 'success',
  Suspended: 'warn',
  Expired: 'secondary',
  Terminated: 'secondary',
};

/**
 * One agreement, the items it covers, and how much of the supplier's stock we are holding against
 * each.
 *
 * Held stock is the figure both sides of the arrangement care about, and editing the item list is
 * the agreement's main ongoing task — both need room to be read line by line, which is why they
 * live here rather than in a dialog stacked on the list.
 */
@Component({
  selector: 'his-inventory-consignment-detail-page',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [
    AppShellLayoutComponent,
    RouterLink,
    ReactiveFormsModule,
    InventoryNavComponent,
    DatePipe,
    DecimalPipe,
    ButtonModule,
    InputTextModule,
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

      <div class="consignment-detail">
        <p-button
          severity="secondary"
          [text]="true"
          icon="pi pi-arrow-left"
          [label]="'consignment.backToList' | translate"
          routerLink="/consignment"
        />

        @if (agreement(); as record) {
          <header class="consignment-detail__header">
            <div class="consignment-detail__title-row">
              <h1>{{ record.number }}</h1>
              <p-tag
                [severity]="statusSeverity(record.status)"
                [value]="'consignment.statusValue.' + record.status | translate"
              />
              <p-tag [value]="'consignment.modelValue.' + record.model | translate" />
            </div>

            <dl class="consignment-detail__meta">
              <dt>{{ 'common.supplier' | translate }}</dt>
              <dd>{{ record.supplierName | localizedName: record.supplierArabicName }}</dd>

              <dt>{{ 'common.warehouse' | translate }}</dt>
              <dd>{{ record.warehouseName | localizedName: record.warehouseArabicName }}</dd>

              <dt>{{ 'recalls.externalReference' | translate }}</dt>
              <dd>{{ record.externalReference ?? '—' }}</dd>

              <dt>{{ 'consignment.effectiveFrom' | translate }}</dt>
              <dd>{{ record.effectiveFrom | date: 'mediumDate' }}</dd>

              <dt>{{ 'consignment.effectiveTo' | translate }}</dt>
              <dd>{{ record.effectiveTo ? (record.effectiveTo | date: 'mediumDate') : '—' }}</dd>

              <dt>{{ 'consignment.settlementDays' | translate }}</dt>
              <dd>{{ record.settlementDays ?? '—' }}</dd>

              <dt>{{ 'replenishment.notes' | translate }}</dt>
              <dd>{{ record.notes ?? '—' }}</dd>
            </dl>
          </header>

          <div class="consignment-detail__section-title">{{ 'consignment.heldStockDialogTitle' | translate }}</div>
          <div class="consignment-detail__card">
            <p class="consignment-detail__hint">{{ 'consignment.heldStockHint' | translate }}</p>

            <p-table [value]="lines()" dataKey="id" styleClass="inventory-table">
              <ng-template #header>
                <tr>
                  <th>{{ 'common.item' | translate }}</th>
                  <th>{{ 'consignment.unitPrice' | translate }}</th>
                  <th>{{ 'consignment.onShelf' | translate }}</th>
                  <th>{{ 'consignment.reorderPoint' | translate }}</th>
                  <th>{{ 'consignment.target' | translate }}</th>
                  <th></th>
                </tr>
              </ng-template>
              <ng-template #body let-line>
                <tr>
                  <td>{{ line.itemCode }} — {{ line.itemName | localizedName: line.itemArabicName }}</td>
                  <td>{{ line.unitPrice | number: '1.2-2' }} {{ line.currencyCode }}</td>
                  <td>
                    <strong>{{ line.quantityOnShelf | number: '1.0-4' }}</strong>
                  </td>
                  <td>{{ line.reorderPoint ?? '—' }}</td>
                  <td>{{ line.targetQuantity ?? '—' }}</td>
                  <td>
                    @if (permissionService.hasPermission('inventory:consignment:write')) {
                      <p-button
                        severity="danger"
                        [text]="true"
                        [label]="'common.remove' | translate"
                        (onClick)="removeLine(line)"
                      />
                    }
                  </td>
                </tr>
              </ng-template>
              <ng-template #emptymessage>
                <tr>
                  <td colspan="6">
                    <div class="inventory-empty">
                      <span class="inventory-empty__icon"><i class="pi pi-handshake" aria-hidden="true"></i></span>
                      <p class="inventory-empty__title">{{ 'consignment.noLines' | translate }}</p>
                    </div>
                  </td>
                </tr>
              </ng-template>
            </p-table>

            @if (permissionService.hasPermission('inventory:consignment:write')) {
              <form [formGroup]="lineForm" (ngSubmit)="submitLine()" class="consignment-detail__line-form">
                <p-select
                  formControlName="itemId"
                  [options]="itemOptions()"
                  optionLabel="label"
                  optionValue="value"
                  [filter]="true"
                  filterBy="label"
                  [placeholder]="'common.item' | translate"
                />
                <input
                  pInputText
                  type="number"
                  min="0"
                  formControlName="unitPrice"
                  [placeholder]="'consignment.unitPrice' | translate"
                />
                <input pInputText formControlName="currencyCode" [placeholder]="'consignment.currency' | translate" />
                <input
                  pInputText
                  type="number"
                  min="0"
                  formControlName="reorderPoint"
                  [placeholder]="'consignment.reorderPoint' | translate"
                />
                <input
                  pInputText
                  type="number"
                  min="0"
                  formControlName="targetQuantity"
                  [placeholder]="'consignment.target' | translate"
                />
                <p-button type="submit" [disabled]="lineForm.invalid" [label]="'consignment.addItem' | translate" />
              </form>
            }
          </div>
        } @else if (!loading()) {
          <div class="inventory-empty">
            <span class="inventory-empty__icon"><i class="pi pi-handshake" aria-hidden="true"></i></span>
            <p class="inventory-empty__title">{{ 'consignment.notFound' | translate }}</p>
          </div>
        }
      </div>
    </gl-app-shell-layout>
  `,
  styleUrl: './consignment-detail.page.scss',
})
export class ConsignmentDetailPage {
  private readonly consignmentService = inject(ConsignmentService);
  private readonly itemService = inject(ItemService);
  private readonly toastService = inject(ToastService);
  private readonly translate = inject(TranslateService);
  private readonly formBuilder = inject(FormBuilder);
  private readonly route = inject(ActivatedRoute);
  protected readonly permissionService = inject(PermissionService);

  protected readonly agreement = signal<ConsignmentAgreement | null>(null);
  protected readonly lines = signal<ConsignmentAgreementLine[]>([]);
  protected readonly items = signal<Item[]>([]);
  protected readonly loading = signal(true);

  protected readonly lineForm = this.formBuilder.nonNullable.group({
    itemId: ['', [Validators.required]],
    unitPrice: [0 as number | null, [Validators.required, Validators.min(0)]],
    currencyCode: ['JOD', [Validators.required, Validators.maxLength(3)]],
    reorderPoint: [null as number | null],
    targetQuantity: [null as number | null],
  });

  protected readonly itemOptions = computed(() =>
    this.items().map((item) => ({ value: item.id, label: `${item.code} — ${item.name}` })),
  );

  private readonly id = this.route.snapshot.paramMap.get('id');

  constructor() {
    if (this.id) {
      this.load(this.id);
      this.itemService.list(null, null).subscribe((page) => this.items.set([...page.items]));
    } else {
      this.loading.set(false);
    }
  }

  protected statusSeverity(status: ConsignmentAgreementStatus): TagSeverity {
    return STATUS_SEVERITY[status];
  }

  protected submitLine(): void {
    if (!this.id || this.lineForm.invalid) {
      return;
    }

    const value = this.lineForm.getRawValue();

    this.consignmentService
      .addLine(
        this.id,
        {
          itemId: value.itemId,
          unitPrice: value.unitPrice ?? 0,
          currencyCode: value.currencyCode,
          reorderPoint: value.reorderPoint,
          targetQuantity: value.targetQuantity,
        },
        crypto.randomUUID(),
      )
      .subscribe({
        next: () => {
          this.toastService.success(this.translate.instant('consignment.lineAddedToast'));
          this.lineForm.reset({
            itemId: '',
            unitPrice: 0,
            currencyCode: 'JOD',
            reorderPoint: null,
            targetQuantity: null,
          });
          this.refreshLines();
        },
        error: (error: { error?: { detail?: string } }) => {
          this.toastService.error(error.error?.detail ?? this.translate.instant('consignment.lineError'));
        },
      });
  }

  protected removeLine(line: ConsignmentAgreementLine): void {
    if (!this.id) {
      return;
    }

    this.consignmentService.removeLine(this.id, line.id).subscribe({
      next: () => this.refreshLines(),
      error: (error: { error?: { detail?: string } }) => {
        this.toastService.error(error.error?.detail ?? this.translate.instant('consignment.lineError'));
      },
    });
  }

  private load(id: string): void {
    this.consignmentService.getAgreement(id).subscribe({
      next: (record) => {
        this.agreement.set(record);
        this.loading.set(false);
      },
      error: () => {
        this.toastService.error(this.translate.instant('consignment.loadError'));
        this.loading.set(false);
      },
    });

    this.refreshLines();
  }

  private refreshLines(): void {
    if (!this.id) {
      return;
    }

    this.consignmentService.getAgreementLines(this.id).subscribe({
      next: (lines) => this.lines.set([...lines]),
      error: () => this.toastService.error(this.translate.instant('consignment.loadError')),
    });
  }
}
