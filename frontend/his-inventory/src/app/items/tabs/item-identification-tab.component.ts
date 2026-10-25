import {
  ChangeDetectionStrategy,
  Component,
  computed,
  effect,
  inject,
  input,
  output,
  signal,
  untracked,
  viewChild,
} from '@angular/core';
import { FormBuilder, ReactiveFormsModule, Validators } from '@angular/forms';
import { RouterLink } from '@angular/router';
import {
  ConfirmDialogService,
  DataTableCellDirective,
  DataTableComponent,
  PermissionService,
  ScanInputDirective,
  ToastService,
  type DataTableColumn,
} from '@greenland/his-shared';
import { TranslatePipe, TranslateService } from '@ngx-translate/core';
import { ButtonModule } from 'primeng/button';
import { InputNumberModule } from 'primeng/inputnumber';
import { InputTextModule } from 'primeng/inputtext';
import { SelectModule } from 'primeng/select';
import { TagModule } from 'primeng/tag';
import { BARCODE_TYPES, ItemBarcode } from '../../barcodes/barcode.models';
import { BarcodeService } from '../../barcodes/barcode.service';
import { RfidTag } from '../../rfid/rfid.models';
import { RfidService } from '../../rfid/rfid.service';
import { InventoryDrawerComponent } from '../../shared/inventory-drawer.component';
import { InventoryEditSectionComponent, withSectionChanges } from '../../shared/inventory-edit-section.component';
import { InventoryInlineEditComponent } from '../../shared/inventory-inline-edit.component';
import { ItemLabelDialogComponent } from '../../shared/item-label-dialog.component';
import { gtinValidator, normaliseGtin } from '../gtin.validator';
import { Item, UDI_ISSUING_AGENCIES, toUpdateItemRequest } from '../item.models';
import { ItemService } from '../item.service';
import { udiPairValidator } from '../udi.validator';

/**
 * How the item is identified in the physical world: its global identifiers, the barcodes printed on
 * it, and the RFID tags bound to it.
 *
 * These were three destinations -- `/items/:id` for the GTIN and UDI pair, `/barcodes` for the
 * codes, `/rfid` for the tags -- so answering "what will a scanner see when it reads this box?"
 * meant visiting all three and remembering the answers. Here they are one panel each.
 *
 * Two things worth knowing:
 *
 * - **Adding a barcode is a scan, not a transcription.** The drawer's field is a `glScanInput`, so
 *   a wedge reads the code straight in. That is the whole reason the existing scan stack is reused
 *   rather than reinvented: it strips the wedge's prefix and suffix, ignores the double-fire some
 *   wedges produce, keeps focus (a scanner cannot click), and -- through `ScanFocusService` -- routes
 *   a burst into this drawer rather than into whatever field was focused behind it.
 * - **The RFID panel reads but does not bind.** Binding a tag means choosing a lot or a serial,
 *   which is a flow of its own; `/rfid` still owns it. Showing the tags here is what stops the trip.
 *
 * Both lists load when this component is built, which the workspace shell does on the first visit
 * to the tab -- neither is part of the `/360` payload the page already holds.
 */
@Component({
  selector: 'his-inventory-item-identification-tab',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [
    ButtonModule,
    DataTableCellDirective,
    DataTableComponent,
    InputNumberModule,
    InputTextModule,
    ReactiveFormsModule,
    RouterLink,
    ScanInputDirective,
    SelectModule,
    TagModule,
    TranslatePipe,
    InventoryDrawerComponent,
    InventoryEditSectionComponent,
    InventoryInlineEditComponent,
    ItemLabelDialogComponent,
  ],
  template: `
    <div class="item-identification-tab">
      <his-inventory-edit-section
        [title]="'items.form.sectionIdentifiers' | translate"
        [form]="identifiers"
        permission="inventory:items:write"
        [saving]="savingIdentifiers()"
        [error]="identifiersError()"
        (save)="saveIdentifiers()"
        #identifiersSection
      >
        <div [formGroup]="identifiers" class="item-identification-tab__fields">
          <his-inventory-inline-edit
            [label]="'items.form.gtinLabel' | translate"
            [display]="itemRecord().gtin"
            controlId="ident-gtin"
          >
            <input
              editor
              pInputText
              id="ident-gtin"
              formControlName="gtin"
              class="item-identification-tab__control"
              [placeholder]="'items.form.gtinPlaceholder' | translate"
            />
          </his-inventory-inline-edit>

          <his-inventory-inline-edit
            [label]="'items.form.udiDeviceIdentifierLabel' | translate"
            [display]="itemRecord().udiDeviceIdentifier"
            controlId="ident-udi-di"
          >
            <input
              editor
              pInputText
              id="ident-udi-di"
              formControlName="udiDeviceIdentifier"
              class="item-identification-tab__control"
              [placeholder]="'items.form.udiDeviceIdentifierPlaceholder' | translate"
            />
          </his-inventory-inline-edit>

          <his-inventory-inline-edit
            [label]="'items.form.udiIssuingAgencyLabel' | translate"
            [display]="agencyLabel()"
            controlId="ident-udi-agency"
          >
            <p-select
              editor
              inputId="ident-udi-agency"
              formControlName="udiIssuingAgency"
              [options]="agencies"
              [showClear]="true"
              class="item-identification-tab__control"
              [placeholder]="'items.form.udiIssuingAgencyPlaceholder' | translate"
            >
              <ng-template #selectedItem let-option>{{ 'items.udiAgency.' + option | translate }}</ng-template>
              <ng-template #item let-option>{{ 'items.udiAgency.' + option | translate }}</ng-template>
            </p-select>
          </his-inventory-inline-edit>

          @if (identifiers.errors?.['udiIncomplete']) {
            <p class="item-identification-tab__hint">{{ 'items.form.udiIncomplete' | translate }}</p>
          }
        </div>
      </his-inventory-edit-section>

      @if (canReadBarcodes()) {
        <section class="item-identification-tab__panel" aria-labelledby="item-identification-barcodes">
          <header class="item-identification-tab__panel-head">
            <h2 class="inventory-section-title" id="item-identification-barcodes">
              {{ 'barcodes.registeredCodes' | translate }}
            </h2>
            <div class="item-identification-tab__panel-actions">
              <!-- Was a link to /barcodes?tab=labels, which the labels tab ignores the itemId of:
                   it landed on an item-agnostic list of template definitions and printed nothing. -->
              <p-button
                size="small"
                severity="secondary"
                icon="pi pi-print"
                [text]="true"
                [label]="'item360.actions.printLabel' | translate"
                (onClick)="labelOpen.set(true)"
              />
              @if (canWriteBarcodes()) {
                <p-button
                  size="small"
                  icon="pi pi-plus"
                  [label]="'barcodes.addCode' | translate"
                  (onClick)="openScanDrawer()"
                />
              }
            </div>
          </header>

          @if (barcodes().length > 0) {
            <gl-data-table [items]="barcodes()" [columns]="barcodeColumns()" [lazy]="false" [rowKey]="'id'">
              <ng-template glCell="code" let-barcode>
                <span class="inventory-code">{{ barcode.code }}</span>
              </ng-template>
              <ng-template glCell="actions" let-barcode>
                <span class="item-identification-tab__row-actions">
                  @if (barcode.isPrimary) {
                    <p-tag severity="info" [value]="'barcodes.primary' | translate" />
                  }
                  @if (canWriteBarcodes()) {
                    <p-button
                      size="small"
                      severity="danger"
                      [text]="true"
                      icon="pi pi-times"
                      [label]="'barcodes.deactivate' | translate"
                      (onClick)="deactivate(barcode)"
                    />
                  }
                </span>
              </ng-template>
            </gl-data-table>
          } @else {
            <p class="item-identification-tab__empty">{{ 'barcodes.emptyTitle' | translate }}</p>
          }
        </section>
      }

      @if (canReadRfid()) {
        <section class="item-identification-tab__panel" aria-labelledby="item-identification-rfid">
          <header class="item-identification-tab__panel-head">
            <h2 class="inventory-section-title" id="item-identification-rfid">{{ 'nav.rfid' | translate }}</h2>
            <p-button
              size="small"
              severity="secondary"
              [text]="true"
              icon="pi pi-external-link"
              [label]="'rfid.manageTags' | translate"
              routerLink="/rfid"
              [queryParams]="{ tab: 'tags', itemId: itemRecord().id }"
            />
          </header>

          @if (tags().length > 0) {
            <gl-data-table [items]="tags()" [columns]="tagColumns()" [lazy]="false" [rowKey]="'id'">
              <ng-template glCell="epc" let-tag>
                <span class="inventory-code">{{ tag.epc }}</span>
              </ng-template>
            </gl-data-table>
          } @else {
            <p class="item-identification-tab__empty">{{ 'rfid.noTags' | translate }}</p>
          }
        </section>
      }
    </div>

    <his-inventory-drawer
      [(visible)]="scanDrawerOpen"
      [header]="'barcodes.addCode' | translate"
      [busy]="addingBarcode()"
    >
      <div [formGroup]="newBarcode" class="item-identification-tab__drawer">
        <label class="inventory-field">
          {{ 'barcodes.scan' | translate }}
          <input
            #scanField="glScanInput"
            glScanInput
            pInputText
            formControlName="code"
            terminator="both"
            [placeholder]="'barcodes.scanPlaceholder' | translate"
            (scanned)="onScanned($event)"
          />
        </label>

        <label class="inventory-field" for="identification-barcode-type">
          {{ 'barcodes.type' | translate }}
          <p-select inputId="identification-barcode-type" formControlName="type" [placeholder]="'common.choosePlaceholder' | translate" [options]="barcodeTypes">
            <ng-template #selectedItem let-option>{{ 'barcodes.typeValue.' + option | translate }}</ng-template>
            <ng-template #item let-option>{{ 'barcodes.typeValue.' + option | translate }}</ng-template>
          </p-select>
        </label>

        <label class="inventory-field" for="identification-units-per-scan">
          {{ 'barcodes.unitsPerScan' | translate }}
          <p-inputnumber
            inputId="identification-units-per-scan"
            formControlName="unitsPerScan"
            [min]="1"
            [showButtons]="true"
          />
        </label>
      </div>

      <div footer>
        <p-button
          severity="secondary"
          [text]="true"
          [disabled]="addingBarcode()"
          [label]="'common.cancel' | translate"
          (onClick)="closeScanDrawer()"
        />
        <p-button
          icon="pi pi-check"
          [loading]="addingBarcode()"
          [disabled]="newBarcode.invalid || addingBarcode()"
          [label]="'common.save' | translate"
          (onClick)="addBarcode()"
        />
      </div>
    </his-inventory-drawer>

    <his-inventory-item-label-dialog [(visible)]="labelOpen" [item]="labelTarget()" />
  `,
  styleUrl: './item-identification-tab.component.scss',
})
export class ItemIdentificationTabComponent {
  private readonly formBuilder = inject(FormBuilder);
  private readonly itemService = inject(ItemService);
  private readonly barcodeService = inject(BarcodeService);
  private readonly rfidService = inject(RfidService);
  private readonly permissionService = inject(PermissionService);
  private readonly toastService = inject(ToastService);
  private readonly translate = inject(TranslateService);

  /** Named `itemRecord` because `#item` is PrimeNG's option-template name and would shadow it. */
  readonly itemRecord = input.required<Item>();

  /** Raised after the item's own identifiers change, so the page can re-read it. */
  readonly saved = output<void>();

  private readonly identifiersSection = viewChild.required<InventoryEditSectionComponent>('identifiersSection');

  /** The item whose lists are loaded, so a re-read of the same item does not refetch them. */
  private loadedFor: string | null = null;
  private readonly scanField = viewChild<ScanInputDirective>('scanField');
  private readonly confirmDialog = inject(ConfirmDialogService);

  protected readonly agencies = UDI_ISSUING_AGENCIES;
  // p-select wants a mutable array; BARCODE_TYPES is readonly so the module cannot be mutated.
  protected readonly barcodeTypes = [...BARCODE_TYPES];

  protected readonly barcodes = signal<ItemBarcode[]>([]);
  protected readonly labelOpen = signal(false);

  protected readonly barcodeColumns = computed<DataTableColumn<ItemBarcode>[]>(() => {
    this.translate.currentLang();
    return [
      { key: 'code', header: this.translate.instant('barcodes.code'), alwaysVisible: true },
      {
        key: 'type',
        header: this.translate.instant('barcodes.type'),
        cell: (row) => this.translate.instant('barcodes.typeValue.' + row.type),
      },
      { key: 'unitsPerScan', header: this.translate.instant('barcodes.unitsPerScan') },
      { key: 'actions', header: '', exportable: false },
    ];
  });

  protected readonly tagColumns = computed<DataTableColumn<RfidTag>[]>(() => {
    this.translate.currentLang();
    return [
      { key: 'epc', header: this.translate.instant('rfid.epc'), alwaysVisible: true },
      {
        key: 'boundTo',
        header: this.translate.instant('rfid.boundTo'),
        cell: (row) => row.serialNumber ?? row.lotNumber ?? this.translate.instant('rfid.boundToItem'),
      },
      {
        key: 'status',
        header: this.translate.instant('common.status'),
        cell: (row) => this.translate.instant('rfid.statusValue.' + row.status),
      },
    ];
  });

  /** Printing a label is an action on this item, so it happens here rather than on another page. */
  protected readonly labelTarget = computed(() => {
    const item = this.itemRecord();
    return { id: item.id, code: item.code, name: item.name, arabicName: item.arabicName ?? null };
  });

  protected readonly tags = signal<RfidTag[]>([]);

  protected readonly savingIdentifiers = signal(false);
  protected readonly identifiersError = signal<string | null>(null);
  protected readonly addingBarcode = signal(false);
  protected readonly scanDrawerOpen = signal(false);

  protected readonly identifiers = this.formBuilder.nonNullable.group(
    {
      gtin: ['', [gtinValidator()]],
      udiDeviceIdentifier: [''],
      udiIssuingAgency: this.formBuilder.control<string | null>(null),
    },
    { validators: udiPairValidator },
  );

  protected readonly newBarcode = this.formBuilder.nonNullable.group({
    code: ['', [Validators.required]],
    type: BARCODE_TYPES[0],
    unitsPerScan: [1, [Validators.required, Validators.min(1)]],
  });

  constructor() {
    effect(() => {
      const item = this.itemRecord();

      this.identifiers.reset(
        {
          gtin: item.gtin ?? '',
          udiDeviceIdentifier: item.udiDeviceIdentifier ?? '',
          udiIssuingAgency: item.udiIssuingAgency,
        },
        { emitEvent: false },
      );
    });

    // Keyed on the item's id rather than the item object: the page hands down a fresh object
    // after every save, and re-reading the barcodes because a name changed is work nobody asked
    // for. A required input is also not readable from the constructor (NG0950), so this is the
    // earliest correct place for it.
    effect(() => {
      const id = this.itemRecord().id;

      untracked(() => {
        if (this.loadedFor === id) return;
        this.loadedFor = id;

        if (this.canReadBarcodes()) this.loadBarcodes(id);
        if (this.canReadRfid()) this.loadTags(id);
      });
    });
  }

  protected canReadBarcodes(): boolean {
    return this.permissionService.hasPermission('inventory:barcodes:read');
  }

  protected canWriteBarcodes(): boolean {
    return this.permissionService.hasPermission('inventory:barcodes:write');
  }

  protected canReadRfid(): boolean {
    return this.permissionService.hasPermission('inventory:rfid:read');
  }

  protected agencyLabel(): string | null {
    const agency = this.itemRecord().udiIssuingAgency;
    return agency ? this.translate.instant(`items.udiAgency.${agency}`) : null;
  }

  protected openScanDrawer(): void {
    this.newBarcode.reset({ code: '', type: BARCODE_TYPES[0], unitsPerScan: 1 });
    this.scanDrawerOpen.set(true);
  }

  protected closeScanDrawer(): void {
    this.scanDrawerOpen.set(false);
  }

  /** A wedge read: fill the field it cleared and leave the caret there for the next one. */
  protected onScanned(code: string): void {
    this.newBarcode.controls.code.setValue(code);
    this.newBarcode.controls.code.markAsDirty();
    this.scanField()?.focus();
  }

  protected addBarcode(): void {
    if (this.newBarcode.invalid) return;

    const { code, type, unitsPerScan } = this.newBarcode.getRawValue();

    this.addingBarcode.set(true);

    this.barcodeService
      .add(
        { itemId: this.itemRecord().id, code, type, unitsPerScan, isPrimary: false, notes: null },
        crypto.randomUUID(),
      )
      .subscribe({
        next: () => {
          this.addingBarcode.set(false);
          this.scanDrawerOpen.set(false);
          this.loadBarcodes();
        },
        error: () => {
          this.addingBarcode.set(false);
          this.toastService.error(this.translate.instant('barcodes.saveError'));
        },
      });
  }

  protected async deactivate(barcode: ItemBarcode): Promise<void> {
    const confirmed = await this.confirmDialog.confirm({
      title: this.translate.instant('barcodes.deactivateConfirmTitle'),
      message: this.translate.instant('barcodes.deactivateConfirmMessage', { code: barcode.code }),
      variant: 'danger',
    });

    if (!confirmed) return;

    this.barcodeService.deactivate(barcode.id, crypto.randomUUID()).subscribe({
      next: () => {
        this.toastService.success(this.translate.instant('barcodes.deactivatedToast'));
        this.loadBarcodes();
      },
      error: () => this.toastService.error(this.translate.instant('barcodes.saveError')),
    });
  }

  protected saveIdentifiers(): void {
    const { gtin, udiDeviceIdentifier, udiIssuingAgency } = this.identifiers.getRawValue();

    this.savingIdentifiers.set(true);
    this.identifiersError.set(null);

    const changes = {
      gtin: normaliseGtin(gtin),
      udiDeviceIdentifier: udiDeviceIdentifier.trim() || null,
      udiIssuingAgency: (udiIssuingAgency as Item['udiIssuingAgency']) ?? null,
    };

    this.itemService.update(withSectionChanges(toUpdateItemRequest(this.itemRecord()), changes)).subscribe({
      next: () => {
        this.savingIdentifiers.set(false);
        this.identifiersSection().editCompleted();
        this.saved.emit();
      },
      error: () => {
        this.savingIdentifiers.set(false);
        this.identifiersError.set(this.translate.instant('items.form.saveError'));
      },
    });
  }

  private loadBarcodes(itemId = this.itemRecord().id): void {
    this.barcodeService.list(itemId).subscribe((barcodes) => this.barcodes.set(barcodes));
  }

  private loadTags(itemId = this.itemRecord().id): void {
    this.rfidService.listTags({ itemId }).subscribe((tags) => this.tags.set(tags));
  }
}
