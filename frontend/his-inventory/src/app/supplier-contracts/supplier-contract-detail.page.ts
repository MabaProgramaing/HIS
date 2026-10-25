import { ActivatedRoute } from '@angular/router';
import { Observable } from 'rxjs';
import { FormBuilder, ReactiveFormsModule, Validators } from '@angular/forms';
import { ChangeDetectionStrategy, Component, computed, inject, signal } from '@angular/core';
import { DatePipe, DecimalPipe } from '@angular/common';
import {
  AutocompleteComponent,
  ConfirmDialogService,
  DataTableCellDirective,
  DataTableComponent,
  LocalizedNamePipe,
  PermissionService,
  ToastService,
  type DataTableColumn,
} from '@greenland/his-shared';
import { TranslateService, TranslatePipe } from '@ngx-translate/core';
import { ButtonModule } from 'primeng/button';
import { InputTextModule } from 'primeng/inputtext';
import { DatePickerModule } from 'primeng/datepicker';
import { MessageModule } from 'primeng/message';
import { SkeletonModule } from 'primeng/skeleton';
import { TagModule } from 'primeng/tag';
import { InventoryPageComponent } from '../shared/inventory-page.component';
import { InventoryDetailPageComponent } from '../shared/inventory-detail-page.component';
import { RecordActionsComponent } from '../shared/record-actions.component';
import { RecordActions } from '../shared/record-actions';
import { InventoryFormDialogComponent } from '../shared/inventory-form-dialog.component';
import { InventoryRowActionsComponent } from '../shared/inventory-row-actions.component';
import { SupplierContractDetail, SupplierContractLine } from './supplier-contract.models';

/** One item as the contract-line picker shows it: the label a buyer recognises, the id the API wants. */
interface ContractLineItemOption {
  readonly id: string;
  readonly label: string;
}
import { ItemService } from '../items/item.service';
import { SupplierContractService } from './supplier-contract.service';

@Component({
  selector: 'his-inventory-supplier-contract-detail-page',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [
    AutocompleteComponent,
    InventoryPageComponent,
    InventoryDetailPageComponent,
    RecordActionsComponent,
    InventoryFormDialogComponent,
    InventoryRowActionsComponent,
    ReactiveFormsModule,
    InputTextModule,
    DatePickerModule,
    SkeletonModule,
    DatePipe,
    DecimalPipe,
    ButtonModule,
    DataTableCellDirective,
    DataTableComponent,
    MessageModule,
    TagModule,
    TranslatePipe,
    LocalizedNamePipe,
  ],
  // DecimalPipe is also used from the `lineColumns()` cell callbacks (not only the template).
  providers: [DecimalPipe],
  template: `
    <his-inventory-page bare>
      @if (detail(); as data) {
        <his-inventory-detail-page
          [title]="data.header.contractNumber"
          [subtitle]="data.header.supplierName | localizedName: data.header.supplierArabicName"
          backLink="/supplier-contracts"
          [backLabel]="'nav.supplierContracts' | translate"
        >
          <!-- isActiveToday is the fact that matters: a contract can be status Active and still be
               outside its effective dates, which is exactly the case the lapsed banner explains. -->
          <p-tag
            detail-status
            [severity]="data.header.isActiveToday ? 'success' : 'secondary'"
            [value]="'supplierContracts.status.' + data.header.status | translate"
          />

          <his-inventory-record-actions detail-actions [actions]="actions()" />

          <ng-container detail-facts>
            <div class="inventory-facts__item">
              <span class="inventory-facts__label">{{ 'supplierContracts.effectivePeriod' | translate }}</span>
              <span class="inventory-facts__value">
                {{ data.header.effectiveFrom | date: 'mediumDate' }}
                @if (data.header.effectiveTo) {
                  &mdash; {{ data.header.effectiveTo | date: 'mediumDate' }}
                } @else {
                  &mdash; {{ 'supplierContracts.openEnded' | translate }}
                }
              </span>
            </div>
            <div class="inventory-facts__item">
              <span class="inventory-facts__label">{{ 'supplierContracts.currency' | translate }}</span>
              <span class="inventory-facts__value">{{ data.header.currencyCode }}</span>
            </div>
            <div class="inventory-facts__item">
              <span class="inventory-facts__label">{{ 'supplierContracts.scope' | translate }}</span>
              <span class="inventory-facts__value">
                {{ data.header.facilityWarehouseName ?? ('supplierContracts.allFacilities' | translate) }}
              </span>
            </div>
            @if (data.header.paymentTerms) {
              <div class="inventory-facts__item">
                <span class="inventory-facts__label">{{ 'supplierContracts.paymentTerms' | translate }}</span>
                <span class="inventory-facts__value">{{ data.header.paymentTerms }}</span>
              </div>
            }
            @if (data.header.deliveryTerms) {
              <div class="inventory-facts__item">
                <span class="inventory-facts__label">{{ 'supplierContracts.deliveryTerms' | translate }}</span>
                <span class="inventory-facts__value">{{ data.header.deliveryTerms }}</span>
              </div>
            }
          </ng-container>

          <ng-container detail-banners>
            @if (data.header.status === 'Active' && !data.header.isActiveToday) {
              <p-message severity="warn" [closable]="false">
                {{ 'supplierContracts.lapsedExplainer' | translate }}
              </p-message>
            }

            @if (data.header.status === 'Terminated') {
              <p-message severity="warn" [closable]="false">
                {{ 'supplierContracts.terminatedExplainer' | translate }}
                @if (data.header.terminationReason) {
                  &mdash; {{ data.header.terminationReason }}
                }
              </p-message>
            }
          </ng-container>

          <section class="inventory-section">
            <p class="inventory-section-hint">{{ 'supplierContracts.pricingExplainer' | translate }}</p>

            <gl-data-table
              [items]="data.lines"
              [columns]="lineColumns()"
              [lazy]="false"
              [rowKey]="'id'"
              [rowClass]="rowClassFor"
            >
              <ng-template glCell="item" let-row>
                <div class="inventory-identity">
                  <span class="inventory-identity__primary">{{ row.itemCode }}</span>
                  <span class="inventory-identity__secondary">{{ row.itemName | localizedName: row.itemArabicName }}</span>
                </div>
              </ng-template>
              <ng-template glCell="effectivePeriod" let-row>
                {{ row.effectiveFrom | date: 'mediumDate' }}
                @if (row.effectiveTo) {
                  &mdash; {{ row.effectiveTo | date: 'mediumDate' }}
                }
                @if (!row.isInForce) {
                  <span class="inventory-identity__secondary">{{ 'supplierContracts.superseded' | translate }}</span>
                }
              </ng-template>
              <ng-template glCell="volumeBreaks" let-row>
                @if (row.volumeBreaks.length) {
                  <div class="contract-detail__breaks">
                    @for (vb of row.volumeBreaks; track vb.id) {
                      <!-- Neutral, not info-blue: a volume break is a price tier, not something
                           that needs anyone's attention today. -->
                      <p-tag
                        severity="secondary"
                        [value]="'&ge; ' + (vb.minimumQuantity | number) + ' &rarr; ' + (vb.price | number: '1.2-4')"
                      />
                    }
                  </div>
                } @else {
                  <span class="inventory-identity__secondary">&mdash;</span>
                }
              </ng-template>
              <ng-template glCell="actions" let-row>
                <!-- Row actions rather than header ones: both need the line they act on. -->
                <his-inventory-row-actions [items]="lineActions(row)" />
              </ng-template>
            </gl-data-table>
          </section>
        </his-inventory-detail-page>
      } @else {
        <div class="inventory-skeleton" aria-busy="true">
          <p-skeleton height="2rem" width="18rem" />
          <p-skeleton height="4rem" />
          <p-skeleton height="20rem" />
        </div>
      }

      <!-- 5 fields, so the standard width.

           The item picker used to be a free-text id field, with a comment arguing that a catalogue
           search "returns every item in the hospital" and is slower than pasting the id. That
           premise was wrong about the tooling: gl-autocomplete queries the server per keystroke and
           shows the matches, so it never fetches the catalogue. What the field actually asked for
           was a GUID, typed by hand, with no way to tell a wrong one from a right one -- and the
           structured-data rule exists for exactly this: reference data goes through a searchable
           lookup that displays the label and submits the identifier. -->
      <his-inventory-form-dialog
        [(visible)]="addingLine"
        [header]="'supplierContracts.addLine' | translate"
        [saving]="saving()"
        [submitDisabled]="lineForm.invalid"
        [submitLabel]="'supplierContracts.addLine' | translate"
        (submitted)="submitLine()"
      >
        <div [formGroup]="lineForm" class="inventory-control-grid">
          <gl-autocomplete
            formControlName="item"
            [label]="'common.item' | translate"
            [required]="true"
            [suggestions]="itemSuggestions()"
            optionLabel="label"
            [forceSelection]="true"
            [showClear]="true"
            [placeholder]="'supplierContracts.itemPlaceholder' | translate"
            (queryChange)="searchItems($event)"
          />
          <label class="inventory-field" for="line-price">
            {{ 'supplierContracts.contractPrice' | translate }} <span aria-hidden="true">*</span>
            <input id="line-price" pInputText type="number" min="0" step="0.0001" formControlName="contractPrice" />
          </label>
          <label class="inventory-field" for="line-from">
            {{ 'supplierContracts.effectiveFrom' | translate }} <span aria-hidden="true">*</span>
            <p-datepicker inputId="line-from" formControlName="effectiveFrom" [placeholder]="'common.datePlaceholder' | translate" dateFormat="yy-mm-dd" [showIcon]="true" />
          </label>
          <label class="inventory-field" for="line-to">
            {{ 'supplierContracts.effectiveTo' | translate }}
            <p-datepicker inputId="line-to" formControlName="effectiveTo" [placeholder]="'common.datePlaceholder' | translate" dateFormat="yy-mm-dd" [showIcon]="true" />
          </label>
          <label class="inventory-field" for="line-moq">
            {{ 'supplierContracts.minimumOrderQuantity' | translate }}
            <input id="line-moq" pInputText type="number" min="0" formControlName="minimumOrderQuantity" />
          </label>
        </div>
      </his-inventory-form-dialog>

      <his-inventory-form-dialog
        [visible]="breakTarget() !== null"
        (visibleChange)="!$event && breakTarget.set(null)"
        [header]="'supplierContracts.addVolumeBreak' | translate"
        [saving]="saving()"
        [submitDisabled]="breakForm.invalid"
        [submitLabel]="'supplierContracts.addVolumeBreak' | translate"
        (submitted)="submitVolumeBreak()"
      >
        <p class="inventory-section-hint">{{ breakTarget()?.itemCode }}</p>

        <div [formGroup]="breakForm" class="inventory-control-grid">
          <label class="inventory-field" for="break-qty">
            {{ 'supplierContracts.minimumQuantity' | translate }} <span aria-hidden="true">*</span>
            <input id="break-qty" pInputText type="number" min="1" formControlName="minimumQuantity" />
          </label>
          <label class="inventory-field" for="break-price">
            {{ 'supplierContracts.breakPrice' | translate }} <span aria-hidden="true">*</span>
            <input id="break-price" pInputText type="number" min="0" step="0.0001" formControlName="price" />
          </label>
        </div>
      </his-inventory-form-dialog>

      <!-- Repricing supersedes rather than edits: the old price stays listed and marked superseded,
           so an order raised under it can still be explained. -->
      <his-inventory-form-dialog
        [visible]="repriceTarget() !== null"
        (visibleChange)="!$event && repriceTarget.set(null)"
        [header]="'supplierContracts.reprice' | translate"
        [saving]="saving()"
        [submitDisabled]="repriceForm.invalid"
        [submitLabel]="'supplierContracts.reprice' | translate"
        (submitted)="submitReprice()"
      >
        <p class="inventory-section-hint">{{ repriceTarget()?.itemCode }}</p>

        <div [formGroup]="repriceForm" class="inventory-control-grid">
          <label class="inventory-field" for="reprice-price">
            {{ 'supplierContracts.newPrice' | translate }} <span aria-hidden="true">*</span>
            <input id="reprice-price" pInputText type="number" min="0" step="0.0001" formControlName="newPrice" />
          </label>
          <label class="inventory-field" for="reprice-from">
            {{ 'supplierContracts.effectiveFrom' | translate }} <span aria-hidden="true">*</span>
            <p-datepicker inputId="reprice-from" formControlName="effectiveFrom" [placeholder]="'common.datePlaceholder' | translate" dateFormat="yy-mm-dd" [showIcon]="true" />
          </label>
        </div>
      </his-inventory-form-dialog>

      <his-inventory-form-dialog
        [(visible)]="terminating"
        [header]="'supplierContracts.terminate' | translate"
        [saving]="saving()"
        [submitDisabled]="terminateForm.invalid"
        [submitLabel]="'supplierContracts.terminate' | translate"
        (submitted)="submitTerminate()"
      >
        <div [formGroup]="terminateForm" class="inventory-control-grid">
          <label class="inventory-field" for="terminate-reason">
            {{ 'supplierContracts.terminationReason' | translate }} <span aria-hidden="true">*</span>
            <input id="terminate-reason" pInputText formControlName="reason" [placeholder]="'common.reasonPlaceholder' | translate" />
          </label>
        </div>
      </his-inventory-form-dialog>
    </his-inventory-page>
  `,
  styleUrl: './supplier-contract-detail.page.scss',
})
export class SupplierContractDetailPage {
  private readonly contractService = inject(SupplierContractService);
  private readonly toastService = inject(ToastService);
  private readonly translate = inject(TranslateService);
  private readonly formBuilder = inject(FormBuilder);
  private readonly confirmDialogService = inject(ConfirmDialogService);
  private readonly route = inject(ActivatedRoute);
  private readonly itemService = inject(ItemService);
  private readonly decimalPipe = inject(DecimalPipe);

  protected readonly permissionService = inject(PermissionService);
  protected readonly detail = signal<SupplierContractDetail | null>(null);

  protected readonly lineColumns = computed<DataTableColumn<SupplierContractLine>[]>(() => {
    this.translate.currentLang();
    return [
      { key: 'item', header: this.translate.instant('common.item'), alwaysVisible: true },
      {
        key: 'contractPrice',
        header: this.translate.instant('supplierContracts.contractPrice'),
        cell: (row) => this.decimalPipe.transform(row.contractPrice, '1.2-4') ?? '',
      },
      { key: 'effectivePeriod', header: this.translate.instant('supplierContracts.effectivePeriod') },
      {
        key: 'minimumOrderQuantity',
        header: this.translate.instant('supplierContracts.minimumOrderQuantity'),
        cell: (row) => (row.minimumOrderQuantity ? this.decimalPipe.transform(row.minimumOrderQuantity) ?? '' : '—'),
      },
      { key: 'volumeBreaks', header: this.translate.instant('supplierContracts.volumeBreaks') },
      { key: 'actions', header: '', exportable: false },
    ];
  });

  /** A superseded price stays listed so an order raised under it can still be explained, but dimmed. */
  protected readonly rowClassFor = (row: SupplierContractLine): string => (row.isInForce ? '' : 'contract-detail__superseded');

  constructor() {
    const id = this.route.snapshot.paramMap.get('id');

    if (id) {
      this.load(id);
    }
  }

  /**
   * A contract has one transition worth a button: a Draft becomes Active. The page previously put
   * Back next to it as a filled secondary, so the way out of the screen carried the same weight as
   * the only thing you could do on it.
   */
  protected readonly actions = computed<RecordActions>(() => {
    const data = this.detail();

    if (!data) {
      return { primary: null, overflow: [] };
    }

    const canWrite = this.permissionService.hasPermission('inventory:contracts:write');
    const canApprove = this.permissionService.hasPermission('inventory:contracts:approve');
    const status = data.header.status;
    const open = status === 'Draft' || status === 'Active';

    const overflow = [];

    // Terminating ends the agreement, so it sits last in the overflow behind a confirmation rather
    // than beside the constructive actions.
    if (open && canApprove) {
      overflow.push({
        label: this.translate.instant('supplierContracts.terminate'),
        icon: 'pi pi-ban',
        styleClass: 'inventory-menu-item--danger',
        command: () => this.startTerminate(),
      });
    }

    return {
      // Activating is what a Draft is waiting for. On an Active contract the expected work is
      // adding priced items, so that becomes the primary instead.
      primary:
        status === 'Draft' && canApprove
          ? { labelKey: 'supplierContracts.activate', run: () => this.activate(data.header.id) }
          : status === 'Active' && canWrite
            ? { labelKey: 'supplierContracts.addLine', icon: 'pi pi-plus', run: () => this.startAddLine() }
            : null,
      secondary:
        status === 'Draft' && canWrite
          ? { labelKey: 'supplierContracts.addLine', icon: 'pi pi-plus', run: () => this.startAddLine() }
          : undefined,
      overflow,
    };
  });

  // ---- Adding a priced item ----------------------------------------------------------------------
  //
  // Without this a contract could only ever be a header. The empty state on the lines table was the
  // single state it could reach, and every downstream price-variance report was structurally empty
  // because there was no contract price for a purchase order to differ from.

  protected readonly addingLine = signal(false);

  protected readonly lineForm = this.formBuilder.nonNullable.group({
    item: this.formBuilder.control<ContractLineItemOption | null>(null, Validators.required),
    contractPrice: [null as number | null, [Validators.required, Validators.min(0)]],
    effectiveFrom: [null as Date | null, Validators.required],
    effectiveTo: [null as Date | null],
    minimumOrderQuantity: [null as number | null],
  });

  /**
   * Matching items for the picker, refreshed per keystroke from the server rather than held locally.
   * Twenty is the page size on purpose: this is a "find the one you mean" list, not a catalogue
   * browse, and a longer list is slower to scan rather than more useful.
   */
  protected readonly itemSuggestions = signal<ContractLineItemOption[]>([]);

  protected searchItems(query: string): void {
    this.itemService.list(query || null, null, 20).subscribe((page) =>
      this.itemSuggestions.set(
        page.items.map((item) => ({ id: item.id, label: `${item.code} — ${item.name}` })),
      ),
    );
  }

  protected startAddLine(): void {
    this.lineForm.reset({
      item: null,
      contractPrice: null,
      effectiveFrom: new Date(),
      effectiveTo: null,
      minimumOrderQuantity: null,
    });
    this.addingLine.set(true);
  }

  protected submitLine(): void {
    const data = this.detail();

    if (!data || this.lineForm.invalid) {
      return;
    }

    const value = this.lineForm.getRawValue();

    this.run(
      this.contractService.addLine(
        data.header.id,
        {
          itemId: value.item?.id ?? '',
          contractPrice: value.contractPrice ?? 0,
          effectiveFrom: this.toIsoDate(value.effectiveFrom) ?? '',
          effectiveTo: this.toIsoDate(value.effectiveTo),
          minimumOrderQuantity: value.minimumOrderQuantity,
        },
        crypto.randomUUID(),
      ),
      'supplierContracts.lineAdded',
      () => this.addingLine.set(false),
    );
  }

  // ---- Volume breaks and repricing ---------------------------------------------------------------

  protected readonly breakTarget = signal<{ lineId: string; itemCode: string } | null>(null);

  protected readonly breakForm = this.formBuilder.nonNullable.group({
    minimumQuantity: [null as number | null, [Validators.required, Validators.min(1)]],
    price: [null as number | null, [Validators.required, Validators.min(0)]],
  });

  protected readonly repriceTarget = signal<{ itemId: string; itemCode: string } | null>(null);

  protected readonly repriceForm = this.formBuilder.nonNullable.group({
    newPrice: [null as number | null, [Validators.required, Validators.min(0)]],
    effectiveFrom: [null as Date | null, Validators.required],
  });

  /**
   * Row actions rather than header ones: both need the line they act on, and repricing is a
   * supersession rather than an edit -- the old price stays listed so an order raised under it can
   * still be explained, which is why this is not an inline edit of the price cell.
   */
  protected lineActions(row: { id: string; itemId: string; itemCode: string; isInForce: boolean }) {
    const data = this.detail();

    if (!data || !this.permissionService.hasPermission('inventory:contracts:write')) {
      return [];
    }

    if (data.header.status === 'Terminated') {
      return [];
    }

    const items = [
      {
        label: this.translate.instant('supplierContracts.addVolumeBreak'),
        icon: 'pi pi-percentage',
        command: () => this.startVolumeBreak(row.id, row.itemCode),
      },
    ];

    // Only a price actually in force is worth superseding; repricing a line that is already
    // superseded would just stack another version behind the current one.
    if (row.isInForce) {
      items.push({
        label: this.translate.instant('supplierContracts.reprice'),
        icon: 'pi pi-tag',
        command: () => this.startReprice(row.itemId, row.itemCode),
      });
    }

    return items;
  }

  protected startVolumeBreak(lineId: string, itemCode: string): void {
    this.breakForm.reset({ minimumQuantity: null, price: null });
    this.breakTarget.set({ lineId, itemCode });
  }

  protected submitVolumeBreak(): void {
    const data = this.detail();
    const target = this.breakTarget();

    if (!data || !target || this.breakForm.invalid) {
      return;
    }

    const value = this.breakForm.getRawValue();

    this.run(
      this.contractService.addVolumeBreak(
        data.header.id,
        target.lineId,
        value.minimumQuantity ?? 0,
        value.price ?? 0,
        crypto.randomUUID(),
      ),
      'supplierContracts.volumeBreakAdded',
      () => this.breakTarget.set(null),
    );
  }

  protected startReprice(itemId: string, itemCode: string): void {
    this.repriceForm.reset({ newPrice: null, effectiveFrom: new Date() });
    this.repriceTarget.set({ itemId, itemCode });
  }

  protected submitReprice(): void {
    const data = this.detail();
    const target = this.repriceTarget();

    if (!data || !target || this.repriceForm.invalid) {
      return;
    }

    const value = this.repriceForm.getRawValue();

    this.run(
      this.contractService.reprice(
        data.header.id,
        {
          itemId: target.itemId,
          newPrice: value.newPrice ?? 0,
          effectiveFrom: this.toIsoDate(value.effectiveFrom) ?? '',
        },
        crypto.randomUUID(),
      ),
      'supplierContracts.repriced',
      () => this.repriceTarget.set(null),
    );
  }

  // ---- Termination --------------------------------------------------------------------------------

  protected readonly terminating = signal(false);

  protected readonly terminateForm = this.formBuilder.nonNullable.group({
    reason: ['', Validators.required],
  });

  protected startTerminate(): void {
    this.terminateForm.reset({ reason: '' });
    this.terminating.set(true);
  }

  protected async submitTerminate(): Promise<void> {
    const data = this.detail();

    if (!data || this.terminateForm.invalid) {
      return;
    }

    const confirmed = await this.confirmDialogService.confirm({
      title: this.translate.instant('supplierContracts.terminateConfirmTitle'),
      message: this.translate.instant('supplierContracts.terminateConfirmMessage'),
      confirmLabel: this.translate.instant('supplierContracts.terminate'),
      variant: 'danger',
    });

    if (!confirmed) {
      return;
    }

    this.run(
      this.contractService.terminate(data.header.id, this.terminateForm.getRawValue().reason, crypto.randomUUID()),
      'supplierContracts.terminated',
      () => this.terminating.set(false),
    );
  }

  // ---- Shared plumbing ----------------------------------------------------------------------------

  protected readonly saving = signal(false);

  /** One place for "call it, say what happened, reload" so five handlers do not each spell it out. */
  private run(call: Observable<unknown>, successKey: string, onSuccess: () => void): void {
    const data = this.detail();

    if (!data) {
      return;
    }

    this.saving.set(true);

    call.subscribe({
      next: () => {
        this.toastService.success(this.translate.instant(successKey));
        this.saving.set(false);
        onSuccess();
        this.load(data.header.id);
      },
      error: (error: { error?: { detail?: string } }) => {
        this.toastService.error(error.error?.detail ?? this.translate.instant('supplierContracts.actionError'));
        this.saving.set(false);
      },
    });
  }

  /** The API takes a date; the picker gives a Date in local time. */
  private toIsoDate(value: Date | null): string | null {
    if (!value) {
      return null;
    }

    const month = `${value.getMonth() + 1}`.padStart(2, '0');
    const day = `${value.getDate()}`.padStart(2, '0');

    return `${value.getFullYear()}-${month}-${day}`;
  }

  protected activate(id: string): void {
    this.contractService.activate(id, crypto.randomUUID()).subscribe({
      next: () => {
        this.toastService.success(this.translate.instant('supplierContracts.activated'));
        this.load(id);
      },
      error: () => this.toastService.error(this.translate.instant('supplierContracts.activateError')),
    });
  }

  private load(id: string): void {
    this.contractService.get(id).subscribe({
      next: (detail) => this.detail.set(detail),
      error: () => this.toastService.error(this.translate.instant('supplierContracts.loadError')),
    });
  }
}
