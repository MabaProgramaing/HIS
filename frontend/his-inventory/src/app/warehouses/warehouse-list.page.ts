import { ChangeDetectionStrategy, Component, inject, signal } from '@angular/core';
import { FormBuilder, FormsModule, ReactiveFormsModule, Validators } from '@angular/forms';
import { TableModule } from 'primeng/table';
import { CheckboxModule } from 'primeng/checkbox';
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
    FormsModule,
    TableModule,
    CheckboxModule,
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
              <label class="warehouse-page__toggle" for="warehouse-show-inactive">
                <p-checkbox
                  inputId="warehouse-show-inactive"
                  [binary]="true"
                  [ngModel]="showInactiveWarehouses()"
                  (onChange)="toggleShowInactiveWarehouses()"
                />
                Show inactive
              </label>
            </div>

            @if (warehouses().length === 0) {
              <his-inventory-empty-state icon="pi-warehouse" title="No warehouses yet" subtitle="Add one using the form on the left." />
            } @else {
              <p-table
                [value]="warehouses()"
                selectionMode="single"
                [selection]="selectedWarehouse()"
                dataKey="id"
                (onRowSelect)="onWarehouseRowSelect($event.data)"
              >
                <ng-template #header>
                  <tr>
                    <th>Code</th>
                    <th>Name</th>
                    <th>Status</th>
                    <th class="warehouse-page__actions-col">Actions</th>
                  </tr>
                </ng-template>
                <ng-template #body let-warehouse>
                  <tr [pSelectableRow]="warehouse">
                    <td class="warehouse-page__code">{{ warehouse.code }}</td>
                    <td>{{ warehouse.name }}</td>
                    <td><his-inventory-status-badge [isActive]="warehouse.isActive" /></td>
                    <td class="warehouse-page__actions-col">
                      <gl-button variant="ghost" (pressed)="toggleWarehouseActive(warehouse)">
                        {{ warehouse.isActive ? 'Deactivate' : 'Activate' }}
                      </gl-button>
                    </td>
                  </tr>
                </ng-template>
              </p-table>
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
                <label class="warehouse-page__toggle" for="location-show-inactive">
                  <p-checkbox
                    inputId="location-show-inactive"
                    [binary]="true"
                    [ngModel]="showInactiveLocations()"
                    (onChange)="toggleShowInactiveLocations(warehouse.id)"
                  />
                  Show inactive
                </label>
              </div>

              @if (locations().length === 0) {
                <his-inventory-empty-state icon="pi-map-marker" title="No locations yet" subtitle="Add one using the form on the left." />
              } @else {
                <p-table [value]="locations()">
                  <ng-template #header>
                    <tr>
                      <th>Code</th>
                      <th>Name</th>
                      <th>Status</th>
                      <th class="warehouse-page__actions-col">Actions</th>
                    </tr>
                  </ng-template>
                  <ng-template #body let-location>
                    <tr>
                      <td class="warehouse-page__code">{{ location.code }}</td>
                      <td>{{ location.name }}</td>
                      <td><his-inventory-status-badge [isActive]="location.isActive" /></td>
                      <td class="warehouse-page__actions-col">
                        <gl-button variant="ghost" (pressed)="toggleLocationActive(warehouse.id, location)">
                          {{ location.isActive ? 'Deactivate' : 'Activate' }}
                        </gl-button>
                      </td>
                    </tr>
                  </ng-template>
                </p-table>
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

  protected onWarehouseRowSelect(data: Warehouse | Warehouse[] | undefined): void {
    if (data && !Array.isArray(data)) {
      this.selectWarehouse(data);
    }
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
