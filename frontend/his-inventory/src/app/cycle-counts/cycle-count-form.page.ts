import { ChangeDetectionStrategy, Component, inject, signal } from '@angular/core';
import { Router, RouterLink } from '@angular/router';
import { FormBuilder, ReactiveFormsModule, Validators } from '@angular/forms';
import { AppShellLayoutComponent, LanguageService, PermissionService, ToastService } from '@greenland/his-shared';
import { TranslateService, TranslatePipe } from '@ngx-translate/core';
import { ButtonModule } from 'primeng/button';
import { CardModule } from 'primeng/card';
import { DatePickerModule } from 'primeng/datepicker';
import { InputTextModule } from 'primeng/inputtext';
import { MultiSelectModule } from 'primeng/multiselect';
import { SelectModule } from 'primeng/select';
import { InventoryNavComponent } from '../shared/inventory-nav.component';
import { Item } from '../items/item.models';
import { ItemService } from '../items/item.service';
import { Warehouse } from '../warehouses/warehouse.models';
import { WarehouseService } from '../warehouses/warehouse.service';
import { CycleCountService } from './cycle-count.service';

@Component({
  selector: 'his-inventory-cycle-count-form-page',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [
    AppShellLayoutComponent,
    ReactiveFormsModule,
    RouterLink,
    InventoryNavComponent,
    ButtonModule,
    CardModule,
    DatePickerModule,
    InputTextModule,
    MultiSelectModule,
    SelectModule,
    TranslatePipe,
  ],
  template: `
    <gl-app-shell-layout>
      <div gl-sidebar-nav>
        <his-inventory-nav />
      </div>

      <div class="cycle-count-form">
        <header class="cycle-count-form__header">
          <p-button
            severity="secondary"
            [text]="true"
            icon="pi pi-arrow-left"
            [label]="'cycleCounts.form.back' | translate"
            routerLink="/cycle-counts"
          />
          <h1>{{ 'cycleCounts.form.title' | translate }}</h1>
          <p class="cycle-count-form__subtitle">
            {{ 'cycleCounts.form.subtitle' | translate }}
          </p>
        </header>

        <p-card>
          <form [formGroup]="form" (ngSubmit)="save()" class="cycle-count-form__form">
            <div class="cycle-count-form__section-title">{{ 'cycleCounts.form.sectionCountDetails' | translate }}</div>

            <div class="cycle-count-form__row">
              <label class="cycle-count-form__field" for="cc-form-warehouse">
                {{ 'common.warehouse' | translate }}
                <p-select
                  inputId="cc-form-warehouse"
                  formControlName="warehouseId"
                  [options]="warehouses()"
                  optionLabel="name"
                  optionValue="id"
                  [placeholder]="'cycleCounts.form.warehousePlaceholder' | translate"
                  (onChange)="onWarehouseChange()"
                >
                  <ng-template #selectedItem let-option>{{ localizedName(option) }}</ng-template>
                  <ng-template #item let-option>{{ localizedName(option) }}</ng-template>
                </p-select>
              </label>

              <label class="cycle-count-form__field" for="cc-form-date">
                {{ 'cycleCounts.form.scheduledDate' | translate }}
                <p-datepicker inputId="cc-form-date" formControlName="scheduledDate" dateFormat="yy-mm-dd" />
              </label>
            </div>

            <label class="cycle-count-form__field" for="cc-form-notes">
              {{ 'cycleCounts.form.notes' | translate }}
              <textarea id="cc-form-notes" rows="2" formControlName="notes"></textarea>
            </label>

            <div class="cycle-count-form__section-title">{{ 'cycleCounts.form.sectionItemsToCount' | translate }}</div>
            <p class="cycle-count-form__section-hint">
              {{ 'cycleCounts.form.itemsToCountHint' | translate }}
            </p>

            <label class="cycle-count-form__field" for="cc-form-items">
              {{ 'common.items' | translate }}
              <p-multiselect
                inputId="cc-form-items"
                formControlName="itemIds"
                [options]="items()"
                optionLabel="code"
                optionValue="id"
                display="chip"
                [placeholder]="'cycleCounts.form.itemsPlaceholder' | translate"
                [filter]="true"
              >
                <ng-template #item let-option>
                  {{ itemLabel(option) }}
                </ng-template>
              </p-multiselect>
            </label>

            <div class="cycle-count-form__actions">
              <p-button severity="secondary" [text]="true" [label]="'common.cancel' | translate" (onClick)="cancel()" />
              @if (permissionService.hasPermission('inventory:cycle-counts:write')) {
                <p-button type="submit" [loading]="saving()" [disabled]="form.invalid" [label]="'cycleCounts.form.createButton' | translate" />
              }
            </div>
          </form>
        </p-card>
      </div>
    </gl-app-shell-layout>
  `,
  styleUrl: './cycle-count-form.page.scss',
})
export class CycleCountFormPage {
  private readonly cycleCountService = inject(CycleCountService);
  private readonly warehouseService = inject(WarehouseService);
  private readonly itemService = inject(ItemService);
  private readonly toastService = inject(ToastService);
  private readonly router = inject(Router);
  private readonly formBuilder = inject(FormBuilder);
  private readonly translate = inject(TranslateService);
  private readonly languageService = inject(LanguageService);

  /** Picks the Arabic name in Arabic mode, falling back to the English name. */
  protected localizedName(entity: { name: string; arabicName?: string | null }): string {
    return this.languageService.language() === 'ar' && entity.arabicName ? entity.arabicName : entity.name;
  }
  protected readonly permissionService = inject(PermissionService);

  protected readonly warehouses = signal<Warehouse[]>([]);
  protected readonly items = signal<Item[]>([]);
  protected readonly saving = signal(false);

  protected readonly form = this.formBuilder.nonNullable.group({
    warehouseId: [null as string | null, Validators.required],
    scheduledDate: [new Date(), Validators.required],
    notes: [''],
    itemIds: [[] as string[]],
  });

  constructor() {
    this.warehouseService.list().subscribe((warehouses) => this.warehouses.set(warehouses));
    this.itemService.list(null, null).subscribe((page) => this.items.set([...page.items]));
  }

  protected itemLabel(item: Item | undefined): string {
    return item ? `${item.code} — ${this.localizedName(item)}` : '';
  }

  protected onWarehouseChange(): void {
    this.form.controls.itemIds.setValue([]);
  }

  protected cancel(): void {
    this.router.navigate(['/cycle-counts']);
  }

  protected save(): void {
    if (this.form.invalid) {
      return;
    }

    const value = this.form.getRawValue();

    if (value.warehouseId === null) {
      return;
    }

    this.saving.set(true);

    this.cycleCountService
      .create(
        {
          warehouseId: value.warehouseId,
          scheduledDate: this.toDateOnly(value.scheduledDate),
          notes: value.notes || null,
          itemIds: value.itemIds.length > 0 ? value.itemIds : null,
        },
        crypto.randomUUID(),
      )
      .subscribe({
        next: (created) => {
          this.toastService.success(this.translate.instant('cycleCounts.form.createdToast'));
          this.router.navigate(['/cycle-counts', created.id]);
        },
        error: (error: { error?: { detail?: string } }) => {
          this.toastService.error(error.error?.detail ?? this.translate.instant('cycleCounts.form.createError'));
          this.saving.set(false);
        },
      });
  }

  private toDateOnly(date: Date): string {
    const year = date.getFullYear();
    const month = String(date.getMonth() + 1).padStart(2, '0');
    const day = String(date.getDate()).padStart(2, '0');
    return `${year}-${month}-${day}`;
  }
}
