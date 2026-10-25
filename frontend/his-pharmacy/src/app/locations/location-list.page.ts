import { ChangeDetectionStrategy, Component, computed, inject, signal } from '@angular/core';
import { FormBuilder, FormsModule, ReactiveFormsModule, Validators } from '@angular/forms';
import { Observable } from 'rxjs';
import {
  AppShellLayoutComponent,
  DataTableCellDirective,
  DataTableComponent,
  LocalizedNamePipe,
  PermissionService,
  ToastService,
  type DataTableColumn,
  type DataTableRowAction,
} from '@greenland/his-shared';
import { TranslatePipe, TranslateService } from '@ngx-translate/core';
import { AutoCompleteCompleteEvent, AutoCompleteModule } from 'primeng/autocomplete';
import { ButtonModule } from 'primeng/button';
import { CheckboxModule } from 'primeng/checkbox';
import { DialogModule } from 'primeng/dialog';
import { InputNumberModule } from 'primeng/inputnumber';
import { InputTextModule } from 'primeng/inputtext';
import { MessageModule } from 'primeng/message';
import { SelectModule } from 'primeng/select';
import { TagModule } from 'primeng/tag';
import { PharmacyNavComponent } from '../shared/pharmacy-nav.component';
import { PharmacyLocation, PharmacyServiceType, SavePharmacyLocationRequest } from './location.models';
import { LocationService, PharmacyWarehouse } from './location.service';

const SERVICE_TYPES: PharmacyServiceType[] = [
  'Central',
  'Inpatient',
  'Outpatient',
  'Emergency',
  'OperatingRoom',
  'Satellite',
  'Oncology',
  'IvRoom',
];

/**
 * Pharmacy service locations (spec §4). The warehouse column is the whole point: a pharmacy location
 * is a service point over Inventory's stock, and this screen never offers a quantity to edit --
 * on-hand belongs to the Inventory ledger (spec §9).
 */
@Component({
  selector: 'his-pharmacy-location-list-page',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [
    AppShellLayoutComponent,
    FormsModule,
    ReactiveFormsModule,
    PharmacyNavComponent,
    AutoCompleteModule,
    ButtonModule,
    CheckboxModule,
    DataTableCellDirective,
    DataTableComponent,
    DialogModule,
    InputNumberModule,
    InputTextModule,
    MessageModule,
    SelectModule,
    TagModule,
    TranslatePipe,
    LocalizedNamePipe,
  ],
  template: `
    <gl-app-shell-layout>
      <div gl-sidebar-nav>
        <his-pharmacy-nav />
      </div>

      <div class="locations">
        <p-dialog
          [(visible)]="dialogVisible"
          (onHide)="resetForm()"
          [modal]="true"
          [style]="{ width: '38rem' }"
          [header]="(editingId() ? 'locations.editTitle' : 'locations.newButton') | translate"
        >
          <form [formGroup]="form" (ngSubmit)="save()" class="locations__form">
            <div class="locations__grid">
              <label class="locations__field">
                {{ 'common.code' | translate }} <span aria-hidden="true">*</span>
                <input pInputText formControlName="code" />
              </label>
              <label class="locations__field">
                {{ 'locations.nameEn' | translate }} <span aria-hidden="true">*</span>
                <input pInputText formControlName="nameEn" />
              </label>
              <label class="locations__field">
                {{ 'locations.nameAr' | translate }}
                <input pInputText formControlName="nameAr" class="gl-rtl-field" />
              </label>
              <label class="locations__field" for="loc-service-type">
                {{ 'locations.serviceType' | translate }} <span aria-hidden="true">*</span>
                <p-select
                  inputId="loc-service-type"
                  formControlName="serviceType"
                  [options]="serviceTypeOptions()"
                  optionLabel="label"
                  optionValue="value"
                  appendTo="body"
                />
              </label>
            </div>

            <label class="locations__field" for="loc-warehouse">
              {{ 'locations.warehouse' | translate }} <span aria-hidden="true">*</span>
              <p-autocomplete
                inputId="loc-warehouse"
                [ngModel]="selectedWarehouse()"
                [ngModelOptions]="{ standalone: true }"
                (ngModelChange)="onWarehouseChange($event)"
                [suggestions]="warehouseSuggestions()"
                (completeMethod)="searchWarehouses($event)"
                [forceSelection]="true"
                [delay]="250"
                [showClear]="true"
                fluid
                optionLabel="name"
              >
                <ng-template let-option #item>
                  <div class="locations__option">
                    <span>{{ option.name }}</span>
                    <span class="locations__meta">{{ option.code }}</span>
                  </div>
                </ng-template>
              </p-autocomplete>
              <span class="locations__hint">{{ 'locations.warehouseHint' | translate }}</span>
            </label>

            <label class="locations__check" for="loc-24h">
              <p-checkbox inputId="loc-24h" formControlName="operatesAroundTheClock" [binary]="true" />
              {{ 'locations.operatesAroundTheClock' | translate }}
            </label>

            @if (!form.controls.operatesAroundTheClock.value) {
              <div class="locations__grid">
                <label class="locations__field">
                  {{ 'locations.opensAt' | translate }}
                  <input pInputText type="time" formControlName="opensAt" />
                </label>
                <label class="locations__field">
                  {{ 'locations.closesAt' | translate }}
                  <input pInputText type="time" formControlName="closesAt" />
                </label>
              </div>
            }

            <div class="locations__grid">
              <label class="locations__check" for="loc-controlled">
                <p-checkbox inputId="loc-controlled" formControlName="allowsControlledDrugs" [binary]="true" />
                {{ 'locations.allowsControlledDrugs' | translate }}
              </label>
              <label class="locations__check" for="loc-hazardous">
                <p-checkbox inputId="loc-hazardous" formControlName="allowsHazardous" [binary]="true" />
                {{ 'locations.allowsHazardous' | translate }}
              </label>
              <label class="locations__check" for="loc-compounding">
                <p-checkbox inputId="loc-compounding" formControlName="allowsCompounding" [binary]="true" />
                {{ 'locations.allowsCompounding' | translate }}
              </label>
              <label class="locations__field" for="loc-priority">
                {{ 'locations.fulfillmentPriority' | translate }}
                <p-inputnumber inputId="loc-priority" formControlName="fulfillmentPriority" [min]="1" [max]="1000" />
              </label>
            </div>

            @if (errorMessage(); as message) {
              <p-message severity="error" [closable]="false">{{ message }}</p-message>
            }

            <div class="locations__form-actions">
              <p-button severity="secondary" [text]="true" [label]="'common.cancel' | translate" (onClick)="dialogVisible.set(false)" />
              <p-button
                type="submit"
                [loading]="saving()"
                [disabled]="form.invalid || !selectedWarehouse()"
                [label]="'common.save' | translate"
              />
            </div>
          </form>
        </p-dialog>

        <gl-data-table
          [items]="locations()"
          [columns]="columns()"
          [loading]="loading()"
          [lazy]="false"
          [rowKey]="'id'"
          [title]="'locations.title' | translate"
          [description]="'locations.subtitle' | translate"
          [editable]="canWrite()"
          (edit)="startEdit($event)"
          [rowActions]="rowActions()"
        >
          @if (canWrite()) {
            <p-button toolbar-actions icon="pi pi-plus" [label]="'locations.newButton' | translate" (onClick)="openNew()" />
          }
          <ng-template glCell="name" let-location>
            {{ location.nameEn | localizedName: location.nameAr }}
          </ng-template>
          <ng-template glCell="warehouse" let-location>
            {{ location.warehouseName | localizedName: location.warehouseArabicName }}
          </ng-template>
          <ng-template glCell="capabilities" let-location>
            <div class="locations__capabilities">
              @if (location.allowsControlledDrugs) {
                <p-tag severity="danger" [value]="'locations.controlledShort' | translate" />
              }
              @if (location.allowsHazardous) {
                <p-tag severity="warn" [value]="'locations.hazardousShort' | translate" />
              }
              @if (location.allowsCompounding) {
                <p-tag severity="info" [value]="'locations.compoundingShort' | translate" />
              }
            </div>
          </ng-template>
          <ng-template glCell="status" let-location>
            <p-tag
              [severity]="location.isActive ? 'success' : 'secondary'"
              [value]="(location.isActive ? 'common.active' : 'common.inactive') | translate"
            />
          </ng-template>
        </gl-data-table>
      </div>
    </gl-app-shell-layout>
  `,
  styleUrl: './location-list.page.scss',
})
export class LocationListPage {
  private readonly locationService = inject(LocationService);
  private readonly toastService = inject(ToastService);
  private readonly translate = inject(TranslateService);
  private readonly formBuilder = inject(FormBuilder);
  private readonly permissionService = inject(PermissionService);

  protected readonly locations = signal<PharmacyLocation[]>([]);
  protected readonly loading = signal(false);
  protected readonly saving = signal(false);
  protected readonly dialogVisible = signal(false);
  protected readonly editingId = signal<string | null>(null);
  protected readonly errorMessage = signal<string | null>(null);

  protected readonly selectedWarehouse = signal<PharmacyWarehouse | null>(null);
  protected readonly warehouseSuggestions = signal<PharmacyWarehouse[]>([]);

  protected readonly canWrite = computed(() => this.permissionService.hasPermission('pharmacy:locations:write'));

  protected readonly form = this.formBuilder.nonNullable.group({
    code: ['', Validators.required],
    nameEn: ['', Validators.required],
    nameAr: [''],
    serviceType: ['Outpatient' as PharmacyServiceType, Validators.required],
    operatesAroundTheClock: [false],
    opensAt: [''],
    closesAt: [''],
    allowsControlledDrugs: [false],
    allowsHazardous: [false],
    allowsCompounding: [false],
    fulfillmentPriority: [100, [Validators.required, Validators.min(1)]],
  });

  protected readonly serviceTypeOptions = computed(() => {
    this.translate.currentLang();
    return SERVICE_TYPES.map((value) => ({ value, label: this.translate.instant(`locations.serviceTypes.${value}`) }));
  });

  protected readonly columns = computed<DataTableColumn<PharmacyLocation>[]>(() => {
    this.translate.currentLang();
    return [
      { key: 'code', header: this.translate.instant('common.code'), alwaysVisible: true, cell: (row) => row.code },
      { key: 'name', header: this.translate.instant('common.name'), exportable: false },
      { key: 'serviceType', header: this.translate.instant('locations.serviceType'), cell: (row) => this.translate.instant('locations.serviceTypes.' + row.serviceType) },
      { key: 'warehouse', header: this.translate.instant('locations.warehouse'), exportable: false },
      {
        key: 'hours',
        header: this.translate.instant('locations.hours'),
        cell: (row) =>
          row.operatesAroundTheClock
            ? this.translate.instant('locations.aroundTheClock')
            : row.opensAt && row.closesAt
              ? `${row.opensAt} – ${row.closesAt}`
              : '—',
      },
      { key: 'capabilities', header: this.translate.instant('locations.capabilities'), exportable: false },
      { key: 'status', header: this.translate.instant('common.status'), exportable: false },
    ];
  });

  protected readonly rowActions = computed<DataTableRowAction<PharmacyLocation>[]>(() => {
    this.translate.currentLang();
    if (!this.canWrite()) return [];
    return [
      {
        icon: 'pi pi-check-circle',
        label: this.translate.instant('common.activate'),
        visible: (row) => !row.isActive,
        onClick: (row) => this.toggleActive(row),
      },
      {
        icon: 'pi pi-ban',
        label: this.translate.instant('common.deactivate'),
        visible: (row) => row.isActive,
        onClick: (row) => this.toggleActive(row),
      },
    ];
  });

  constructor() {
    this.load();
  }

  protected searchWarehouses(event: AutoCompleteCompleteEvent): void {
    this.locationService.searchWarehouses(event.query).subscribe({
      next: (rows) => this.warehouseSuggestions.set(rows),
      error: () => this.warehouseSuggestions.set([]),
    });
  }

  protected onWarehouseChange(value: PharmacyWarehouse | string | null): void {
    this.selectedWarehouse.set(typeof value === 'string' ? null : value);
  }

  protected openNew(): void {
    this.resetForm();
    this.dialogVisible.set(true);
  }

  protected startEdit(location: PharmacyLocation): void {
    this.editingId.set(location.id);
    this.errorMessage.set(null);
    this.form.patchValue({
      code: location.code,
      nameEn: location.nameEn,
      nameAr: location.nameAr ?? '',
      serviceType: location.serviceType,
      operatesAroundTheClock: location.operatesAroundTheClock,
      opensAt: toTimeInput(location.opensAt),
      closesAt: toTimeInput(location.closesAt),
      allowsControlledDrugs: location.allowsControlledDrugs,
      allowsHazardous: location.allowsHazardous,
      allowsCompounding: location.allowsCompounding,
      fulfillmentPriority: location.fulfillmentPriority,
    });

    this.selectedWarehouse.set({
      id: location.warehouseId,
      code: location.warehouseCode,
      name: location.warehouseName,
      arabicName: location.warehouseArabicName,
    });

    this.dialogVisible.set(true);
  }

  protected resetForm(): void {
    this.editingId.set(null);
    this.errorMessage.set(null);
    this.form.reset({ serviceType: 'Outpatient', fulfillmentPriority: 100 });
    this.selectedWarehouse.set(null);
  }

  protected save(): void {
    const warehouse = this.selectedWarehouse();

    if (this.form.invalid || !warehouse) {
      return;
    }

    const value = this.form.getRawValue();
    const request: SavePharmacyLocationRequest = {
      code: value.code,
      nameEn: value.nameEn,
      nameAr: value.nameAr || null,
      serviceType: value.serviceType,
      warehouseId: warehouse.id,
      warehouseLocationId: null,
      responsiblePharmacistUserId: null,
      operatesAroundTheClock: value.operatesAroundTheClock,
      opensAt: value.operatesAroundTheClock ? null : toTimeSpan(value.opensAt),
      closesAt: value.operatesAroundTheClock ? null : toTimeSpan(value.closesAt),
      allowsControlledDrugs: value.allowsControlledDrugs,
      allowsHazardous: value.allowsHazardous,
      allowsCompounding: value.allowsCompounding,
      fulfillmentPriority: value.fulfillmentPriority,
    };

    this.errorMessage.set(null);
    this.saving.set(true);

    const editingId = this.editingId();
    const request$: Observable<{ id: string }> = editingId
      ? this.locationService.update(editingId, request)
      : this.locationService.create(request, crypto.randomUUID());

    request$.subscribe({
      next: () => {
        this.toastService.success(this.translate.instant(editingId ? 'locations.updatedToast' : 'locations.createdToast'));
        this.saving.set(false);
        this.dialogVisible.set(false);
        this.resetForm();
        this.load();
      },
      error: (error: { message?: string }) => {
        this.errorMessage.set(error?.message || this.translate.instant('locations.saveError'));
        this.saving.set(false);
      },
    });
  }

  protected toggleActive(location: PharmacyLocation): void {
    this.locationService.setActive(location.id, !location.isActive).subscribe({
      next: () => {
        this.toastService.success(this.translate.instant('locations.statusUpdatedToast'));
        this.load();
      },
      error: () => this.toastService.error(this.translate.instant('locations.statusUpdateError')),
    });
  }

  private load(): void {
    this.loading.set(true);
    this.locationService.list().subscribe({
      next: (rows) => {
        this.locations.set(rows);
        this.loading.set(false);
      },
      error: () => {
        this.toastService.error(this.translate.instant('locations.loadError'));
        this.loading.set(false);
      },
    });
  }
}

/** The API serializes TimeOnly as "HH:mm:ss"; the native time input wants "HH:mm". */
function toTimeInput(value: string | null): string {
  return value ? value.slice(0, 5) : '';
}

function toTimeSpan(value: string): string | null {
  return value ? `${value}:00` : null;
}
