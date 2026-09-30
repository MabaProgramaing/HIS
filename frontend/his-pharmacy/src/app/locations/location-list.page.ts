import { ChangeDetectionStrategy, Component, computed, inject, signal } from '@angular/core';
import { FormBuilder, FormsModule, ReactiveFormsModule, Validators } from '@angular/forms';
import { Observable } from 'rxjs';
import { AppShellLayoutComponent, LocalizedNamePipe, PermissionService, ToastService } from '@greenland/his-shared';
import { TranslatePipe, TranslateService } from '@ngx-translate/core';
import { AutoCompleteCompleteEvent, AutoCompleteModule } from 'primeng/autocomplete';
import { ButtonModule } from 'primeng/button';
import { CheckboxModule } from 'primeng/checkbox';
import { DialogModule } from 'primeng/dialog';
import { InputNumberModule } from 'primeng/inputnumber';
import { InputTextModule } from 'primeng/inputtext';
import { MessageModule } from 'primeng/message';
import { SelectModule } from 'primeng/select';
import { TableModule } from 'primeng/table';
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
    DialogModule,
    InputNumberModule,
    InputTextModule,
    MessageModule,
    SelectModule,
    TableModule,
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
        <header class="locations__header">
          <div>
            <h1>{{ 'locations.title' | translate }}</h1>
            <p class="locations__subtitle">{{ 'locations.subtitle' | translate }}</p>
          </div>
          @if (canWrite()) {
            <p-button icon="pi pi-plus" [label]="'locations.newButton' | translate" (onClick)="openNew()" />
          }
        </header>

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

        <p-table [value]="locations()" dataKey="id" [rowHover]="true" [loading]="loading()" styleClass="pharmacy-table">
          <ng-template #header>
            <tr>
              <th>{{ 'common.code' | translate }}</th>
              <th>{{ 'common.name' | translate }}</th>
              <th>{{ 'locations.serviceType' | translate }}</th>
              <th>{{ 'locations.warehouse' | translate }}</th>
              <th>{{ 'locations.hours' | translate }}</th>
              <th>{{ 'locations.capabilities' | translate }}</th>
              <th>{{ 'common.status' | translate }}</th>
              <th>{{ 'common.actions' | translate }}</th>
            </tr>
          </ng-template>
          <ng-template #body let-location>
            <tr>
              <td>{{ location.code }}</td>
              <td>{{ location.nameEn | localizedName: location.nameAr }}</td>
              <td>{{ 'locations.serviceTypes.' + location.serviceType | translate }}</td>
              <td>{{ location.warehouseName | localizedName: location.warehouseArabicName }}</td>
              <td>
                @if (location.operatesAroundTheClock) {
                  {{ 'locations.aroundTheClock' | translate }}
                } @else if (location.opensAt && location.closesAt) {
                  {{ location.opensAt }} – {{ location.closesAt }}
                } @else {
                  <span class="locations__meta">—</span>
                }
              </td>
              <td>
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
              </td>
              <td>
                <p-tag
                  [severity]="location.isActive ? 'success' : 'secondary'"
                  [value]="(location.isActive ? 'common.active' : 'common.inactive') | translate"
                />
              </td>
              <td>
                @if (canWrite()) {
                  <p-button icon="pi pi-pencil" [text]="true" [ariaLabel]="'common.edit' | translate" (onClick)="startEdit(location)" />
                  <p-button
                    [text]="true"
                    [label]="(location.isActive ? 'common.deactivate' : 'common.activate') | translate"
                    (onClick)="toggleActive(location)"
                  />
                }
              </td>
            </tr>
          </ng-template>
          <ng-template #emptymessage>
            <tr>
              <td colspan="8" class="locations__empty">{{ 'locations.empty' | translate }}</td>
            </tr>
          </ng-template>
        </p-table>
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
