import { ChangeDetectionStrategy, Component, computed, inject, signal } from '@angular/core';
import { FormBuilder, FormsModule, ReactiveFormsModule, Validators } from '@angular/forms';
import { Observable, Subject, debounceTime } from 'rxjs';
import {
  AppShellLayoutComponent,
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
import { MedicationService } from '../medications/medication.service';
import { PharmacyNavComponent } from '../shared/pharmacy-nav.component';
import { MedicationProduct, SaveMedicationProductRequest } from './product.models';
import { PharmacyInventoryItem, ProductService } from './product.service';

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
    FormsModule,
    ReactiveFormsModule,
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
            <label class="product-list__field" for="product-medication">
              {{ 'products.medication' | translate }} <span aria-hidden="true">*</span>
              <p-autocomplete
                inputId="product-medication"
                [ngModel]="selectedMedication()"
                [ngModelOptions]="{ standalone: true }"
                (ngModelChange)="onMedicationChange($event)"
                [suggestions]="medicationSuggestions()"
                (completeMethod)="searchMedications($event)"
                [forceSelection]="true"
                [disabled]="editingId() !== null"
                [delay]="250"
                [showClear]="true"
                fluid
                optionLabel="genericNameEn"
              >
                <ng-template let-option #item>
                  <div class="product-list__option">
                    <span>{{ option.genericNameEn }} {{ option.strengthDisplay }}</span>
                    <span class="product-list__meta">{{ option.code }} · {{ option.doseForm }}</span>
                  </div>
                </ng-template>
              </p-autocomplete>
            </label>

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
              <label class="product-list__field" for="product-units-per-package">
                {{ 'products.unitsPerPackage' | translate }} <span aria-hidden="true">*</span>
                <p-inputnumber inputId="product-units-per-package" formControlName="unitsPerPackage" [min]="0.0001" [maxFractionDigits]="4" />
              </label>
              <label class="product-list__field">
                {{ 'products.barcode' | translate }}
                <input pInputText formControlName="barcode" />
              </label>
              <label class="product-list__field">
                {{ 'products.substitutionGroup' | translate }}
                <input pInputText formControlName="substitutionGroupCode" />
              </label>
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
              <td>{{ product.unitsPerPackage }}</td>
              <td>
                <p-tag
                  [severity]="product.isActive ? 'success' : 'secondary'"
                  [value]="(product.isActive ? 'common.active' : 'common.inactive') | translate"
                />
              </td>
              <td>
                @if (canWrite()) {
                  <p-button icon="pi pi-pencil" [text]="true" (onClick)="startEdit(product)" />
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
  private readonly medicationService = inject(MedicationService);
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
  protected readonly medicationSuggestions = signal<MedicationConceptLookup[]>([]);
  protected readonly selectedItem = signal<PharmacyInventoryItem | null>(null);
  protected readonly itemSuggestions = signal<PharmacyInventoryItem[]>([]);

  protected readonly canWrite = computed(() => this.permissionService.hasPermission('pharmacy:products:write'));

  private readonly searchChanged = new Subject<string>();

  protected readonly form = this.formBuilder.nonNullable.group({
    code: ['', Validators.required],
    brandNameEn: ['', Validators.required],
    brandNameAr: [''],
    unitsPerPackage: [1, [Validators.required, Validators.min(0.0001)]],
    barcode: [''],
    substitutionGroupCode: [''],
    isPreferred: [false],
  });

  constructor() {
    this.load();
    this.searchChanged.pipe(debounceTime(300)).subscribe((term) => {
      this.search.set(term);
      this.load();
    });
  }

  protected onSearchChange(value: string): void {
    this.searchChanged.next(value);
  }

  protected toggleShowInactive(): void {
    this.showInactive.set(!this.showInactive());
    this.load();
  }

  protected searchMedications(event: AutoCompleteCompleteEvent): void {
    this.medicationService.search(event.query, { limit: 20 }).subscribe({
      next: (rows) => this.medicationSuggestions.set(rows),
      error: () => this.medicationSuggestions.set([]),
    });
  }

  protected onMedicationChange(value: MedicationConceptLookup | string | null): void {
    this.selectedMedication.set(typeof value === 'string' ? null : value);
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
      barcode: product.barcode ?? '',
      substitutionGroupCode: product.substitutionGroupCode ?? '',
      isPreferred: product.isPreferred,
    });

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
    this.form.reset({ unitsPerPackage: 1, isPreferred: false });
    this.selectedMedication.set(null);
    this.selectedItem.set(null);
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
      packageUnitOfMeasureId: null,
      dispensingUnitOfMeasureId: null,
      barcode: value.barcode || null,
      globalTradeItemNumber: null,
      manufacturerProductCode: null,
      isPreferred: value.isPreferred,
      substitutionGroupCode: value.substitutionGroupCode || null,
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
