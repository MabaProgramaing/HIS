import { ChangeDetectionStrategy, Component, inject, signal } from '@angular/core';
import { FormBuilder, ReactiveFormsModule, Validators } from '@angular/forms';
import {
  AppShellLayoutComponent,
  ButtonComponent,
  ConfirmDialogService,
  InputComponent,
  ToastService,
} from '@greenland/his-shared';
import { EmptyStateComponent } from '../shared/empty-state.component';
import { InventoryNavComponent } from '../shared/inventory-nav.component';
import { StatusBadgeComponent } from '../shared/status-badge.component';
import { ItemCategory, UnitOfMeasure } from '../items/item.models';
import { ItemService } from '../items/item.service';

type MasterDataTab = 'categories' | 'uom';

@Component({
  selector: 'his-inventory-item-master-data-page',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [
    AppShellLayoutComponent,
    ButtonComponent,
    InputComponent,
    ReactiveFormsModule,
    InventoryNavComponent,
    EmptyStateComponent,
    StatusBadgeComponent,
  ],
  template: `
    <gl-app-shell-layout>
      <div gl-sidebar-nav>
        <his-inventory-nav />
      </div>

      <div class="master-data-page">
        <h1>Item Master Data</h1>

        <div class="master-data-page__tabs" role="tablist">
          <button
            type="button"
            role="tab"
            class="master-data-page__tab"
            [class.master-data-page__tab--active]="activeTab() === 'categories'"
            [attr.aria-selected]="activeTab() === 'categories'"
            (click)="activeTab.set('categories')"
          >
            Item Categories
          </button>
          <button
            type="button"
            role="tab"
            class="master-data-page__tab"
            [class.master-data-page__tab--active]="activeTab() === 'uom'"
            [attr.aria-selected]="activeTab() === 'uom'"
            (click)="activeTab.set('uom')"
          >
            Units of Measure
          </button>
        </div>

        @if (activeTab() === 'categories') {
          <div class="master-data-page__grid">
            <section class="master-data-page__card">
              <h2 class="master-data-page__card-title">New Category</h2>

              <form [formGroup]="categoryForm" (ngSubmit)="createCategory()" class="master-data-page__form">
                <gl-input label="Code" formControlName="code" [required]="true" placeholder="e.g. SURG" />
                <gl-input label="Name (English)" formControlName="name" [required]="true" placeholder="Surgical Supplies" />
                <gl-input
                  label="Name (Arabic)"
                  formControlName="arabicName"
                  dir="rtl"
                  placeholder="مستلزمات جراحية"
                />

                <div class="master-data-page__form-actions">
                  <gl-button [loading]="creatingCategory()" [disabled]="categoryForm.invalid" (pressed)="createCategory()">
                    Add Category
                  </gl-button>
                </div>
              </form>
            </section>

            <section class="master-data-page__card">
              <div class="master-data-page__card-header">
                <h2 class="master-data-page__card-title">Categories</h2>
                <label class="master-data-page__toggle">
                  <input type="checkbox" [checked]="showInactiveCategories()" (change)="toggleShowInactiveCategories()" />
                  Show inactive
                </label>
              </div>

              @if (categories().length === 0) {
                <his-inventory-empty-state
                  icon="🏷️"
                  title="No categories yet"
                  subtitle="Add your first item category using the form on the left."
                />
              } @else {
                <div class="master-data-page__table-wrap">
                  <table class="master-data-page__table">
                    <thead>
                      <tr>
                        <th>Code</th>
                        <th>Name (EN)</th>
                        <th>Name (AR)</th>
                        <th>Status</th>
                        <th class="master-data-page__actions-col">Actions</th>
                      </tr>
                    </thead>
                    <tbody>
                      @for (category of categories(); track category.id) {
                        <tr>
                          <td class="master-data-page__code">{{ category.code }}</td>
                          <td>{{ category.name }}</td>
                          <td dir="rtl" class="master-data-page__arabic">{{ category.arabicName || '—' }}</td>
                          <td><his-inventory-status-badge [isActive]="category.isActive" /></td>
                          <td class="master-data-page__actions-col">
                            <gl-button variant="ghost" (pressed)="toggleCategoryActive(category)">
                              {{ category.isActive ? 'Deactivate' : 'Activate' }}
                            </gl-button>
                          </td>
                        </tr>
                      }
                    </tbody>
                  </table>
                </div>
              }
            </section>
          </div>
        }

        @if (activeTab() === 'uom') {
          <div class="master-data-page__grid">
            <section class="master-data-page__card">
              <h2 class="master-data-page__card-title">New Unit of Measure</h2>

              <form [formGroup]="uomForm" (ngSubmit)="createUom()" class="master-data-page__form">
                <gl-input label="Code" formControlName="code" [required]="true" placeholder="e.g. BOX" />
                <gl-input label="Name (English)" formControlName="name" [required]="true" placeholder="Box" />
                <gl-input label="Name (Arabic)" formControlName="arabicName" dir="rtl" placeholder="صندوق" />

                <div class="master-data-page__form-actions">
                  <gl-button [loading]="creatingUom()" [disabled]="uomForm.invalid" (pressed)="createUom()">Add UOM</gl-button>
                </div>
              </form>
            </section>

            <section class="master-data-page__card">
              <div class="master-data-page__card-header">
                <h2 class="master-data-page__card-title">Units of Measure</h2>
                <label class="master-data-page__toggle">
                  <input type="checkbox" [checked]="showInactiveUom()" (change)="toggleShowInactiveUom()" />
                  Show inactive
                </label>
              </div>

              @if (unitsOfMeasure().length === 0) {
                <his-inventory-empty-state
                  icon="📐"
                  title="No units of measure yet"
                  subtitle="Add your first UOM using the form on the left."
                />
              } @else {
                <div class="master-data-page__table-wrap">
                  <table class="master-data-page__table">
                    <thead>
                      <tr>
                        <th>Code</th>
                        <th>Name (EN)</th>
                        <th>Name (AR)</th>
                        <th>Status</th>
                        <th class="master-data-page__actions-col">Actions</th>
                      </tr>
                    </thead>
                    <tbody>
                      @for (uom of unitsOfMeasure(); track uom.id) {
                        <tr>
                          <td class="master-data-page__code">{{ uom.code }}</td>
                          <td>{{ uom.name }}</td>
                          <td dir="rtl" class="master-data-page__arabic">{{ uom.arabicName || '—' }}</td>
                          <td><his-inventory-status-badge [isActive]="uom.isActive" /></td>
                          <td class="master-data-page__actions-col">
                            <gl-button variant="ghost" (pressed)="toggleUomActive(uom)">
                              {{ uom.isActive ? 'Deactivate' : 'Activate' }}
                            </gl-button>
                          </td>
                        </tr>
                      }
                    </tbody>
                  </table>
                </div>
              }
            </section>
          </div>
        }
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

  protected readonly activeTab = signal<MasterDataTab>('categories');

  protected readonly categories = signal<ItemCategory[]>([]);
  protected readonly unitsOfMeasure = signal<UnitOfMeasure[]>([]);
  protected readonly creatingCategory = signal(false);
  protected readonly creatingUom = signal(false);
  protected readonly showInactiveCategories = signal(false);
  protected readonly showInactiveUom = signal(false);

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

  constructor() {
    this.loadCategories();
    this.loadUnitsOfMeasure();
  }

  protected createCategory(): void {
    if (this.categoryForm.invalid) {
      return;
    }

    const value = this.categoryForm.getRawValue();
    this.creatingCategory.set(true);

    this.itemService
      .createCategory(
        { code: value.code, name: value.name, arabicName: value.arabicName || null },
        crypto.randomUUID(),
      )
      .subscribe({
        next: () => {
          this.toastService.success('Category created.');
          this.categoryForm.reset();
          this.creatingCategory.set(false);
          this.loadCategories();
        },
        error: () => {
          this.toastService.error('Failed to create category.');
          this.creatingCategory.set(false);
        },
      });
  }

  protected createUom(): void {
    if (this.uomForm.invalid) {
      return;
    }

    const value = this.uomForm.getRawValue();
    this.creatingUom.set(true);

    this.itemService
      .createUnitOfMeasure(
        { code: value.code, name: value.name, arabicName: value.arabicName || null },
        crypto.randomUUID(),
      )
      .subscribe({
        next: () => {
          this.toastService.success('Unit of measure created.');
          this.uomForm.reset();
          this.creatingUom.set(false);
          this.loadUnitsOfMeasure();
        },
        error: () => {
          this.toastService.error('Failed to create unit of measure.');
          this.creatingUom.set(false);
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

  private loadCategories(): void {
    this.itemService.listCategories(this.showInactiveCategories()).subscribe((categories) => this.categories.set(categories));
  }

  private loadUnitsOfMeasure(): void {
    this.itemService.listUnitsOfMeasure(this.showInactiveUom()).subscribe((uoms) => this.unitsOfMeasure.set(uoms));
  }
}
