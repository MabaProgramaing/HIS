import { ChangeDetectionStrategy, Component, inject, signal } from '@angular/core';
import { ActivatedRoute, Router, RouterLink } from '@angular/router';
import { FormBuilder, ReactiveFormsModule, Validators } from '@angular/forms';
import { AppShellLayoutComponent, PermissionService, ToastService } from '@greenland/his-shared';
import { forkJoin, Observable, of } from 'rxjs';
import { ButtonModule } from 'primeng/button';
import { CardModule } from 'primeng/card';
import { CheckboxModule } from 'primeng/checkbox';
import { InputTextModule } from 'primeng/inputtext';
import { MultiSelectModule } from 'primeng/multiselect';
import { SelectModule } from 'primeng/select';
import { InventoryNavComponent } from '../shared/inventory-nav.component';
import { ItemCategory, ItemTag, UnitOfMeasure } from './item.models';
import { ItemService } from './item.service';

@Component({
  selector: 'his-inventory-item-form-page',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [
    AppShellLayoutComponent,
    ReactiveFormsModule,
    RouterLink,
    InventoryNavComponent,
    ButtonModule,
    CardModule,
    CheckboxModule,
    InputTextModule,
    MultiSelectModule,
    SelectModule,
  ],
  template: `
    <gl-app-shell-layout>
      <div gl-sidebar-nav>
        <his-inventory-nav />
      </div>

      <div class="item-form">
        <header class="item-form__header">
          <p-button
            severity="secondary"
            [text]="true"
            icon="pi pi-arrow-left"
            label="Back to Items"
            routerLink="/items"
          />
          <h1>{{ isEditMode() ? 'Edit Item' : 'New Item' }}</h1>
          <p class="item-form__subtitle">
            {{ isEditMode() ? 'Update this item, its classification, and tracking rules.' : 'Add a new item to the master catalog.' }}
          </p>
        </header>

        <p-card>
          <form [formGroup]="form" (ngSubmit)="save()" class="item-form__form">
            <div class="item-form__section-title">Identification</div>
            <p class="item-form__section-hint">The code is permanent once created and cannot be changed later.</p>

            <div class="item-form__row">
              @if (!isEditMode()) {
                <label class="item-form__field">
                  Code <span class="item-form__required" aria-hidden="true">*</span>
                  <input pInputText formControlName="code" placeholder="e.g. GLV-100" />
                </label>
              }
              <label class="item-form__field">
                Name (English) <span class="item-form__required" aria-hidden="true">*</span>
                <input pInputText formControlName="name" placeholder="Nitrile Gloves" />
              </label>
            </div>

            <div class="item-form__row">
              <label class="item-form__field">
                Name (Arabic)
                <input pInputText formControlName="arabicName" class="gl-rtl-field" placeholder="قفازات نيتريل" />
              </label>
              <label class="item-form__field">
                Description
                <input pInputText formControlName="description" placeholder="Optional notes" />
              </label>
            </div>

            <div class="item-form__row">
              <label class="item-form__field">
                Barcode
                <input pInputText formControlName="barcode" placeholder="Optional, e.g. scanned UPC/EAN" />
              </label>
            </div>

            <div class="item-form__section-title">Classification</div>
            <p class="item-form__section-hint">Determines which reports and pickers this item appears in.</p>

            <div class="item-form__row">
              <label class="item-form__field" for="item-form-category">
                Category <span class="item-form__required" aria-hidden="true">*</span>
                <p-select
                  inputId="item-form-category"
                  formControlName="categoryId"
                  [options]="categories()"
                  optionLabel="name"
                  optionValue="id"
                  placeholder="Select category..."
                />
              </label>

              <label class="item-form__field" for="item-form-uom">
                Base Unit of Measure <span class="item-form__required" aria-hidden="true">*</span>
                <p-select
                  inputId="item-form-uom"
                  formControlName="baseUomId"
                  [options]="unitsOfMeasure()"
                  optionLabel="name"
                  optionValue="id"
                  placeholder="Select UOM..."
                />
              </label>
            </div>

            <div class="item-form__section-title">Tags</div>
            <p class="item-form__section-hint">
              Optional, multi-value labels (e.g. "Cold Chain", "High Value") to make this item easier to
              search and filter -- independent of the mandatory category above.
            </p>

            <div class="item-form__row">
              <label class="item-form__field" for="item-form-tags">
                Tags
                <p-multiselect
                  inputId="item-form-tags"
                  formControlName="tagIds"
                  [options]="tags()"
                  optionLabel="name"
                  optionValue="id"
                  display="chip"
                  placeholder="No tags"
                  [filter]="true"
                />
              </label>
            </div>

            <div class="item-form__section-title">Tracking</div>
            <p class="item-form__section-hint">Controls whether receiving and issuing this item require lot/expiry capture.</p>

            <div class="item-form__checkbox-row">
              <label class="item-form__checkbox" for="item-form-lot-tracking">
                <p-checkbox inputId="item-form-lot-tracking" formControlName="lotTrackingRequired" [binary]="true" />
                Lot tracking required
              </label>

              <label class="item-form__checkbox" for="item-form-expiry-tracking">
                <p-checkbox inputId="item-form-expiry-tracking" formControlName="expiryTrackingRequired" [binary]="true" />
                Expiry tracking required
              </label>
            </div>

            <div class="item-form__section-title">Reorder Point</div>
            <p class="item-form__section-hint">
              When on-hand stock across a warehouse falls to or below this level, the item appears on the
              Warehouse Shortages report. Leave blank to exclude this item from that report entirely.
            </p>

            <div class="item-form__row">
              <label class="item-form__field">
                Minimum Quantity
                <input pInputText type="number" min="0" formControlName="minQuantity" placeholder="No threshold set" />
              </label>
            </div>

            <div class="item-form__section-title">Carton Packaging</div>
            <p class="item-form__section-hint">
              When set, purchase order and goods receipt lines for this item can be entered by carton
              instead of base unit — the quantity is converted automatically. Leave blank if this item
              has no carton packaging.
            </p>

            <div class="item-form__row">
              <label class="item-form__field">
                Units per Carton
                <input
                  pInputText
                  type="number"
                  min="0"
                  step="0.01"
                  formControlName="unitsPerCarton"
                  placeholder="e.g. 24"
                />
              </label>
            </div>

            <div class="item-form__actions">
              @if (isEditMode()) {
                <p-button
                  severity="secondary"
                  [text]="true"
                  icon="pi pi-chart-line"
                  label="View Movement Analysis"
                  [routerLink]="['/items', itemIdForLink(), 'movement-analysis']"
                />
              }
              <p-button severity="secondary" [outlined]="true" label="Cancel" (onClick)="cancel()" />
              @if (isEditMode() && permissionService.hasPermission('inventory:items:write')) {
                <p-button
                  severity="danger"
                  [outlined]="true"
                  [loading]="togglingActive()"
                  [label]="isActive() ? 'Deactivate' : 'Activate'"
                  (onClick)="toggleActive()"
                />
              }
              @if (permissionService.hasPermission('inventory:items:write')) {
                <p-button type="submit" [loading]="saving()" [disabled]="form.invalid" label="Save" />
              }
            </div>
          </form>
        </p-card>
      </div>
    </gl-app-shell-layout>
  `,
  styleUrl: './item-form.page.scss',
})
export class ItemFormPage {
  private readonly itemService = inject(ItemService);
  private readonly toastService = inject(ToastService);
  private readonly router = inject(Router);
  private readonly route = inject(ActivatedRoute);
  private readonly formBuilder = inject(FormBuilder);
  protected readonly permissionService = inject(PermissionService);

  protected readonly categories = signal<ItemCategory[]>([]);
  protected readonly unitsOfMeasure = signal<UnitOfMeasure[]>([]);
  protected readonly tags = signal<ItemTag[]>([]);
  protected readonly saving = signal(false);
  protected readonly isEditMode = signal(false);
  protected readonly isActive = signal(true);
  protected readonly togglingActive = signal(false);

  private itemId: string | null = null;
  private originalTagIds: string[] = [];

  protected readonly form = this.formBuilder.nonNullable.group({
    code: ['', Validators.required],
    name: ['', Validators.required],
    arabicName: [''],
    description: [''],
    barcode: [''],
    categoryId: [null as string | null, Validators.required],
    baseUomId: [null as string | null, Validators.required],
    lotTrackingRequired: [false],
    expiryTrackingRequired: [false],
    minQuantity: [null as number | null, [Validators.min(0)]],
    unitsPerCarton: [null as number | null, [Validators.min(0.01)]],
    tagIds: [[] as string[]],
  });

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
          categoryId: item.categoryId,
          baseUomId: item.baseUomId,
          lotTrackingRequired: item.lotTrackingRequired,
          expiryTrackingRequired: item.expiryTrackingRequired,
          minQuantity: item.minQuantity,
          unitsPerCarton: item.unitsPerCarton,
          tagIds,
        });
        this.isActive.set(item.isActive);
      });
    }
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
        this.toastService.success(nextActive ? 'Item activated.' : 'Item deactivated.');
        this.togglingActive.set(false);
      },
      error: () => {
        this.toastService.error('Failed to update item status.');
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
          lotTrackingRequired: value.lotTrackingRequired,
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
            lotTrackingRequired: value.lotTrackingRequired,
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
          this.toastService.success(this.isEditMode() ? 'Item updated.' : 'Item created.');
          this.router.navigate(['/items']);
          return;
        }

        this.applyTagChanges(itemId, value.tagIds).subscribe({
          next: () => {
            this.toastService.success(this.isEditMode() ? 'Item updated.' : 'Item created.');
            this.router.navigate(['/items']);
          },
          error: () => {
            // The item itself saved successfully; only the tag diff failed partway through.
            this.toastService.error('Item saved, but updating its tags failed. Please retry from the edit screen.');
            this.router.navigate(['/items']);
          },
        });
      },
      error: () => {
        this.toastService.error('Failed to save item.');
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
