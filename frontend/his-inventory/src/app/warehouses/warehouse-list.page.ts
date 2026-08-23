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
import { Warehouse, WarehouseLocation } from './warehouse.models';
import { WarehouseService } from './warehouse.service';

@Component({
  selector: 'his-inventory-warehouse-list-page',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [
    AppShellLayoutComponent,
    ButtonComponent,
    InputComponent,
    ReactiveFormsModule,
    InventoryNavComponent,
    EmptyStateComponent,
  ],
  template: `
    <gl-app-shell-layout>
      <div gl-sidebar-nav>
        <his-inventory-nav />
      </div>

      <div class="warehouse-page">
        <h1>Warehouses</h1>

        <div class="warehouse-page__grid">
          <section class="warehouse-page__card">
            <h2 class="warehouse-page__card-title">New Warehouse</h2>

            <form [formGroup]="warehouseForm" (ngSubmit)="createWarehouse()" class="warehouse-page__form">
              <gl-input label="Code" formControlName="code" [required]="true" />
              <gl-input label="Name" formControlName="name" [required]="true" />
              <div class="warehouse-page__form-actions">
                <gl-button [loading]="creatingWarehouse()" [disabled]="warehouseForm.invalid" (pressed)="createWarehouse()">
                  Add Warehouse
                </gl-button>
              </div>
            </form>
          </section>

          <section class="warehouse-page__card">
            <h2 class="warehouse-page__card-title">Warehouses</h2>

            @if (warehouses().length === 0) {
              <his-inventory-empty-state icon="🏬" title="No warehouses yet" subtitle="Add one using the form on the left." />
            } @else {
              <ul class="warehouse-page__list">
                @for (warehouse of warehouses(); track warehouse.id) {
                  <li class="warehouse-page__list-row">
                    <button
                      type="button"
                      class="warehouse-page__list-item"
                      [class.warehouse-page__list-item--selected]="selectedWarehouse()?.id === warehouse.id"
                      (click)="selectWarehouse(warehouse)"
                    >
                      <span class="warehouse-page__code">{{ warehouse.code }}</span>
                      <span>{{ warehouse.name }}</span>
                    </button>
                    <gl-button variant="ghost" (pressed)="deactivateWarehouse(warehouse)">Deactivate</gl-button>
                  </li>
                }
              </ul>
            }
          </section>
        </div>

        @if (selectedWarehouse(); as warehouse) {
          <div class="warehouse-page__grid">
            <section class="warehouse-page__card">
              <h2 class="warehouse-page__card-title">New Location</h2>

              <form [formGroup]="locationForm" (ngSubmit)="createLocation(warehouse.id)" class="warehouse-page__form">
                <gl-input label="Code" formControlName="code" [required]="true" />
                <gl-input label="Name" formControlName="name" [required]="true" />
                <div class="warehouse-page__form-actions">
                  <gl-button
                    [loading]="creatingLocation()"
                    [disabled]="locationForm.invalid"
                    (pressed)="createLocation(warehouse.id)"
                  >
                    Add Location
                  </gl-button>
                </div>
              </form>
            </section>

            <section class="warehouse-page__card">
              <h2 class="warehouse-page__card-title">Locations in {{ warehouse.name }}</h2>

              @if (locations().length === 0) {
                <his-inventory-empty-state icon="📍" title="No locations yet" subtitle="Add one using the form on the left." />
              } @else {
                <ul class="warehouse-page__list">
                  @for (location of locations(); track location.id) {
                    <li class="warehouse-page__list-row">
                      <span class="warehouse-page__location-name">
                        <span class="warehouse-page__code">{{ location.code }}</span>
                        <span>{{ location.name }}</span>
                      </span>
                      <gl-button variant="ghost" (pressed)="deactivateLocation(warehouse.id, location)">Deactivate</gl-button>
                    </li>
                  }
                </ul>
              }
            </section>
          </div>
        }
      </div>
    </gl-app-shell-layout>
  `,
  styleUrl: './warehouse-list.page.scss',
})
export class WarehouseListPage {
  private readonly warehouseService = inject(WarehouseService);
  private readonly toastService = inject(ToastService);
  private readonly confirmDialogService = inject(ConfirmDialogService);
  private readonly formBuilder = inject(FormBuilder);

  protected readonly warehouses = signal<Warehouse[]>([]);
  protected readonly locations = signal<WarehouseLocation[]>([]);
  protected readonly selectedWarehouse = signal<Warehouse | null>(null);
  protected readonly creatingWarehouse = signal(false);
  protected readonly creatingLocation = signal(false);

  protected readonly warehouseForm = this.formBuilder.nonNullable.group({
    code: ['', Validators.required],
    name: ['', Validators.required],
  });

  protected readonly locationForm = this.formBuilder.nonNullable.group({
    code: ['', Validators.required],
    name: ['', Validators.required],
  });

  constructor() {
    this.loadWarehouses();
  }

  protected selectWarehouse(warehouse: Warehouse): void {
    this.selectedWarehouse.set(warehouse);
    this.warehouseService.listLocations(warehouse.id).subscribe((locations) => this.locations.set(locations));
  }

  protected createWarehouse(): void {
    if (this.warehouseForm.invalid) {
      return;
    }

    this.creatingWarehouse.set(true);

    this.warehouseService.create(this.warehouseForm.getRawValue(), crypto.randomUUID()).subscribe({
      next: () => {
        this.toastService.success('Warehouse created.');
        this.warehouseForm.reset();
        this.creatingWarehouse.set(false);
        this.loadWarehouses();
      },
      error: () => {
        this.toastService.error('Failed to create warehouse.');
        this.creatingWarehouse.set(false);
      },
    });
  }

  protected createLocation(warehouseId: string): void {
    if (this.locationForm.invalid) {
      return;
    }

    this.creatingLocation.set(true);

    this.warehouseService.createLocation(warehouseId, this.locationForm.getRawValue(), crypto.randomUUID()).subscribe({
      next: () => {
        this.toastService.success('Location created.');
        this.locationForm.reset();
        this.creatingLocation.set(false);
        this.warehouseService.listLocations(warehouseId).subscribe((locations) => this.locations.set(locations));
      },
      error: () => {
        this.toastService.error('Failed to create location.');
        this.creatingLocation.set(false);
      },
    });
  }

  protected async deactivateWarehouse(warehouse: Warehouse): Promise<void> {
    const confirmed = await this.confirmDialogService.confirm({
      title: 'Deactivate warehouse',
      message: `Deactivate "${warehouse.name}"? It will no longer appear in warehouse pickers.`,
      confirmLabel: 'Deactivate',
      variant: 'danger',
    });

    if (!confirmed) {
      return;
    }

    this.warehouseService.deactivate(warehouse.id).subscribe({
      next: () => {
        this.toastService.success('Warehouse deactivated.');
        if (this.selectedWarehouse()?.id === warehouse.id) {
          this.selectedWarehouse.set(null);
        }
        this.loadWarehouses();
      },
      error: () => this.toastService.error('Failed to deactivate warehouse.'),
    });
  }

  protected async deactivateLocation(warehouseId: string, location: WarehouseLocation): Promise<void> {
    const confirmed = await this.confirmDialogService.confirm({
      title: 'Deactivate location',
      message: `Deactivate "${location.name}"? It will no longer appear in location pickers.`,
      confirmLabel: 'Deactivate',
      variant: 'danger',
    });

    if (!confirmed) {
      return;
    }

    this.warehouseService.deactivateLocation(warehouseId, location.id).subscribe({
      next: () => {
        this.toastService.success('Location deactivated.');
        this.warehouseService.listLocations(warehouseId).subscribe((locations) => this.locations.set(locations));
      },
      error: () => this.toastService.error('Failed to deactivate location.'),
    });
  }

  private loadWarehouses(): void {
    this.warehouseService.list().subscribe((warehouses) => this.warehouses.set(warehouses));
  }
}
