import { ChangeDetectionStrategy, Component, computed, inject, signal } from '@angular/core';
import { DecimalPipe } from '@angular/common';
import { FormBuilder, FormsModule, ReactiveFormsModule, Validators } from '@angular/forms';
import { Observable, Subject, debounceTime } from 'rxjs';
import {
  ConfirmDialogService,
  DataTableCellDirective,
  DataTableComponent,
  LocalizedNamePipe,
  PermissionService,
  ToastService,
  type DataTableColumn,
  type DataTableRowAction,
} from '@greenland/his-shared';
import { TranslateService, TranslatePipe } from '@ngx-translate/core';
import { ButtonModule } from 'primeng/button';
import { CardModule } from 'primeng/card';
import { CheckboxModule } from 'primeng/checkbox';
import { IconFieldModule } from 'primeng/iconfield';
import { InputIconModule } from 'primeng/inputicon';
import { InputTextModule } from 'primeng/inputtext';
import { SelectModule } from 'primeng/select';
import { TagModule } from 'primeng/tag';
import { InventoryPageComponent } from '../shared/inventory-page.component';
import { InventoryFormDialogComponent } from '../shared/inventory-form-dialog.component';
import { InventoryDrawerComponent } from '../shared/inventory-drawer.component';
import { Item } from '../items/item.models';
import { ItemService } from '../items/item.service';
import {
  PutawaySuggestion,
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
    FormsModule,
    ReactiveFormsModule,
    InventoryPageComponent,
    InventoryFormDialogComponent,
    InventoryDrawerComponent,
    DecimalPipe,
    ButtonModule,
    CardModule,
    CheckboxModule,
    IconFieldModule,
    InputIconModule,
    InputTextModule,
    SelectModule,
    DataTableCellDirective,
    DataTableComponent,
    TagModule,
    TranslatePipe,
    LocalizedNamePipe,
  ],
  template: `
    <his-inventory-page [title]="'nav.warehouses' | translate"
      [subtitle]="'warehouses.list.subtitle' | translate"
    >
      @if (permissionService.hasPermission('inventory:warehouses:write')) {
            <p-button
          actions icon="pi pi-plus" [label]="'warehouses.list.newButton' | translate" (onClick)="openNewWarehouseDialog()" />
          }

        <his-inventory-form-dialog
          [(visible)]="managerDialogVisible"
          [header]="'warehouses.list.editManagerContact' | translate"
          [saving]="savingManager()"
          [error]="managerError()"
          [submitLabel]="'suppliers.list.saveChanges' | translate"
          (submitted)="saveManager()"
          (cancelled)="cancelEditManager()"
        >
          <p class="inventory-section-hint">{{ 'warehouses.list.editManagerHint' | translate }}</p>
          <div [formGroup]="managerForm" class="warehouse-page__form">
            <label class="inventory-field">
              {{ 'warehouses.list.managerName' | translate }}
              <input pInputText formControlName="managerName" />
            </label>
            <label class="inventory-field">
              {{ 'warehouses.list.managerContact' | translate }}
              <input pInputText formControlName="managerContact" />
            </label>
          </div>
        </his-inventory-form-dialog>

        <!-- Ten fields across three sections is past what a dialog comfortably holds, but a
             warehouse is created rarely and always from this screen; giving it a route of its own
             would cost more than it saves. The shared dialog scrolls, so the length is survivable. -->
        <his-inventory-form-dialog
          [(visible)]="warehouseDialogVisible"
          [header]="(editingWarehouseId() ? 'warehouses.list.editWarehouse' : 'warehouses.list.newButton') | translate"
          [saving]="creatingWarehouse()"
          [submitDisabled]="warehouseForm.invalid"
          [error]="warehouseError()"
          [submitLabel]="(editingWarehouseId() ? 'suppliers.list.saveChanges' : 'warehouses.list.addWarehouse') | translate"
          (submitted)="saveWarehouse()"
          (cancelled)="cancelEditWarehouse()"
        >
          <p class="inventory-section-hint">{{ 'warehouses.list.dialogHint' | translate }}</p>
          <div [formGroup]="warehouseForm" class="warehouse-page__form">
            <h2 class="inventory-section-title">{{ 'warehouses.list.sectionClassification' | translate }}</h2>
            <div class="warehouse-page__grid-2">
              @if (!editingWarehouseId()) {
                <label class="inventory-field">
                  {{ 'common.code' | translate }} <span class="warehouse-page__required" aria-hidden="true">*</span>
                  <input pInputText formControlName="code" [placeholder]="'warehouses.codePlaceholder' | translate" />
                </label>
              }
              <label class="inventory-field">
                {{ 'common.name' | translate }} <span class="warehouse-page__required" aria-hidden="true">*</span>
                <input pInputText formControlName="name" [placeholder]="'warehouses.namePlaceholder' | translate" />
              </label>
              <label class="inventory-field">
                {{ 'items.form.nameArLabel' | translate }}
                <input pInputText formControlName="arabicName" class="gl-rtl-field" placeholder="اسم المخزن" />
              </label>
              <label class="inventory-field" for="warehouse-type">
                {{ 'warehouses.list.type' | translate }} <span class="warehouse-page__required" aria-hidden="true">*</span>
                <p-select
                  inputId="warehouse-type"
                  [options]="warehouseTypeOptions"
                  optionLabel="label"
                  optionValue="value"
                  formControlName="type"
                  [placeholder]="'common.choosePlaceholder' | translate"
                />
              </label>
              <label class="warehouse-page__field warehouse-page__field--checkbox" for="warehouse-dept-destination">
                <p-checkbox formControlName="isDepartmentDestination" [binary]="true" inputId="warehouse-dept-destination" />
                <span>{{ 'warehouses.list.departmentDestination' | translate }}</span>
              </label>
            </div>

            <h2 class="inventory-section-title">{{ 'warehouses.list.sectionLocation' | translate }}</h2>
            <div class="warehouse-page__grid-2">
              <label class="inventory-field">
                {{ 'warehouses.list.addressLine1' | translate }}
                <input pInputText formControlName="addressLine1" />
              </label>
              <label class="inventory-field">
                {{ 'warehouses.list.addressLine2' | translate }}
                <input pInputText formControlName="addressLine2" />
              </label>
              <label class="inventory-field">
                {{ 'warehouses.list.city' | translate }}
                <input pInputText formControlName="city" />
              </label>
              <label class="inventory-field">
                {{ 'warehouses.list.region' | translate }}
                <input pInputText formControlName="region" />
              </label>
            </div>

            <h2 class="inventory-section-title">{{ 'warehouses.list.sectionManagement' | translate }}</h2>
            <div class="warehouse-page__grid-2">
              <label class="inventory-field">
                {{ 'warehouses.list.managerName' | translate }}
                <input pInputText formControlName="managerName" />
              </label>
              <label class="inventory-field">
                {{ 'warehouses.list.managerContact' | translate }}
                <input pInputText formControlName="managerContact" />
              </label>
              <label class="warehouse-page__field warehouse-page__field--span-2">
                {{ 'warehouses.list.capacityNotes' | translate }}
                <input pInputText formControlName="capacityNotes" />
              </label>
            </div>
          </div>
        </his-inventory-form-dialog>

        <p-card>
            <ng-template #header>
              <div class="warehouse-page__card-header">
                <span class="warehouse-page__card-title">{{ 'nav.warehouses' | translate }}</span>
                <label class="inventory-checkbox" for="warehouse-show-inactive">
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

            @if (loadError(); as error) {
              <!-- In place of the table, never beside it: an empty table under an error reads as
                   "there are no warehouses", which is the one meaning it must not carry. -->
              <div class="warehouse-page__empty">
                <span class="inventory-empty__icon"><i class="pi pi-exclamation-triangle" aria-hidden="true"></i></span>
                <p class="inventory-empty__title">{{ error }}</p>
                <p-button
                  severity="secondary"
                  [outlined]="true"
                  [label]="'common.retry' | translate"
                  (onClick)="reloadWarehouses()"
                />
              </div>
            } @else if (warehouses().length === 0 && !loadingWarehouses()) {
              <div class="warehouse-page__empty">
                <span class="inventory-empty__icon"><i class="pi pi-building" aria-hidden="true"></i></span>
                <p class="inventory-empty__title">{{ 'warehouses.list.emptyTitle' | translate }}</p>
                <p class="inventory-empty__subtitle">{{ 'warehouses.list.emptySubtitle' | translate }}</p>
              </div>
            } @else {
              <gl-data-table
                [items]="warehouses()"
                [columns]="warehouseColumns()"
                [lazy]="false"
                [rowKey]="'id'"
                [clickableRows]="true"
                (rowClick)="selectWarehouse($event)"
                [rowClass]="warehouseRowClass"
                [rowActions]="warehouseRowActions()"
              >
                <ng-template glCell="code" let-warehouse><span class="warehouse-page__code">{{ warehouse.code }}</span></ng-template>
                <ng-template glCell="name" let-warehouse>{{ warehouse.name | localizedName: warehouse.arabicName }}</ng-template>
                <ng-template glCell="type" let-warehouse><p-tag [severity]="warehouseTypeSeverity(warehouse.type)" [value]="warehouseTypeLabel(warehouse.type)" /></ng-template>
                <ng-template glCell="manager" let-warehouse>
                  <span style="display: flex; align-items: center; gap: var(--gl-space-2)">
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
                  </span>
                </ng-template>
                <ng-template glCell="status" let-warehouse>
                  <p-tag
                    [severity]="warehouse.isActive ? 'success' : 'secondary'"
                    [value]="warehouse.isActive ? ('common.active' | translate) : ('common.inactive' | translate)"
                  />
                </ng-template>
              </gl-data-table>
            }
          </p-card>

        @if (selectedWarehouse(); as warehouse) {
          <div class="warehouse-page__location-header">
            @if (permissionService.hasPermission('inventory:warehouse-locations:write')) {
              <p-button icon="pi pi-plus" [label]="'warehouses.list.newLocation' | translate" (onClick)="openNewLocationDialog()" />
            }
          </div>

          <his-inventory-form-dialog
            [(visible)]="locationDialogVisible"
            [header]="(editingLocationId() ? 'warehouses.list.editLocation' : 'warehouses.list.newLocation') | translate"
            [saving]="creatingLocation()"
            [submitDisabled]="locationForm.invalid"
            [error]="locationError()"
            [submitLabel]="(editingLocationId() ? 'suppliers.list.saveChanges' : 'warehouses.list.addLocation') | translate"
            (submitted)="saveLocation(warehouse.id)"
            (cancelled)="cancelEditLocation()"
          >
            <p class="inventory-section-hint">{{ 'warehouses.list.locationDialogHint' | translate }}</p>
            <div [formGroup]="locationForm" class="warehouse-page__form">
              @if (!editingLocationId()) {
                <label class="inventory-field">
                  {{ 'common.code' | translate }} <span class="warehouse-page__required" aria-hidden="true">*</span>
                  <input pInputText formControlName="code" [placeholder]="'warehouses.locationCodePlaceholder' | translate" />
                </label>
              }
              <label class="inventory-field">
                {{ 'common.name' | translate }} <span class="warehouse-page__required" aria-hidden="true">*</span>
                <input pInputText formControlName="name" [placeholder]="'warehouses.locationNamePlaceholder' | translate" />
              </label>
              <label class="inventory-field">
                {{ 'items.form.nameArLabel' | translate }}
                <input pInputText formControlName="arabicName" class="gl-rtl-field" placeholder="اسم الموقع" />
              </label>
              <label class="inventory-field" for="location-type">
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
              <label class="inventory-field" for="location-level">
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
              <label class="inventory-field">
                {{ 'warehouses.list.locationCapacity' | translate }}
                <input pInputText type="number" formControlName="capacity" />
              </label>
            </div>
          </his-inventory-form-dialog>

          <p-card>
              <ng-template #header>
                <div class="warehouse-page__card-header">
                  <span class="warehouse-page__card-title">{{ 'warehouses.list.locationsIn' | translate }} {{ warehouse.name | localizedName: warehouse.arabicName }}</span>
                  <label class="inventory-checkbox" for="warehouse-locations-show-inactive">
                    <p-checkbox
                      inputId="warehouse-locations-show-inactive"
                      [ngModel]="showInactiveLocations()"
                      (ngModelChange)="toggleShowInactiveLocations(warehouse.id)"
                      [binary]="true"
                    />
                    {{ 'suppliers.list.showInactive' | translate }}
                  </label>

                  <p-button
                    severity="secondary"
                    [text]="true"
                    size="small"
                    icon="pi pi-compass"
                    [label]="'warehouses.list.putaway' | translate"
                    (onClick)="openPutaway(warehouse)"
                  />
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
                  @if (locationsError(); as error) {
                    <span class="inventory-empty__icon"><i class="pi pi-exclamation-triangle" aria-hidden="true"></i></span>
                    <p class="inventory-empty__title">{{ error }}</p>
                  } @else {
                    <span class="inventory-empty__icon"><i class="pi pi-map-marker" aria-hidden="true"></i></span>
                    <p class="inventory-empty__title">{{ 'warehouses.list.noLocationsTitle' | translate }}</p>
                    <p class="inventory-empty__subtitle">{{ 'warehouses.list.noLocationsSubtitle' | translate }}</p>
                  }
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
      </his-inventory-page>

      <!-- Where a pallet should go. The endpoint was tested and had no client at all, so a receiver
           deciding where to put something was reading the location list and guessing -- which is how
           a cold item ends up on an ambient shelf that happened to be empty. -->
      <his-inventory-drawer
        [(visible)]="putawayOpen"
        [header]="'warehouses.list.putaway' | translate"
        [busy]="suggestingPutaway()"
        width="min(40rem, 100vw)"
      >
        <p class="inventory-section-hint">{{ 'warehouses.list.putawayHint' | translate }}</p>

        <div [formGroup]="putawayForm" class="warehouse-page__putaway-form">
          <label class="inventory-field" for="putaway-item">
            {{ 'common.item' | translate }} <span aria-hidden="true">*</span>
            <p-select
              inputId="putaway-item"
              formControlName="itemId"
              [placeholder]="'common.itemPlaceholder' | translate"
              [options]="itemOptions()"
              optionLabel="label"
              optionValue="value"
              [filter]="true"
              filterBy="label"
            />
          </label>

          <label class="inventory-field" for="putaway-quantity">
            {{ 'common.quantity' | translate }} <span aria-hidden="true">*</span>
            <input id="putaway-quantity" pInputText type="number" min="0.0001" step="0.0001" formControlName="quantity" [placeholder]="'common.quantityPlaceholder' | translate" />
          </label>

          <p-button
            [label]="'warehouses.list.putawaySuggest' | translate"
            [loading]="suggestingPutaway()"
            [disabled]="putawayForm.invalid"
            (onClick)="runPutaway()"
          />
        </div>

        @if (putawaySuggestions(); as suggestions) {
          <gl-data-table [items]="suggestions" [columns]="putawayColumns()" [lazy]="false" [rowKey]="'locationId'">
            <ng-template glCell="name" let-row>
              {{ row.name }}
              <p-tag severity="info" [value]="'storageLocationType.' + row.locationType | translate" />
            </ng-template>
            <ng-template glCell="remaining" let-row>
              @if (row.remainingCapacity !== null) {
                {{ row.remainingCapacity | number: '1.0-4' }}
              } @else {
                {{ 'warehouses.list.putawayNoCapacity' | translate }}
              }
            </ng-template>
            <ng-template glCell="match" let-row>
              <!-- The ranking's first key, said out loud: a location restricted to this item's
                   category outranks a bigger one that is not. -->
              @if (row.categoryMatches) {
                <p-tag severity="success" [value]="'warehouses.list.putawayCategoryMatch' | translate" />
              }
            </ng-template>
          </gl-data-table>
        }
      </his-inventory-drawer>
  `,
  styleUrl: './warehouse-list.page.scss',
})
export class WarehouseListPage {
  private readonly warehouseService = inject(WarehouseService);
  private readonly itemService = inject(ItemService);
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

  // ---- Putaway suggestion --------------------------------------------------------------------------

  protected readonly putawayOpen = signal(false);
  protected readonly suggestingPutaway = signal(false);
  protected readonly putawaySuggestions = signal<PutawaySuggestion[] | null>(null);
  protected readonly items = signal<Item[]>([]);
  private putawayWarehouseId = '';

  protected readonly putawayForm = this.formBuilder.nonNullable.group({
    itemId: ['', Validators.required],
    quantity: [1 as number | null, [Validators.required, Validators.min(0.0001)]],
  });

  protected readonly itemOptions = computed(() =>
    this.items().map((item) => ({ value: item.id, label: `${item.code} — ${item.name}` })),
  );

  protected openPutaway(warehouse: Warehouse): void {
    this.putawayWarehouseId = warehouse.id;

    // Last warehouse's answer is not this warehouse's answer.
    this.putawaySuggestions.set(null);
    this.putawayForm.reset({ itemId: '', quantity: 1 });
    this.putawayOpen.set(true);

    // Items are only needed once this drawer is opened, which on a master-data screen is rarely.
    if (!this.items().length) {
      this.itemService.list(null, null).subscribe((page) => this.items.set([...page.items]));
    }
  }

  protected runPutaway(): void {
    if (this.putawayForm.invalid || !this.putawayWarehouseId) {
      return;
    }

    const value = this.putawayForm.getRawValue();

    this.suggestingPutaway.set(true);

    this.warehouseService
      .getPutawaySuggestion(this.putawayWarehouseId, value.itemId, Number(value.quantity))
      .subscribe({
        next: (suggestions) => {
          this.putawaySuggestions.set([...suggestions]);
          this.suggestingPutaway.set(false);
        },
        error: (error: { error?: { detail?: string } }) => {
          this.toastService.error(error.error?.detail ?? this.translate.instant('warehouses.list.putawayError'));
          this.putawaySuggestions.set(null);
          this.suggestingPutaway.set(false);
        },
      });
  }

  /**
   * Failures, each shown where the person caused it: a load in place of its table, a save inside the
   * dialog still on screen. Both loads on this page previously had no error handler at all, so a
   * failure left the previous rows in place with nothing to say they were stale -- which is worse
   * than an empty table, because the list looks fine and is quietly wrong.
   */
  protected readonly loadError = signal<string | null>(null);
  protected readonly locationsError = signal<string | null>(null);
  protected readonly warehouseError = signal<string | null>(null);
  protected readonly managerError = signal<string | null>(null);
  protected readonly locationError = signal<string | null>(null);
  protected readonly loadingWarehouses = signal(false);
  protected readonly loadingLocations = signal(false);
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

  protected readonly warehouseColumns = computed<DataTableColumn<Warehouse>[]>(() => {
    this.translate.currentLang();
    return [
      { key: 'code', header: this.translate.instant('common.code'), alwaysVisible: true, exportable: false },
      { key: 'name', header: this.translate.instant('common.name'), exportable: false },
      { key: 'type', header: this.translate.instant('warehouses.list.type'), exportable: false },
      { key: 'manager', header: this.translate.instant('warehouses.list.manager'), exportable: false },
      { key: 'status', header: this.translate.instant('common.status'), exportable: false },
    ];
  });

  protected readonly warehouseRowClass = (warehouse: Warehouse): string =>
    this.selectedWarehouse()?.id === warehouse.id ? 'warehouse-page__row--selected' : '';

  protected readonly warehouseRowActions = computed<DataTableRowAction<Warehouse>[]>(() => {
    this.translate.currentLang();
    return [
      {
        icon: 'pi pi-pencil',
        label: this.translate.instant('common.edit'),
        visible: () => this.permissionService.hasPermission('inventory:warehouses:write'),
        onClick: (row) => this.startEditWarehouse(row),
      },
      {
        icon: 'pi pi-power-off',
        label: this.translate.instant('items.form.deactivate'),
        severity: 'danger',
        visible: (row) => row.isActive && this.permissionService.hasPermission('inventory:warehouses:write'),
        onClick: (row) => this.toggleWarehouseActive(row),
      },
      {
        icon: 'pi pi-check-circle',
        label: this.translate.instant('items.form.activate'),
        visible: (row) => !row.isActive && this.permissionService.hasPermission('inventory:warehouses:write'),
        onClick: (row) => this.toggleWarehouseActive(row),
      },
    ];
  });

  protected readonly putawayColumns = computed<DataTableColumn<PutawaySuggestion>[]>(() => {
    this.translate.currentLang();
    return [
      { key: 'code', header: this.translate.instant('warehouses.list.locationCode'), alwaysVisible: true, cell: (row) => row.code },
      { key: 'name', header: this.translate.instant('common.name'), exportable: false },
      { key: 'remaining', header: this.translate.instant('warehouses.list.putawayRemaining'), exportable: false },
      { key: 'match', header: '', exportable: false },
    ];
  });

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
    this.warehouseError.set(null);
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
    this.locationError.set(null);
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
        this.warehouseError.set(this.translate.instant(editingId ? 'warehouses.list.updateError' : 'warehouses.list.createError'));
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
        this.locationError.set(this.translate.instant(editingId ? 'warehouses.list.locationUpdateError' : 'warehouses.list.locationCreateError'));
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
    this.managerError.set(null);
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
        this.managerError.set(this.translate.instant('warehouses.list.managerUpdateError'));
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

  protected reloadWarehouses(): void {
    this.loadWarehouses();
  }

  private loadWarehouses(): void {
    this.loadingWarehouses.set(true);
    this.loadError.set(null);

    this.warehouseService.list(this.showInactiveWarehouses(), this.warehouseSearch() || null).subscribe({
      next: (warehouses) => {
        this.warehouses.set(warehouses);
        this.loadingWarehouses.set(false);
      },
      error: () => {
        this.loadError.set(this.translate.instant('warehouses.list.loadError'));
        this.loadingWarehouses.set(false);
      },
    });
  }

  private loadLocations(warehouseId: string): void {
    this.loadingLocations.set(true);
    this.locationsError.set(null);

    this.warehouseService
      .listLocations(warehouseId, this.showInactiveLocations(), this.locationSearch() || null)
      .subscribe({
        next: (locations) => {
          this.locations.set(locations);
          this.loadingLocations.set(false);
        },
        error: () => {
          this.locationsError.set(this.translate.instant('warehouses.list.locationsLoadError'));
          this.loadingLocations.set(false);
        },
      });
  }
}
