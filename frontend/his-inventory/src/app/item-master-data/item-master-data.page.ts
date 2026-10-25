import { ChangeDetectionStrategy, Component, computed, inject, signal } from '@angular/core';
import { FormBuilder, FormsModule, ReactiveFormsModule, Validators } from '@angular/forms';
import { Observable, Subject, debounceTime } from 'rxjs';
import {
  ConfirmDialogService, DataTableCellDirective, DataTableComponent, DataTableFiltersDirective, PermissionService, ToastService,
  type DataTableColumn, type DataTableRowAction,
} from '@greenland/his-shared';
import { TranslateService, TranslatePipe } from '@ngx-translate/core';
import { ButtonModule } from 'primeng/button';
import { CheckboxModule } from 'primeng/checkbox';
import { IconFieldModule } from 'primeng/iconfield';
import { InputIconModule } from 'primeng/inputicon';
import { InputTextModule } from 'primeng/inputtext';
import { TabsModule } from 'primeng/tabs';
import { TagModule } from 'primeng/tag';
import { InventoryFormDialogComponent } from '../shared/inventory-form-dialog.component';
import { InventoryPageComponent } from '../shared/inventory-page.component';
import { ItemCategory, ItemTag, UnitOfMeasure } from '../items/item.models';
import { ItemService } from '../items/item.service';

type MasterDataTab = 'categories' | 'uom' | 'tags';

@Component({
  selector: 'his-inventory-item-master-data-page',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [
    FormsModule,
    ReactiveFormsModule,
    InventoryPageComponent,
    InventoryFormDialogComponent,
    ButtonModule,
    CheckboxModule,
    DataTableCellDirective,
    DataTableComponent,
    DataTableFiltersDirective,
    IconFieldModule,
    InputIconModule,
    InputTextModule,
    TabsModule,
    TagModule,
    TranslatePipe,
  ],
  template: `
    <his-inventory-page [title]="'itemMasterData.title' | translate"
      [subtitle]="'itemMasterData.subtitle' | translate"
    >

        <p-tabs [value]="activeTab()" (valueChange)="activeTab.set($any($event))">
          <p-tablist>
            <p-tab value="categories">{{ 'itemMasterData.tabCategories' | translate }}</p-tab>
            <p-tab value="uom">{{ 'itemMasterData.tabUom' | translate }}</p-tab>
            <p-tab value="tags">{{ 'itemMasterData.tabTags' | translate }}</p-tab>
          </p-tablist>

          <p-tabpanels>
            <p-tabpanel value="categories">
              <div class="master-data-page__actions">
                @if (permissionService.hasPermission('inventory:item-categories:write')) {
                  <p-button icon="pi pi-plus" [label]="'itemMasterData.newCategory' | translate" (onClick)="openNewCategoryDialog()" />
                }
              </div>

              <his-inventory-form-dialog
                [(visible)]="categoryDialogVisible"
                [header]="(editingCategoryId() ? 'itemMasterData.editCategory' : 'itemMasterData.newCategory') | translate"
                [saving]="creatingCategory()"
                [submitDisabled]="categoryForm.invalid"
                [submitLabel]="(editingCategoryId() ? 'suppliers.list.saveChanges' : 'itemMasterData.addCategory') | translate"
                (submitted)="saveCategory()"
                (cancelled)="cancelEditCategory()"
              >
                <p class="master-data-page__hint">
                  {{ 'itemMasterData.categoryDialogHint' | translate }}
                </p>
                <div [formGroup]="categoryForm" class="master-data-page__form">
                  @if (!editingCategoryId()) {
                    <label class="inventory-field">
                      {{ 'common.code' | translate }} <span class="master-data-page__required" aria-hidden="true">*</span>
                      <input pInputText formControlName="code" [placeholder]="'itemMasterData.categoryCodePlaceholder' | translate" />
                    </label>
                  }
                  <label class="inventory-field">
                    {{ 'items.form.nameEnLabel' | translate }} <span class="master-data-page__required" aria-hidden="true">*</span>
                    <input pInputText formControlName="name" [placeholder]="'itemMasterData.categoryNamePlaceholder' | translate" />
                  </label>
                  <label class="inventory-field">
                    {{ 'items.form.nameArLabel' | translate }}
                    <input pInputText formControlName="arabicName" class="gl-rtl-field" placeholder="مستلزمات جراحية" />
                  </label>
                </div>
              </his-inventory-form-dialog>

              <gl-data-table
                [items]="categories()"
                [columns]="categoryColumns()"
                [lazy]="false"
                [rowKey]="'id'"
                [title]="'itemMasterData.tabCategories' | translate"
                [searchable]="true"
                [search]="categorySearch()"
                (searchChange)="onCategorySearchChange($event)"
                [showFiltersButton]="true"
                [activeFilterSummary]="categoryFilterSummary()"
                (clearFilters)="showInactiveCategories.set(false); loadCategories()"
                [rowActions]="categoryRowActions()"
              >
                <ng-template glFilters>
                  <label class="inventory-checkbox" for="master-data-show-inactive-categories">
                    <p-checkbox
                      inputId="master-data-show-inactive-categories"
                      [ngModel]="showInactiveCategories()"
                      (ngModelChange)="toggleShowInactiveCategories()"
                      [binary]="true"
                    />
                    {{ 'suppliers.list.showInactive' | translate }}
                  </label>
                </ng-template>
                <ng-template glCell="arabicName" let-category>
                  <span class="gl-rtl-field">{{ category.arabicName || '—' }}</span>
                </ng-template>
                <ng-template glCell="status" let-category>
                  <p-tag
                    [severity]="category.isActive ? 'success' : 'secondary'"
                    [value]="category.isActive ? ('common.active' | translate) : ('common.inactive' | translate)"
                  />
                </ng-template>
              </gl-data-table>
            </p-tabpanel>

            <p-tabpanel value="uom">
              <div class="master-data-page__actions">
                @if (permissionService.hasPermission('inventory:units-of-measure:write')) {
                  <p-button icon="pi pi-plus" [label]="'itemMasterData.newUom' | translate" (onClick)="openNewUomDialog()" />
                }
              </div>

              <his-inventory-form-dialog
                [(visible)]="uomDialogVisible"
                [header]="(editingUomId() ? 'itemMasterData.editUom' : 'itemMasterData.newUom') | translate"
                [saving]="creatingUom()"
                [submitDisabled]="uomForm.invalid"
                [submitLabel]="(editingUomId() ? 'suppliers.list.saveChanges' : 'itemMasterData.addUom') | translate"
                (submitted)="saveUom()"
                (cancelled)="cancelEditUom()"
              >
                <p class="master-data-page__hint">
                  {{ 'itemMasterData.uomDialogHint' | translate }}
                </p>
                <div [formGroup]="uomForm" class="master-data-page__form">
                  @if (!editingUomId()) {
                    <label class="inventory-field">
                      {{ 'common.code' | translate }} <span class="master-data-page__required" aria-hidden="true">*</span>
                      <input pInputText formControlName="code" [placeholder]="'itemMasterData.uomCodePlaceholder' | translate" />
                    </label>
                  }
                  <label class="inventory-field">
                    {{ 'items.form.nameEnLabel' | translate }} <span class="master-data-page__required" aria-hidden="true">*</span>
                    <input pInputText formControlName="name" [placeholder]="'itemMasterData.uomNamePlaceholder' | translate" />
                  </label>
                  <label class="inventory-field">
                    {{ 'items.form.nameArLabel' | translate }}
                    <input pInputText formControlName="arabicName" class="gl-rtl-field" placeholder="صندوق" />
                  </label>
                </div>
              </his-inventory-form-dialog>

              <gl-data-table
                [items]="unitsOfMeasure()"
                [columns]="uomColumns()"
                [lazy]="false"
                [rowKey]="'id'"
                [title]="'itemMasterData.tabUom' | translate"
                [searchable]="true"
                [search]="uomSearch()"
                (searchChange)="onUomSearchChange($event)"
                [showFiltersButton]="true"
                [activeFilterSummary]="uomFilterSummary()"
                (clearFilters)="showInactiveUom.set(false); loadUnitsOfMeasure()"
                [rowActions]="uomRowActions()"
              >
                <ng-template glFilters>
                  <label class="inventory-checkbox" for="master-data-show-inactive-uom">
                    <p-checkbox
                      inputId="master-data-show-inactive-uom"
                      [ngModel]="showInactiveUom()"
                      (ngModelChange)="toggleShowInactiveUom()"
                      [binary]="true"
                    />
                    {{ 'suppliers.list.showInactive' | translate }}
                  </label>
                </ng-template>
                <ng-template glCell="arabicName" let-uom>
                  <span class="gl-rtl-field">{{ uom.arabicName || '—' }}</span>
                </ng-template>
                <ng-template glCell="status" let-uom>
                  <p-tag
                    [severity]="uom.isActive ? 'success' : 'secondary'"
                    [value]="uom.isActive ? ('common.active' | translate) : ('common.inactive' | translate)"
                  />
                </ng-template>
              </gl-data-table>
            </p-tabpanel>

            <p-tabpanel value="tags">
              <div class="master-data-page__actions">
                @if (permissionService.hasPermission('inventory:item-tags:write')) {
                  <p-button icon="pi pi-plus" [label]="'itemMasterData.newTag' | translate" (onClick)="openNewTagDialog()" />
                }
              </div>

              <his-inventory-form-dialog
                [(visible)]="tagDialogVisible"
                [header]="(editingTagId() ? 'itemMasterData.editTag' : 'itemMasterData.newTag') | translate"
                [saving]="creatingTag()"
                [submitDisabled]="tagForm.invalid"
                [submitLabel]="(editingTagId() ? 'suppliers.list.saveChanges' : 'itemMasterData.addTag') | translate"
                (submitted)="saveTag()"
                (cancelled)="cancelEditTag()"
              >
                <p class="master-data-page__hint">
                  {{ 'itemMasterData.tagDialogHint' | translate }}
                </p>
                <div [formGroup]="tagForm" class="master-data-page__form">
                  <label class="inventory-field">
                    {{ 'common.name' | translate }} <span class="master-data-page__required" aria-hidden="true">*</span>
                    <input pInputText formControlName="name" [placeholder]="'itemMasterData.tagNamePlaceholder' | translate" />
                  </label>

                  <label class="inventory-field">
                    {{ 'common.arabicName' | translate }}
                    <input pInputText formControlName="arabicName" class="gl-rtl-field" placeholder="مستلزمات جراحية" />
                  </label>
                </div>
              </his-inventory-form-dialog>

              <gl-data-table
                [items]="tags()"
                [columns]="tagColumns()"
                [lazy]="false"
                [rowKey]="'id'"
                [title]="'itemMasterData.tabTags' | translate"
                [searchable]="true"
                [search]="tagSearch()"
                (searchChange)="onTagSearchChange($event)"
                [showFiltersButton]="true"
                [activeFilterSummary]="tagFilterSummary()"
                (clearFilters)="showInactiveTags.set(false); loadTags()"
                [rowActions]="tagRowActions()"
              >
                <ng-template glFilters>
                  <label class="inventory-checkbox" for="master-data-show-inactive-tags">
                    <p-checkbox
                      inputId="master-data-show-inactive-tags"
                      [ngModel]="showInactiveTags()"
                      (ngModelChange)="toggleShowInactiveTags()"
                      [binary]="true"
                    />
                    {{ 'suppliers.list.showInactive' | translate }}
                  </label>
                </ng-template>
                <ng-template glCell="arabicName" let-tag>
                  <span class="gl-rtl-field">{{ tag.arabicName || '—' }}</span>
                </ng-template>
                <ng-template glCell="status" let-tag>
                  <p-tag
                    [severity]="tag.isActive ? 'success' : 'secondary'"
                    [value]="tag.isActive ? ('common.active' | translate) : ('common.inactive' | translate)"
                  />
                </ng-template>
              </gl-data-table>
            </p-tabpanel>
          </p-tabpanels>
        </p-tabs>
      </his-inventory-page>
  `,
  styleUrl: './item-master-data.page.scss',
})
export class ItemMasterDataPage {
  private readonly itemService = inject(ItemService);
  private readonly toastService = inject(ToastService);
  private readonly confirmDialogService = inject(ConfirmDialogService);
  private readonly formBuilder = inject(FormBuilder);
  private readonly translate = inject(TranslateService);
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

  protected readonly categoryColumns = computed<DataTableColumn<ItemCategory>[]>(() => {
    this.translate.currentLang();
    return [
      { key: 'code', header: this.translate.instant('common.code'), alwaysVisible: true },
      { key: 'name', header: this.translate.instant('itemMasterData.nameEn') },
      { key: 'arabicName', header: this.translate.instant('itemMasterData.nameAr') },
      { key: 'status', header: this.translate.instant('common.status'), exportable: false },
    ];
  });

  protected readonly uomColumns = computed<DataTableColumn<UnitOfMeasure>[]>(() => {
    this.translate.currentLang();
    return [
      { key: 'code', header: this.translate.instant('common.code'), alwaysVisible: true },
      { key: 'name', header: this.translate.instant('itemMasterData.nameEn') },
      { key: 'arabicName', header: this.translate.instant('itemMasterData.nameAr') },
      { key: 'status', header: this.translate.instant('common.status'), exportable: false },
    ];
  });

  protected readonly tagColumns = computed<DataTableColumn<ItemTag>[]>(() => {
    this.translate.currentLang();
    return [
      { key: 'name', header: this.translate.instant('common.name'), alwaysVisible: true },
      { key: 'arabicName', header: this.translate.instant('common.arabicName') },
      { key: 'status', header: this.translate.instant('common.status'), exportable: false },
    ];
  });

  protected readonly categoryFilterSummary = computed(() =>
    this.showInactiveCategories() ? [this.translate.instant('suppliers.list.showInactive')] : []);

  protected readonly uomFilterSummary = computed(() =>
    this.showInactiveUom() ? [this.translate.instant('suppliers.list.showInactive')] : []);

  protected readonly tagFilterSummary = computed(() =>
    this.showInactiveTags() ? [this.translate.instant('suppliers.list.showInactive')] : []);

  protected readonly categoryRowActions = computed<DataTableRowAction<ItemCategory>[]>(() => {
    this.translate.currentLang();
    const canManage = this.permissionService.hasPermission('inventory:item-categories:write');
    return [
      { icon: 'pi pi-pencil', label: this.translate.instant('common.edit'), visible: () => canManage, onClick: (row) => this.startEditCategory(row) },
      {
        icon: 'pi pi-ban',
        label: this.translate.instant('items.form.deactivate'),
        visible: (row) => canManage && row.isActive,
        onClick: (row) => this.toggleCategoryActive(row),
      },
      {
        icon: 'pi pi-check',
        label: this.translate.instant('items.form.activate'),
        visible: (row) => canManage && !row.isActive,
        onClick: (row) => this.toggleCategoryActive(row),
      },
    ];
  });

  protected readonly uomRowActions = computed<DataTableRowAction<UnitOfMeasure>[]>(() => {
    this.translate.currentLang();
    const canManage = this.permissionService.hasPermission('inventory:units-of-measure:write');
    return [
      { icon: 'pi pi-pencil', label: this.translate.instant('common.edit'), visible: () => canManage, onClick: (row) => this.startEditUom(row) },
      {
        icon: 'pi pi-ban',
        label: this.translate.instant('items.form.deactivate'),
        visible: (row) => canManage && row.isActive,
        onClick: (row) => this.toggleUomActive(row),
      },
      {
        icon: 'pi pi-check',
        label: this.translate.instant('items.form.activate'),
        visible: (row) => canManage && !row.isActive,
        onClick: (row) => this.toggleUomActive(row),
      },
    ];
  });

  protected readonly tagRowActions = computed<DataTableRowAction<ItemTag>[]>(() => {
    this.translate.currentLang();
    const canManage = this.permissionService.hasPermission('inventory:item-tags:write');
    return [
      { icon: 'pi pi-pencil', label: this.translate.instant('common.edit'), visible: () => canManage, onClick: (row) => this.startEditTag(row) },
      {
        icon: 'pi pi-ban',
        label: this.translate.instant('items.form.deactivate'),
        visible: (row) => canManage && row.isActive,
        onClick: (row) => this.toggleTagActive(row),
      },
      {
        icon: 'pi pi-check',
        label: this.translate.instant('items.form.activate'),
        visible: (row) => canManage && !row.isActive,
        onClick: (row) => this.toggleTagActive(row),
      },
    ];
  });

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
    arabicName: [''],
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
    this.tagForm.patchValue({ name: tag.name, arabicName: tag.arabicName ?? '' });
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
        this.toastService.success(this.translate.instant(editingId ? 'itemMasterData.categoryUpdatedToast' : 'itemMasterData.categoryCreatedToast'));
        this.categoryForm.reset();
        this.editingCategoryId.set(null);
        this.creatingCategory.set(false);
        this.categoryDialogVisible.set(false);
        this.loadCategories();
      },
      error: () => {
        this.toastService.error(this.translate.instant(editingId ? 'itemMasterData.categoryUpdateError' : 'itemMasterData.categoryCreateError'));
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
        this.toastService.success(this.translate.instant(editingId ? 'itemMasterData.uomUpdatedToast' : 'itemMasterData.uomCreatedToast'));
        this.uomForm.reset();
        this.editingUomId.set(null);
        this.creatingUom.set(false);
        this.uomDialogVisible.set(false);
        this.loadUnitsOfMeasure();
      },
      error: () => {
        this.toastService.error(this.translate.instant(editingId ? 'itemMasterData.uomUpdateError' : 'itemMasterData.uomCreateError'));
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
      ? this.itemService.updateTag(editingId, { name: value.name, arabicName: value.arabicName || null })
      : this.itemService.createTag({ name: value.name, arabicName: value.arabicName || null }, crypto.randomUUID());

    request$.subscribe({
      next: () => {
        this.toastService.success(this.translate.instant(editingId ? 'itemMasterData.tagUpdatedToast' : 'itemMasterData.tagCreatedToast'));
        this.tagForm.reset();
        this.editingTagId.set(null);
        this.creatingTag.set(false);
        this.tagDialogVisible.set(false);
        this.loadTags();
      },
      error: () => {
        this.toastService.error(this.translate.instant(editingId ? 'itemMasterData.tagUpdateError' : 'itemMasterData.tagCreateError'));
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
        title: this.translate.instant('itemMasterData.deactivateCategoryTitle'),
        message: `${this.translate.instant('suppliers.list.deactivateConfirmMessagePrefix')} "${category.name}"? ${this.translate.instant('itemMasterData.deactivateItemsMessageSuffix')}`,
        confirmLabel: this.translate.instant('items.form.deactivate'),
        variant: 'danger',
      });

      if (!confirmed) {
        return;
      }
    }

    this.itemService.setCategoryActive(category.id, nextActive).subscribe({
      next: () => {
        this.toastService.success(this.translate.instant(nextActive ? 'itemMasterData.categoryActivatedToast' : 'itemMasterData.categoryDeactivatedToast'));
        this.loadCategories();
      },
      error: () => this.toastService.error(this.translate.instant('itemMasterData.categoryStatusUpdateError')),
    });
  }

  protected async toggleUomActive(uom: UnitOfMeasure): Promise<void> {
    const nextActive = !uom.isActive;

    if (!nextActive) {
      const confirmed = await this.confirmDialogService.confirm({
        title: this.translate.instant('itemMasterData.deactivateUomTitle'),
        message: `${this.translate.instant('suppliers.list.deactivateConfirmMessagePrefix')} "${uom.name}"? ${this.translate.instant('itemMasterData.deactivateItemsMessageSuffix')}`,
        confirmLabel: this.translate.instant('items.form.deactivate'),
        variant: 'danger',
      });

      if (!confirmed) {
        return;
      }
    }

    this.itemService.setUnitOfMeasureActive(uom.id, nextActive).subscribe({
      next: () => {
        this.toastService.success(this.translate.instant(nextActive ? 'itemMasterData.uomActivatedToast' : 'itemMasterData.uomDeactivatedToast'));
        this.loadUnitsOfMeasure();
      },
      error: () => this.toastService.error(this.translate.instant('itemMasterData.uomStatusUpdateError')),
    });
  }

  protected async toggleTagActive(tag: ItemTag): Promise<void> {
    const nextActive = !tag.isActive;

    if (!nextActive) {
      const confirmed = await this.confirmDialogService.confirm({
        title: this.translate.instant('itemMasterData.deactivateTagTitle'),
        message: `${this.translate.instant('suppliers.list.deactivateConfirmMessagePrefix')} "${tag.name}"? ${this.translate.instant('itemMasterData.deactivateTagMessageSuffix')}`,
        confirmLabel: this.translate.instant('items.form.deactivate'),
        variant: 'danger',
      });

      if (!confirmed) {
        return;
      }
    }

    this.itemService.setTagActive(tag.id, nextActive).subscribe({
      next: () => {
        this.toastService.success(this.translate.instant(nextActive ? 'itemMasterData.tagActivatedToast' : 'itemMasterData.tagDeactivatedToast'));
        this.loadTags();
      },
      error: () => this.toastService.error(this.translate.instant('itemMasterData.tagStatusUpdateError')),
    });
  }

  protected loadCategories(): void {
    this.itemService
      .listCategories(this.showInactiveCategories(), this.categorySearch() || null)
      .subscribe((categories) => this.categories.set(categories));
  }

  protected loadUnitsOfMeasure(): void {
    this.itemService
      .listUnitsOfMeasure(this.showInactiveUom(), this.uomSearch() || null)
      .subscribe((uoms) => this.unitsOfMeasure.set(uoms));
  }

  protected loadTags(): void {
    this.itemService
      .listTags(this.showInactiveTags(), this.tagSearch() || null)
      .subscribe((tags) => this.tags.set(tags));
  }
}
