import { ChangeDetectionStrategy, Component, computed, inject, signal, viewChild, ElementRef } from '@angular/core';
import { DecimalPipe } from '@angular/common';
import { FormBuilder, FormsModule, ReactiveFormsModule, Validators } from '@angular/forms';
import { ActivatedRoute } from '@angular/router';
import {
  ConfirmDialogService, DataTableCellDirective, DataTableComponent, LocalizedNamePipe, PermissionService, ToastService,
  type DataTableColumn,
} from '@greenland/his-shared';
import { TranslateService, TranslatePipe } from '@ngx-translate/core';
import { ButtonModule } from 'primeng/button';
import { CheckboxModule } from 'primeng/checkbox';
import { IconFieldModule } from 'primeng/iconfield';
import { InputIconModule } from 'primeng/inputicon';
import { InputTextModule } from 'primeng/inputtext';
import { MessageModule } from 'primeng/message';
import { SelectModule } from 'primeng/select';
import { TabsModule } from 'primeng/tabs';
import { TagModule } from 'primeng/tag';
import { InventoryFormDialogComponent } from '../shared/inventory-form-dialog.component';
import { InventoryPageComponent } from '../shared/inventory-page.component';
import { Item } from '../items/item.models';
import { ItemService } from '../items/item.service';
import {
  BARCODE_TYPES,
  BarcodeType,
  ItemBarcode,
  LABEL_PURPOSES,
  LABEL_SYMBOLOGIES,
  LabelPurpose,
  LabelSymbology,
  LabelTemplate,
  ScanResolution,
} from './barcode.models';
import { BarcodeService } from './barcode.service';

@Component({
  selector: 'his-inventory-barcode-page',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [
    FormsModule,
    ReactiveFormsModule,
    InventoryPageComponent,
    InventoryFormDialogComponent,
    DecimalPipe,
    ButtonModule,
    CheckboxModule,
    DataTableCellDirective,
    DataTableComponent,
    IconFieldModule,
    InputIconModule,
    InputTextModule,
    MessageModule,
    SelectModule,
    TabsModule,
    TagModule,
    TranslatePipe,
    LocalizedNamePipe,
  ],
  // DecimalPipe and LocalizedNamePipe are also used from the columns' cell callbacks (not only the template).
  providers: [DecimalPipe, LocalizedNamePipe],
  template: `
    <his-inventory-page [title]="'nav.barcodes' | translate"
      [subtitle]="'barcodes.subtitle' | translate"
    >

        <p-tabs [value]="activeTab()" (valueChange)="onTabChange($event)">
          <p-tablist>
            <p-tab value="scan">{{ 'barcodes.scan' | translate }}</p-tab>
            <p-tab value="codes">{{ 'barcodes.registeredCodes' | translate }}</p-tab>
            <p-tab value="labels">{{ 'barcodes.labelTemplates' | translate }}</p-tab>
          </p-tablist>

          <p-tabpanels>
            <p-tabpanel value="scan">
              <div class="barcodes__scan-box">
                <p-iconfield class="barcodes__scan-input">
                  <p-inputicon styleClass="pi pi-qrcode" />
                  <input
                    #scanInput
                    pInputText
                    [placeholder]="'barcodes.scanPlaceholder' | translate"
                    [ngModel]="scanCode()"
                    (ngModelChange)="scanCode.set($event)"
                    (keyup.enter)="submitScan()"
                  />
                </p-iconfield>
                <p-button [label]="'barcodes.resolve' | translate" [loading]="scanning()" (onClick)="submitScan()" />
              </div>

              <p class="barcodes__hint">{{ 'barcodes.scanHint' | translate }}</p>

              @if (scanResult(); as result) {
                <div class="barcodes__result">
                  @if (!result.resolved) {
                    <p-message severity="warn" [closable]="false">
                      {{ 'barcodes.notRecognised' | translate: { code: result.rawCode } }}
                    </p-message>
                  }

                  @for (warning of result.warnings; track warning) {
                    <p-message severity="error" [closable]="false">{{ warning }}</p-message>
                  }

                  <div class="barcodes__result-card">
                    <dl class="barcodes__facts">
                      <div>
                        <dt>{{ 'common.item' | translate }}</dt>
                        <dd>
                          @if (result.resolved) {
                            {{ result.itemCode }} — {{ result.itemName | localizedName: result.itemArabicName }}
                          } @else {
                            —
                          }
                        </dd>
                      </div>
                      <div>
                        <dt>{{ 'barcodes.unitsPerScan' | translate }}</dt>
                        <dd>{{ result.unitsPerScan | number: '1.0-4' }}</dd>
                      </div>
                      <div>
                        <dt>{{ 'recalls.lotNumber' | translate }}</dt>
                        <dd>
                          {{ result.lotNumber ?? '—' }}
                          @if (result.lotIsRecallBlocked) {
                            <p-tag severity="danger" [value]="'barcodes.recalled' | translate" />
                          }
                        </dd>
                      </div>
                      <div>
                        <dt>{{ 'barcodes.expiry' | translate }}</dt>
                        <dd>
                          {{ result.expiryDate ?? '—' }}
                          @if (result.lotIsExpired) {
                            <p-tag severity="danger" [value]="'barcodes.expired' | translate" />
                          }
                        </dd>
                      </div>
                      <div>
                        <dt>{{ 'barcodes.gtin' | translate }}</dt>
                        <dd>{{ result.gtin ?? '—' }}</dd>
                      </div>
                      <div>
                        <dt>{{ 'barcodes.serial' | translate }}</dt>
                        <dd>{{ result.serialNumber ?? '—' }}</dd>
                      </div>
                    </dl>
                  </div>
                </div>
              }
            </p-tabpanel>

            <p-tabpanel value="codes">
              <div class="barcodes__filters">
                <p-select
                  [ngModel]="itemFilter()"
                  (ngModelChange)="onItemFilterChange($event)"
                  [options]="itemOptions()"
                  optionLabel="label"
                  optionValue="value"
                  [filter]="true"
                  filterBy="label"
                  [showClear]="true"
                  [placeholder]="'common.item' | translate"
                />

                @if (permissionService.hasPermission('inventory:barcodes:write')) {
                  <p-button [label]="'barcodes.addCode' | translate" (onClick)="openAddCode()" />
                }
              </div>

              <gl-data-table
                [items]="barcodes()"
                [columns]="barcodeColumns()"
                [loading]="loading()"
                [lazy]="false"
                [rowKey]="'id'"
              >
                <ng-template glCell="code" let-row>
                  <strong>{{ row.code }}</strong>
                  @if (row.isPrimary) {
                    <p-tag severity="info" [value]="'barcodes.primary' | translate" />
                  }
                </ng-template>
                <ng-template glCell="actions" let-row>
                  @if (permissionService.hasPermission('inventory:barcodes:write')) {
                    <p-button
                      severity="danger"
                      [text]="true"
                      [label]="'replenishment.deactivate' | translate"
                      (onClick)="deactivate(row)"
                    />
                  }
                </ng-template>
              </gl-data-table>
            </p-tabpanel>

            <p-tabpanel value="labels">
              @if (permissionService.hasPermission('inventory:labels:write')) {
                <div class="barcodes__filters">
                  <p-button [label]="'barcodes.addTemplate' | translate" (onClick)="openAddTemplate()" />
                </div>
              }

              <p class="barcodes__hint">{{ 'barcodes.templateHint' | translate }}</p>

              <gl-data-table
                [items]="templates()"
                [columns]="templateColumns()"
                [lazy]="false"
                [rowKey]="'id'"
              >
                <ng-template glCell="code" let-row>
                  <strong>{{ row.code }}</strong>
                  @if (row.isDefault) {
                    <p-tag severity="success" [value]="'barcodes.default' | translate" />
                  }
                </ng-template>
                <ng-template glCell="carries" let-row>
                  <div class="barcodes__carries">
                    @if (row.includeLotNumber) {
                      <p-tag [value]="'recalls.lotNumber' | translate" />
                    }
                    @if (row.includeExpiryDate) {
                      <p-tag [value]="'barcodes.expiry' | translate" />
                    }
                    @if (row.includeQuantity) {
                      <p-tag [value]="'common.quantity' | translate" />
                    }
                  </div>
                </ng-template>
                <ng-template glCell="actions" let-row>
                  @if (!row.isDefault && permissionService.hasPermission('inventory:labels:write')) {
                    <p-button
                      [text]="true"
                      [label]="'barcodes.makeDefault' | translate"
                      (onClick)="makeDefault(row)"
                    />
                  }
                </ng-template>
              </gl-data-table>
            </p-tabpanel>
          </p-tabpanels>
        </p-tabs>
      </his-inventory-page>

      <his-inventory-form-dialog
        [visible]="addCodeOpen()"
        (visibleChange)="onAddCodeVisibleChange($event)"
        [header]="'barcodes.addCode' | translate"
        [submitDisabled]="codeForm.invalid"
        (submitted)="submitCode()"
        (cancelled)="closeAddCode()"
      >
        <div [formGroup]="codeForm" class="barcodes__form">
          <label class="inventory-field" for="bc-item">
            {{ 'common.item' | translate }}
            <p-select
              inputId="bc-item"
              formControlName="itemId"
              [placeholder]="'common.itemPlaceholder' | translate"
              [options]="itemOptions()"
              optionLabel="label"
              optionValue="value"
              [filter]="true"
              filterBy="label"
            />
          </label>

          <label class="inventory-field" for="bc-code">
            {{ 'barcodes.code' | translate }}
            <input id="bc-code" pInputText formControlName="code" [placeholder]="'barcodes.codePlaceholder' | translate" />
          </label>

          <label class="inventory-field" for="bc-type">
            {{ 'barcodes.type' | translate }}
            <p-select
              inputId="bc-type"
              formControlName="type"
              [placeholder]="'common.choosePlaceholder' | translate"
              [options]="typeOptions()"
              optionLabel="label"
              optionValue="value"
            />
          </label>

          <label class="inventory-field" for="bc-units">
            {{ 'barcodes.unitsPerScan' | translate }}
            <input id="bc-units" pInputText type="number" min="0" formControlName="unitsPerScan" />
          </label>

          <p-message severity="info" [closable]="false">
            {{ 'barcodes.unitsHint' | translate }}
          </p-message>

          <label class="inventory-checkbox" for="bc-primary">
            <p-checkbox inputId="bc-primary" formControlName="isPrimary" [binary]="true" />
            {{ 'barcodes.isPrimary' | translate }}
          </label>
        </div>
      </his-inventory-form-dialog>

      <his-inventory-form-dialog
        [visible]="addTemplateOpen()"
        (visibleChange)="onAddTemplateVisibleChange($event)"
        [header]="'barcodes.addTemplate' | translate"
        [submitDisabled]="templateForm.invalid"
        (submitted)="submitTemplate()"
        (cancelled)="closeAddTemplate()"
      >
        <div [formGroup]="templateForm" class="barcodes__form">
          <label class="inventory-field" for="lt-code">
            {{ 'barcodes.code' | translate }}
            <input id="lt-code" pInputText formControlName="code" [placeholder]="'barcodes.templateCodePlaceholder' | translate" />
          </label>

          <label class="inventory-field" for="lt-name">
            {{ 'common.name' | translate }}
            <input id="lt-name" pInputText formControlName="name" [placeholder]="'barcodes.templateNamePlaceholder' | translate" />
          </label>

          <label class="inventory-field" for="lt-purpose">
            {{ 'barcodes.purpose' | translate }}
            <p-select
              inputId="lt-purpose"
              formControlName="purpose"
              [options]="purposeOptions()"
              optionLabel="label"
              optionValue="value"
            />
          </label>

          <label class="inventory-field" for="lt-symbology">
            {{ 'barcodes.symbology' | translate }}
            <p-select
              inputId="lt-symbology"
              formControlName="symbology"
              [options]="symbologyOptions()"
              optionLabel="label"
              optionValue="value"
            />
          </label>

          <div class="barcodes__size">
            <label class="inventory-field" for="lt-width">
              {{ 'barcodes.widthMm' | translate }}
              <input id="lt-width" pInputText type="number" min="1" formControlName="widthMm" />
            </label>

            <label class="inventory-field" for="lt-height">
              {{ 'barcodes.heightMm' | translate }}
              <input id="lt-height" pInputText type="number" min="1" formControlName="heightMm" />
            </label>
          </div>

          <label class="inventory-checkbox" for="lt-lot">
            <p-checkbox inputId="lt-lot" formControlName="includeLotNumber" [binary]="true" />
            {{ 'barcodes.includeLot' | translate }}
          </label>

          <label class="inventory-checkbox" for="lt-expiry">
            <p-checkbox inputId="lt-expiry" formControlName="includeExpiryDate" [binary]="true" />
            {{ 'barcodes.includeExpiry' | translate }}
          </label>

          <label class="inventory-checkbox" for="lt-quantity">
            <p-checkbox inputId="lt-quantity" formControlName="includeQuantity" [binary]="true" />
            {{ 'barcodes.includeQuantity' | translate }}
          </label>

          <p-message severity="info" [closable]="false">
            {{ 'barcodes.gs1Hint' | translate }}
          </p-message>
        </div>
      </his-inventory-form-dialog>
      `,
  styleUrl: './barcode.page.scss',
})
export class BarcodePage {
  private readonly barcodeService = inject(BarcodeService);
  private readonly itemService = inject(ItemService);
  private readonly toastService = inject(ToastService);
  private readonly confirmDialogService = inject(ConfirmDialogService);
  private readonly translate = inject(TranslateService);
  private readonly formBuilder = inject(FormBuilder);
  private readonly route = inject(ActivatedRoute);
  private readonly decimalPipe = inject(DecimalPipe);
  private readonly localizedName = inject(LocalizedNamePipe);
  protected readonly permissionService = inject(PermissionService);

  private readonly scanInput = viewChild<ElementRef<HTMLInputElement>>('scanInput');

  protected readonly barcodeColumns = computed<DataTableColumn<ItemBarcode>[]>(() => {
    this.translate.currentLang();
    return [
      { key: 'code', header: this.translate.instant('barcodes.code'), alwaysVisible: true },
      {
        key: 'item',
        header: this.translate.instant('common.item'),
        cell: (row) => `${row.itemCode} — ${this.localizedName.transform(row.itemName, row.itemArabicName)}`,
      },
      { key: 'type', header: this.translate.instant('barcodes.type'), cell: (row) => this.translate.instant('barcodes.typeValue.' + row.type) },
      {
        key: 'unitsPerScan',
        header: this.translate.instant('barcodes.unitsPerScan'),
        cell: (row) => this.decimalPipe.transform(row.unitsPerScan, '1.0-4') ?? '',
      },
      { key: 'actions', header: '', exportable: false },
    ];
  });

  protected readonly templateColumns = computed<DataTableColumn<LabelTemplate>[]>(() => {
    this.translate.currentLang();
    return [
      { key: 'code', header: this.translate.instant('barcodes.code'), alwaysVisible: true },
      { key: 'name', header: this.translate.instant('common.name'), cell: (row) => this.localizedName.transform(row.name, row.arabicName) },
      {
        key: 'purpose',
        header: this.translate.instant('barcodes.purpose'),
        cell: (row) => this.translate.instant('barcodes.purposeValue.' + row.purpose),
      },
      {
        key: 'symbology',
        header: this.translate.instant('barcodes.symbology'),
        cell: (row) => this.translate.instant('barcodes.symbologyValue.' + row.symbology),
      },
      { key: 'size', header: this.translate.instant('barcodes.size'), cell: (row) => `${row.widthMm}×${row.heightMm} mm` },
      { key: 'carries', header: this.translate.instant('barcodes.carries'), exportable: false },
      { key: 'actions', header: '', exportable: false },
    ];
  });

  protected readonly barcodes = signal<ItemBarcode[]>([]);
  protected readonly templates = signal<LabelTemplate[]>([]);
  protected readonly items = signal<Item[]>([]);
  protected readonly scanResult = signal<ScanResolution | null>(null);

  protected readonly activeTab = signal<string>('scan');
  protected readonly scanCode = signal('');
  protected readonly itemFilter = signal<string | null>(null);
  protected readonly loading = signal(false);
  protected readonly scanning = signal(false);
  protected readonly addCodeOpen = signal(false);
  protected readonly addTemplateOpen = signal(false);

  protected readonly codeForm = this.formBuilder.nonNullable.group({
    itemId: ['', [Validators.required]],
    code: ['', [Validators.required, Validators.maxLength(64)]],
    type: ['Ean13' as BarcodeType, [Validators.required]],
    unitsPerScan: [1 as number | null, [Validators.required, Validators.min(0.0001)]],
    isPrimary: [false],
  });

  protected readonly templateForm = this.formBuilder.nonNullable.group({
    code: ['', [Validators.required, Validators.maxLength(32)]],
    name: ['', [Validators.required, Validators.maxLength(128)]],
    purpose: ['StockLabel' as LabelPurpose, [Validators.required]],
    symbology: ['Code128' as LabelSymbology, [Validators.required]],
    widthMm: [50 as number | null, [Validators.required, Validators.min(1)]],
    heightMm: [30 as number | null, [Validators.required, Validators.min(1)]],
    includeLotNumber: [false],
    includeExpiryDate: [false],
    includeQuantity: [false],
  });

  protected readonly typeOptions = computed(() =>
    BARCODE_TYPES.map((value) => ({ value, label: this.translate.instant(`barcodes.typeValue.${value}`) })),
  );

  protected readonly purposeOptions = computed(() =>
    LABEL_PURPOSES.map((value) => ({ value, label: this.translate.instant(`barcodes.purposeValue.${value}`) })),
  );

  protected readonly symbologyOptions = computed(() =>
    LABEL_SYMBOLOGIES.map((value) => ({
      value,
      label: this.translate.instant(`barcodes.symbologyValue.${value}`),
    })),
  );

  protected readonly itemOptions = computed(() =>
    this.items().map((item) => ({ value: item.id, label: `${item.code} — ${item.name}` })),
  );

  constructor() {
    this.itemService.list(null, null).subscribe((page) => this.items.set([...page.items]));

    // Item 360's "Print label" (HIS-064): the tab and the item come in the URL.
    const params = this.route.snapshot.queryParamMap;
    const itemId = params.get('itemId');
    if (itemId) {
      this.itemFilter.set(itemId);
      this.codeForm.patchValue({ itemId });
    }
    const tab = params.get('tab');
    if (tab) {
      this.onTabChange(tab);
    }
  }

  protected onTabChange(value: string | number | undefined): void {
    const tab = String(value ?? 'scan');
    this.activeTab.set(tab);

    if (tab === 'codes') {
      this.loadBarcodes();
    } else if (tab === 'labels') {
      this.loadTemplates();
    }
  }

  protected submitScan(): void {
    const code = this.scanCode().trim();
    if (!code) {
      return;
    }

    this.scanning.set(true);

    this.barcodeService.resolve(code).subscribe({
      next: (result) => {
        this.scanResult.set(result);
        this.scanning.set(false);

        // Clear and refocus so the next scan goes straight in — a scanner types and presses enter.
        this.scanCode.set('');
        this.scanInput()?.nativeElement.focus();
      },
      error: (error: { error?: { detail?: string } }) => {
        this.toastService.error(error.error?.detail ?? this.translate.instant('barcodes.scanError'));
        this.scanning.set(false);
      },
    });
  }

  protected onItemFilterChange(value: string | null): void {
    this.itemFilter.set(value);
    this.loadBarcodes();
  }

  protected openAddCode(): void {
    this.codeForm.reset({
      itemId: this.itemFilter() ?? '',
      code: '',
      type: 'Ean13',
      unitsPerScan: 1,
      isPrimary: false,
    });
    this.addCodeOpen.set(true);
  }

  protected closeAddCode(): void {
    this.addCodeOpen.set(false);
  }

  protected onAddCodeVisibleChange(visible: boolean): void {
    if (!visible) {
      this.closeAddCode();
    }
  }

  protected submitCode(): void {
    if (this.codeForm.invalid) {
      return;
    }

    const value = this.codeForm.getRawValue();

    this.barcodeService
      .add(
        {
          itemId: value.itemId,
          code: value.code,
          type: value.type,
          unitsPerScan: value.unitsPerScan ?? 1,
          isPrimary: value.isPrimary,
          notes: null,
        },
        crypto.randomUUID(),
      )
      .subscribe({
        next: () => {
          this.toastService.success(this.translate.instant('barcodes.codeAddedToast'));
          this.closeAddCode();
          this.loadBarcodes();
        },
        error: (error: { error?: { detail?: string } }) => {
          this.toastService.error(error.error?.detail ?? this.translate.instant('barcodes.saveError'));
        },
      });
  }

  protected async deactivate(row: ItemBarcode): Promise<void> {
    // Retiring a code stops it scanning. Worth a confirmation: on a scanner the failure is silent —
    // the code simply stops resolving, with nothing on screen to say why.
    const confirmed = await this.confirmDialogService.confirm({
      title: this.translate.instant('barcodes.deactivateConfirmTitle'),
      message: this.translate.instant('barcodes.deactivateConfirmMessage', { code: row.code }),
      confirmLabel: this.translate.instant('replenishment.deactivate'),
    });

    if (!confirmed) {
      return;
    }

    this.barcodeService.deactivate(row.id, crypto.randomUUID()).subscribe({
      next: () => {
        this.toastService.success(this.translate.instant('barcodes.deactivatedToast'));
        this.loadBarcodes();
      },
      error: (error: { error?: { detail?: string } }) => {
        this.toastService.error(error.error?.detail ?? this.translate.instant('barcodes.saveError'));
      },
    });
  }

  protected openAddTemplate(): void {
    this.templateForm.reset({
      code: '',
      name: '',
      purpose: 'StockLabel',
      symbology: 'Code128',
      widthMm: 50,
      heightMm: 30,
      includeLotNumber: false,
      includeExpiryDate: false,
      includeQuantity: false,
    });
    this.addTemplateOpen.set(true);
  }

  protected closeAddTemplate(): void {
    this.addTemplateOpen.set(false);
  }

  protected onAddTemplateVisibleChange(visible: boolean): void {
    if (!visible) {
      this.closeAddTemplate();
    }
  }

  protected submitTemplate(): void {
    if (this.templateForm.invalid) {
      return;
    }

    const value = this.templateForm.getRawValue();

    this.barcodeService
      .createTemplate(
        {
          code: value.code,
          name: value.name,
          purpose: value.purpose,
          symbology: value.symbology,
          widthMm: value.widthMm ?? 50,
          heightMm: value.heightMm ?? 30,
          arabicName: null,
          includeItemName: true,
          includeLotNumber: value.includeLotNumber,
          includeExpiryDate: value.includeExpiryDate,
          includeQuantity: value.includeQuantity,
          footerText: null,
        },
        crypto.randomUUID(),
      )
      .subscribe({
        next: () => {
          this.toastService.success(this.translate.instant('barcodes.templateAddedToast'));
          this.closeAddTemplate();
          this.loadTemplates();
        },
        error: (error: { error?: { detail?: string } }) => {
          this.toastService.error(error.error?.detail ?? this.translate.instant('barcodes.saveError'));
        },
      });
  }

  protected makeDefault(row: LabelTemplate): void {
    this.barcodeService.setDefaultTemplate(row.id, crypto.randomUUID()).subscribe({
      next: () => {
        this.toastService.success(this.translate.instant('barcodes.defaultSetToast'));
        this.loadTemplates();
      },
      error: (error: { error?: { detail?: string } }) => {
        this.toastService.error(error.error?.detail ?? this.translate.instant('barcodes.saveError'));
      },
    });
  }

  private loadBarcodes(): void {
    this.loading.set(true);

    this.barcodeService.list(this.itemFilter()).subscribe({
      next: (rows) => {
        this.barcodes.set([...rows]);
        this.loading.set(false);
      },
      error: () => {
        this.toastService.error(this.translate.instant('barcodes.loadError'));
        this.loading.set(false);
      },
    });
  }

  private loadTemplates(): void {
    this.barcodeService.listTemplates(null).subscribe({
      next: (rows) => this.templates.set([...rows]),
      error: () => this.toastService.error(this.translate.instant('barcodes.loadError')),
    });
  }
}
