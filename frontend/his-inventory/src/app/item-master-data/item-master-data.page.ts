import { ChangeDetectionStrategy, Component, inject, signal } from '@angular/core';
import { FormBuilder, FormsModule, ReactiveFormsModule, Validators } from '@angular/forms';
import { Observable, Subject, debounceTime } from 'rxjs';
import { AppShellLayoutComponent, ConfirmDialogService, PermissionService, ToastService } from '@greenland/his-shared';
import { ButtonModule } from 'primeng/button';
import { CardModule } from 'primeng/card';
import { CheckboxModule } from 'primeng/checkbox';
import { DialogModule } from 'primeng/dialog';
import { IconFieldModule } from 'primeng/iconfield';
import { InputIconModule } from 'primeng/inputicon';
import { InputTextModule } from 'primeng/inputtext';
import { TableModule } from 'primeng/table';
import { TabsModule } from 'primeng/tabs';
import { TagModule } from 'primeng/tag';
import { InventoryNavComponent } from '../shared/inventory-nav.component';
import { ItemCategory, ItemTag, UnitOfMeasure } from '../items/item.models';
import { ItemService } from '../items/item.service';

type MasterDataTab = 'categories' | 'uom' | 'tags';

@Component({
  selector: 'his-inventory-item-master-data-page',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [
    AppShellLayoutComponent,
    FormsModule,
    ReactiveFormsModule,
    InventoryNavComponent,
    ButtonModule,
    CardModule,
    CheckboxModule,
    DialogModule,
    IconFieldModule,
    InputIconModule,
    InputTextModule,
    TableModule,
    TabsModule,
    TagModule,
  ],
  template: `
    <gl-app-shell-layout>
      <div gl-sidebar-nav>
        <his-inventory-nav />
      </div>

      <div class="master-data-page">
        <header class="master-data-page__header">
          <div>
            <h1>Item Master Data</h1>
            <p class="master-data-page__subtitle">Manage the categories, units of measure, and tags used by the item catalog.</p>
          </div>
        </header>

        <p-tabs [value]="activeTab()" (valueChange)="activeTab.set($any($event))">
          <p-tablist>
            <p-tab value="categories">Item Categories</p-tab>
            <p-tab value="uom">Units of Measure</p-tab>
            <p-tab value="tags">Item Tags</p-tab>
          </p-tablist>

          <p-tabpanels>
            <p-tabpanel value="categories">
              <div class="master-data-page__actions">
                @if (permissionService.hasPermission('inventory:item-categories:write')) {
                  <p-button icon="pi pi-plus" label="New Category" (onClick)="openNewCategoryDialog()" />
                }
              </div>

              <p-dialog
                [(visible)]="categoryDialogVisible"
                (onHide)="cancelEditCategory()"
                [modal]="true"
                [style]="{ width: '28rem' }"
                [header]="editingCategoryId() ? 'Edit Category' : 'New Category'"
              >
                <p class="master-data-page__hint">
                  Categories group items for reporting and filtering across the catalog.
                </p>
                <form [formGroup]="categoryForm" (ngSubmit)="saveCategory()" class="master-data-page__form">
                  @if (!editingCategoryId()) {
                    <label class="master-data-page__field">
                      Code <span class="master-data-page__required" aria-hidden="true">*</span>
                      <input pInputText formControlName="code" placeholder="e.g. SURG" />
                    </label>
                  }
                  <label class="master-data-page__field">
                    Name (English) <span class="master-data-page__required" aria-hidden="true">*</span>
                    <input pInputText formControlName="name" placeholder="Surgical Supplies" />
                  </label>
                  <label class="master-data-page__field">
                    Name (Arabic)
                    <input pInputText formControlName="arabicName" class="gl-rtl-field" placeholder="مستلزمات جراحية" />
                  </label>

                  <div class="master-data-page__form-actions">
                    @if (editingCategoryId()) {
                      <p-button severity="secondary" [text]="true" label="Cancel" (onClick)="categoryDialogVisible.set(false)" />
                    }
                    <p-button
                      type="submit"
                      [loading]="creatingCategory()"
                      [disabled]="categoryForm.invalid"
                      [label]="editingCategoryId() ? 'Save Changes' : 'Add Category'"
                    />
                  </div>
                </form>
              </p-dialog>

              <p-card>
                <ng-template #header>
                  <div class="master-data-page__card-header">
                    <span class="master-data-page__card-title">Categories</span>
                    <label class="master-data-page__toggle" for="master-data-show-inactive-categories">
                      <p-checkbox
                        inputId="master-data-show-inactive-categories"
                        [ngModel]="showInactiveCategories()"
                        (ngModelChange)="toggleShowInactiveCategories()"
                        [binary]="true"
                      />
                      Show inactive
                    </label>
                  </div>
                </ng-template>

                <p-iconfield class="master-data-page__search">
                  <p-inputicon styleClass="pi pi-search" />
                  <input
                    pInputText
                    placeholder="Search categories..."
                    [ngModel]="categorySearch()"
                    (ngModelChange)="onCategorySearchChange($event)"
                    [ngModelOptions]="{ standalone: true }"
                  />
                </p-iconfield>

                <p-table [value]="categories()" dataKey="id" [rowHover]="true" styleClass="inventory-table">
                  <ng-template #header>
                    <tr>
                      <th>Code</th>
                      <th>Name (EN)</th>
                      <th>Name (AR)</th>
                      <th>Status</th>
                      <th class="master-data-page__actions-col">Actions</th>
                    </tr>
                  </ng-template>
                  <ng-template #body let-category>
                    <tr>
                      <td class="master-data-page__code">{{ category.code }}</td>
                      <td>{{ category.name }}</td>
                      <td class="master-data-page__arabic gl-rtl-field">{{ category.arabicName || '—' }}</td>
                      <td>
                        <p-tag [severity]="category.isActive ? 'success' : 'secondary'" [value]="category.isActive ? 'Active' : 'Inactive'" />
                      </td>
                      <td class="master-data-page__actions-col">
                        @if (permissionService.hasPermission('inventory:item-categories:write')) {
                          <p-button severity="secondary" [text]="true" icon="pi pi-pencil" (onClick)="startEditCategory(category)" />
                          <p-button
                            severity="secondary"
                            [text]="true"
                            [label]="category.isActive ? 'Deactivate' : 'Activate'"
                            (onClick)="toggleCategoryActive(category)"
                          />
                        }
                      </td>
                    </tr>
                  </ng-template>
                  <ng-template #emptymessage>
                    <tr>
                      <td colspan="5">
                        <div class="master-data-page__empty">
                          <span class="inventory-empty__icon"><i class="pi pi-tag" aria-hidden="true"></i></span>
                          <p class="inventory-empty__title">No categories yet</p>
                          <p class="inventory-empty__subtitle">Add your first item category using the 'New Category' button above.</p>
                        </div>
                      </td>
                    </tr>
                  </ng-template>
                </p-table>
              </p-card>
            </p-tabpanel>

            <p-tabpanel value="uom">
              <div class="master-data-page__actions">
                @if (permissionService.hasPermission('inventory:units-of-measure:write')) {
                  <p-button icon="pi pi-plus" label="New Unit of Measure" (onClick)="openNewUomDialog()" />
                }
              </div>

              <p-dialog
                [(visible)]="uomDialogVisible"
                (onHide)="cancelEditUom()"
                [modal]="true"
                [style]="{ width: '28rem' }"
                [header]="editingUomId() ? 'Edit Unit of Measure' : 'New Unit of Measure'"
              >
                <p class="master-data-page__hint">
                  Units of measure define how item quantities are counted and stocked.
                </p>
                <form [formGroup]="uomForm" (ngSubmit)="saveUom()" class="master-data-page__form">
                  @if (!editingUomId()) {
                    <label class="master-data-page__field">
                      Code <span class="master-data-page__required" aria-hidden="true">*</span>
                      <input pInputText formControlName="code" placeholder="e.g. BOX" />
                    </label>
                  }
                  <label class="master-data-page__field">
                    Name (English) <span class="master-data-page__required" aria-hidden="true">*</span>
                    <input pInputText formControlName="name" placeholder="Box" />
                  </label>
                  <label class="master-data-page__field">
                    Name (Arabic)
                    <input pInputText formControlName="arabicName" class="gl-rtl-field" placeholder="صندوق" />
                  </label>

                  <div class="master-data-page__form-actions">
                    @if (editingUomId()) {
                      <p-button severity="secondary" [text]="true" label="Cancel" (onClick)="uomDialogVisible.set(false)" />
                    }
                    <p-button
                      type="submit"
                      [loading]="creatingUom()"
                      [disabled]="uomForm.invalid"
                      [label]="editingUomId() ? 'Save Changes' : 'Add UOM'"
                    />
                  </div>
                </form>
              </p-dialog>

              <p-card>
                <ng-template #header>
                  <div class="master-data-page__card-header">
                    <span class="master-data-page__card-title">Units of Measure</span>
                    <label class="master-data-page__toggle" for="master-data-show-inactive-uom">
                      <p-checkbox
                        inputId="master-data-show-inactive-uom"
                        [ngModel]="showInactiveUom()"
                        (ngModelChange)="toggleShowInactiveUom()"
                        [binary]="true"
                      />
                      Show inactive
                    </label>
                  </div>
                </ng-template>

                <p-iconfield class="master-data-page__search">
                  <p-inputicon styleClass="pi pi-search" />
                  <input
                    pInputText
                    placeholder="Search units of measure..."
                    [ngModel]="uomSearch()"
                    (ngModelChange)="onUomSearchChange($event)"
                    [ngModelOptions]="{ standalone: true }"
                  />
                </p-iconfield>

                <p-table [value]="unitsOfMeasure()" dataKey="id" [rowHover]="true" styleClass="inventory-table">
                  <ng-template #header>
                    <tr>
                      <th>Code</th>
                      <th>Name (EN)</th>
                      <th>Name (AR)</th>
                      <th>Status</th>
                      <th class="master-data-page__actions-col">Actions</th>
                    </tr>
                  </ng-template>
                  <ng-template #body let-uom>
                    <tr>
                      <td class="master-data-page__code">{{ uom.code }}</td>
                      <td>{{ uom.name }}</td>
                      <td class="master-data-page__arabic gl-rtl-field">{{ uom.arabicName || '—' }}</td>
                      <td>
                        <p-tag [severity]="uom.isActive ? 'success' : 'secondary'" [value]="uom.isActive ? 'Active' : 'Inactive'" />
                      </td>
                      <td class="master-data-page__actions-col">
                        @if (permissionService.hasPermission('inventory:units-of-measure:write')) {
                          <p-button severity="secondary" [text]="true" icon="pi pi-pencil" (onClick)="startEditUom(uom)" />
                          <p-button
                            severity="secondary"
                            [text]="true"
                            [label]="uom.isActive ? 'Deactivate' : 'Activate'"
                            (onClick)="toggleUomActive(uom)"
                          />
                        }
                      </td>
                    </tr>
                  </ng-template>
                  <ng-template #emptymessage>
                    <tr>
                      <td colspan="5">
                        <div class="master-data-page__empty">
                          <span class="inventory-empty__icon"><i class="pi pi-box" aria-hidden="true"></i></span>
                          <p class="inventory-empty__title">No units of measure yet</p>
                          <p class="inventory-empty__subtitle">Add your first UOM using the 'New Unit of Measure' button above.</p>
                        </div>
                      </td>
                    </tr>
                  </ng-template>
                </p-table>
              </p-card>
            </p-tabpanel>

            <p-tabpanel value="tags">
              <div class="master-data-page__actions">
                @if (permissionService.hasPermission('inventory:item-tags:write')) {
                  <p-button icon="pi pi-plus" label="New Tag" (onClick)="openNewTagDialog()" />
                }
              </div>

              <p-dialog
                [(visible)]="tagDialogVisible"
                (onHide)="cancelEditTag()"
                [modal]="true"
                [style]="{ width: '28rem' }"
                [header]="editingTagId() ? 'Edit Tag' : 'New Tag'"
              >
                <p class="master-data-page__hint">
                  Tags are optional, multi-value labels (e.g. "Cold Chain", "High Value") to make items easier
                  to search and filter -- independent of the mandatory item category.
                </p>
                <form [formGroup]="tagForm" (ngSubmit)="saveTag()" class="master-data-page__form">
                  <label class="master-data-page__field">
                    Name <span class="master-data-page__required" aria-hidden="true">*</span>
                    <input pInputText formControlName="name" placeholder="e.g. Cold Chain" />
                  </label>

                  <div class="master-data-page__form-actions">
                    @if (editingTagId()) {
                      <p-button severity="secondary" [text]="true" label="Cancel" (onClick)="tagDialogVisible.set(false)" />
                    }
                    <p-button
                      type="submit"
                      [loading]="creatingTag()"
                      [disabled]="tagForm.invalid"
                      [label]="editingTagId() ? 'Save Changes' : 'Add Tag'"
                    />
                  </div>
                </form>
              </p-dialog>

              <p-card>
                <ng-template #header>
                  <div class="master-data-page__card-header">
                    <span class="master-data-page__card-title">Tags</span>
                    <label class="master-data-page__toggle" for="master-data-show-inactive-tags">
                      <p-checkbox
                        inputId="master-data-show-inactive-tags"
                        [ngModel]="showInactiveTags()"
                        (ngModelChange)="toggleShowInactiveTags()"
                        [binary]="true"
                      />
                      Show inactive
                    </label>
                  </div>
                </ng-template>

                <p-iconfield class="master-data-page__search">
                  <p-inputicon styleClass="pi pi-search" />
                  <input
                    pInputText
                    placeholder="Search tags..."
                    [ngModel]="tagSearch()"
                    (ngModelChange)="onTagSearchChange($event)"
                    [ngModelOptions]="{ standalone: true }"
                  />
                </p-iconfield>

                <p-table [value]="tags()" dataKey="id" [rowHover]="true" styleClass="inventory-table">
                  <ng-template #header>
                    <tr>
                      <th>Name</th>
                      <th>Status</th>
                      <th class="master-data-page__actions-col">Actions</th>
                    </tr>
                  </ng-template>
                  <ng-template #body let-tag>
                    <tr>
                      <td>{{ tag.name }}</td>
                      <td>
                        <p-tag [severity]="tag.isActive ? 'success' : 'secondary'" [value]="tag.isActive ? 'Active' : 'Inactive'" />
                      </td>
                      <td class="master-data-page__actions-col">
                        @if (permissionService.hasPermission('inventory:item-tags:write')) {
                          <p-button severity="secondary" [text]="true" icon="pi pi-pencil" (onClick)="startEditTag(tag)" />
                          <p-button
                            severity="secondary"
                            [text]="true"
                            [label]="tag.isActive ? 'Deactivate' : 'Activate'"
                            (onClick)="toggleTagActive(tag)"
                          />
                        }
                      </td>
                    </tr>
                  </ng-template>
                  <ng-template #emptymessage>
                    <tr>
                      <td colspan="3">
                        <div class="master-data-page__empty">
                          <span class="inventory-empty__icon"><i class="pi pi-tags" aria-hidden="true"></i></span>
                          <p class="inventory-empty__title">No tags yet</p>
                          <p class="inventory-empty__subtitle">Add your first item tag using the 'New Tag' button above.</p>
                        </div>
                      </td>
                    </tr>
                  </ng-template>
                </p-table>
              </p-card>
            </p-tabpanel>
          </p-tabpanels>
        </p-tabs>
      </div>
    </gl-app-shell-layout>
  `,
  styleUrl: './item-master-data.page.scss',
})
export class ItemMasterDataPage {
  private readonly itemService = inject(ItemService);
  private readonly toastService = inject(ToastService);
  private readonly confirmDialogService = inject(ConfirmDialogService);
  private readonly formBuilder = inject(FormBuilder);
  protected readonly permissionService = inject(PermissionService);

  protected readonly activeTab = signal<MasterDataTab>('categories');

  protected readonly categories = signal<ItemCategory[]>([]);
  protected readonly unitsOfMeasure = signal<UnitOfMeasure[]>([]);
  protected readonly tags = signal<ItemTag[]>([]);
  protected readonly creatingCategory = signal(false);
  protected readonly creatingUom = signal(false);
  protected readonly creatingTag = signal(false);
  protected readonly showInactiveCategories = signal(false);
  protected readonly showInactiveUom = signal(false);
  protected readonly showInactiveTags = signal(false);
  protected readonly categorySearch = signal('');
  protected readonly uomSearch = signal('');
  protected readonly tagSearch = signal('');
  protected readonly editingCategoryId = signal<string | null>(null);
  protected readonly editingUomId = signal<string | null>(null);
  protected readonly editingTagId = signal<string | null>(null);
  protected readonly categoryDialogVisible = signal(false);
  protected readonly uomDialogVisible = signal(false);
  protected readonly tagDialogVisible = signal(false);

  private readonly categorySearchChanged = new Subject<string>();
  private readonly uomSearchChanged = new Subject<string>();
  private readonly tagSearchChanged = new Subject<string>();

  protected readonly categoryForm = this.formBuilder.nonNullable.group({
    code: ['', Validators.required],
    name: ['', Validators.required],
    arabicName: [''],
  });

  protected readonly uomForm = this.formBuilder.nonNullable.group({
    code: ['', Validators.required],
    name: ['', Validators.required],
    arabicName: [''],
  });

  protected readonly tagForm = this.formBuilder.nonNullable.group({
    name: ['', Validators.required],
  });

  constructor() {
    this.loadCategories();
    this.loadUnitsOfMeasure();
    this.loadTags();

    this.categorySearchChanged.pipe(debounceTime(300)).subscribe((search) => {
      this.categorySearch.set(search);
      this.loadCategories();
    });

    this.uomSearchChanged.pipe(debounceTime(300)).subscribe((search) => {
      this.uomSearch.set(search);
      this.loadUnitsOfMeasure();
    });

    this.tagSearchChanged.pipe(debounceTime(300)).subscribe((search) => {
      this.tagSearch.set(search);
      this.loadTags();
    });
  }

  protected onCategorySearchChange(search: string): void {
    this.categorySearchChanged.next(search);
  }

  protected onUomSearchChange(search: string): void {
    this.uomSearchChanged.next(search);
  }

  protected onTagSearchChange(search: string): void {
    this.tagSearchChanged.next(search);
  }

  protected openNewCategoryDialog(): void {
    this.cancelEditCategory();
    this.categoryDialogVisible.set(true);
  }

  protected startEditCategory(category: ItemCategory): void {
    this.editingCategoryId.set(category.id);
    this.categoryForm.patchValue({ code: category.code, name: category.name, arabicName: category.arabicName ?? '' });
    this.categoryDialogVisible.set(true);
  }

  protected cancelEditCategory(): void {
    this.editingCategoryId.set(null);
    this.categoryForm.reset();
  }

  protected openNewUomDialog(): void {
    this.cancelEditUom();
    this.uomDialogVisible.set(true);
  }

  protected startEditUom(uom: UnitOfMeasure): void {
    this.editingUomId.set(uom.id);
    this.uomForm.patchValue({ code: uom.code, name: uom.name, arabicName: uom.arabicName ?? '' });
    this.uomDialogVisible.set(true);
  }

  protected cancelEditUom(): void {
    this.editingUomId.set(null);
    this.uomForm.reset();
  }

  protected openNewTagDialog(): void {
    this.cancelEditTag();
    this.tagDialogVisible.set(true);
  }

  protected startEditTag(tag: ItemTag): void {
    this.editingTagId.set(tag.id);
    this.tagForm.patchValue({ name: tag.name });
    this.tagDialogVisible.set(true);
  }

  protected cancelEditTag(): void {
    this.editingTagId.set(null);
    this.tagForm.reset();
  }

  protected saveCategory(): void {
    if (this.categoryForm.invalid) {
      return;
    }

    const value = this.categoryForm.getRawValue();
    const editingId = this.editingCategoryId();
    this.creatingCategory.set(true);

    const request$: Observable<unknown> = editingId
      ? this.itemService.updateCategory(editingId, { name: value.name, arabicName: value.arabicName || null })
      : this.itemService.createCategory(
          { code: value.code, name: value.name, arabicName: value.arabicName || null },
          crypto.randomUUID(),
        );

    request$.subscribe({
      next: () => {
        this.toastService.success(editingId ? 'Category updated.' : 'Category created.');
        this.categoryForm.reset();
        this.editingCategoryId.set(null);
        this.creatingCategory.set(false);
        this.categoryDialogVisible.set(false);
        this.loadCategories();
      },
      error: () => {
        this.toastService.error(editingId ? 'Failed to update category.' : 'Failed to create category.');
        this.creatingCategory.set(false);
      },
    });
  }

  protected saveUom(): void {
    if (this.uomForm.invalid) {
      return;
    }

    const value = this.uomForm.getRawValue();
    const editingId = this.editingUomId();
    this.creatingUom.set(true);

    const request$: Observable<unknown> = editingId
      ? this.itemService.updateUnitOfMeasure(editingId, { name: value.name, arabicName: value.arabicName || null })
      : this.itemService.createUnitOfMeasure(
          { code: value.code, name: value.name, arabicName: value.arabicName || null },
          crypto.randomUUID(),
        );

    request$.subscribe({
      next: () => {
        this.toastService.success(editingId ? 'Unit of measure updated.' : 'Unit of measure created.');
        this.uomForm.reset();
        this.editingUomId.set(null);
        this.creatingUom.set(false);
        this.uomDialogVisible.set(false);
        this.loadUnitsOfMeasure();
      },
      error: () => {
        this.toastService.error(editingId ? 'Failed to update unit of measure.' : 'Failed to create unit of measure.');
        this.creatingUom.set(false);
      },
    });
  }

  protected saveTag(): void {
    if (this.tagForm.invalid) {
      return;
    }

    const value = this.tagForm.getRawValue();
    const editingId = this.editingTagId();
    this.creatingTag.set(true);

    const request$: Observable<unknown> = editingId
      ? this.itemService.updateTag(editingId, { name: value.name })
      : this.itemService.createTag({ name: value.name }, crypto.randomUUID());

    request$.subscribe({
      next: () => {
        this.toastService.success(editingId ? 'Tag updated.' : 'Tag created.');
        this.tagForm.reset();
        this.editingTagId.set(null);
        this.creatingTag.set(false);
        this.tagDialogVisible.set(false);
        this.loadTags();
      },
      error: () => {
        this.toastService.error(editingId ? 'Failed to update tag.' : 'Failed to create tag.');
        this.creatingTag.set(false);
      },
    });
  }

  protected toggleShowInactiveCategories(): void {
    this.showInactiveCategories.update((value) => !value);
    this.loadCategories();
  }

  protected toggleShowInactiveUom(): void {
    this.showInactiveUom.update((value) => !value);
    this.loadUnitsOfMeasure();
  }

  protected toggleShowInactiveTags(): void {
    this.showInactiveTags.update((value) => !value);
    this.loadTags();
  }

  protected async toggleCategoryActive(category: ItemCategory): Promise<void> {
    const nextActive = !category.isActive;

    if (!nextActive) {
      const confirmed = await this.confirmDialogService.confirm({
        title: 'Deactivate category',
        message: `Deactivate "${category.name}"? It will no longer appear when creating or editing items.`,
        confirmLabel: 'Deactivate',
        variant: 'danger',
      });

      if (!confirmed) {
        return;
      }
    }

    this.itemService.setCategoryActive(category.id, nextActive).subscribe({
      next: () => {
        this.toastService.success(nextActive ? 'Category activated.' : 'Category deactivated.');
        this.loadCategories();
      },
      error: () => this.toastService.error('Failed to update category status.'),
    });
  }

  protected async toggleUomActive(uom: UnitOfMeasure): Promise<void> {
    const nextActive = !uom.isActive;

    if (!nextActive) {
      const confirmed = await this.confirmDialogService.confirm({
        title: 'Deactivate unit of measure',
        message: `Deactivate "${uom.name}"? It will no longer appear when creating or editing items.`,
        confirmLabel: 'Deactivate',
        variant: 'danger',
      });

      if (!confirmed) {
        return;
      }
    }

    this.itemService.setUnitOfMeasureActive(uom.id, nextActive).subscribe({
      next: () => {
        this.toastService.success(nextActive ? 'Unit of measure activated.' : 'Unit of measure deactivated.');
        this.loadUnitsOfMeasure();
      },
      error: () => this.toastService.error('Failed to update unit of measure status.'),
    });
  }

  protected async toggleTagActive(tag: ItemTag): Promise<void> {
    const nextActive = !tag.isActive;

    if (!nextActive) {
      const confirmed = await this.confirmDialogService.confirm({
        title: 'Deactivate tag',
        message: `Deactivate "${tag.name}"? It will no longer appear when tagging items.`,
        confirmLabel: 'Deactivate',
        variant: 'danger',
      });

      if (!confirmed) {
        return;
      }
    }

    this.itemService.setTagActive(tag.id, nextActive).subscribe({
      next: () => {
        this.toastService.success(nextActive ? 'Tag activated.' : 'Tag deactivated.');
        this.loadTags();
      },
      error: () => this.toastService.error('Failed to update tag status.'),
    });
  }

  private loadCategories(): void {
    this.itemService
      .listCategories(this.showInactiveCategories(), this.categorySearch() || null)
      .subscribe((categories) => this.categories.set(categories));
  }

  private loadUnitsOfMeasure(): void {
    this.itemService
      .listUnitsOfMeasure(this.showInactiveUom(), this.uomSearch() || null)
      .subscribe((uoms) => this.unitsOfMeasure.set(uoms));
  }

  private loadTags(): void {
    this.itemService
      .listTags(this.showInactiveTags(), this.tagSearch() || null)
      .subscribe((tags) => this.tags.set(tags));
  }
}
