import { ChangeDetectionStrategy, Component, inject, signal } from '@angular/core';
import { FormBuilder, ReactiveFormsModule, Validators } from '@angular/forms';
import {
  AppShellLayoutComponent,
  ButtonComponent,
  ConfirmDialogService,
  InputComponent,
  ToastService,
} from '@greenland/his-shared';
import { InventoryNavComponent } from '../shared/inventory-nav.component';
import { ItemCategory, UnitOfMeasure } from '../items/item.models';
import { ItemService } from '../items/item.service';

@Component({
  selector: 'his-inventory-item-master-data-page',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [AppShellLayoutComponent, ButtonComponent, InputComponent, ReactiveFormsModule, InventoryNavComponent],
  template: `
    <gl-app-shell-layout>
      <div gl-sidebar-nav>
        <his-inventory-nav />
      </div>

      <div class="item-master-data-page">
        <section class="item-master-data-page__panel">
          <h1>Item Categories</h1>

          <form [formGroup]="categoryForm" (ngSubmit)="createCategory()" class="item-master-data-page__inline-form">
            <gl-input label="Code" formControlName="code" />
            <gl-input label="Name" formControlName="name" />
            <gl-button [loading]="creatingCategory()" [disabled]="categoryForm.invalid">Add Category</gl-button>
          </form>

          <ul class="item-master-data-page__list">
            @for (category of categories(); track category.id) {
              <li class="item-master-data-page__list-row">
                <span>{{ category.code }} — {{ category.name }}</span>
                <gl-button variant="ghost" (pressed)="deactivateCategory(category)">Deactivate</gl-button>
              </li>
            } @empty {
              <li>No categories yet.</li>
            }
          </ul>
        </section>

        <section class="item-master-data-page__panel">
          <h1>Units of Measure</h1>

          <form [formGroup]="uomForm" (ngSubmit)="createUom()" class="item-master-data-page__inline-form">
            <gl-input label="Code" formControlName="code" />
            <gl-input label="Name" formControlName="name" />
            <gl-button [loading]="creatingUom()" [disabled]="uomForm.invalid">Add UOM</gl-button>
          </form>

          <ul class="item-master-data-page__list">
            @for (uom of unitsOfMeasure(); track uom.id) {
              <li class="item-master-data-page__list-row">
                <span>{{ uom.code }} — {{ uom.name }}</span>
                <gl-button variant="ghost" (pressed)="deactivateUom(uom)">Deactivate</gl-button>
              </li>
            } @empty {
              <li>No units of measure yet.</li>
            }
          </ul>
        </section>
      </div>
    </gl-app-shell-layout>
  `,
})
export class ItemMasterDataPage {
  private readonly itemService = inject(ItemService);
  private readonly toastService = inject(ToastService);
  private readonly confirmDialogService = inject(ConfirmDialogService);
  private readonly formBuilder = inject(FormBuilder);

  protected readonly categories = signal<ItemCategory[]>([]);
  protected readonly unitsOfMeasure = signal<UnitOfMeasure[]>([]);
  protected readonly creatingCategory = signal(false);
  protected readonly creatingUom = signal(false);

  protected readonly categoryForm = this.formBuilder.nonNullable.group({
    code: ['', Validators.required],
    name: ['', Validators.required],
  });

  protected readonly uomForm = this.formBuilder.nonNullable.group({
    code: ['', Validators.required],
    name: ['', Validators.required],
  });

  constructor() {
    this.loadCategories();
    this.loadUnitsOfMeasure();
  }

  protected createCategory(): void {
    if (this.categoryForm.invalid) {
      return;
    }

    this.creatingCategory.set(true);

    this.itemService.createCategory(this.categoryForm.getRawValue(), crypto.randomUUID()).subscribe({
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

    this.creatingUom.set(true);

    this.itemService.createUnitOfMeasure(this.uomForm.getRawValue(), crypto.randomUUID()).subscribe({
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

  protected async deactivateCategory(category: ItemCategory): Promise<void> {
    const confirmed = await this.confirmDialogService.confirm({
      title: 'Deactivate category',
      message: `Deactivate "${category.name}"? It will no longer appear when creating or editing items.`,
      confirmLabel: 'Deactivate',
      variant: 'danger',
    });

    if (!confirmed) {
      return;
    }

    this.itemService.setCategoryActive(category.id, false).subscribe({
      next: () => {
        this.toastService.success('Category deactivated.');
        this.loadCategories();
      },
      error: () => this.toastService.error('Failed to deactivate category.'),
    });
  }

  protected async deactivateUom(uom: UnitOfMeasure): Promise<void> {
    const confirmed = await this.confirmDialogService.confirm({
      title: 'Deactivate unit of measure',
      message: `Deactivate "${uom.name}"? It will no longer appear when creating or editing items.`,
      confirmLabel: 'Deactivate',
      variant: 'danger',
    });

    if (!confirmed) {
      return;
    }

    this.itemService.setUnitOfMeasureActive(uom.id, false).subscribe({
      next: () => {
        this.toastService.success('Unit of measure deactivated.');
        this.loadUnitsOfMeasure();
      },
      error: () => this.toastService.error('Failed to deactivate unit of measure.'),
    });
  }

  private loadCategories(): void {
    this.itemService.listCategories().subscribe((categories) => this.categories.set(categories));
  }

  private loadUnitsOfMeasure(): void {
    this.itemService.listUnitsOfMeasure().subscribe((uoms) => this.unitsOfMeasure.set(uoms));
  }
}
