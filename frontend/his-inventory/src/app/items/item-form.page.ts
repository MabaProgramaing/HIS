import { DatePipe } from '@angular/common';
import { ChangeDetectionStrategy, Component, computed, inject, signal } from '@angular/core';
import { ActivatedRoute, Router, RouterLink } from '@angular/router';
import {
  AbstractControl,
  FormBuilder,
  ReactiveFormsModule,
  ValidationErrors,
  Validators,
} from '@angular/forms';
import {LanguageService, PermissionService, ToastService} from '@greenland/his-shared';
import { TranslateService, TranslatePipe } from '@ngx-translate/core';
import { forkJoin, Observable, of } from 'rxjs';
import { ButtonModule } from 'primeng/button';
import { CardModule } from 'primeng/card';
import { CheckboxModule } from 'primeng/checkbox';
import { InputTextModule } from 'primeng/inputtext';
import { MultiSelectModule } from 'primeng/multiselect';
import { SelectModule } from 'primeng/select';
import { TableModule } from 'primeng/table';
import { InventoryPageComponent } from '../shared/inventory-page.component';
import { InventoryFormPageComponent } from '../shared/inventory-form-page.component';
import {
  ItemCategory,
  ItemTag,
  ItemType,
  ITEM_TYPES,
  ItemUnitConversion,
  UnitConversionType,
  UNIT_CONVERSION_TYPES,
  UnitOfMeasure,
  UdiIssuingAgency,
  UDI_ISSUING_AGENCIES,
  UDI_REQUIRED_ITEM_TYPES,
} from './item.models';
import { gtinValidator, normaliseGtin } from './gtin.validator';
import { ItemService } from './item.service';

/**
 * A UDI device identifier and its issuing agency are entered together or not at all — the identifier
 * cannot be decoded without knowing whose scheme it follows, so half of one is a record that looks
 * populated and is not usable. Mirrors the same rule in `Item.SetGlobalIdentifiers`.
 */
function udiPairValidator(control: AbstractControl): ValidationErrors | null {
  const deviceIdentifier = (control.get('udiDeviceIdentifier')?.value as string | null)?.trim();
  const agency = control.get('udiIssuingAgency')?.value as UdiIssuingAgency | null;

  return !!deviceIdentifier === !!agency ? null : { udiIncomplete: true };
}

@Component({
  selector: 'his-inventory-item-form-page',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [
    ReactiveFormsModule,
    RouterLink,
    InventoryPageComponent,
    InventoryFormPageComponent,
    ButtonModule,
    CardModule,
    CheckboxModule,
    InputTextModule,
    MultiSelectModule,
    SelectModule,
    TableModule,
    DatePipe,
    TranslatePipe,
  ],
  template: `
    <his-inventory-page bare>
      <his-inventory-form-page
        [title]="headTitle()"
        [subtitle]="headSubtitle()"
        backLink="/items"
        [backLabel]="'items.form.backToItems' | translate"
        [saving]="saving()"
        [submitDisabled]="form.invalid || !permissionService.hasPermission('inventory:items:write')"
        (submitted)="save()"
        (cancelled)="cancel()"
      >
        <!-- Secondary actions sit between cancel and save so the primary keeps the trailing edge.
             Deactivate is destructive and outlined; movement analysis is a navigation. -->
        <ng-container secondary-actions>
          @if (isEditMode()) {
            <p-button
              severity="secondary"
              [text]="true"
              icon="pi pi-chart-line"
              [label]="'items.form.viewMovementAnalysis' | translate"
              [routerLink]="['/items', itemIdForLink(), 'movement-analysis']"
            />
          }
          @if (isEditMode() && permissionService.hasPermission('inventory:items:write')) {
            <p-button
              severity="danger"
              [outlined]="true"
              [loading]="togglingActive()"
              [label]="(isActive() ? 'items.form.deactivate' : 'items.form.activate') | translate"
              (onClick)="toggleActive()"
            />
          }
        </ng-container>

          <form [formGroup]="form" class="item-form__form">
            <h2 class="inventory-section-title">{{ 'items.form.sectionIdentification' | translate }}</h2>
            <p class="item-form__section-hint">{{ 'items.form.identificationHint' | translate }}</p>

            <div class="item-form__row">
              @if (!isEditMode()) {
                <label class="inventory-field">
                  {{ 'items.form.codeLabel' | translate }} <span class="item-form__required" aria-hidden="true">*</span>
                  <input pInputText formControlName="code" [placeholder]="'items.form.codePlaceholder' | translate" />
                </label>
              }
              <label class="inventory-field">
                {{ 'items.form.nameEnLabel' | translate }} <span class="item-form__required" aria-hidden="true">*</span>
                <input pInputText formControlName="name" [placeholder]="'items.form.namePlaceholder' | translate" />
              </label>
            </div>

            <div class="item-form__row">
              <label class="inventory-field">
                {{ 'items.form.nameArLabel' | translate }}
                <input pInputText formControlName="arabicName" class="gl-rtl-field" [placeholder]="'items.form.nameArPlaceholder' | translate" />
              </label>
              <label class="inventory-field">
                {{ 'items.form.descriptionLabel' | translate }}
                <input pInputText formControlName="description" [placeholder]="'items.form.descriptionPlaceholder' | translate" />
              </label>
            </div>

            <div class="item-form__row">
              <label class="inventory-field">
                {{ 'items.form.barcodeLabel' | translate }}
                <input pInputText formControlName="barcode" [placeholder]="'items.form.barcodePlaceholder' | translate" />
              </label>
            </div>

            <h2 class="inventory-section-title">{{ 'items.form.sectionIdentifiers' | translate }}</h2>
            <p class="item-form__section-hint">{{ 'items.form.identifiersHint' | translate }}</p>

            <div class="item-form__row">
              <label class="inventory-field">
                {{ 'items.form.gtinLabel' | translate }}
                <input
                  pInputText
                  formControlName="gtin"
                  inputmode="numeric"
                  [placeholder]="'items.form.gtinPlaceholder' | translate"
                />
                @if (form.controls.gtin.touched && form.controls.gtin.hasError('gtin')) {
                  <small class="item-form__error">{{ 'items.form.gtinInvalid' | translate }}</small>
                } @else if (normalisedGtin(); as normalised) {
                  <small class="item-form__hint">{{ 'items.form.gtinNormalised' | translate: { gtin: normalised } }}</small>
                }
              </label>
            </div>

            <div class="item-form__row">
              <label class="inventory-field">
                {{ 'items.form.udiDeviceIdentifierLabel' | translate }}
                @if (udiExpected()) {
                  <span class="item-form__required" aria-hidden="true">*</span>
                }
                <input
                  pInputText
                  formControlName="udiDeviceIdentifier"
                  [placeholder]="'items.form.udiDeviceIdentifierPlaceholder' | translate"
                />
              </label>

              <label class="inventory-field" for="item-form-udi-agency">
                {{ 'items.form.udiIssuingAgencyLabel' | translate }}
                @if (udiExpected()) {
                  <span class="item-form__required" aria-hidden="true">*</span>
                }
                <p-select
                  inputId="item-form-udi-agency"
                  formControlName="udiIssuingAgency"
                  [options]="udiIssuingAgencies"
                  [showClear]="true"
                  [placeholder]="'items.form.udiIssuingAgencyPlaceholder' | translate"
                >
                  <ng-template #selectedItem let-option>{{ 'items.udiAgency.' + option | translate }}</ng-template>
                  <ng-template #item let-option>{{ 'items.udiAgency.' + option | translate }}</ng-template>
                </p-select>
              </label>
            </div>

            @if (form.hasError('udiIncomplete')) {
              <p class="item-form__error">{{ 'items.form.udiIncomplete' | translate }}</p>
            } @else if (udiExpected() && !hasUdi()) {
              <p class="item-form__hint">{{ 'items.form.udiExpected' | translate }}</p>
            }

            <h2 class="inventory-section-title">{{ 'items.form.sectionClassification' | translate }}</h2>
            <p class="item-form__section-hint">{{ 'items.form.classificationHint' | translate }}</p>

            <div class="item-form__row">
              <label class="inventory-field" for="item-form-category">
                {{ 'items.form.categoryLabel' | translate }} <span class="item-form__required" aria-hidden="true">*</span>
                <p-select
                  inputId="item-form-category"
                  formControlName="categoryId"
                  [options]="categories()"
                  optionLabel="name"
                  optionValue="id"
                  [placeholder]="'items.form.categoryPlaceholder' | translate"
                >
                  <ng-template #selectedItem let-option>{{ localizedName(option) }}</ng-template>
                  <ng-template #item let-option>{{ localizedName(option) }}</ng-template>
                </p-select>
              </label>

              <label class="inventory-field" for="item-form-type">
                {{ 'items.form.typeLabel' | translate }} <span class="item-form__required" aria-hidden="true">*</span>
                <p-select
                  inputId="item-form-type"
                  formControlName="type"
                  [options]="itemTypes"
                  [placeholder]="'items.form.typeLabel' | translate"
                >
                  <ng-template #selectedItem let-v>{{ 'itemType.' + v | translate }}</ng-template>
                  <ng-template #item let-v>{{ 'itemType.' + v | translate }}</ng-template>
                </p-select>
              </label>

              <label class="inventory-field" for="item-form-uom">
                {{ 'items.form.uomLabel' | translate }} <span class="item-form__required" aria-hidden="true">*</span>
                <p-select
                  inputId="item-form-uom"
                  formControlName="baseUomId"
                  [options]="unitsOfMeasure()"
                  optionLabel="name"
                  optionValue="id"
                  [placeholder]="'items.form.uomPlaceholder' | translate"
                >
                  <ng-template #selectedItem let-option>{{ localizedName(option) }}</ng-template>
                  <ng-template #item let-option>{{ localizedName(option) }}</ng-template>
                </p-select>
              </label>
            </div>

            <h2 class="inventory-section-title">{{ 'items.form.sectionTags' | translate }}</h2>
            <p class="item-form__section-hint">
              {{ 'items.form.tagsHint' | translate }}
            </p>

            <div class="item-form__row">
              <label class="inventory-field" for="item-form-tags">
                {{ 'items.form.tagsLabel' | translate }}
                <p-multiselect
                  inputId="item-form-tags"
                  formControlName="tagIds"
                  [options]="tags()"
                  optionLabel="name"
                  optionValue="id"
                  display="chip"
                  [placeholder]="'items.form.tagsPlaceholder' | translate"
                  [filter]="true"
                >
                  <ng-template #item let-option>{{ localizedName(option) }}</ng-template>
                </p-multiselect>
              </label>
            </div>

            <h2 class="inventory-section-title">{{ 'items.form.sectionTracking' | translate }}</h2>
            <p class="item-form__section-hint">{{ 'items.form.trackingHint' | translate }}</p>

            <div class="item-form__checkbox-row">
              <label class="inventory-checkbox" for="item-form-lot-tracking">
                <p-checkbox inputId="item-form-lot-tracking" formControlName="lotTrackingRequired" [binary]="true" />
                {{ 'items.form.lotTrackingLabel' | translate }}
              </label>

              <label class="inventory-checkbox" for="item-form-expiry-tracking">
                <p-checkbox inputId="item-form-expiry-tracking" formControlName="expiryTrackingRequired" [binary]="true" />
                {{ 'items.form.expiryTrackingLabel' | translate }}
              </label>

              <label class="inventory-checkbox" for="item-form-serial-tracking">
                <p-checkbox inputId="item-form-serial-tracking" formControlName="serialTrackingRequired" [binary]="true" />
                {{ 'items.form.serialTrackingLabel' | translate }}
              </label>
            </div>

            <h2 class="inventory-section-title">{{ 'items.form.sectionReorderPoint' | translate }}</h2>
            <p class="item-form__section-hint">
              {{ 'items.form.reorderPointHint' | translate }}
            </p>

            <div class="item-form__row">
              <label class="inventory-field">
                {{ 'items.form.minQuantityLabel' | translate }}
                <input pInputText type="number" min="0" formControlName="minQuantity" [placeholder]="'items.form.minQuantityPlaceholder' | translate" />
              </label>
            </div>

            <h2 class="inventory-section-title">{{ 'items.form.sectionCartonPackaging' | translate }}</h2>
            <p class="item-form__section-hint">
              {{ 'items.form.cartonPackagingHint' | translate }}
            </p>

            <div class="item-form__row">
              <label class="inventory-field">
                {{ 'items.form.unitsPerCartonLabel' | translate }}
                <input
                  pInputText
                  type="number"
                  min="0"
                  step="0.01"
                  formControlName="unitsPerCarton"
                  [placeholder]="'items.form.unitsPerCartonPlaceholder' | translate"
                />
              </label>
            </div>

            @if (isEditMode()) {
              <h2 class="inventory-section-title">{{ 'items.form.sectionUnitConversions' | translate }}</h2>
              <p class="item-form__section-hint">{{ 'items.form.unitConversionsHint' | translate }}</p>

              <p-table [value]="conversions()" dataKey="id" styleClass="inventory-table" class="item-form__conversions">
                <ng-template #header>
                  <tr>
                    <th>{{ 'itemUnitConversions.from' | translate }}</th>
                    <th>{{ 'itemUnitConversions.to' | translate }}</th>
                    <th>{{ 'itemUnitConversions.factor' | translate }}</th>
                    <th>{{ 'itemUnitConversions.type' | translate }}</th>
                    <th>{{ 'itemUnitConversions.effectiveDate' | translate }}</th>
                    <th></th>
                  </tr>
                </ng-template>
                <ng-template #body let-c>
                  <tr>
                    <td>{{ c.fromUomCode }}</td>
                    <td>{{ c.toUomCode }}</td>
                    <td>{{ c.factor }}</td>
                    <td>{{ 'unitConversionType.' + c.conversionType | translate }}</td>
                    <td>{{ c.effectiveDate | date: 'yyyy-MM-dd' }}</td>
                    <td class="item-form__conversion-actions">
                      @if (permissionService.hasPermission('inventory:unit-conversions:write')) {
                        <p-button severity="danger" [text]="true" icon="pi pi-trash" (onClick)="removeConversion(c.id)" />
                      }
                    </td>
                  </tr>
                </ng-template>
                <ng-template #emptymessage>
                  <tr>
                    <td colspan="6" class="item-form__conversions-empty">{{ 'itemUnitConversions.empty' | translate }}</td>
                  </tr>
                </ng-template>
              </p-table>

              @if (permissionService.hasPermission('inventory:unit-conversions:write')) {
                <div [formGroup]="conversionForm" class="item-form__conversion-add">
                  <p-select
                    formControlName="fromUomId"
                    [options]="unitsOfMeasure()"
                    optionLabel="code"
                    optionValue="id"
                    [placeholder]="'itemUnitConversions.from' | translate"
                  />
                  <p-select
                    formControlName="toUomId"
                    [options]="unitsOfMeasure()"
                    optionLabel="code"
                    optionValue="id"
                    [placeholder]="'itemUnitConversions.to' | translate"
                  />
                  <input pInputText type="number" step="0.000001" formControlName="factor" [placeholder]="'itemUnitConversions.factor' | translate" />
                  <p-select formControlName="conversionType" [options]="conversionTypes">
                    <ng-template #selectedItem let-v>{{ 'unitConversionType.' + v | translate }}</ng-template>
                    <ng-template #item let-v>{{ 'unitConversionType.' + v | translate }}</ng-template>
                  </p-select>
                  <p-button type="button" [disabled]="conversionForm.invalid" icon="pi pi-plus" [label]="'itemUnitConversions.add' | translate" (onClick)="addConversion()" />
                </div>
              }
            }

          </form>
      </his-inventory-form-page>
    </his-inventory-page>
  `,
  styleUrl: './item-form.page.scss',
})
export class ItemFormPage {
  private readonly itemService = inject(ItemService);
  private readonly toastService = inject(ToastService);
  private readonly router = inject(Router);
  private readonly route = inject(ActivatedRoute);
  private readonly formBuilder = inject(FormBuilder);
  private readonly translate = inject(TranslateService);
  private readonly languageService = inject(LanguageService);

  /** Picks the Arabic name in Arabic mode, falling back to the English name. */
  protected localizedName(entity: { name: string; arabicName?: string | null }): string {
    return this.languageService.language() === 'ar' && entity.arabicName ? entity.arabicName : entity.name;
  }
  protected readonly permissionService = inject(PermissionService);

  protected readonly categories = signal<ItemCategory[]>([]);
  protected readonly unitsOfMeasure = signal<UnitOfMeasure[]>([]);
  protected readonly tags = signal<ItemTag[]>([]);
  protected readonly saving = signal(false);
  protected readonly isEditMode = signal(false);

  // The frame takes plain strings, so the new-versus-edit choice is made once here rather than
  // twice in the template -- deciding a title in two places is how the two halves drift apart.
  protected readonly headTitle = computed(() =>
    this.translate.instant(this.isEditMode() ? 'items.form.titleEdit' : 'items.form.titleNew'),
  );

  protected readonly headSubtitle = computed(() =>
    this.translate.instant(this.isEditMode() ? 'items.form.subtitleEdit' : 'items.form.subtitleNew'),
  );
  protected readonly isActive = signal(true);
  protected readonly togglingActive = signal(false);
  protected readonly conversions = signal<ItemUnitConversion[]>([]);
  protected readonly itemTypes = ITEM_TYPES;
  protected readonly udiIssuingAgencies = UDI_ISSUING_AGENCIES;
  protected readonly conversionTypes = UNIT_CONVERSION_TYPES;

  private itemId: string | null = null;
  private originalTagIds: string[] = [];

  protected readonly conversionForm = this.formBuilder.nonNullable.group({
    fromUomId: [null as string | null, Validators.required],
    toUomId: [null as string | null, Validators.required],
    factor: [null as number | null, [Validators.required, Validators.min(0.000001)]],
    conversionType: ['Purchase' as UnitConversionType, Validators.required],
  });

  protected readonly form = this.formBuilder.nonNullable.group({
    code: ['', Validators.required],
    name: ['', Validators.required],
    arabicName: [''],
    description: [''],
    barcode: [''],
    gtin: ['', gtinValidator()],
    udiDeviceIdentifier: [''],
    udiIssuingAgency: [null as UdiIssuingAgency | null],
    categoryId: [null as string | null, Validators.required],
    baseUomId: [null as string | null, Validators.required],
    type: ['Consumable' as ItemType, Validators.required],
    lotTrackingRequired: [false],
    serialTrackingRequired: [false],
    expiryTrackingRequired: [false],
    minQuantity: [null as number | null, [Validators.min(0)]],
    unitsPerCarton: [null as number | null, [Validators.min(0.01)]],
    tagIds: [[] as string[]],
  }, { validators: udiPairValidator });

  constructor() {
    this.itemService.listCategories().subscribe((categories) => this.categories.set(categories));
    this.itemService.listUnitsOfMeasure().subscribe((uoms) => this.unitsOfMeasure.set(uoms));
    this.itemService.listTags().subscribe((tags) => this.tags.set(tags));

    const id = this.route.snapshot.paramMap.get('id');

    if (id) {
      this.itemId = id;
      this.isEditMode.set(true);
      this.form.controls.code.disable();

      this.itemService.getById(id).subscribe((item) => {
        const tagIds = item.tags.map((tag) => tag.id);
        this.originalTagIds = tagIds;

        this.form.patchValue({
          code: item.code,
          name: item.name,
          arabicName: item.arabicName ?? '',
          description: item.description ?? '',
          barcode: item.barcode ?? '',
          gtin: item.gtin ?? '',
          udiDeviceIdentifier: item.udiDeviceIdentifier ?? '',
          udiIssuingAgency: item.udiIssuingAgency,
          categoryId: item.categoryId,
          baseUomId: item.baseUomId,
          type: item.type,
          lotTrackingRequired: item.lotTrackingRequired,
          serialTrackingRequired: item.serialTrackingRequired,
          expiryTrackingRequired: item.expiryTrackingRequired,
          minQuantity: item.minQuantity,
          unitsPerCarton: item.unitsPerCarton,
          tagIds,
        });
        this.isActive.set(item.isActive);
      });

      this.loadConversions();
    }
  }

  private loadConversions(): void {
    if (!this.itemId) {
      return;
    }
    this.itemService.listUnitConversions(this.itemId).subscribe((list) => this.conversions.set(list));
  }

  protected addConversion(): void {
    if (this.conversionForm.invalid || !this.itemId) {
      return;
    }
    const v = this.conversionForm.getRawValue();
    if (!v.fromUomId || !v.toUomId || v.factor === null) {
      return;
    }
    this.itemService
      .createUnitConversion(
        this.itemId,
        {
          fromUomId: v.fromUomId,
          toUomId: v.toUomId,
          factor: Number(v.factor),
          conversionType: v.conversionType,
          effectiveDate: new Date().toISOString().slice(0, 10),
        },
        crypto.randomUUID(),
      )
      .subscribe({
        next: () => {
          this.toastService.success(this.translate.instant('itemUnitConversions.addedToast'));
          this.conversionForm.reset({ conversionType: 'Purchase' });
          this.loadConversions();
        },
        error: () => this.toastService.error(this.translate.instant('itemUnitConversions.saveError')),
      });
  }

  protected removeConversion(conversionId: string): void {
    if (!this.itemId) {
      return;
    }
    this.itemService.deleteUnitConversion(this.itemId, conversionId).subscribe({
      next: () => {
        this.toastService.success(this.translate.instant('itemUnitConversions.removedToast'));
        this.loadConversions();
      },
      error: () => this.toastService.error(this.translate.instant('itemUnitConversions.saveError')),
    });
  }

  /**
   * The 14-digit form the backend will actually store, shown back while typing so a GTIN entered as
   * an EAN-13 is visibly the same key as the one in the supplier catalogue rather than looking like
   * a different number that happened to be accepted.
   */
  protected normalisedGtin(): string | null {
    return normaliseGtin(this.form.controls.gtin.value);
  }

  /** Regulated devices carry a UDI by law, so the asterisk appears for those item types only. */
  protected udiExpected(): boolean {
    return UDI_REQUIRED_ITEM_TYPES.includes(this.form.controls.type.value);
  }

  protected hasUdi(): boolean {
    return !!this.form.controls.udiDeviceIdentifier.value.trim();
  }

  protected itemIdForLink(): string {
    return this.itemId ?? '';
  }

  protected cancel(): void {
    this.router.navigate(['/items']);
  }

  protected toggleActive(): void {
    if (!this.itemId) {
      return;
    }

    const nextActive = !this.isActive();
    this.togglingActive.set(true);

    this.itemService.setActive(this.itemId, nextActive).subscribe({
      next: () => {
        this.isActive.set(nextActive);
        this.toastService.success(this.translate.instant(nextActive ? 'items.form.activatedToast' : 'items.form.deactivatedToast'));
        this.togglingActive.set(false);
      },
      error: () => {
        this.toastService.error(this.translate.instant('items.form.statusUpdateError'));
        this.togglingActive.set(false);
      },
    });
  }

  protected save(): void {
    if (this.form.invalid) {
      return;
    }

    const value = this.form.getRawValue();

    // Validators.required on categoryId/baseUomId guarantee non-null here; form.invalid returned above otherwise.
    if (value.categoryId === null || value.baseUomId === null) {
      return;
    }

    this.saving.set(true);

    const request$: Observable<{ id: string } | void> = this.isEditMode()
      ? this.itemService.update({
          id: this.itemId as string,
          name: value.name,
          categoryId: value.categoryId,
          baseUomId: value.baseUomId,
          arabicName: value.arabicName || null,
          description: value.description || null,
          barcode: value.barcode || null,
          gtin: value.gtin || null,
          udiDeviceIdentifier: value.udiDeviceIdentifier || null,
          udiIssuingAgency: value.udiIssuingAgency,
          type: value.type,
          lotTrackingRequired: value.lotTrackingRequired,
          serialTrackingRequired: value.serialTrackingRequired,
          manufacturerId: null,
          expiryTrackingRequired: value.expiryTrackingRequired,
          minQuantity: value.minQuantity,
          unitsPerCarton: value.unitsPerCarton,
        })
      : this.itemService.create(
          {
            code: value.code,
            name: value.name,
            categoryId: value.categoryId,
            baseUomId: value.baseUomId,
            arabicName: value.arabicName || null,
            description: value.description || null,
            barcode: value.barcode || null,
            gtin: value.gtin || null,
            udiDeviceIdentifier: value.udiDeviceIdentifier || null,
            udiIssuingAgency: value.udiIssuingAgency,
            type: value.type,
            lotTrackingRequired: value.lotTrackingRequired,
            serialTrackingRequired: value.serialTrackingRequired,
            manufacturerId: null,
            expiryTrackingRequired: value.expiryTrackingRequired,
            minQuantity: value.minQuantity,
            unitsPerCarton: value.unitsPerCarton,
          },
          crypto.randomUUID(),
        );

    request$.subscribe({
      next: (result) => {
        const itemId = this.itemId ?? (result as { id: string } | null)?.id ?? null;

        if (!itemId) {
          this.toastService.success(this.translate.instant(this.isEditMode() ? 'items.form.updatedToast' : 'items.form.createdToast'));
          this.router.navigate(['/items']);
          return;
        }

        this.applyTagChanges(itemId, value.tagIds).subscribe({
          next: () => {
            this.toastService.success(this.translate.instant(this.isEditMode() ? 'items.form.updatedToast' : 'items.form.createdToast'));
            this.router.navigate(['/items']);
          },
          error: () => {
            // The item itself saved successfully; only the tag diff failed partway through.
            this.toastService.error(this.translate.instant('items.form.tagsSaveError'));
            this.router.navigate(['/items']);
          },
        });
      },
      error: () => {
        this.toastService.error(this.translate.instant('items.form.saveError'));
        this.saving.set(false);
      },
    });
  }

  /**
   * Diffs the selected tag ids against the item's previously-known tags (empty for a new item) and
   * calls add/remove only for what changed, mirroring the add/update/remove diffing pattern used
   * for PO line editing elsewhere in this module.
   */
  private applyTagChanges(itemId: string, selectedTagIds: string[]): Observable<unknown> {
    const toAdd = selectedTagIds.filter((id) => !this.originalTagIds.includes(id));
    const toRemove = this.originalTagIds.filter((id) => !selectedTagIds.includes(id));

    if (toAdd.length === 0 && toRemove.length === 0) {
      return of(null);
    }

    const requests = [
      ...toAdd.map((tagId) => this.itemService.addItemTag(itemId, tagId, crypto.randomUUID())),
      ...toRemove.map((tagId) => this.itemService.removeItemTag(itemId, tagId)),
    ];

    return forkJoin(requests);
  }
}
