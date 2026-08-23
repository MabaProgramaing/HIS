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
    StatusBadgeComponent,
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
            <div class="warehouse-page__card-header">
              <h2 class="warehouse-page__card-title">Warehouses</h2>
              <label class="warehouse-page__toggle">
                <input type="checkbox" [checked]="showInactiveWarehouses()" (change)="toggleShowInactiveWarehouses()" />
                Show inactive
              </label>
            </div>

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
                      <his-inventory-status-badge [isActive]="warehouse.isActive" />
                    </button>
                    <gl-button variant="ghost" (pressed)="toggleWarehouseActive(warehouse)">
                      {{ warehouse.isActive ? 'Deactivate' : 'Activate' }}
                    </gl-button>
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
              <div class="warehouse-page__card-header">
                <h2 class="warehouse-page__card-title">Locations in {{ warehouse.name }}</h2>
                <label class="warehouse-page__toggle">
                  <input type="checkbox" [checked]="showInactiveLocations()" (change)="toggleShowInactiveLocations(warehouse.id)" />
                  Show inactive
                </label>
              </div>

              @if (locations().length === 0) {
                <his-inventory-empty-state icon="📍" title="No locations yet" subtitle="Add one using the form on the left." />
              } @else {
                <ul class="warehouse-page__list">
                  @for (location of locations(); track location.id) {
                    <li class="warehouse-page__list-row">
                      <span class="warehouse-page__location-name">
                        <span class="warehouse-page__code">{{ location.code }}</span>
                        <span>{{ location.name }}</span>
                        <his-inventory-status-badge [isActive]="location.isActive" />
                      </span>
                      <gl-button variant="ghost" (pressed)="toggleLocationActive(warehouse.id, location)">
                        {{ location.isActive ? 'Deactivate' : 'Activate' }}
                      </gl-button>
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
  protected readonly showInactiveWarehouses = signal(false);
  protected readonly showInactiveLocations = signal(false);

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
    this.showInactiveLocations.set(false);
    this.loadLocations(warehouse.id);
  }

  protected toggleShowInactiveWarehouses(): void {
    this.showInactiveWarehouses.update((value) => !value);
    this.loadWarehouses();
  }

  protected toggleShowInactiveLocations(warehouseId: string): void {
    this.showInactiveLocations.update((value) => !value);
    this.loadLocations(warehouseId);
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
        this.loadLocations(warehouseId);
      },
      error: () => {
        this.toastService.error('Failed to create location.');
        this.creatingLocation.set(false);
      },
    });
  }

  protected async toggleWarehouseActive(warehouse: Warehouse): Promise<void> {
    const nextActive = !warehouse.isActive;

    if (!nextActive) {
      const confirmed = await this.confirmDialogService.confirm({
        title: 'Deactivate warehouse',
        message: `Deactivate "${warehouse.name}"? It will no longer appear in warehouse pickers.`,
        confirmLabel: 'Deactivate',
        variant: 'danger',
      });

      if (!confirmed) {
        return;
      }
    }

    this.warehouseService.setActive(warehouse.id, nextActive).subscribe({
      next: () => {
        this.toastService.success(nextActive ? 'Warehouse activated.' : 'Warehouse deactivated.');
        if (!nextActive && this.selectedWarehouse()?.id === warehouse.id) {
          this.selectedWarehouse.set(null);
        }
        this.loadWarehouses();
      },
      error: () => this.toastService.error('Failed to update warehouse status.'),
    });
  }

  protected async toggleLocationActive(warehouseId: string, location: WarehouseLocation): Promise<void> {
    const nextActive = !location.isActive;

    if (!nextActive) {
      const confirmed = await this.confirmDialogService.confirm({
        title: 'Deactivate location',
        message: `Deactivate "${location.name}"? It will no longer appear in location pickers.`,
        confirmLabel: 'Deactivate',
        variant: 'danger',
      });

      if (!confirmed) {
        return;
      }
    }

    this.warehouseService.setLocationActive(warehouseId, location.id, nextActive).subscribe({
      next: () => {
        this.toastService.success(nextActive ? 'Location activated.' : 'Location deactivated.');
        this.loadLocations(warehouseId);
      },
      error: () => this.toastService.error('Failed to update location status.'),
    });
  }

  private loadWarehouses(): void {
    this.warehouseService.list(this.showInactiveWarehouses()).subscribe((warehouses) => this.warehouses.set(warehouses));
  }

  private loadLocations(warehouseId: string): void {
    this.warehouseService
      .listLocations(warehouseId, this.showInactiveLocations())
      .subscribe((locations) => this.locations.set(locations));
  }
}
