import { ChangeDetectionStrategy, Component, inject, signal } from '@angular/core';
import { FormBuilder, FormsModule, ReactiveFormsModule, Validators } from '@angular/forms';
import { AppShellLayoutComponent, ConfirmDialogService, ToastService } from '@greenland/his-shared';
import { ButtonModule } from 'primeng/button';
import { CardModule } from 'primeng/card';
import { CheckboxModule } from 'primeng/checkbox';
import { InputTextModule } from 'primeng/inputtext';
import { TableModule } from 'primeng/table';
import { TabsModule } from 'primeng/tabs';
import { TagModule } from 'primeng/tag';
import { InventoryNavComponent } from '../shared/inventory-nav.component';
import { ItemCategory, UnitOfMeasure } from '../items/item.models';
import { ItemService } from '../items/item.service';

type MasterDataTab = 'categories' | 'uom';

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
        <h1>Item Master Data</h1>

        <p-tabs [value]="activeTab()" (valueChange)="activeTab.set($any($event))">
          <p-tablist>
            <p-tab value="categories">Item Categories</p-tab>
            <p-tab value="uom">Units of Measure</p-tab>
          </p-tablist>

          <p-tabpanels>
            <p-tabpanel value="categories">
              <div class="master-data-page__grid">
                <p-card header="New Category">
                  <form [formGroup]="categoryForm" (ngSubmit)="createCategory()" class="master-data-page__form">
                    <label class="master-data-page__field">
                      Code <span class="master-data-page__required" aria-hidden="true">*</span>
                      <input pInputText formControlName="code" placeholder="e.g. SURG" />
                    </label>
                    <label class="master-data-page__field">
                      Name (English) <span class="master-data-page__required" aria-hidden="true">*</span>
                      <input pInputText formControlName="name" placeholder="Surgical Supplies" />
                    </label>
                    <label class="master-data-page__field">
                      Name (Arabic)
                      <input pInputText formControlName="arabicName" dir="rtl" placeholder="مستلزمات جراحية" />
                    </label>

                    <div class="master-data-page__form-actions">
                      <p-button
                        type="submit"
                        [loading]="creatingCategory()"
                        [disabled]="categoryForm.invalid"
                        label="Add Category"
                      />
                    </div>
                  </form>
                </p-card>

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

                  <p-table [value]="categories()" dataKey="id" [rowHover]="true">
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
                        <td dir="rtl" class="master-data-page__arabic">{{ category.arabicName || '—' }}</td>
                        <td>
                          <p-tag [severity]="category.isActive ? 'success' : 'secondary'" [value]="category.isActive ? 'Active' : 'Inactive'" />
                        </td>
                        <td class="master-data-page__actions-col">
                          <p-button
                            severity="secondary"
                            [text]="true"
                            [label]="category.isActive ? 'Deactivate' : 'Activate'"
                            (onClick)="toggleCategoryActive(category)"
                          />
                        </td>
                      </tr>
                    </ng-template>
                    <ng-template #emptymessage>
                      <tr>
                        <td colspan="5">
                          <div class="master-data-page__empty">
                            <i class="pi pi-tag master-data-page__empty-icon" aria-hidden="true"></i>
                            <p class="master-data-page__empty-title">No categories yet</p>
                            <p class="master-data-page__empty-subtitle">Add your first item category using the form on the left.</p>
                          </div>
                        </td>
                      </tr>
                    </ng-template>
                  </p-table>
                </p-card>
              </div>
            </p-tabpanel>

            <p-tabpanel value="uom">
              <div class="master-data-page__grid">
                <p-card header="New Unit of Measure">
                  <form [formGroup]="uomForm" (ngSubmit)="createUom()" class="master-data-page__form">
                    <label class="master-data-page__field">
                      Code <span class="master-data-page__required" aria-hidden="true">*</span>
                      <input pInputText formControlName="code" placeholder="e.g. BOX" />
                    </label>
                    <label class="master-data-page__field">
                      Name (English) <span class="master-data-page__required" aria-hidden="true">*</span>
                      <input pInputText formControlName="name" placeholder="Box" />
                    </label>
                    <label class="master-data-page__field">
                      Name (Arabic)
                      <input pInputText formControlName="arabicName" dir="rtl" placeholder="صندوق" />
                    </label>

                    <div class="master-data-page__form-actions">
                      <p-button type="submit" [loading]="creatingUom()" [disabled]="uomForm.invalid" label="Add UOM" />
                    </div>
                  </form>
                </p-card>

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

                  <p-table [value]="unitsOfMeasure()" dataKey="id" [rowHover]="true">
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
                        <td dir="rtl" class="master-data-page__arabic">{{ uom.arabicName || '—' }}</td>
                        <td>
                          <p-tag [severity]="uom.isActive ? 'success' : 'secondary'" [value]="uom.isActive ? 'Active' : 'Inactive'" />
                        </td>
                        <td class="master-data-page__actions-col">
                          <p-button
                            severity="secondary"
                            [text]="true"
                            [label]="uom.isActive ? 'Deactivate' : 'Activate'"
                            (onClick)="toggleUomActive(uom)"
                          />
                        </td>
                      </tr>
                    </ng-template>
                    <ng-template #emptymessage>
                      <tr>
                        <td colspan="5">
                          <div class="master-data-page__empty">
                            <i class="pi pi-box master-data-page__empty-icon" aria-hidden="true"></i>
                            <p class="master-data-page__empty-title">No units of measure yet</p>
                            <p class="master-data-page__empty-subtitle">Add your first UOM using the form on the left.</p>
                          </div>
                        </td>
                      </tr>
                    </ng-template>
                  </p-table>
                </p-card>
              </div>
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
