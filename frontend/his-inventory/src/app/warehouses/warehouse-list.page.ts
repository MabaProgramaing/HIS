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
import { SelectModule } from 'primeng/select';
import { TableModule } from 'primeng/table';
import { TagModule } from 'primeng/tag';
import { InventoryNavComponent } from '../shared/inventory-nav.component';
import { WAREHOUSE_TYPE_OPTIONS, WAREHOUSE_TYPE_SEVERITY, Warehouse, WarehouseLocation, WarehouseType } from './warehouse.models';
import { WarehouseService } from './warehouse.service';

@Component({
  selector: 'his-inventory-warehouse-list-page',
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
    SelectModule,
    TableModule,
    TagModule,
  ],
  template: `
    <gl-app-shell-layout>
      <div gl-sidebar-nav>
        <his-inventory-nav />
      </div>

      <div class="warehouse-page">
        <header class="warehouse-page__header">
          <div>
            <h1>Warehouses</h1>
            <p class="warehouse-page__subtitle">Manage warehouses and the storage locations within each of them.</p>
          </div>
          @if (permissionService.hasPermission('inventory:warehouses:write')) {
            <p-button icon="pi pi-plus" label="New Warehouse" (onClick)="openNewWarehouseDialog()" />
          }
        </header>

        <p-dialog
          [(visible)]="managerDialogVisible"
          (onHide)="cancelEditManager()"
          [modal]="true"
          [style]="{ width: '24rem' }"
          header="Edit Manager Contact"
        >
          <p class="warehouse-page__hint">Update just the manager's name and contact info -- no need to touch the rest of the warehouse record.</p>
          <form [formGroup]="managerForm" (ngSubmit)="saveManager()" class="warehouse-page__form">
            <label class="warehouse-page__field">
              Manager Name
              <input pInputText formControlName="managerName" />
            </label>
            <label class="warehouse-page__field">
              Manager Contact
              <input pInputText formControlName="managerContact" />
            </label>
            <div class="warehouse-page__form-actions">
              <p-button
                type="button"
                severity="secondary"
                [text]="true"
                label="Cancel"
                [disabled]="savingManager()"
                (onClick)="managerDialogVisible.set(false)"
              />
              <p-button type="submit" [loading]="savingManager()" label="Save Changes" />
            </div>
          </form>
        </p-dialog>

        <p-dialog
          [(visible)]="warehouseDialogVisible"
          (onHide)="cancelEditWarehouse()"
          [modal]="true"
          [style]="{ width: '34rem', 'max-height': '90vh' }"
          [contentStyle]="{ 'overflow-y': 'auto' }"
          [header]="editingWarehouseId() ? 'Edit Warehouse' : 'New Warehouse'"
        >
          <p class="warehouse-page__hint">Warehouses represent physical or logical storage sites used across inventory and purchasing.</p>
          <form id="warehouse-form" [formGroup]="warehouseForm" (ngSubmit)="saveWarehouse()" class="warehouse-page__form">
            <div class="warehouse-page__section-title">Classification</div>
            <div class="warehouse-page__grid-2">
              @if (!editingWarehouseId()) {
                <label class="warehouse-page__field">
                  Code <span class="warehouse-page__required" aria-hidden="true">*</span>
                  <input pInputText formControlName="code" />
                </label>
              }
              <label class="warehouse-page__field">
                Name <span class="warehouse-page__required" aria-hidden="true">*</span>
                <input pInputText formControlName="name" />
              </label>
              <label class="warehouse-page__field">
                Name (Arabic)
                <input pInputText formControlName="arabicName" class="gl-rtl-field" placeholder="اسم المخزن" />
              </label>
              <label class="warehouse-page__field" for="warehouse-type">
                Type <span class="warehouse-page__required" aria-hidden="true">*</span>
                <p-select
                  inputId="warehouse-type"
                  [options]="warehouseTypeOptions"
                  optionLabel="label"
                  optionValue="value"
                  formControlName="type"
                />
              </label>
              <label class="warehouse-page__field warehouse-page__field--checkbox" for="warehouse-dept-destination">
                <p-checkbox formControlName="isDepartmentDestination" [binary]="true" inputId="warehouse-dept-destination" />
                <span>Suggested department transfer destination</span>
              </label>
            </div>

            <div class="warehouse-page__section-title">Location</div>
            <div class="warehouse-page__grid-2">
              <label class="warehouse-page__field">
                Address Line 1
                <input pInputText formControlName="addressLine1" />
              </label>
              <label class="warehouse-page__field">
                Address Line 2
                <input pInputText formControlName="addressLine2" />
              </label>
              <label class="warehouse-page__field">
                City
                <input pInputText formControlName="city" />
              </label>
              <label class="warehouse-page__field">
                Region
                <input pInputText formControlName="region" />
              </label>
            </div>

            <div class="warehouse-page__section-title">Management</div>
            <div class="warehouse-page__grid-2">
              <label class="warehouse-page__field">
                Manager Name
                <input pInputText formControlName="managerName" />
              </label>
              <label class="warehouse-page__field">
                Manager Contact
                <input pInputText formControlName="managerContact" />
              </label>
              <label class="warehouse-page__field warehouse-page__field--span-2">
                Capacity Notes
                <input pInputText formControlName="capacityNotes" />
              </label>
            </div>
          </form>
          <ng-template #footer>
            <div class="warehouse-page__form-actions">
              @if (editingWarehouseId()) {
                <p-button severity="secondary" [text]="true" label="Cancel" (onClick)="warehouseDialogVisible.set(false)" />
              }
              <p-button
                type="submit"
                form="warehouse-form"
                [loading]="creatingWarehouse()"
                [disabled]="warehouseForm.invalid"
                [label]="editingWarehouseId() ? 'Save Changes' : 'Add Warehouse'"
              />
            </div>
          </ng-template>
        </p-dialog>

        <p-card>
            <ng-template #header>
              <div class="warehouse-page__card-header">
                <span class="warehouse-page__card-title">Warehouses</span>
                <label class="warehouse-page__toggle" for="warehouse-show-inactive">
                  <p-checkbox
                    inputId="warehouse-show-inactive"
                    [ngModel]="showInactiveWarehouses()"
                    (ngModelChange)="toggleShowInactiveWarehouses()"
                    [binary]="true"
                  />
                  Show inactive
                </label>
              </div>
            </ng-template>

            <p-iconfield class="warehouse-page__search">
              <p-inputicon styleClass="pi pi-search" />
              <input
                pInputText
                placeholder="Search warehouses..."
                [ngModel]="warehouseSearch()"
                (ngModelChange)="onWarehouseSearchChange($event)"
                [ngModelOptions]="{ standalone: true }"
              />
            </p-iconfield>

            @if (warehouses().length === 0) {
              <div class="warehouse-page__empty">
                <span class="inventory-empty__icon"><i class="pi pi-building" aria-hidden="true"></i></span>
                <p class="inventory-empty__title">No warehouses yet</p>
                <p class="inventory-empty__subtitle">Add one using the 'New Warehouse' button above.</p>
              </div>
            } @else {
              <p-table
                [value]="warehouses()"
                selectionMode="single"
                [selection]="selectedWarehouse()"
                dataKey="id"
                styleClass="inventory-table"
                (onRowSelect)="onWarehouseRowSelect($event.data)"
              >
                <ng-template #header>
                  <tr>
                    <th>Code</th>
                    <th>Name</th>
                    <th>Type</th>
                    <th>Manager</th>
                    <th>Status</th>
                    <th class="warehouse-page__actions-col">Actions</th>
                  </tr>
                </ng-template>
                <ng-template #body let-warehouse>
                  <tr [pSelectableRow]="warehouse">
                    <td class="warehouse-page__code">{{ warehouse.code }}</td>
                    <td>{{ warehouse.name }}</td>
                    <td><p-tag [severity]="warehouseTypeSeverity(warehouse.type)" [value]="warehouseTypeLabel(warehouse.type)" /></td>
                    <td style="display: flex; align-items: center; gap: var(--gl-space-2)">
                      <span>{{ warehouse.managerName || '—' }}{{ warehouse.managerContact ? ' (' + warehouse.managerContact + ')' : '' }}</span>
                      @if (permissionService.hasPermission('inventory:warehouses:write')) {
                        <p-button
                          severity="secondary"
                          [text]="true"
                          icon="pi pi-pencil"
                          ariaLabel="Edit manager contact"
                          (onClick)="startEditManager(warehouse)"
                        />
                      }
                    </td>
                    <td><p-tag [severity]="warehouse.isActive ? 'success' : 'secondary'" [value]="warehouse.isActive ? 'Active' : 'Inactive'" /></td>
                    <td class="warehouse-page__actions-col">
                      @if (permissionService.hasPermission('inventory:warehouses:write')) {
                        <p-button severity="secondary" [text]="true" icon="pi pi-pencil" (onClick)="startEditWarehouse(warehouse)" />
                        <p-button
                          severity="secondary"
                          [text]="true"
                          [label]="warehouse.isActive ? 'Deactivate' : 'Activate'"
                          (onClick)="toggleWarehouseActive(warehouse)"
                        />
                      }
                    </td>
                  </tr>
                </ng-template>
              </p-table>
            }
          </p-card>

        @if (selectedWarehouse(); as warehouse) {
          <div class="warehouse-page__location-header">
            @if (permissionService.hasPermission('inventory:warehouse-locations:write')) {
              <p-button icon="pi pi-plus" label="New Location" (onClick)="openNewLocationDialog()" />
            }
          </div>

          <p-dialog
            [(visible)]="locationDialogVisible"
            (onHide)="cancelEditLocation()"
            [modal]="true"
            [style]="{ width: '28rem' }"
            [header]="editingLocationId() ? 'Edit Location' : 'New Location'"
          >
            <p class="warehouse-page__hint">Locations are specific bins, shelves, or areas within this warehouse used for stock placement.</p>
            <form [formGroup]="locationForm" (ngSubmit)="saveLocation(warehouse.id)" class="warehouse-page__form">
              @if (!editingLocationId()) {
                <label class="warehouse-page__field">
                  Code <span class="warehouse-page__required" aria-hidden="true">*</span>
                  <input pInputText formControlName="code" />
                </label>
              }
              <label class="warehouse-page__field">
                Name <span class="warehouse-page__required" aria-hidden="true">*</span>
                <input pInputText formControlName="name" />
              </label>
              <label class="warehouse-page__field">
                Name (Arabic)
                <input pInputText formControlName="arabicName" class="gl-rtl-field" placeholder="اسم الموقع" />
              </label>
              <div class="warehouse-page__form-actions">
                @if (editingLocationId()) {
                  <p-button severity="secondary" [text]="true" label="Cancel" (onClick)="locationDialogVisible.set(false)" />
                }
                <p-button
                  type="submit"
                  [loading]="creatingLocation()"
                  [disabled]="locationForm.invalid"
                  [label]="editingLocationId() ? 'Save Changes' : 'Add Location'"
                />
              </div>
            </form>
          </p-dialog>

          <p-card>
              <ng-template #header>
                <div class="warehouse-page__card-header">
                  <span class="warehouse-page__card-title">Locations in {{ warehouse.name }}</span>
                  <label class="warehouse-page__toggle" for="warehouse-locations-show-inactive">
                    <p-checkbox
                      inputId="warehouse-locations-show-inactive"
                      [ngModel]="showInactiveLocations()"
                      (ngModelChange)="toggleShowInactiveLocations(warehouse.id)"
                      [binary]="true"
                    />
                    Show inactive
                  </label>
                </div>
              </ng-template>

              <p-iconfield class="warehouse-page__search">
                <p-inputicon styleClass="pi pi-search" />
                <input
                  pInputText
                  placeholder="Search locations..."
                  [ngModel]="locationSearch()"
                  (ngModelChange)="onLocationSearchChange($event, warehouse.id)"
                  [ngModelOptions]="{ standalone: true }"
                />
              </p-iconfield>

              @if (locations().length === 0) {
                <div class="warehouse-page__empty">
                  <span class="inventory-empty__icon"><i class="pi pi-map-marker" aria-hidden="true"></i></span>
                  <p class="inventory-empty__title">No locations yet</p>
                  <p class="inventory-empty__subtitle">Add one using the 'New Location' button above.</p>
                </div>
              } @else {
                <ul class="warehouse-page__list">
                  @for (location of locations(); track location.id) {
                    <li class="warehouse-page__list-row">
                      <span class="warehouse-page__location-name">
                        <span class="warehouse-page__code">{{ location.code }}</span>
                        <span>{{ location.name }}</span>
                        <p-tag [severity]="location.isActive ? 'success' : 'secondary'" [value]="location.isActive ? 'Active' : 'Inactive'" />
                      </span>
                      <span>
                        @if (permissionService.hasPermission('inventory:warehouse-locations:write')) {
                          <p-button severity="secondary" [text]="true" icon="pi pi-pencil" (onClick)="startEditLocation(location)" />
                          <p-button
                            severity="secondary"
                            [text]="true"
                            [label]="location.isActive ? 'Deactivate' : 'Activate'"
                            (onClick)="toggleLocationActive(warehouse.id, location)"
                          />
                        }
                      </span>
                    </li>
                  }
                </ul>
              }
          </p-card>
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
  protected readonly permissionService = inject(PermissionService);

  protected readonly warehouses = signal<Warehouse[]>([]);
  protected readonly locations = signal<WarehouseLocation[]>([]);
  protected readonly selectedWarehouse = signal<Warehouse | null>(null);
  protected readonly creatingWarehouse = signal(false);
  protected readonly creatingLocation = signal(false);
  protected readonly showInactiveWarehouses = signal(false);
  protected readonly showInactiveLocations = signal(false);
  protected readonly warehouseSearch = signal('');
  protected readonly locationSearch = signal('');
  protected readonly editingWarehouseId = signal<string | null>(null);
  protected readonly editingLocationId = signal<string | null>(null);
  protected readonly warehouseDialogVisible = signal(false);
  protected readonly locationDialogVisible = signal(false);
  protected readonly managerDialogVisible = signal(false);
  protected readonly savingManager = signal(false);
  private editingManagerWarehouseId: string | null = null;

  private readonly warehouseSearchChanged = new Subject<string>();
  private readonly locationSearchChanged = new Subject<{ search: string; warehouseId: string }>();

  protected readonly warehouseTypeOptions = WAREHOUSE_TYPE_OPTIONS;

  protected warehouseTypeLabel(type: WarehouseType): string {
    return this.warehouseTypeOptions.find((option) => option.value === type)?.label ?? type;
  }

  protected warehouseTypeSeverity(type: WarehouseType) {
    return WAREHOUSE_TYPE_SEVERITY[type];
  }

  protected readonly warehouseForm = this.formBuilder.nonNullable.group({
    code: ['', Validators.required],
    name: ['', Validators.required],
    arabicName: [''],
    type: ['MainWarehouse' as WarehouseType, Validators.required],
    addressLine1: [''],
    addressLine2: [''],
    city: [''],
    region: [''],
    managerName: [''],
    managerContact: [''],
    capacityNotes: [''],
    isDepartmentDestination: [false],
  });

  protected readonly locationForm = this.formBuilder.nonNullable.group({
    code: ['', Validators.required],
    name: ['', Validators.required],
    arabicName: [''],
  });

  protected readonly managerForm = this.formBuilder.nonNullable.group({
    managerName: [''],
    managerContact: [''],
  });

  constructor() {
    this.loadWarehouses();

    this.warehouseSearchChanged.pipe(debounceTime(300)).subscribe((search) => {
      this.warehouseSearch.set(search);
      this.loadWarehouses();
    });

    this.locationSearchChanged.pipe(debounceTime(300)).subscribe(({ search, warehouseId }) => {
      this.locationSearch.set(search);
      this.loadLocations(warehouseId);
    });
  }

  protected onWarehouseSearchChange(search: string): void {
    this.warehouseSearchChanged.next(search);
  }

  protected onLocationSearchChange(search: string, warehouseId: string): void {
    this.locationSearchChanged.next({ search, warehouseId });
  }

  protected onWarehouseRowSelect(data: Warehouse | Warehouse[] | undefined): void {
    if (data && !Array.isArray(data)) {
      this.selectWarehouse(data);
    }
  }

  protected selectWarehouse(warehouse: Warehouse): void {
    this.selectedWarehouse.set(warehouse);
    this.showInactiveLocations.set(false);
    this.locationSearch.set('');
    this.editingLocationId.set(null);
    this.locationForm.reset();
    this.locationDialogVisible.set(false);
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

  protected openNewWarehouseDialog(): void {
    this.cancelEditWarehouse();
    this.warehouseDialogVisible.set(true);
  }

  protected startEditWarehouse(warehouse: Warehouse): void {
    this.editingWarehouseId.set(warehouse.id);
    this.warehouseForm.patchValue({
      code: warehouse.code,
      name: warehouse.name,
      arabicName: warehouse.arabicName ?? '',
      type: warehouse.type,
      addressLine1: warehouse.addressLine1 ?? '',
      addressLine2: warehouse.addressLine2 ?? '',
      city: warehouse.city ?? '',
      region: warehouse.region ?? '',
      managerName: warehouse.managerName ?? '',
      managerContact: warehouse.managerContact ?? '',
      capacityNotes: warehouse.capacityNotes ?? '',
      isDepartmentDestination: warehouse.isDepartmentDestination,
    });
    this.warehouseDialogVisible.set(true);
  }

  protected cancelEditWarehouse(): void {
    this.editingWarehouseId.set(null);
    this.warehouseForm.reset();
  }

  protected openNewLocationDialog(): void {
    this.cancelEditLocation();
    this.locationDialogVisible.set(true);
  }

  protected startEditLocation(location: WarehouseLocation): void {
    this.editingLocationId.set(location.id);
    this.locationForm.patchValue({ code: location.code, name: location.name, arabicName: location.arabicName ?? '' });
    this.locationDialogVisible.set(true);
  }

  protected cancelEditLocation(): void {
    this.editingLocationId.set(null);
    this.locationForm.reset();
  }

  protected saveWarehouse(): void {
    if (this.warehouseForm.invalid) {
      return;
    }

    const value = this.warehouseForm.getRawValue();
    const editingId = this.editingWarehouseId();
    this.creatingWarehouse.set(true);

    const depthFields = {
      type: value.type,
      arabicName: value.arabicName || null,
      addressLine1: value.addressLine1 || null,
      addressLine2: value.addressLine2 || null,
      city: value.city || null,
      region: value.region || null,
      managerName: value.managerName || null,
      managerContact: value.managerContact || null,
      capacityNotes: value.capacityNotes || null,
      isDepartmentDestination: value.isDepartmentDestination,
    };

    const request$: Observable<unknown> = editingId
      ? this.warehouseService.update(editingId, { name: value.name, ...depthFields })
      : this.warehouseService.create({ code: value.code, name: value.name, ...depthFields }, crypto.randomUUID());

    request$.subscribe({
      next: () => {
        this.toastService.success(editingId ? 'Warehouse updated.' : 'Warehouse created.');
        this.warehouseForm.reset();
        this.editingWarehouseId.set(null);
        this.creatingWarehouse.set(false);
        this.warehouseDialogVisible.set(false);
        this.loadWarehouses();
      },
      error: () => {
        this.toastService.error(editingId ? 'Failed to update warehouse.' : 'Failed to create warehouse.');
        this.creatingWarehouse.set(false);
      },
    });
  }

  protected saveLocation(warehouseId: string): void {
    if (this.locationForm.invalid) {
      return;
    }

    const value = this.locationForm.getRawValue();
    const editingId = this.editingLocationId();
    this.creatingLocation.set(true);

    const request$: Observable<unknown> = editingId
      ? this.warehouseService.updateLocation(warehouseId, editingId, { name: value.name, arabicName: value.arabicName || null })
      : this.warehouseService.createLocation(
          warehouseId,
          { code: value.code, name: value.name, arabicName: value.arabicName || null },
          crypto.randomUUID(),
        );

    request$.subscribe({
      next: () => {
        this.toastService.success(editingId ? 'Location updated.' : 'Location created.');
        this.locationForm.reset();
        this.editingLocationId.set(null);
        this.creatingLocation.set(false);
        this.locationDialogVisible.set(false);
        this.loadLocations(warehouseId);
      },
      error: () => {
        this.toastService.error(editingId ? 'Failed to update location.' : 'Failed to create location.');
        this.creatingLocation.set(false);
      },
    });
  }

  protected startEditManager(warehouse: Warehouse): void {
    this.editingManagerWarehouseId = warehouse.id;
    this.managerForm.setValue({
      managerName: warehouse.managerName ?? '',
      managerContact: warehouse.managerContact ?? '',
    });
    this.managerDialogVisible.set(true);
  }

  protected cancelEditManager(): void {
    this.editingManagerWarehouseId = null;
    this.managerForm.reset();
  }

  protected saveManager(): void {
    const warehouseId = this.editingManagerWarehouseId;
    if (!warehouseId) {
      return;
    }

    const value = this.managerForm.getRawValue();
    this.savingManager.set(true);

    this.warehouseService.updateManager(warehouseId, value.managerName || null, value.managerContact || null).subscribe({
      next: () => {
        this.toastService.success('Manager contact updated.');
        this.savingManager.set(false);
        this.managerDialogVisible.set(false);
        this.editingManagerWarehouseId = null;
        this.loadWarehouses();
      },
      error: () => {
        this.toastService.error('Failed to update manager contact.');
        this.savingManager.set(false);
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
    this.warehouseService
      .list(this.showInactiveWarehouses(), this.warehouseSearch() || null)
      .subscribe((warehouses) => this.warehouses.set(warehouses));
  }

  private loadLocations(warehouseId: string): void {
    this.warehouseService
      .listLocations(warehouseId, this.showInactiveLocations(), this.locationSearch() || null)
      .subscribe((locations) => this.locations.set(locations));
  }
}
