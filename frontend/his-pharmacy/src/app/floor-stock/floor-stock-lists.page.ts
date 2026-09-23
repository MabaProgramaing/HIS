import { DecimalPipe } from '@angular/common';
import { ChangeDetectionStrategy, Component, computed, inject, signal } from '@angular/core';
import { FormsModule } from '@angular/forms';
import { AppShellLayoutComponent, AutocompleteComponent, PermissionService, ToastService } from '@greenland/his-shared';
import { TranslatePipe, TranslateService } from '@ngx-translate/core';
import { ButtonModule } from 'primeng/button';
import { InputNumberModule } from 'primeng/inputnumber';
import { MessageModule } from 'primeng/message';
import { SelectModule } from 'primeng/select';
import { TagModule } from 'primeng/tag';
import { LocationService, PharmacyWarehouse } from '../locations/location.service';
import { PharmacyLocation } from '../locations/location.models';
import { MedicationProduct } from '../products/product.models';
import { ProductService } from '../products/product.service';
import { WardSummary } from '../queue/queue.models';
import { QueueService } from '../queue/queue.service';
import { PharmacyNavComponent } from '../shared/pharmacy-nav.component';
import {
  FloorStockList,
  FloorStockListLine,
  FloorStockReplenishmentMethod,
  SaveFloorStockListRequest,
} from './floor-stock.models';
import { FloorStockService } from './floor-stock.service';

interface EditableLine {
  readonly medicationProductId: string;
  readonly label: string;
  parQuantity: number;
  maxQuantity: number;
  /** Derived by the server from the catalogue, shown here and never set here. */
  readonly isControlled: boolean;
  readonly isHighAlert: boolean;
  readonly requiresWitness: boolean;
}

/**
 * Ward floor-stock lists (HIS-108; spec §21): what a ward is approved to hold, and how much.
 *
 * <p>
 * HIS-078 shipped the ward worklist — what the ward holds now against its par, and the top-ups sent
 * to it — but the list behind it could only be maintained by whoever could reach the endpoint. A
 * ward that needed its paracetamol par raised from 20 to 40 had to ask an administrator.
 * </p>
 *
 * <p>
 * <b>This is not the replenishment page and must not become one.</b> HIS-076's
 * <c>replenishment/</c> worklist is a <em>pharmacy</em> restocking itself from Inventory (a
 * department requisition: the pharmacy asks, Inventory fulfils). A ward top-up is the opposite
 * direction — pharmacy → ward, an Inventory transfer against this list — and it already has its run
 * and variance view on <c>floor-stock/</c>. The two are different movements and are deliberately
 * kept apart.
 * </p>
 *
 * <p>
 * The controlled, high-alert and witness flags on each line are <b>read-only here</b>. The server
 * takes them from the medication catalogue when the list is saved and drops products that are no
 * longer approved, which is the behaviour HIS-093 tested; letting a ward set its own controlled flag
 * would let a ward decide a drug is not controlled.
 * </p>
 */
@Component({
  selector: 'his-pharmacy-floor-stock-lists-page',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [
    AppShellLayoutComponent,
    AutocompleteComponent,
    ButtonModule,
    DecimalPipe,
    FormsModule,
    InputNumberModule,
    MessageModule,
    PharmacyNavComponent,
    SelectModule,
    TagModule,
    TranslatePipe,
  ],
  template: `
    <gl-app-shell-layout>
      <div gl-sidebar-nav>
        <his-pharmacy-nav />
      </div>

      <div class="lists">
        <header class="lists__header">
          <div>
            <h1>{{ 'floorStockLists.title' | translate }}</h1>
            <p class="lists__subtitle">{{ 'floorStockLists.subtitle' | translate }}</p>
          </div>
          <p-button
            [label]="'floorStockLists.newList' | translate"
            icon="pi pi-plus"
            [disabled]="!canWrite()"
            (onClick)="startNew()"
          />
        </header>

        @if (error(); as message) {
          <p-message severity="error" [closable]="false">{{ message }}</p-message>
        }

        <div class="lists__layout">
          <aside class="lists__index">
            <h2>{{ 'floorStockLists.existing' | translate }}</h2>
            @for (list of lists(); track list.id) {
              <button
                type="button"
                class="lists__index-item"
                [class.lists__index-item--active]="selectedId() === list.id"
                (click)="select(list)"
              >
                <span class="lists__index-title">{{ list.wardNameEn }}</span>
                <span class="lists__meta">{{ list.pharmacyLocationName }} · {{ list.lines.length }}</span>
                @if (!list.isActive) {
                  <p-tag severity="secondary" [value]="'floorStockLists.inactive' | translate" />
                }
              </button>
            } @empty {
              <p class="lists__meta">{{ 'floorStockLists.none' | translate }}</p>
            }
          </aside>

          <section class="lists__editor">
            @if (editing()) {
              <div class="lists__grid">
                <label class="lists__field" for="fsl-ward">
                  <span>{{ 'floorStockLists.ward' | translate }}</span>
                  <p-select
                    inputId="fsl-ward"
                    [ngModel]="wardId()"
                    (ngModelChange)="wardId.set($event)"
                    [options]="wards()"
                    optionLabel="nameEn"
                    optionValue="id"
                    [disabled]="!isNew()"
                    appendTo="body"
                  />
                </label>

                <label class="lists__field" for="fsl-location">
                  <span>{{ 'floorStockLists.pharmacy' | translate }}</span>
                  <p-select
                    inputId="fsl-location"
                    [ngModel]="pharmacyLocationId()"
                    (ngModelChange)="pharmacyLocationId.set($event)"
                    [options]="locations()"
                    optionLabel="nameEn"
                    optionValue="id"
                    appendTo="body"
                  />
                </label>

                <div class="lists__field">
                  <gl-autocomplete
                    [label]="'floorStockLists.destination' | translate"
                    [hint]="'floorStockLists.destinationHint' | translate"
                    [suggestions]="warehouseSuggestions()"
                    optionLabel="name"
                    [dropdown]="true"
                    [minQueryLength]="0"
                    [ngModel]="warehouse()"
                    (ngModelChange)="onWarehouseChange($event)"
                    (queryChange)="searchWarehouses($event)"
                  />
                </div>

                <label class="lists__field" for="fsl-method">
                  <span>{{ 'floorStockLists.method' | translate }}</span>
                  <p-select
                    inputId="fsl-method"
                    [ngModel]="method()"
                    (ngModelChange)="method.set($event)"
                    [options]="methods"
                    optionLabel="label"
                    optionValue="value"
                    appendTo="body"
                  />
                </label>

                <label class="lists__field" for="fsl-window">
                  <span>{{ 'floorStockLists.window' | translate }}</span>
                  <p-inputnumber
                    inputId="fsl-window"
                    [ngModel]="consumptionWindowDays()"
                    (ngModelChange)="consumptionWindowDays.set($event)"
                    [min]="1"
                    [max]="90"
                    [showButtons]="true"
                  />
                </label>

                <label class="lists__field" for="fsl-manager">
                  <span>{{ 'floorStockLists.manager' | translate }}</span>
                  <p-select
                    inputId="fsl-manager"
                    [ngModel]="managerUserId()"
                    (ngModelChange)="managerUserId.set($event)"
                    [options]="staff()"
                    optionLabel="name"
                    optionValue="id"
                    [showClear]="true"
                    appendTo="body"
                  />
                </label>
              </div>

              @if (method() === 'ConsumptionBased') {
                <p class="lists__hint">{{ 'floorStockLists.consumptionHint' | translate }}</p>
              }

              <h2 class="lists__section">{{ 'floorStockLists.products' | translate }}</h2>

              <div class="lists__add">
                <gl-autocomplete
                  [label]="'floorStockLists.addProduct' | translate"
                  [suggestions]="productSuggestions()"
                  optionLabel="brandNameEn"
                  [minQueryLength]="2"
                  [ngModel]="null"
                  (ngModelChange)="addProduct($event)"
                  (queryChange)="searchProducts($event)"
                />
              </div>

              <table class="lists__table">
                <thead>
                  <tr>
                    <th>{{ 'floorStockLists.product' | translate }}</th>
                    <th class="lists__num">{{ 'floorStock.par' | translate }}</th>
                    <th class="lists__num">{{ 'floorStock.max' | translate }}</th>
                    <th></th>
                  </tr>
                </thead>
                <tbody>
                  @for (line of lines(); track line.medicationProductId) {
                    <tr>
                      <td>
                        <div>{{ line.label }}</div>
                        <div class="lists__flags">
                          @if (line.isControlled) {
                            <p-tag severity="danger" [value]=" 'medications.flags.controlled' | translate" />
                          }
                          @if (line.isHighAlert) {
                            <p-tag severity="warn" [value]=" 'medications.flags.highAlert' | translate" />
                          }
                          @if (line.requiresWitness) {
                            <p-tag severity="secondary" [value]="'floorStock.witnessRequired' | translate" />
                          }
                        </div>
                      </td>
                      <td class="lists__num">
                        <p-inputnumber
                          [ngModel]="line.parQuantity"
                          (ngModelChange)="setPar(line, $event)"
                          [min]="0"
                          [max]="100000"
                        />
                      </td>
                      <td class="lists__num">
                        <p-inputnumber
                          [ngModel]="line.maxQuantity"
                          (ngModelChange)="setMax(line, $event)"
                          [min]="0"
                          [max]="100000"
                        />
                      </td>
                      <td class="lists__num">
                        <p-button
                          [text]="true"
                          severity="danger"
                          icon="pi pi-times"
                          [ariaLabel]="'common.remove' | translate"
                          (onClick)="removeLine(line)"
                        />
                      </td>
                    </tr>
                  } @empty {
                    <tr>
                      <td colspan="4" class="lists__empty">{{ 'floorStockLists.noProducts' | translate }}</td>
                    </tr>
                  }
                </tbody>
              </table>

              @if (invalidLine(); as message) {
                <p-message severity="warn" [closable]="false">{{ message }}</p-message>
              }

              <div class="lists__actions">
                <p-button
                  [label]="'common.save' | translate"
                  [disabled]="!canWrite() || !canSave() || saving()"
                  [loading]="saving()"
                  (onClick)="save()"
                />
              </div>
            } @else {
              <p class="lists__meta">{{ 'floorStockLists.pick' | translate }}</p>
            }
          </section>
        </div>
      </div>
    </gl-app-shell-layout>
  `,
  styleUrl: './floor-stock-lists.page.scss',
})
export class FloorStockListsPage {
  private readonly floorStockService = inject(FloorStockService);
  private readonly queueService = inject(QueueService);
  private readonly locationService = inject(LocationService);
  private readonly productService = inject(ProductService);
  private readonly permissionService = inject(PermissionService);
  private readonly toastService = inject(ToastService);
  private readonly translate = inject(TranslateService);

  protected readonly canWrite = computed(() => this.permissionService.hasPermission('pharmacy:floor-stock:govern'));

  protected readonly methods: { label: string; value: FloorStockReplenishmentMethod }[] = [
    { label: this.translate.instant('floorStockLists.methods.ParLevel'), value: 'ParLevel' },
    { label: this.translate.instant('floorStockLists.methods.ConsumptionBased'), value: 'ConsumptionBased' },
  ];

  protected readonly lists = signal<FloorStockList[]>([]);
  protected readonly wards = signal<WardSummary[]>([]);
  protected readonly locations = signal<PharmacyLocation[]>([]);
  protected readonly staff = signal<{ id: string; name: string }[]>([]);
  protected readonly warehouseSuggestions = signal<PharmacyWarehouse[]>([]);
  protected readonly productSuggestions = signal<MedicationProduct[]>([]);

  protected readonly selectedId = signal<string | null>(null);
  protected readonly editing = signal(false);
  protected readonly isNew = signal(false);
  protected readonly saving = signal(false);
  protected readonly error = signal<string | null>(null);

  protected readonly wardId = signal<string | null>(null);
  protected readonly pharmacyLocationId = signal<string | null>(null);
  protected readonly warehouse = signal<PharmacyWarehouse | null>(null);
  protected readonly destinationLocationId = signal<string | null>(null);
  protected readonly managerUserId = signal<string | null>(null);
  protected readonly method = signal<FloorStockReplenishmentMethod>('ParLevel');
  protected readonly consumptionWindowDays = signal(7);
  protected readonly lines = signal<EditableLine[]>([]);

  /**
   * A max below par is the mistake worth catching before the server does: it reads as a typo but it
   * would make every run propose a top-up the ceiling immediately refuses.
   */
  protected readonly invalidLine = computed(() => {
    const offender = this.lines().find((line) => line.maxQuantity < line.parQuantity);

    return offender ? this.translate.instant('floorStockLists.maxBelowPar', { product: offender.label }) : null;
  });

  protected readonly canSave = computed(
    () =>
      this.wardId() !== null &&
      this.pharmacyLocationId() !== null &&
      this.warehouse() !== null &&
      this.lines().length > 0 &&
      this.invalidLine() === null,
  );

  constructor() {
    this.load();
  }

  protected select(list: FloorStockList): void {
    this.selectedId.set(list.id);
    this.isNew.set(false);
    this.editing.set(true);
    this.error.set(null);

    this.wardId.set(list.wardId);
    this.pharmacyLocationId.set(list.pharmacyLocationId);
    this.warehouse.set({
      id: list.destinationWarehouseId,
      code: '',
      name: list.destinationWarehouseName,
      arabicName: null,
    });
    this.destinationLocationId.set(list.destinationLocationId);
    this.managerUserId.set(list.responsibleNurseManagerUserId);
    this.method.set(list.method);
    this.consumptionWindowDays.set(list.consumptionWindowDays);
    this.lines.set(list.lines.map((line) => this.toEditable(line)));
  }

  protected startNew(): void {
    this.selectedId.set(null);
    this.isNew.set(true);
    this.editing.set(true);
    this.error.set(null);

    this.wardId.set(null);
    this.pharmacyLocationId.set(this.locations()[0]?.id ?? null);
    this.warehouse.set(null);
    this.destinationLocationId.set(null);
    this.managerUserId.set(null);
    this.method.set('ParLevel');
    this.consumptionWindowDays.set(7);
    this.lines.set([]);
  }

  protected searchWarehouses(query: string): void {
    this.locationService.searchWarehouses(query || null).subscribe({
      next: (rows) => this.warehouseSuggestions.set(rows),
      error: () => this.warehouseSuggestions.set([]),
    });
  }

  protected onWarehouseChange(value: unknown): void {
    this.warehouse.set(value && typeof value === 'object' ? (value as PharmacyWarehouse) : null);
  }

  protected searchProducts(query: string): void {
    this.productService.list({ search: query || null, isActive: true, limit: 20 }).subscribe({
      next: (rows) => this.productSuggestions.set(rows),
      error: () => this.productSuggestions.set([]),
    });
  }

  protected addProduct(value: unknown): void {
    if (!value || typeof value !== 'object') {
      return;
    }

    const product = value as MedicationProduct;

    // The same product twice would be two par levels for one shelf; the second is ignored rather
    // than silently replacing the first.
    if (this.lines().some((line) => line.medicationProductId === product.id)) {
      return;
    }

    this.lines.update((rows) => [
      ...rows,
      {
        medicationProductId: product.id,
        label: `${product.brandNameEn} · ${product.code}`,
        parQuantity: 0,
        maxQuantity: 0,
        // Unknown until the server re-derives them from the catalogue on save.
        isControlled: false,
        isHighAlert: false,
        requiresWitness: false,
      },
    ]);
  }

  protected setPar(line: EditableLine, value: number): void {
    this.lines.update((rows) =>
      rows.map((row) => (row.medicationProductId === line.medicationProductId ? { ...row, parQuantity: value ?? 0 } : row)),
    );
  }

  protected setMax(line: EditableLine, value: number): void {
    this.lines.update((rows) =>
      rows.map((row) => (row.medicationProductId === line.medicationProductId ? { ...row, maxQuantity: value ?? 0 } : row)),
    );
  }

  protected removeLine(line: EditableLine): void {
    this.lines.update((rows) => rows.filter((row) => row.medicationProductId !== line.medicationProductId));
  }

  protected save(): void {
    const wardId = this.wardId();
    const pharmacyLocationId = this.pharmacyLocationId();
    const warehouse = this.warehouse();

    if (!wardId || !pharmacyLocationId || !warehouse || !this.canSave()) {
      return;
    }

    const request: SaveFloorStockListRequest = {
      id: this.selectedId(),
      wardId,
      pharmacyLocationId,
      destinationWarehouseId: warehouse.id,
      destinationLocationId: this.destinationLocationId(),
      responsibleNurseManagerUserId: this.managerUserId(),
      method: this.method(),
      consumptionWindowDays: this.consumptionWindowDays(),
      lines: this.lines().map((line) => ({
        medicationProductId: line.medicationProductId,
        parQuantity: line.parQuantity,
        maxQuantity: line.maxQuantity,
      })),
    };

    this.saving.set(true);
    this.error.set(null);

    this.floorStockService.saveList(request).subscribe({
      next: ({ id }) => {
        this.saving.set(false);
        this.toastService.success(this.translate.instant('floorStockLists.savedToast'));
        this.selectedId.set(id);
        this.isNew.set(false);
        this.load(id);
      },
      error: (error: { message?: string }) => {
        this.saving.set(false);
        this.error.set(error?.message || this.translate.instant('floorStockLists.saveError'));
      },
    });
  }

  private toEditable(line: FloorStockListLine): EditableLine {
    return {
      medicationProductId: line.medicationProductId,
      label: `${line.brandNameEn} · ${line.productCode}`,
      parQuantity: line.parQuantity,
      maxQuantity: line.maxQuantity,
      isControlled: line.isControlled,
      isHighAlert: line.isHighAlert,
      requiresWitness: line.requiresWitness,
    };
  }

  private load(reselect: string | null = null): void {
    this.floorStockService.lists({ activeOnly: false }).subscribe({
      next: (rows) => {
        this.lists.set(rows);

        // After a save the server has re-derived the flags and may have dropped a product that is no
        // longer approved, so the editor is refilled from what was actually stored rather than from
        // what was sent.
        const id = reselect ?? this.selectedId();
        const current = id ? rows.find((row) => row.id === id) : null;

        if (current) {
          this.select(current);
        }
      },
      error: () => this.error.set(this.translate.instant('floorStockLists.loadError')),
    });

    this.queueService.wards().subscribe({
      next: (rows) => this.wards.set(rows.filter((ward) => ward.isActive)),
      error: () => this.wards.set([]),
    });

    this.locationService.list({ isActive: true }).subscribe({
      next: (rows) => this.locations.set(rows),
      error: () => this.locations.set([]),
    });

    this.queueService.searchStaff(null).subscribe({
      next: (rows) => this.staff.set(rows.map((member) => ({ id: member.id, name: member.name }))),
      error: () => this.staff.set([]),
    });
  }
}
