import { ChangeDetectionStrategy, Component, computed, inject, signal } from '@angular/core';
import { DatePipe, DecimalPipe } from '@angular/common';
import { FormBuilder, ReactiveFormsModule, Validators } from '@angular/forms';
import { ActivatedRoute, RouterLink } from '@angular/router';
import {LocalizedNamePipe, PermissionService, ToastService} from '@greenland/his-shared';
import { TranslateService, TranslatePipe } from '@ngx-translate/core';
import { ButtonModule } from 'primeng/button';
import { InputTextModule } from 'primeng/inputtext';
import { SelectModule } from 'primeng/select';
import { CURRENCY_OPTIONS, DEFAULT_CURRENCY } from '../shared/currencies';
import { TableModule } from 'primeng/table';
import { SkeletonModule } from 'primeng/skeleton';
import { TagModule } from 'primeng/tag';
import { InventoryPageComponent } from '../shared/inventory-page.component';
import { InventoryDetailPageComponent } from '../shared/inventory-detail-page.component';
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
    RouterLink,
    ReactiveFormsModule,
    InventoryPageComponent,
    InventoryDetailPageComponent,
    SkeletonModule,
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
    <his-inventory-page bare>
      @if (agreement(); as record) {
        <his-inventory-detail-page
          [title]="record.number"
          [subtitle]="record.supplierName | localizedName: record.supplierArabicName"
          backLink="/consignment"
          [backLabel]="'consignment.backToList' | translate"
        >
          <ng-container detail-status>
            <p-tag [severity]="statusSeverity(record.status)" [value]="'consignment.statusValue.' + record.status | translate" />
            <!-- Neutral: which consignment model an agreement uses is a property of the contract,
                 not a state that needs anyone's attention. -->
            <p-tag severity="secondary" [value]="'consignment.modelValue.' + record.model | translate" />
          </ng-container>

          <ng-container detail-facts>
            <div class="inventory-facts__item">
              <span class="inventory-facts__label">{{ 'common.warehouse' | translate }}</span>
              <span class="inventory-facts__value">{{ record.warehouseName | localizedName: record.warehouseArabicName }}</span>
            </div>
            <div class="inventory-facts__item">
              <span class="inventory-facts__label">{{ 'consignment.effectiveFrom' | translate }}</span>
              <span class="inventory-facts__value">{{ record.effectiveFrom | date: 'mediumDate' }}</span>
            </div>
            <div class="inventory-facts__item">
              <span class="inventory-facts__label">{{ 'consignment.effectiveTo' | translate }}</span>
              <span class="inventory-facts__value">
                {{ record.effectiveTo ? (record.effectiveTo | date: 'mediumDate') : '&mdash;' }}
              </span>
            </div>
            <div class="inventory-facts__item">
              <span class="inventory-facts__label">{{ 'consignment.settlementDays' | translate }}</span>
              <span class="inventory-facts__value">{{ record.settlementDays ?? '&mdash;' }}</span>
            </div>
            <div class="inventory-facts__item">
              <span class="inventory-facts__label">{{ 'recalls.externalReference' | translate }}</span>
              <span class="inventory-facts__value">{{ record.externalReference ?? '&mdash;' }}</span>
            </div>
            @if (record.notes) {
              <div class="inventory-facts__item">
                <span class="inventory-facts__label">{{ 'replenishment.notes' | translate }}</span>
                <span class="inventory-facts__value">{{ record.notes }}</span>
              </div>
            }
          </ng-container>

          <section class="inventory-section">
            <h2 class="inventory-section-title">{{ 'consignment.heldStockDialogTitle' | translate }}</h2>
            <p class="inventory-section-hint">{{ 'consignment.heldStockHint' | translate }}</p>

            <p-table [value]="lines()" dataKey="id" styleClass="inventory-table">
              <ng-template #header>
                <tr>
                  <th>{{ 'common.item' | translate }}</th>
                  <th class="inventory-numeric">{{ 'consignment.unitPrice' | translate }}</th>
                  <th class="inventory-numeric">{{ 'consignment.onShelf' | translate }}</th>
                  <th class="inventory-numeric">{{ 'consignment.reorderPoint' | translate }}</th>
                  <th class="inventory-numeric">{{ 'consignment.target' | translate }}</th>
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
                  <td class="inventory-numeric">{{ line.unitPrice | number: '1.2-2' }} {{ line.currencyCode }}</td>
                  <td class="inventory-numeric">{{ line.quantityOnShelf | number: '1.0-4' }}</td>
                  <td class="inventory-numeric">{{ line.reorderPoint ?? '&mdash;' }}</td>
                  <td class="inventory-numeric">{{ line.targetQuantity ?? '&mdash;' }}</td>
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
              <!-- Every control had a placeholder and no label, so the moment a value was typed the
                   person lost the only indication of what the field was -- and a screen reader never
                   had one at all. -->
              <form [formGroup]="lineForm" (ngSubmit)="submitLine()" class="consignment-detail__line-form">
                <label class="inventory-field" for="consignment-line-item">
                  {{ 'common.item' | translate }}
                  <p-select
                    inputId="consignment-line-item"
                    formControlName="itemId"
                    [options]="itemOptions()"
                    optionLabel="label"
                    optionValue="value"
                    [filter]="true"
                    filterBy="label"
                    [placeholder]="'common.item' | translate"
                  />
                </label>
                <label class="inventory-field" for="consignment-line-price">
                  {{ 'consignment.unitPrice' | translate }}
                  <input id="consignment-line-price" pInputText type="number" min="0" formControlName="unitPrice" />
                </label>
                <label class="inventory-field" for="consignment-line-currency">
                  {{ 'consignment.currency' | translate }}
                  <p-select inputId="consignment-line-currency" formControlName="currencyCode" [options]="currencyOptions" optionLabel="label" optionValue="value" appendTo="body" />
                </label>
                <label class="inventory-field" for="consignment-line-reorder">
                  {{ 'consignment.reorderPoint' | translate }}
                  <input id="consignment-line-reorder" pInputText type="number" min="0" formControlName="reorderPoint" />
                </label>
                <label class="inventory-field" for="consignment-line-target">
                  {{ 'consignment.target' | translate }}
                  <input id="consignment-line-target" pInputText type="number" min="0" formControlName="targetQuantity" />
                </label>
                <p-button type="submit" [disabled]="lineForm.invalid" [label]="'consignment.addItem' | translate" />
              </form>
            }
          </section>
        </his-inventory-detail-page>
      } @else if (loading()) {
        <div class="inventory-skeleton" aria-busy="true">
          <p-skeleton height="2rem" width="18rem" />
          <p-skeleton height="4rem" />
          <p-skeleton height="20rem" />
        </div>
      } @else {
        <div class="inventory-empty">
          <span class="inventory-empty__icon"><i class="pi pi-handshake" aria-hidden="true"></i></span>
          <p class="inventory-empty__title">{{ 'consignment.notFound' | translate }}</p>
          <a routerLink="/consignment">{{ 'consignment.backToList' | translate }}</a>
        </div>
      }
    </his-inventory-page>
  `,
  styleUrl: './consignment-detail.page.scss',
})
export class ConsignmentDetailPage {
  protected readonly currencyOptions = CURRENCY_OPTIONS;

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
    currencyCode: [DEFAULT_CURRENCY, [Validators.required, Validators.maxLength(3)]],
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
            currencyCode: DEFAULT_CURRENCY,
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
