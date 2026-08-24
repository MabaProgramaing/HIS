import { ChangeDetectionStrategy, Component, computed, inject, signal } from '@angular/core';
import { ActivatedRoute, Router } from '@angular/router';
import { FormBuilder, ReactiveFormsModule, Validators } from '@angular/forms';
import { SelectModule } from 'primeng/select';
import { CheckboxModule } from 'primeng/checkbox';
import { AppShellLayoutComponent, ButtonComponent, InputComponent, ToastService } from '@greenland/his-shared';
import { Observable } from 'rxjs';
import { InventoryNavComponent } from '../shared/inventory-nav.component';
import { ItemCategory, UnitOfMeasure } from './item.models';
import { ItemService } from './item.service';

@Component({
  selector: 'his-inventory-item-form-page',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [
    AppShellLayoutComponent,
    ButtonComponent,
    InputComponent,
    ReactiveFormsModule,
    SelectModule,
    CheckboxModule,
    InventoryNavComponent,
  ],
  template: `
    <gl-app-shell-layout>
      <div gl-sidebar-nav>
        <his-inventory-nav />
      </div>

      <div class="item-form">
        <h1>{{ isEditMode() ? 'Edit Item' : 'New Item' }}</h1>

        <form [formGroup]="form" (ngSubmit)="save()" class="item-form__card">
          <div class="item-form__section-title">Identification</div>

          <div class="item-form__row">
            @if (!isEditMode()) {
              <gl-input label="Code" formControlName="code" [required]="true" placeholder="e.g. GLV-100" />
            }
            <gl-input label="Name (English)" formControlName="name" [required]="true" placeholder="Nitrile Gloves" />
          </div>

          <div class="item-form__row">
            <gl-input label="Name (Arabic)" formControlName="arabicName" dir="rtl" placeholder="قفازات نيتريل" />
            <gl-input label="Description" formControlName="description" placeholder="Optional notes" />
          </div>

          <div class="item-form__section-title">Classification</div>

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
                fluid
              />
            </label>

            <label class="item-form__field" for="item-form-uom">
              Base Unit of Measure <span class="item-form__required" aria-hidden="true">*</span>
              <p-select
                inputId="item-form-uom"
                formControlName="baseUomId"
                [options]="uomOptions()"
                optionLabel="label"
                optionValue="value"
                placeholder="Select UOM..."
                fluid
              />
            </label>
          </div>

          <div class="item-form__section-title">Tracking</div>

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

          <div class="item-form__actions">
            <gl-button variant="secondary" (pressed)="cancel()">Cancel</gl-button>
            @if (isEditMode()) {
              <gl-button variant="danger" [loading]="togglingActive()" (pressed)="toggleActive()">
                {{ isActive() ? 'Deactivate' : 'Activate' }}
              </gl-button>
            }
            <gl-button [loading]="saving()" [disabled]="form.invalid" (pressed)="save()">Save</gl-button>
          </div>
        </form>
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

  protected readonly categories = signal<ItemCategory[]>([]);
  protected readonly unitsOfMeasure = signal<UnitOfMeasure[]>([]);
  protected readonly uomOptions = computed(() =>
    this.unitsOfMeasure().map((uom) => ({ label: `${uom.name} (${uom.code})`, value: uom.id })),
  );
  protected readonly saving = signal(false);
  protected readonly isEditMode = signal(false);
  protected readonly isActive = signal(true);
  protected readonly togglingActive = signal(false);

  private itemId: string | null = null;

  protected readonly form = this.formBuilder.nonNullable.group({
    code: ['', Validators.required],
    name: ['', Validators.required],
    arabicName: [''],
    description: [''],
    categoryId: [null as string | null, Validators.required],
    baseUomId: [null as string | null, Validators.required],
    lotTrackingRequired: [false],
    expiryTrackingRequired: [false],
  });

  constructor() {
    this.itemService.listCategories().subscribe((categories) => this.categories.set(categories));
    this.itemService.listUnitsOfMeasure().subscribe((uoms) => this.unitsOfMeasure.set(uoms));

    const id = this.route.snapshot.paramMap.get('id');

    if (id) {
      this.itemId = id;
      this.isEditMode.set(true);
      this.form.controls.code.disable();

      this.itemService.getById(id).subscribe((item) => {
        this.form.patchValue({
          code: item.code,
          name: item.name,
          arabicName: item.arabicName ?? '',
          description: item.description ?? '',
          categoryId: item.categoryId,
          baseUomId: item.baseUomId,
          lotTrackingRequired: item.lotTrackingRequired,
          expiryTrackingRequired: item.expiryTrackingRequired,
        });
        this.isActive.set(item.isActive);
      });
    }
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

    const request$: Observable<unknown> = this.isEditMode()
      ? this.itemService.update({
          id: this.itemId as string,
          name: value.name,
          categoryId: value.categoryId,
          baseUomId: value.baseUomId,
          arabicName: value.arabicName || null,
          description: value.description || null,
          lotTrackingRequired: value.lotTrackingRequired,
          expiryTrackingRequired: value.expiryTrackingRequired,
        })
      : this.itemService.create(
          {
            code: value.code,
            name: value.name,
            categoryId: value.categoryId,
            baseUomId: value.baseUomId,
            arabicName: value.arabicName || null,
            description: value.description || null,
            lotTrackingRequired: value.lotTrackingRequired,
            expiryTrackingRequired: value.expiryTrackingRequired,
          },
          crypto.randomUUID(),
        );

    request$.subscribe({
      next: () => {
        this.toastService.success(this.isEditMode() ? 'Item updated.' : 'Item created.');
        this.router.navigate(['/items']);
      },
      error: () => {
        this.toastService.error('Failed to save item.');
        this.saving.set(false);
      },
    });
  }
}
