import { ChangeDetectionStrategy, Component, inject, signal } from '@angular/core';
import { FormBuilder, FormsModule, ReactiveFormsModule, Validators } from '@angular/forms';
import { Observable, Subject, debounceTime } from 'rxjs';
import { AppShellLayoutComponent, ConfirmDialogService, LocalizedNamePipe, PermissionService, ToastService } from '@greenland/his-shared';
import { TranslateService, TranslatePipe } from '@ngx-translate/core';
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
import {
  STORAGE_LOCATION_LEVEL_OPTIONS,
  STORAGE_LOCATION_TYPE_OPTIONS,
  StorageLocationLevel,
  StorageLocationType,
  WAREHOUSE_TYPE_OPTIONS,
  WAREHOUSE_TYPE_SEVERITY,
  Warehouse,
  WarehouseLocation,
  WarehouseType,
} from './warehouse.models';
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
    TranslatePipe,
    LocalizedNamePipe,
  ],
  template: `
    <gl-app-shell-layout>
      <div gl-sidebar-nav>
        <his-inventory-nav />
      </div>

      <div class="warehouse-page">
        <header class="warehouse-page__header">
          <div>
            <h1>{{ 'nav.warehouses' | translate }}</h1>
            <p class="warehouse-page__subtitle">{{ 'warehouses.list.subtitle' | translate }}</p>
          </div>
          @if (permissionService.hasPermission('inventory:warehouses:write')) {
            <p-button icon="pi pi-plus" [label]="'warehouses.list.newButton' | translate" (onClick)="openNewWarehouseDialog()" />
          }
        </header>

        <p-dialog
          [(visible)]="managerDialogVisible"
          (onHide)="cancelEditManager()"
          [modal]="true"
          [style]="{ width: '24rem' }"
          [header]="'warehouses.list.editManagerContact' | translate"
        >
          <p class="warehouse-page__hint">{{ 'warehouses.list.editManagerHint' | translate }}</p>
          <form [formGroup]="managerForm" (ngSubmit)="saveManager()" class="warehouse-page__form">
            <label class="warehouse-page__field">
              {{ 'warehouses.list.managerName' | translate }}
              <input pInputText formControlName="managerName" />
            </label>
            <label class="warehouse-page__field">
              {{ 'warehouses.list.managerContact' | translate }}
              <input pInputText formControlName="managerContact" />
            </label>
            <div class="warehouse-page__form-actions">
              <p-button
                type="button"
                severity="secondary"
                [text]="true"
                [label]="'common.cancel' | translate"
                [disabled]="savingManager()"
                (onClick)="managerDialogVisible.set(false)"
              />
              <p-button type="submit" [loading]="savingManager()" [label]="'suppliers.list.saveChanges' | translate" />
            </div>
          </form>
        </p-dialog>

        <p-dialog
          [(visible)]="warehouseDialogVisible"
          (onHide)="cancelEditWarehouse()"
          [modal]="true"
          [style]="{ width: '34rem', 'max-height': '90vh' }"
          [contentStyle]="{ 'overflow-y': 'auto' }"
          [header]="(editingWarehouseId() ? 'warehouses.list.editWarehouse' : 'warehouses.list.newButton') | translate"
        >
          <p class="warehouse-page__hint">{{ 'warehouses.list.dialogHint' | translate }}</p>
          <form id="warehouse-form" [formGroup]="warehouseForm" (ngSubmit)="saveWarehouse()" class="warehouse-page__form">
            <div class="warehouse-page__section-title">{{ 'warehouses.list.sectionClassification' | translate }}</div>
            <div class="warehouse-page__grid-2">
              @if (!editingWarehouseId()) {
                <label class="warehouse-page__field">
                  {{ 'common.code' | translate }} <span class="warehouse-page__required" aria-hidden="true">*</span>
                  <input pInputText formControlName="code" />
                </label>
              }
              <label class="warehouse-page__field">
                {{ 'common.name' | translate }} <span class="warehouse-page__required" aria-hidden="true">*</span>
                <input pInputText formControlName="name" />
              </label>
              <label class="warehouse-page__field">
                {{ 'items.form.nameArLabel' | translate }}
                <input pInputText formControlName="arabicName" class="gl-rtl-field" placeholder="اسم المخزن" />
              </label>
              <label class="warehouse-page__field" for="warehouse-type">
                {{ 'warehouses.list.type' | translate }} <span class="warehouse-page__required" aria-hidden="true">*</span>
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
                <span>{{ 'warehouses.list.departmentDestination' | translate }}</span>
              </label>
            </div>

            <div class="warehouse-page__section-title">{{ 'warehouses.list.sectionLocation' | translate }}</div>
            <div class="warehouse-page__grid-2">
              <label class="warehouse-page__field">
                {{ 'warehouses.list.addressLine1' | translate }}
                <input pInputText formControlName="addressLine1" />
              </label>
              <label class="warehouse-page__field">
                {{ 'warehouses.list.addressLine2' | translate }}
                <input pInputText formControlName="addressLine2" />
              </label>
              <label class="warehouse-page__field">
                {{ 'warehouses.list.city' | translate }}
                <input pInputText formControlName="city" />
              </label>
              <label class="warehouse-page__field">
                {{ 'warehouses.list.region' | translate }}
                <input pInputText formControlName="region" />
              </label>
            </div>

            <div class="warehouse-page__section-title">{{ 'warehouses.list.sectionManagement' | translate }}</div>
            <div class="warehouse-page__grid-2">
              <label class="warehouse-page__field">
                {{ 'warehouses.list.managerName' | translate }}
                <input pInputText formControlName="managerName" />
              </label>
              <label class="warehouse-page__field">
                {{ 'warehouses.list.managerContact' | translate }}
                <input pInputText formControlName="managerContact" />
              </label>
              <label class="warehouse-page__field warehouse-page__field--span-2">
                {{ 'warehouses.list.capacityNotes' | translate }}
                <input pInputText formControlName="capacityNotes" />
              </label>
            </div>
          </form>
          <ng-template #footer>
            <div class="warehouse-page__form-actions">
              @if (editingWarehouseId()) {
                <p-button severity="secondary" [text]="true" [label]="'common.cancel' | translate" (onClick)="warehouseDialogVisible.set(false)" />
              }
              <p-button
                type="submit"
                form="warehouse-form"
                [loading]="creatingWarehouse()"
                [disabled]="warehouseForm.invalid"
                [label]="(editingWarehouseId() ? 'suppliers.list.saveChanges' : 'warehouses.list.addWarehouse') | translate"
              />
            </div>
          </ng-template>
        </p-dialog>

        <p-card>
            <ng-template #header>
              <div class="warehouse-page__card-header">
                <span class="warehouse-page__card-title">{{ 'nav.warehouses' | translate }}</span>
                <label class="warehouse-page__toggle" for="warehouse-show-inactive">
                  <p-checkbox
                    inputId="warehouse-show-inactive"
                    [ngModel]="showInactiveWarehouses()"
                    (ngModelChange)="toggleShowInactiveWarehouses()"
                    [binary]="true"
                  />
                  {{ 'suppliers.list.showInactive' | translate }}
                </label>
              </div>
            </ng-template>

            <p-iconfield class="warehouse-page__search">
              <p-inputicon styleClass="pi pi-search" />
              <input
                pInputText
                [placeholder]="'warehouses.list.searchPlaceholder' | translate"
                [ngModel]="warehouseSearch()"
                (ngModelChange)="onWarehouseSearchChange($event)"
                [ngModelOptions]="{ standalone: true }"
              />
            </p-iconfield>

            @if (warehouses().length === 0) {
              <div class="warehouse-page__empty">
                <span class="inventory-empty__icon"><i class="pi pi-building" aria-hidden="true"></i></span>
                <p class="inventory-empty__title">{{ 'warehouses.list.emptyTitle' | translate }}</p>
                <p class="inventory-empty__subtitle">{{ 'warehouses.list.emptySubtitle' | translate }}</p>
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
                    <th>{{ 'common.code' | translate }}</th>
                    <th>{{ 'common.name' | translate }}</th>
                    <th>{{ 'warehouses.list.type' | translate }}</th>
                    <th>{{ 'warehouses.list.manager' | translate }}</th>
                    <th>{{ 'common.status' | translate }}</th>
                    <th class="warehouse-page__actions-col">{{ 'common.actions' | translate }}</th>
                  </tr>
                </ng-template>
                <ng-template #body let-warehouse>
                  <tr [pSelectableRow]="warehouse">
                    <td class="warehouse-page__code">{{ warehouse.code }}</td>
                    <td>{{ warehouse.name | localizedName: warehouse.arabicName }}</td>
                    <td><p-tag [severity]="warehouseTypeSeverity(warehouse.type)" [value]="warehouseTypeLabel(warehouse.type)" /></td>
                    <td style="display: flex; align-items: center; gap: var(--gl-space-2)">
                      <span>{{ warehouse.managerName || '—' }}{{ warehouse.managerContact ? ' (' + warehouse.managerContact + ')' : '' }}</span>
                      @if (permissionService.hasPermission('inventory:warehouses:write')) {
                        <p-button
                          severity="secondary"
                          [text]="true"
                          icon="pi pi-pencil"
                          [ariaLabel]="'warehouses.list.editManagerContactAriaLabel' | translate"
                          (onClick)="startEditManager(warehouse)"
                        />
                      }
                    </td>
                    <td>
                      <p-tag
                        [severity]="warehouse.isActive ? 'success' : 'secondary'"
                        [value]="warehouse.isActive ? ('common.active' | translate) : ('common.inactive' | translate)"
                      />
                    </td>
                    <td class="warehouse-page__actions-col">
                      @if (permissionService.hasPermission('inventory:warehouses:write')) {
                        <p-button severity="secondary" [text]="true" icon="pi pi-pencil" (onClick)="startEditWarehouse(warehouse)" />
                        <p-button
                          severity="secondary"
                          [text]="true"
                          [label]="(warehouse.isActive ? 'items.form.deactivate' : 'items.form.activate') | translate"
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
              <p-button icon="pi pi-plus" [label]="'warehouses.list.newLocation' | translate" (onClick)="openNewLocationDialog()" />
            }
          </div>

          <p-dialog
            [(visible)]="locationDialogVisible"
            (onHide)="cancelEditLocation()"
            [modal]="true"
            [style]="{ width: '28rem' }"
            [header]="(editingLocationId() ? 'warehouses.list.editLocation' : 'warehouses.list.newLocation') | translate"
          >
            <p class="warehouse-page__hint">{{ 'warehouses.list.locationDialogHint' | translate }}</p>
            <form [formGroup]="locationForm" (ngSubmit)="saveLocation(warehouse.id)" class="warehouse-page__form">
              @if (!editingLocationId()) {
                <label class="warehouse-page__field">
                  {{ 'common.code' | translate }} <span class="warehouse-page__required" aria-hidden="true">*</span>
                  <input pInputText formControlName="code" />
                </label>
              }
              <label class="warehouse-page__field">
                {{ 'common.name' | translate }} <span class="warehouse-page__required" aria-hidden="true">*</span>
                <input pInputText formControlName="name" />
              </label>
              <label class="warehouse-page__field">
                {{ 'items.form.nameArLabel' | translate }}
                <input pInputText formControlName="arabicName" class="gl-rtl-field" placeholder="اسم الموقع" />
              </label>
              <label class="warehouse-page__field" for="location-type">
                {{ 'warehouses.list.locationType' | translate }}
                <p-select
                  inputId="location-type"
                  formControlName="locationType"
                  [options]="storageLocationTypeOptions"
                  [placeholder]="'warehouses.list.locationType' | translate"
                >
                  <ng-template #selectedItem let-v>{{ 'storageLocationType.' + v | translate }}</ng-template>
                  <ng-template #item let-v>{{ 'storageLocationType.' + v | translate }}</ng-template>
                </p-select>
              </label>
              <label class="warehouse-page__field" for="location-level">
                {{ 'warehouses.list.locationLevel' | translate }}
                <p-select
                  inputId="location-level"
                  formControlName="level"
                  [options]="storageLocationLevelOptions"
                  [placeholder]="'warehouses.list.locationLevel' | translate"
                >
                  <ng-template #selectedItem let-v>{{ 'storageLocationLevel.' + v | translate }}</ng-template>
                  <ng-template #item let-v>{{ 'storageLocationLevel.' + v | translate }}</ng-template>
                </p-select>
              </label>
              <label class="warehouse-page__field">
                {{ 'warehouses.list.locationCapacity' | translate }}
                <input pInputText type="number" formControlName="capacity" />
              </label>
              <div class="warehouse-page__form-actions">
                @if (editingLocationId()) {
                  <p-button severity="secondary" [text]="true" [label]="'common.cancel' | translate" (onClick)="locationDialogVisible.set(false)" />
                }
                <p-button
                  type="submit"
                  [loading]="creatingLocation()"
                  [disabled]="locationForm.invalid"
                  [label]="(editingLocationId() ? 'suppliers.list.saveChanges' : 'warehouses.list.addLocation') | translate"
                />
              </div>
            </form>
          </p-dialog>

          <p-card>
              <ng-template #header>
                <div class="warehouse-page__card-header">
                  <span class="warehouse-page__card-title">{{ 'warehouses.list.locationsIn' | translate }} {{ warehouse.name | localizedName: warehouse.arabicName }}</span>
                  <label class="warehouse-page__toggle" for="warehouse-locations-show-inactive">
                    <p-checkbox
                      inputId="warehouse-locations-show-inactive"
                      [ngModel]="showInactiveLocations()"
                      (ngModelChange)="toggleShowInactiveLocations(warehouse.id)"
                      [binary]="true"
                    />
                    {{ 'suppliers.list.showInactive' | translate }}
                  </label>
                </div>
              </ng-template>

              <p-iconfield class="warehouse-page__search">
                <p-inputicon styleClass="pi pi-search" />
                <input
                  pInputText
                  [placeholder]="'warehouses.list.searchLocationsPlaceholder' | translate"
                  [ngModel]="locationSearch()"
                  (ngModelChange)="onLocationSearchChange($event, warehouse.id)"
                  [ngModelOptions]="{ standalone: true }"
                />
              </p-iconfield>

              @if (locations().length === 0) {
                <div class="warehouse-page__empty">
                  <span class="inventory-empty__icon"><i class="pi pi-map-marker" aria-hidden="true"></i></span>
                  <p class="inventory-empty__title">{{ 'warehouses.list.noLocationsTitle' | translate }}</p>
                  <p class="inventory-empty__subtitle">{{ 'warehouses.list.noLocationsSubtitle' | translate }}</p>
                </div>
              } @else {
                <ul class="warehouse-page__list">
                  @for (location of locations(); track location.id) {
                    <li class="warehouse-page__list-row">
                      <span class="warehouse-page__location-name">
                        <span class="warehouse-page__code">{{ location.code }}</span>
                        <span>{{ location.name | localizedName: location.arabicName }}</span>
                        <p-tag severity="info" [value]="'storageLocationType.' + location.locationType | translate" />
                        <p-tag
                          [severity]="location.isActive ? 'success' : 'secondary'"
                          [value]="location.isActive ? ('common.active' | translate) : ('common.inactive' | translate)"
                        />
                      </span>
                      <span>
                        @if (permissionService.hasPermission('inventory:warehouse-locations:write')) {
                          <p-button severity="secondary" [text]="true" icon="pi pi-pencil" (onClick)="startEditLocation(location)" />
                          <p-button
                            severity="secondary"
                            [text]="true"
                            [label]="(location.isActive ? 'items.form.deactivate' : 'items.form.activate') | translate"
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
  private readonly translate = inject(TranslateService);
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

  private readonly warehouseTypeLabelKeyByValue: Record<WarehouseType, string> = {
    MainWarehouse: 'warehouses.list.typeMainWarehouse',
    DepartmentalStore: 'warehouses.list.typeDepartmentalStore',
    ColdStorage: 'warehouses.list.typeColdStorage',
    Quarantine: 'warehouses.list.typeQuarantine',
  };

  protected warehouseTypeLabel(type: WarehouseType): string {
    return this.translate.instant(this.warehouseTypeLabelKeyByValue[type]);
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
    locationType: ['Normal' as StorageLocationType],
    level: ['Logical' as StorageLocationLevel],
    capacity: [null as number | null],
  });

  protected readonly storageLocationTypeOptions = STORAGE_LOCATION_TYPE_OPTIONS;
  protected readonly storageLocationLevelOptions = STORAGE_LOCATION_LEVEL_OPTIONS;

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
    this.locationForm.patchValue({
      code: location.code,
      name: location.name,
      arabicName: location.arabicName ?? '',
      locationType: location.locationType,
      level: location.level,
      capacity: location.capacity,
    });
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
        this.toastService.success(this.translate.instant(editingId ? 'warehouses.list.updatedToast' : 'warehouses.list.createdToast'));
        this.warehouseForm.reset();
        this.editingWarehouseId.set(null);
        this.creatingWarehouse.set(false);
        this.warehouseDialogVisible.set(false);
        this.loadWarehouses();
      },
      error: () => {
        this.toastService.error(this.translate.instant(editingId ? 'warehouses.list.updateError' : 'warehouses.list.createError'));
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

    const storageFields = {
      arabicName: value.arabicName || null,
      locationType: value.locationType,
      level: value.level,
      capacity: value.capacity ?? null,
    };
    const request$: Observable<unknown> = editingId
      ? this.warehouseService.updateLocation(warehouseId, editingId, { name: value.name, ...storageFields })
      : this.warehouseService.createLocation(
          warehouseId,
          { code: value.code, name: value.name, ...storageFields },
          crypto.randomUUID(),
        );

    request$.subscribe({
      next: () => {
        this.toastService.success(this.translate.instant(editingId ? 'warehouses.list.locationUpdatedToast' : 'warehouses.list.locationCreatedToast'));
        this.locationForm.reset();
        this.editingLocationId.set(null);
        this.creatingLocation.set(false);
        this.locationDialogVisible.set(false);
        this.loadLocations(warehouseId);
      },
      error: () => {
        this.toastService.error(this.translate.instant(editingId ? 'warehouses.list.locationUpdateError' : 'warehouses.list.locationCreateError'));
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
        this.toastService.success(this.translate.instant('warehouses.list.managerUpdatedToast'));
        this.savingManager.set(false);
        this.managerDialogVisible.set(false);
        this.editingManagerWarehouseId = null;
        this.loadWarehouses();
      },
      error: () => {
        this.toastService.error(this.translate.instant('warehouses.list.managerUpdateError'));
        this.savingManager.set(false);
      },
    });
  }

  protected async toggleWarehouseActive(warehouse: Warehouse): Promise<void> {
    const nextActive = !warehouse.isActive;

    if (!nextActive) {
      const confirmed = await this.confirmDialogService.confirm({
        title: this.translate.instant('warehouses.list.deactivateWarehouseTitle'),
        message: `${this.translate.instant('suppliers.list.deactivateConfirmMessagePrefix')} "${warehouse.name}"? ${this.translate.instant('warehouses.list.deactivateWarehouseMessageSuffix')}`,
        confirmLabel: this.translate.instant('items.form.deactivate'),
        variant: 'danger',
      });

      if (!confirmed) {
        return;
      }
    }

    this.warehouseService.setActive(warehouse.id, nextActive).subscribe({
      next: () => {
        this.toastService.success(this.translate.instant(nextActive ? 'warehouses.list.activatedToast' : 'warehouses.list.deactivatedToast'));
        if (!nextActive && this.selectedWarehouse()?.id === warehouse.id) {
          this.selectedWarehouse.set(null);
        }
        this.loadWarehouses();
      },
      error: () => this.toastService.error(this.translate.instant('warehouses.list.statusUpdateError')),
    });
  }

  protected async toggleLocationActive(warehouseId: string, location: WarehouseLocation): Promise<void> {
    const nextActive = !location.isActive;

    if (!nextActive) {
      const confirmed = await this.confirmDialogService.confirm({
        title: this.translate.instant('warehouses.list.deactivateLocationTitle'),
        message: `${this.translate.instant('suppliers.list.deactivateConfirmMessagePrefix')} "${location.name}"? ${this.translate.instant('warehouses.list.deactivateLocationMessageSuffix')}`,
        confirmLabel: this.translate.instant('items.form.deactivate'),
        variant: 'danger',
      });

      if (!confirmed) {
        return;
      }
    }

    this.warehouseService.setLocationActive(warehouseId, location.id, nextActive).subscribe({
      next: () => {
        this.toastService.success(this.translate.instant(nextActive ? 'warehouses.list.locationActivatedToast' : 'warehouses.list.locationDeactivatedToast'));
        this.loadLocations(warehouseId);
      },
      error: () => this.toastService.error(this.translate.instant('warehouses.list.locationStatusUpdateError')),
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
