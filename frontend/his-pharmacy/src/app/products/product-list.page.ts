import { ChangeDetectionStrategy, Component, computed, inject, signal } from '@angular/core';
import { FormBuilder, FormsModule, ReactiveFormsModule, Validators } from '@angular/forms';
import { Observable, Subject, debounceTime, of, switchMap } from 'rxjs';
import {
  AppShellLayoutComponent,
  AutocompleteComponent,
  ConfirmDialogService,
  LocalizedNamePipe,
  PermissionService,
  ToastService,
} from '@greenland/his-shared';
import { TranslatePipe, TranslateService } from '@ngx-translate/core';
import { AutoCompleteCompleteEvent, AutoCompleteModule } from 'primeng/autocomplete';
import { ButtonModule } from 'primeng/button';
import { CheckboxModule } from 'primeng/checkbox';
import { DialogModule } from 'primeng/dialog';
import { IconFieldModule } from 'primeng/iconfield';
import { InputIconModule } from 'primeng/inputicon';
import { InputNumberModule } from 'primeng/inputnumber';
import { InputTextModule } from 'primeng/inputtext';
import { MessageModule } from 'primeng/message';
import { TableModule } from 'primeng/table';
import { TagModule } from 'primeng/tag';
import { MedicationConceptLookup } from '../medications/medication.models';
import { MedicationPickerComponent } from '../shared/medication-picker.component';
import { PharmacyNavComponent } from '../shared/pharmacy-nav.component';
import { PharmacyFacility, PharmacyReferenceService, PharmacyUnitOfMeasure } from '../shared/pharmacy-reference.service';
import { MedicationProduct, MedicationSubstitutionGroup, SaveMedicationProductRequest } from './product.models';
import { PharmacyInventoryItem, ProductService } from './product.service';

function unitOption(id: string | null, name: string | null): PharmacyUnitOfMeasure | null {
  return id ? { id, code: '', name: name ?? '', nameAr: null } : null;
}

/**
 * Pharmaceutical products (spec §5.2). The Inventory item column is the point of the screen: a
 * product without one cannot be dispensed, and the lot/expiry markers next to it tell the user
 * up front whether every dispense of it will carry batch traceability (spec §10).
 */
@Component({
  selector: 'his-pharmacy-product-list-page',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [
    AppShellLayoutComponent,
    AutocompleteComponent,
    FormsModule,
    ReactiveFormsModule,
    MedicationPickerComponent,
    PharmacyNavComponent,
    AutoCompleteModule,
    ButtonModule,
    CheckboxModule,
    DialogModule,
    IconFieldModule,
    InputIconModule,
    InputNumberModule,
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
        <his-pharmacy-nav />
      </div>

      <div class="product-list">
        <header class="product-list__header">
          <div>
            <h1>{{ 'products.title' | translate }}</h1>
            <p class="product-list__subtitle">{{ 'products.subtitle' | translate }}</p>
          </div>
          @if (canWrite()) {
            <p-button icon="pi pi-plus" [label]="'products.newButton' | translate" (onClick)="openNew()" />
          }
        </header>

        <div class="product-list__filters">
          <p-iconfield class="product-list__search">
            <p-inputicon styleClass="pi pi-search" />
            <input
              pInputText
              [placeholder]="'products.searchPlaceholder' | translate"
              [ngModel]="search()"
              (ngModelChange)="onSearchChange($event)"
            />
          </p-iconfield>

          <label class="product-list__toggle" for="product-show-inactive">
            <p-checkbox inputId="product-show-inactive" [ngModel]="showInactive()" (ngModelChange)="toggleShowInactive()" [binary]="true" />
            {{ 'common.showInactive' | translate }}
          </label>
        </div>

        <p-dialog
          [(visible)]="dialogVisible"
          (onHide)="resetForm()"
          [modal]="true"
          [style]="{ width: '42rem' }"
          [header]="(editingId() ? 'products.editTitle' : 'products.newButton') | translate"
        >
          <form [formGroup]="form" (ngSubmit)="save()" class="product-list__form">
            <his-pharmacy-medication-picker
              [label]="'products.medication' | translate"
              [required]="true"
              [ngModel]="selectedMedication()"
              [ngModelOptions]="{ standalone: true }"
              [disabled]="editingId() !== null"
              (ngModelChange)="selectedMedication.set($event)"
            />

            <label class="product-list__field" for="product-inventory-item">
              {{ 'products.inventoryItem' | translate }} <span aria-hidden="true">*</span>
              <p-autocomplete
                inputId="product-inventory-item"
                [ngModel]="selectedItem()"
                [ngModelOptions]="{ standalone: true }"
                (ngModelChange)="onItemChange($event)"
                [suggestions]="itemSuggestions()"
                (completeMethod)="searchItems($event)"
                [forceSelection]="true"
                [delay]="250"
                [showClear]="true"
                fluid
                optionLabel="name"
              >
                <ng-template let-option #item>
                  <div class="product-list__option">
                    <span>{{ option.name }}</span>
                    <span class="product-list__meta">{{ option.code }}</span>
                  </div>
                </ng-template>
              </p-autocomplete>
              <span class="product-list__hint">{{ 'products.inventoryItemHint' | translate }}</span>
            </label>

            @if (selectedItem(); as item) {
              @if (!item.lotTrackingRequired || !item.expiryTrackingRequired) {
                <p-message severity="warn" [closable]="false">{{ 'products.traceabilityWarning' | translate }}</p-message>
              }
            }

            <div class="product-list__grid">
              <label class="product-list__field">
                {{ 'common.code' | translate }} <span aria-hidden="true">*</span>
                <input pInputText formControlName="code" />
              </label>
              <label class="product-list__field">
                {{ 'products.brandNameEn' | translate }} <span aria-hidden="true">*</span>
                <input pInputText formControlName="brandNameEn" />
              </label>
              <label class="product-list__field">
                {{ 'products.brandNameAr' | translate }}
                <input pInputText formControlName="brandNameAr" class="gl-rtl-field" />
              </label>
              <label class="product-list__field">
                {{ 'products.barcode' | translate }}
                <input pInputText formControlName="barcode" />
              </label>
            </div>

            <h3 class="product-list__section">{{ 'products.units' | translate }}</h3>
            <p class="product-list__hint">
              {{ 'products.unitsHint' | translate }}
              @if (stockUnitName(); as stockUnit) {
                — {{ 'products.stockUnit' | translate }}: <strong>{{ stockUnit }}</strong>
              }
            </p>
            <div class="product-list__grid">
              <gl-autocomplete
                [label]="'products.packageUnit' | translate"
                [suggestions]="unitSuggestions()"
                optionLabel="name"
                [dropdown]="true"
                [showClear]="true"
                [minQueryLength]="0"
                [ngModel]="packageUnit()"
                [ngModelOptions]="{ standalone: true }"
                (ngModelChange)="packageUnit.set($event)"
                (queryChange)="searchUnits($event)"
              />
              <gl-autocomplete
                [label]="'products.dispensingUnit' | translate"
                [suggestions]="unitSuggestions()"
                optionLabel="name"
                [dropdown]="true"
                [showClear]="true"
                [minQueryLength]="0"
                [ngModel]="dispensingUnit()"
                [ngModelOptions]="{ standalone: true }"
                (ngModelChange)="dispensingUnit.set($event)"
                (queryChange)="searchUnits($event)"
              />
              <label class="product-list__field" for="product-units-per-package">
                {{ 'products.unitsPerPackage' | translate }} <span aria-hidden="true">*</span>
                <p-inputnumber inputId="product-units-per-package" formControlName="unitsPerPackage" [min]="0.0001" [maxFractionDigits]="4" />
                @if (packageFactorFromInventory()) {
                  <span class="product-list__hint">{{ 'products.unitsPerPackageFromInventory' | translate }}</span>
                }
              </label>
              <gl-autocomplete
                [label]="'products.administrationUnit' | translate"
                [suggestions]="unitSuggestions()"
                optionLabel="name"
                [dropdown]="true"
                [showClear]="true"
                [minQueryLength]="0"
                [ngModel]="administrationUnit()"
                [ngModelOptions]="{ standalone: true }"
                (ngModelChange)="administrationUnit.set($event)"
                (queryChange)="searchUnits($event)"
              />
              <label class="product-list__field" for="product-administration-factor">
                {{ 'products.administrationUnitsPerDispensingUnit' | translate }}
                <p-inputnumber
                  inputId="product-administration-factor"
                  formControlName="administrationUnitsPerDispensingUnit"
                  [min]="0.000001"
                  [maxFractionDigits]="6"
                />
                <span class="product-list__hint">{{ 'products.administrationUnitsHint' | translate }}</span>
              </label>
            </div>
            @if (conversionPreview(); as preview) {
              <p class="product-list__preview">{{ preview }}</p>
            }

            <div class="product-list__grid">
              <div class="product-list__field">
                <gl-autocomplete
                  [label]="'products.substitutionGroup' | translate"
                  [placeholder]="'products.substitutionGroupPlaceholder' | translate"
                  [hint]="'products.substitutionGroupHint' | translate"
                  [suggestions]="groupSuggestions()"
                  optionLabel="nameEn"
                  [dropdown]="true"
                  [showClear]="true"
                  [minQueryLength]="0"
                  [ngModel]="substitutionGroup()"
                  [ngModelOptions]="{ standalone: true }"
                  (ngModelChange)="substitutionGroup.set($event)"
                  (queryChange)="searchGroups($event)"
                >
                  <ng-template #option let-group>
                    <div class="product-list__option">
                      <span>{{ group.nameEn | localizedName: group.nameAr }}</span>
                      <span class="product-list__meta">{{ group.code }} · {{ group.productCount }}</span>
                    </div>
                  </ng-template>
                </gl-autocomplete>
                @if (canWrite()) {
                  <p-button
                    type="button"
                    [text]="true"
                    size="small"
                    icon="pi pi-plus"
                    [label]="'products.newSubstitutionGroup' | translate"
                    (onClick)="groupDialogVisible.set(true)"
                  />
                }
              </div>
              <div class="product-list__field">
                <gl-autocomplete
                  [label]="'products.preferredFacilities' | translate"
                  [placeholder]="'products.preferredFacilitiesPlaceholder' | translate"
                  [hint]="'products.preferredFacilitiesHint' | translate"
                  [suggestions]="facilitySuggestions()"
                  optionLabel="name"
                  [dropdown]="true"
                  [minQueryLength]="0"
                  [ngModel]="null"
                  [ngModelOptions]="{ standalone: true }"
                  (ngModelChange)="addFacility($event)"
                  (queryChange)="searchFacilities($event)"
                />
                @if (preferredFacilities().length > 0) {
                  <ul class="product-list__chips">
                    @for (facility of preferredFacilities(); track facility.id) {
                      <li class="product-list__chip">
                        {{ facility.name | localizedName: facility.nameAr }}
                        <p-button type="button" [text]="true" size="small" icon="pi pi-times" [ariaLabel]="'common.remove' | translate" (onClick)="removeFacility(facility.id)" />
                      </li>
                    }
                  </ul>
                }
              </div>
            </div>

            <label class="product-list__check" for="product-preferred">
              <p-checkbox inputId="product-preferred" formControlName="isPreferred" [binary]="true" />
              {{ 'products.isPreferred' | translate }}
            </label>

            @if (errorMessage(); as message) {
              <p-message severity="error" [closable]="false">{{ message }}</p-message>
            }

            <div class="product-list__form-actions">
              <p-button severity="secondary" [text]="true" [label]="'common.cancel' | translate" (onClick)="dialogVisible.set(false)" />
              <p-button
                type="submit"
                [loading]="saving()"
                [disabled]="form.invalid || !selectedMedication() || !selectedItem()"
                [label]="'common.save' | translate"
              />
            </div>
          </form>
        </p-dialog>

        <p-dialog
          [visible]="groupDialogVisible()"
          (visibleChange)="groupDialogVisible.set($event)"
          [modal]="true"
          [style]="{ width: '28rem' }"
          [header]="'products.newSubstitutionGroup' | translate"
        >
          <form [formGroup]="groupForm" (ngSubmit)="saveGroup()" class="product-list__form">
            <label class="product-list__field">
              {{ 'products.substitutionGroupCode' | translate }} <span aria-hidden="true">*</span>
              <input pInputText formControlName="code" />
            </label>
            <label class="product-list__field">
              {{ 'products.substitutionGroupNameEn' | translate }} <span aria-hidden="true">*</span>
              <input pInputText formControlName="nameEn" />
            </label>
            <label class="product-list__field">
              {{ 'products.substitutionGroupNameAr' | translate }}
              <input pInputText formControlName="nameAr" class="gl-rtl-field" />
            </label>
            <div class="product-list__form-actions">
              <p-button severity="secondary" [text]="true" [label]="'common.cancel' | translate" (onClick)="groupDialogVisible.set(false)" />
              <p-button type="submit" [loading]="savingGroup()" [disabled]="groupForm.invalid" [label]="'common.save' | translate" />
            </div>
          </form>
        </p-dialog>

        <p-table [value]="products()" dataKey="id" [rowHover]="true" [loading]="loading()" styleClass="pharmacy-table">
          <ng-template #header>
            <tr>
              <th>{{ 'common.code' | translate }}</th>
              <th>{{ 'products.brand' | translate }}</th>
              <th>{{ 'products.medication' | translate }}</th>
              <th>{{ 'products.inventoryItem' | translate }}</th>
              <th>{{ 'products.packSize' | translate }}</th>
              <th>{{ 'common.status' | translate }}</th>
              <th>{{ 'common.actions' | translate }}</th>
            </tr>
          </ng-template>
          <ng-template #body let-product>
            <tr>
              <td>{{ product.code }}</td>
              <td>
                {{ product.brandNameEn | localizedName: product.brandNameAr }}
                @if (product.isPreferred) {
                  <p-tag severity="info" [value]="'products.preferredShort' | translate" />
                }
                @if (product.preferredFacilityIds.length > 0) {
                  <p-tag severity="secondary" [value]="'products.preferredAtCount' | translate: { count: product.preferredFacilityIds.length }" />
                }
              </td>
              <td>{{ product.medicationGenericName }} {{ product.medicationStrength }}</td>
              <td>
                {{ product.inventoryItemName }}
                <div class="product-list__trace">
                  @if (product.inventoryLotTracked) {
                    <p-tag severity="success" [value]="'products.lotTracked' | translate" />
                  }
                  @if (product.inventoryExpiryTracked) {
                    <p-tag severity="success" [value]="'products.expiryTracked' | translate" />
                  }
                </div>
              </td>
              <td>
                {{ product.unitsPerPackage }}
                @if (product.dispensingUnitName) {
                  {{ product.dispensingUnitName }}
                }
                @if (product.packageUnitName) {
                  / {{ product.packageUnitName }}
                }
                @if (product.administrationUnitName) {
                  <div class="product-list__meta">
                    {{ product.administrationUnitsPerDispensingUnit }} {{ product.administrationUnitName }} / {{ product.dispensingUnitName }}
                  </div>
                }
              </td>
              <td>
                <p-tag
                  [severity]="product.isActive ? 'success' : 'secondary'"
                  [value]="(product.isActive ? 'common.active' : 'common.inactive') | translate"
                />
              </td>
              <td>
                @if (canWrite()) {
                  <p-button icon="pi pi-pencil" [text]="true" [ariaLabel]="'common.edit' | translate" (onClick)="startEdit(product)" />
                  <p-button
                    [text]="true"
                    [label]="(product.isActive ? 'common.deactivate' : 'common.activate') | translate"
                    (onClick)="toggleActive(product)"
                  />
                }
              </td>
            </tr>
          </ng-template>
          <ng-template #emptymessage>
            <tr>
              <td colspan="7" class="product-list__empty">{{ 'products.empty' | translate }}</td>
            </tr>
          </ng-template>
        </p-table>
      </div>
    </gl-app-shell-layout>
  `,
  styleUrl: './product-list.page.scss',
})
export class ProductListPage {
  private readonly productService = inject(ProductService);
  private readonly referenceService = inject(PharmacyReferenceService);
  private readonly toastService = inject(ToastService);
  private readonly translate = inject(TranslateService);
  private readonly formBuilder = inject(FormBuilder);
  private readonly confirmDialogService = inject(ConfirmDialogService);
  private readonly permissionService = inject(PermissionService);

  protected readonly products = signal<MedicationProduct[]>([]);
  protected readonly search = signal('');
  protected readonly showInactive = signal(false);
  protected readonly loading = signal(false);
  protected readonly saving = signal(false);
  protected readonly dialogVisible = signal(false);
  protected readonly editingId = signal<string | null>(null);
  protected readonly errorMessage = signal<string | null>(null);

  protected readonly selectedMedication = signal<MedicationConceptLookup | null>(null);
  protected readonly selectedItem = signal<PharmacyInventoryItem | null>(null);
  protected readonly itemSuggestions = signal<PharmacyInventoryItem[]>([]);

  // Units (HIS-071): reference data picked from Inventory's list, never typed.
  protected readonly unitSuggestions = signal<PharmacyUnitOfMeasure[]>([]);
  protected readonly packageUnit = signal<PharmacyUnitOfMeasure | null>(null);
  protected readonly dispensingUnit = signal<PharmacyUnitOfMeasure | null>(null);
  protected readonly administrationUnit = signal<PharmacyUnitOfMeasure | null>(null);
  protected readonly stockUnitName = signal<string | null>(null);
  /** True when the saved product's factor came from an Inventory ItemUnitConversion, which the form must not pretend to edit. */
  protected readonly packageFactorFromInventory = signal(false);
  protected readonly conversionPreview = signal<string | null>(null);

  protected readonly groupSuggestions = signal<MedicationSubstitutionGroup[]>([]);
  protected readonly substitutionGroup = signal<MedicationSubstitutionGroup | null>(null);
  protected readonly groupDialogVisible = signal(false);
  protected readonly savingGroup = signal(false);

  protected readonly facilitySuggestions = signal<PharmacyFacility[]>([]);
  protected readonly preferredFacilities = signal<PharmacyFacility[]>([]);

  protected readonly canWrite = computed(() => this.permissionService.hasPermission('pharmacy:products:write'));

  private readonly searchChanged = new Subject<string>();

  protected readonly form = this.formBuilder.nonNullable.group({
    code: ['', Validators.required],
    brandNameEn: ['', Validators.required],
    brandNameAr: [''],
    unitsPerPackage: [1, [Validators.required, Validators.min(0.0001)]],
    administrationUnitsPerDispensingUnit: [null as number | null],
    barcode: [''],
    isPreferred: [false],
  });

  protected readonly groupForm = this.formBuilder.nonNullable.group({
    code: ['', Validators.required],
    nameEn: ['', Validators.required],
    nameAr: [''],
  });

  private readonly previewChanged = new Subject<void>();

  constructor() {
    this.load();
    this.searchChanged.pipe(debounceTime(300)).subscribe((term) => {
      this.search.set(term);
      this.load();
    });
    // The preview asks the server, so what the user reads is what the ledger will get -- but only
    // for a saved product, whose units the server knows.
    this.previewChanged
      .pipe(
        debounceTime(300),
        switchMap(() => {
          const id = this.editingId();
          const dispensing = this.dispensingUnit();
          const factor = this.form.controls.unitsPerPackage.value;
          return id && dispensing && factor > 0 ? this.productService.convert(id, factor, dispensing.id, null) : of(null);
        }),
      )
      .subscribe({
        next: (conversion) => {
          const dispensing = this.dispensingUnit();
          this.conversionPreview.set(
            conversion && dispensing
              ? this.translate.instant('products.conversionPreview', {
                  quantity: conversion.quantity,
                  unit: dispensing.name,
                  stock: conversion.stockQuantity,
                  stockUnit: this.stockUnitName() ?? '',
                })
              : null,
          );
        },
        error: () => this.conversionPreview.set(null),
      });
    this.form.controls.unitsPerPackage.valueChanges.subscribe(() => this.previewChanged.next());
  }

  protected onSearchChange(value: string): void {
    this.searchChanged.next(value);
  }

  protected toggleShowInactive(): void {
    this.showInactive.set(!this.showInactive());
    this.load();
  }

  protected searchUnits(query: string): void {
    this.referenceService.unitsOfMeasure(query || null).subscribe({
      next: (rows) => this.unitSuggestions.set(rows),
      error: () => this.unitSuggestions.set([]),
    });
  }

  protected searchGroups(query: string): void {
    this.productService.substitutionGroups(query || null).subscribe({
      next: (rows) => this.groupSuggestions.set(rows),
      error: () => this.groupSuggestions.set([]),
    });
  }

  protected searchFacilities(query: string): void {
    this.referenceService.facilities(query || null).subscribe({
      next: (rows) => this.facilitySuggestions.set(rows.filter((row) => !this.preferredFacilities().some((f) => f.id === row.id))),
      error: () => this.facilitySuggestions.set([]),
    });
  }

  protected addFacility(value: unknown): void {
    const facility = value && typeof value === 'object' ? (value as PharmacyFacility) : null;
    if (facility && !this.preferredFacilities().some((f) => f.id === facility.id)) {
      this.preferredFacilities.set([...this.preferredFacilities(), facility]);
    }
  }

  protected removeFacility(id: string): void {
    this.preferredFacilities.set(this.preferredFacilities().filter((f) => f.id !== id));
  }

  protected saveGroup(): void {
    if (this.groupForm.invalid) {
      return;
    }

    const value = this.groupForm.getRawValue();
    this.savingGroup.set(true);
    this.productService
      .createSubstitutionGroup({ code: value.code, nameEn: value.nameEn, nameAr: value.nameAr || null, isActive: true }, crypto.randomUUID())
      .subscribe({
        next: ({ id }) => {
          this.substitutionGroup.set({ id, code: value.code.toUpperCase(), nameEn: value.nameEn, nameAr: value.nameAr || null, isActive: true, productCount: 0 });
          this.toastService.success(this.translate.instant('products.substitutionGroupCreatedToast'));
          this.savingGroup.set(false);
          this.groupDialogVisible.set(false);
          this.groupForm.reset();
        },
        error: (error: { message?: string }) => {
          this.toastService.error(error?.message || this.translate.instant('products.substitutionGroupSaveError'));
          this.savingGroup.set(false);
        },
      });
  }

  protected searchItems(event: AutoCompleteCompleteEvent): void {
    // While editing, the product's own item must stay findable even though it is already linked.
    this.productService.searchInventoryItems(event.query, this.editingId() !== null).subscribe({
      next: (rows) => this.itemSuggestions.set(rows),
      error: () => this.itemSuggestions.set([]),
    });
  }

  protected onItemChange(value: PharmacyInventoryItem | string | null): void {
    this.selectedItem.set(typeof value === 'string' ? null : value);
  }

  protected openNew(): void {
    this.resetForm();
    this.dialogVisible.set(true);
  }

  protected startEdit(product: MedicationProduct): void {
    this.editingId.set(product.id);
    this.errorMessage.set(null);
    this.form.patchValue({
      code: product.code,
      brandNameEn: product.brandNameEn,
      brandNameAr: product.brandNameAr ?? '',
      unitsPerPackage: product.unitsPerPackage,
      administrationUnitsPerDispensingUnit: product.administrationUnitsPerDispensingUnit,
      barcode: product.barcode ?? '',
      isPreferred: product.isPreferred,
    });

    this.stockUnitName.set(product.stockUnitName);
    this.packageUnit.set(unitOption(product.packageUnitOfMeasureId, product.packageUnitName));
    this.dispensingUnit.set(unitOption(product.dispensingUnitOfMeasureId, product.dispensingUnitName));
    this.administrationUnit.set(unitOption(product.administrationUnitOfMeasureId, product.administrationUnitName));
    this.substitutionGroup.set(
      product.substitutionGroupId
        ? {
            id: product.substitutionGroupId,
            code: product.substitutionGroupCode ?? '',
            nameEn: product.substitutionGroupNameEn ?? product.substitutionGroupCode ?? '',
            nameAr: product.substitutionGroupNameAr,
            isActive: true,
            productCount: 0,
          }
        : null,
    );
    this.preferredFacilities.set([]);
    this.packageFactorFromInventory.set(false);
    this.conversionPreview.set(null);
    this.productService.units(product.id).subscribe({
      next: (units) => {
        this.packageFactorFromInventory.set(units.conversions.some((c) => c.source === 'Inventory'));
        this.previewChanged.next();
      },
      error: () => this.packageFactorFromInventory.set(false),
    });
    if (product.preferredFacilityIds.length > 0) {
      this.referenceService.facilities(null, 100).subscribe({
        next: (rows) => this.preferredFacilities.set(rows.filter((row) => product.preferredFacilityIds.includes(row.id))),
        error: () => this.preferredFacilities.set([]),
      });
    }

    this.selectedMedication.set({
      id: product.medicationConceptId,
      code: product.medicationCode,
      genericNameEn: product.medicationGenericName,
      genericNameAr: null,
      strengthDisplay: product.medicationStrength,
      doseForm: '',
      isControlled: false,
      isHighAlert: false,
      isHazardous: false,
      lasaGroupItemId: null,
      formularyStatus: null,
      requiresFormularyApproval: false,
    });

    this.selectedItem.set({
      id: product.inventoryItemId,
      code: product.inventoryItemCode,
      name: product.inventoryItemName,
      arabicName: null,
      lotTrackingRequired: product.inventoryLotTracked,
      expiryTrackingRequired: product.inventoryExpiryTracked,
      alreadyLinked: true,
    });

    this.dialogVisible.set(true);
  }

  protected resetForm(): void {
    this.editingId.set(null);
    this.errorMessage.set(null);
    this.form.reset({ unitsPerPackage: 1, isPreferred: false, administrationUnitsPerDispensingUnit: null });
    this.selectedMedication.set(null);
    this.selectedItem.set(null);
    this.stockUnitName.set(null);
    this.packageUnit.set(null);
    this.dispensingUnit.set(null);
    this.administrationUnit.set(null);
    this.packageFactorFromInventory.set(false);
    this.conversionPreview.set(null);
    this.substitutionGroup.set(null);
    this.preferredFacilities.set([]);
  }

  protected save(): void {
    const medication = this.selectedMedication();
    const item = this.selectedItem();

    if (this.form.invalid || !medication || !item) {
      return;
    }

    const value = this.form.getRawValue();
    const request: SaveMedicationProductRequest = {
      medicationConceptId: medication.id,
      code: value.code,
      brandNameEn: value.brandNameEn,
      brandNameAr: value.brandNameAr || null,
      inventoryItemId: item.id,
      unitsPerPackage: value.unitsPerPackage,
      manufacturerId: null,
      packageUnitOfMeasureId: this.packageUnit()?.id ?? null,
      dispensingUnitOfMeasureId: this.dispensingUnit()?.id ?? null,
      administrationUnitOfMeasureId: this.administrationUnit()?.id ?? null,
      administrationUnitsPerDispensingUnit: this.administrationUnit() ? value.administrationUnitsPerDispensingUnit : null,
      barcode: value.barcode || null,
      globalTradeItemNumber: null,
      manufacturerProductCode: null,
      isPreferred: value.isPreferred,
      preferredFacilityIds: this.preferredFacilities().map((f) => f.id),
      substitutionGroupId: this.substitutionGroup()?.id ?? null,
      marketAuthorizationNumber: null,
      marketAuthorizationExpiry: null,
    };

    this.errorMessage.set(null);
    this.saving.set(true);

    const editingId = this.editingId();
    const request$: Observable<{ id: string }> = editingId
      ? this.productService.update(editingId, request)
      : this.productService.create(request, crypto.randomUUID());

    request$.subscribe({
      next: () => {
        this.toastService.success(this.translate.instant(editingId ? 'products.updatedToast' : 'products.createdToast'));
        this.saving.set(false);
        this.dialogVisible.set(false);
        this.resetForm();
        this.load();
      },
      error: (error: { message?: string }) => {
        this.errorMessage.set(error?.message || this.translate.instant('products.saveError'));
        this.saving.set(false);
      },
    });
  }

  protected async toggleActive(product: MedicationProduct): Promise<void> {
    if (product.isActive) {
      const confirmed = await this.confirmDialogService.confirm({
        title: this.translate.instant('products.deactivateConfirmTitle'),
        message: `${this.translate.instant('products.deactivateConfirmMessage')} "${product.brandNameEn}"?`,
        confirmLabel: this.translate.instant('common.deactivate'),
        variant: 'danger',
      });

      if (!confirmed) {
        return;
      }
    }

    this.productService.setActive(product.id, !product.isActive).subscribe({
      next: () => {
        this.toastService.success(this.translate.instant('products.statusUpdatedToast'));
        this.load();
      },
      error: () => this.toastService.error(this.translate.instant('products.statusUpdateError')),
    });
  }

  private load(): void {
    this.loading.set(true);
    this.productService
      .list({ search: this.search() || null, isActive: this.showInactive() ? undefined : true })
      .subscribe({
        next: (rows) => {
          this.products.set(rows);
          this.loading.set(false);
        },
        error: () => {
          this.toastService.error(this.translate.instant('products.loadError'));
          this.loading.set(false);
        },
      });
  }
}
