import { DatePipe } from '@angular/common';
import { ChangeDetectionStrategy, Component, computed, inject, signal } from '@angular/core';
import { Router } from '@angular/router';
import { FormsModule } from '@angular/forms';
import {
  AppShellLayoutComponent,
  DataTableCellDirective,
  DataTableComponent,
  PermissionService,
  ToastService,
  type DataTableColumn,
  type DataTableRowAction,
} from '@greenland/his-shared';
import { TranslatePipe, TranslateService } from '@ngx-translate/core';
import { ButtonModule } from 'primeng/button';
import { CheckboxModule } from 'primeng/checkbox';
import { DialogModule } from 'primeng/dialog';
import { InputNumberModule } from 'primeng/inputnumber';
import { InputTextModule } from 'primeng/inputtext';
import { MessageModule } from 'primeng/message';
import { SelectModule } from 'primeng/select';
import { TagModule } from 'primeng/tag';
import { TextareaModule } from 'primeng/textarea';
import { PharmacyLocation } from '../locations/location.models';
import { LocationService } from '../locations/location.service';
import { MedicationProduct } from '../products/product.models';
import { ProductService } from '../products/product.service';
import { PharmacyLookupComponent } from '../shared/pharmacy-lookup.component';
import { PharmacyLookupItem } from '../shared/pharmacy-reference.service';
import { PharmacyNavComponent } from '../shared/pharmacy-nav.component';
import {
  CompoundedPreparation,
  CompoundingFormula,
  CompoundingOrder,
  CompoundingOrderStatus,
  PREPARATION_CHECK_DIMENSIONS,
  PreparationCheckDimension,
  PreparationIngredientInput,
  PreparationStatus,
} from './compounding.models';
import { CompoundingService } from './compounding.service';

interface PreparationIngredientRow extends PreparationIngredientInput {
  productName: string;
}

/**
 * The compounding worklist (spec §33, §34).
 *
 * Recording a batch and releasing it are two separate acts by two different people: the preparer
 * records what was actually consumed -- which issues the ingredient lots from Inventory -- and a
 * second pharmacist checks it before anything can be dispensed. The page never offers release to the
 * preparer, and the server refuses it anyway.
 */
@Component({
  selector: 'his-pharmacy-compounding-page',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [
    AppShellLayoutComponent,
    DatePipe,
    FormsModule,
    PharmacyNavComponent,
    PharmacyLookupComponent,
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
    TextareaModule,
    TranslatePipe,
  ],
  template: `
    <gl-app-shell-layout>
      <div gl-sidebar-nav>
        <his-pharmacy-nav />
      </div>

      <div class="compounding">
        <header class="compounding__header">
          <div>
            <h1>{{ 'compounding.title' | translate }}</h1>
            <p class="compounding__subtitle">{{ 'compounding.subtitle' | translate }}</p>
          </div>
          <div class="compounding__header-actions">
            @if (canPrepare()) {
              <p-button icon="pi pi-plus" [label]="'compounding.requestBatch' | translate" (onClick)="openRequest()" />
            }
            <p-button icon="pi pi-refresh" [text]="true" [label]="'queue.refresh' | translate" (onClick)="load()" />
          </div>
        </header>

        <div class="compounding__filters">
          <label class="compounding__field" for="compounding-location">
            {{ 'locations.title' | translate }}
            <p-select
              inputId="compounding-location"
              [ngModel]="locationId()"
              (ngModelChange)="onLocationChange($event)"
              [options]="compoundingLocations()"
              optionLabel="nameEn"
              optionValue="id"
              [showClear]="true"
              appendTo="body"
            />
          </label>
          <label class="compounding__toggle" for="compounding-open-only">
            <p-checkbox
              inputId="compounding-open-only"
              [ngModel]="openOnly()"
              (ngModelChange)="toggleOpenOnly()"
              [binary]="true"
            />
            {{ 'compounding.openOnly' | translate }}
          </label>
        </div>

        <h2 class="compounding__section">{{ 'compounding.queue' | translate }}</h2>

        <gl-data-table
          [items]="orders()"
          [columns]="orderColumns()"
          [loading]="loading()"
          [lazy]="false"
          [rowKey]="'id'"
          [rowClass]="orderRowClass"
          [rowActions]="orderRowActions()"
        >
          <ng-template glCell="formula" let-order>
            {{ order.formulaName }} · v{{ order.formulaVersion }}
            <div class="compounding__meta">{{ 'compounding.types.' + order.compoundingType | translate }}</div>
          </ng-template>
          <ng-template glCell="patient" let-order>
            @if (order.patientName) {
              {{ order.patientName }}
              <div class="compounding__meta">{{ order.patientMrn }}</div>
            } @else {
              <span class="compounding__meta">{{ 'compounding.stockBatch' | translate }}</span>
            }
          </ng-template>
          <ng-template glCell="requiredBy" let-order>
            @if (order.requiredBy) {
              {{ order.requiredBy | date: 'short' }}
              @if (order.isOverdue) {
                <p-tag severity="danger" [value]="'compounding.overdue' | translate" />
              }
            } @else {
              —
            }
          </ng-template>
          <ng-template glCell="status" let-order>
            <p-tag
              [severity]="orderTone(order.status)"
              [value]="'compounding.orderStatuses.' + order.status | translate"
            />
          </ng-template>
        </gl-data-table>

        <h2 class="compounding__section">{{ 'compounding.batches' | translate }}</h2>

        <gl-data-table [items]="preparations()" [columns]="preparationColumns()" [lazy]="false" [rowKey]="'id'" [rowActions]="preparationRowActions()">
          <ng-template glCell="batch" let-preparation>
            {{ preparation.batchNumber }}
            <div class="compounding__meta">{{ preparation.compoundingOrderNumber }}</div>
          </ng-template>
          <ng-template glCell="formula" let-preparation>
            {{ preparation.formulaName }} · v{{ preparation.formulaVersion }}
            @for (ingredient of preparation.ingredients; track ingredient.id) {
              <div class="compounding__meta">
                {{ ingredient.productBrandName }} · {{ ingredient.quantity }}
                @if (ingredient.lotNumber) {
                  <span> · {{ ingredient.lotNumber }}</span>
                }
              </div>
            }
          </ng-template>
          <ng-template glCell="yield" let-preparation>
            {{ preparation.actualYield }} / {{ preparation.expectedYield }}
            @if (!preparation.isYieldWithinTolerance) {
              <p-tag severity="warn" [value]="'compounding.outOfTolerance' | translate" />
            }
          </ng-template>
          <ng-template glCell="preparedBy" let-preparation>
            {{ preparation.preparedByName }}
            @if (preparation.checkedByName) {
              <div class="compounding__meta">↳ {{ preparation.checkedByName }}</div>
            }
          </ng-template>
          <ng-template glCell="beyondUseDate" let-preparation>
            @if (preparation.beyondUseDate) {
              {{ preparation.beyondUseDate | date: 'short' }}
            } @else {
              —
            }
          </ng-template>
          <ng-template glCell="status" let-preparation>
            <p-tag
              [severity]="preparationTone(preparation.status)"
              [value]="'compounding.preparationStatuses.' + preparation.status | translate"
            />
            @if (preparation.rejectionReasonName) {
              <div class="compounding__meta">{{ preparation.rejectionReasonName }}</div>
            }
          </ng-template>
        </gl-data-table>

        <p-dialog
          [(visible)]="requestVisible"
          [modal]="true"
          [style]="{ width: '38rem' }"
          [header]="'compounding.requestBatch' | translate"
        >
          <div class="compounding__form">
            <label class="compounding__field" for="request-formula">
              {{ 'compounding.formula' | translate }} <span aria-hidden="true">*</span>
              <p-select
                inputId="request-formula"
                [(ngModel)]="requestVersionId"
                [options]="producibleVersions()"
                optionLabel="label"
                optionValue="value"
                [filter]="true"
                filterBy="label"
                appendTo="body"
              />
            </label>
            <label class="compounding__field" for="request-location">
              {{ 'locations.title' | translate }} <span aria-hidden="true">*</span>
              <p-select
                inputId="request-location"
                [(ngModel)]="requestLocationId"
                [options]="compoundingLocations()"
                optionLabel="nameEn"
                optionValue="id"
                appendTo="body"
              />
            </label>
            <label class="compounding__field" for="request-quantity">
              {{ 'compounding.quantity' | translate }} <span aria-hidden="true">*</span>
              <p-inputnumber inputId="request-quantity" [(ngModel)]="requestQuantity" [min]="0" [maxFractionDigits]="4" />
            </label>
            <label class="compounding__field" for="request-notes">
              {{ 'common.notes' | translate }}
              <textarea id="request-notes" pTextarea rows="2" [(ngModel)]="requestNotes"></textarea>
            </label>

            <p class="compounding__hint">{{ 'compounding.stockBatchHint' | translate }}</p>

            @if (requestError(); as message) {
              <p-message severity="error" [closable]="false">{{ message }}</p-message>
            }

            <div class="compounding__actions">
              <p-button severity="secondary" [text]="true" [label]="'common.cancel' | translate" (onClick)="requestVisible.set(false)" />
              <p-button [disabled]="!canSubmitRequest()" [label]="'common.save' | translate" (onClick)="submitRequest()" />
            </div>
          </div>
        </p-dialog>

        <p-dialog
          [(visible)]="recordVisible"
          [modal]="true"
          [style]="{ width: '46rem' }"
          [header]="'compounding.recordTitle' | translate"
        >
          <div class="compounding__form">
            @if (recordTarget(); as order) {
              <p-message severity="info" [closable]="false">
                {{ order.number }} · {{ order.formulaName }} v{{ order.formulaVersion }} · {{ order.requestedQuantity }}
              </p-message>
            }

            <label class="compounding__field" for="record-yield">
              {{ 'compounding.actualYield' | translate }} <span aria-hidden="true">*</span>
              <p-inputnumber inputId="record-yield" [(ngModel)]="recordYield" [min]="0" [maxFractionDigits]="4" />
            </label>

            <label class="compounding__field" for="record-work-area">
              {{ 'compounding.workArea' | translate }}
              <input id="record-work-area" pInputText [(ngModel)]="recordWorkArea" />
            </label>

            <h3 class="compounding__section">{{ 'compounding.ingredientsUsed' | translate }}</h3>

            <div class="compounding__ingredient-add">
              <p-select
                [(ngModel)]="ingredientProductId"
                [options]="products()"
                optionLabel="brandNameEn"
                optionValue="id"
                [filter]="true"
                filterBy="brandNameEn"
                [showClear]="true"
                appendTo="body"
                [placeholder]="'compounding.selectProduct' | translate"
              />
              <p-inputnumber
                [(ngModel)]="ingredientQuantity"
                [min]="0"
                [maxFractionDigits]="6"
                [placeholder]="'compounding.quantity' | translate"
              />
              <p-button
                icon="pi pi-plus"
                [label]="'compounding.addIngredient' | translate"
                [disabled]="!canAddIngredient()"
                (onClick)="addIngredient()"
              />
            </div>

            <gl-data-table [items]="ingredientRows()" [columns]="ingredientColumns()" [lazy]="false" [rowKey]="'key'" [rowActions]="ingredientRowActions()" />

            <p class="compounding__hint">{{ 'compounding.ingredientHint' | translate }}</p>

            <label class="compounding__toggle" for="record-variance">
              <p-checkbox inputId="record-variance" [(ngModel)]="recordVarianceAcknowledged" [binary]="true" />
              {{ 'compounding.acknowledgeVariance' | translate }}
            </label>

            <label class="compounding__field" for="record-notes">
              {{ 'common.notes' | translate }}
              <textarea id="record-notes" pTextarea rows="2" [(ngModel)]="recordNotes"></textarea>
            </label>

            @if (recordError(); as message) {
              <p-message severity="error" [closable]="false">{{ message }}</p-message>
            }

            <div class="compounding__actions">
              <p-button severity="secondary" [text]="true" [label]="'common.cancel' | translate" (onClick)="recordVisible.set(false)" />
              <p-button [disabled]="!canSubmitRecord()" [label]="'common.save' | translate" (onClick)="submitRecord()" />
            </div>
          </div>
        </p-dialog>

        <p-dialog
          [(visible)]="releaseVisible"
          [modal]="true"
          [style]="{ width: '34rem' }"
          [header]="'compounding.release' | translate"
        >
          <div class="compounding__form">
            <p class="compounding__hint">{{ 'compounding.doubleCheckHint' | translate }}</p>

            @for (dimension of checkDimensions; track dimension) {
              <label class="compounding__toggle" [for]="'release-check-' + dimension">
                <p-checkbox
                  [inputId]="'release-check-' + dimension"
                  [binary]="true"
                  [ngModel]="isChecked(dimension)"
                  (ngModelChange)="toggleCheck(dimension)"
                />
                {{ 'compounding.checkDimensions.' + dimension | translate }}
              </label>
            }

            <label class="compounding__field" for="release-notes">
              {{ 'common.notes' | translate }}
              <textarea id="release-notes" pTextarea rows="2" [(ngModel)]="releaseNotes"></textarea>
            </label>

            @if (releaseError(); as message) {
              <p-message severity="error" [closable]="false">{{ message }}</p-message>
            }

            <div class="compounding__actions">
              <p-button severity="secondary" [text]="true" [label]="'common.cancel' | translate" (onClick)="releaseVisible.set(false)" />
              <p-button [label]="'compounding.release' | translate" (onClick)="submitRelease()" />
            </div>
          </div>
        </p-dialog>

        <p-dialog
          [(visible)]="decisionVisible"
          [modal]="true"
          [style]="{ width: '34rem' }"
          [header]="(decisionMode() === 'reject' ? 'compounding.reject' : 'compounding.quarantine') | translate"
        >
          <div class="compounding__form">
            <his-pharmacy-lookup
              catalog="reason-preparation-rejection"
              [label]="'compounding.reason' | translate"
              [required]="true"
              [(selected)]="decisionReason"
            />
            <label class="compounding__field" for="decision-notes">
              {{ 'common.notes' | translate }}
              <textarea id="decision-notes" pTextarea rows="3" [(ngModel)]="decisionNotes"></textarea>
            </label>

            @if (decisionError(); as message) {
              <p-message severity="error" [closable]="false">{{ message }}</p-message>
            }

            <div class="compounding__actions">
              <p-button severity="secondary" [text]="true" [label]="'common.cancel' | translate" (onClick)="decisionVisible.set(false)" />
              <p-button [disabled]="decisionReason() === null" [label]="'common.save' | translate" (onClick)="submitDecision()" />
            </div>
          </div>
        </p-dialog>
      </div>
    </gl-app-shell-layout>
  `,
  styleUrl: './compounding.page.scss',
})
export class CompoundingPage {
  private readonly compoundingService = inject(CompoundingService);
  private readonly locationService = inject(LocationService);
  private readonly productService = inject(ProductService);
  private readonly permissionService = inject(PermissionService);
  private readonly toastService = inject(ToastService);
  private readonly translate = inject(TranslateService);
  private readonly router = inject(Router);

  protected readonly orders = signal<CompoundingOrder[]>([]);
  protected readonly preparations = signal<CompoundedPreparation[]>([]);
  protected readonly locations = signal<PharmacyLocation[]>([]);
  protected readonly products = signal<MedicationProduct[]>([]);
  protected readonly formulas = signal<CompoundingFormula[]>([]);
  protected readonly loading = signal(false);
  protected readonly locationId = signal<string | null>(null);
  protected readonly openOnly = signal(true);

  protected readonly requestVisible = signal(false);
  protected readonly requestError = signal<string | null>(null);
  protected readonly requestVersionId = signal<string | null>(null);
  protected readonly requestLocationId = signal<string | null>(null);
  protected readonly requestQuantity = signal<number | null>(null);
  protected readonly requestNotes = signal('');

  protected readonly recordVisible = signal(false);
  protected readonly recordError = signal<string | null>(null);
  protected readonly recordTarget = signal<CompoundingOrder | null>(null);
  protected readonly recordYield = signal<number | null>(null);
  protected readonly recordWorkArea = signal('');
  protected readonly recordNotes = signal('');
  protected readonly recordVarianceAcknowledged = signal(false);
  protected readonly recordIngredients = signal<PreparationIngredientRow[]>([]);
  protected readonly ingredientProductId = signal<string | null>(null);
  protected readonly ingredientQuantity = signal<number | null>(null);

  protected readonly checkDimensions = PREPARATION_CHECK_DIMENSIONS;
  protected readonly releaseVisible = signal(false);
  protected readonly releaseError = signal<string | null>(null);
  protected readonly releaseTargetId = signal<string | null>(null);
  protected readonly releaseNotes = signal('');
  protected readonly confirmedChecks = signal<PreparationCheckDimension[]>([]);

  protected readonly decisionVisible = signal(false);
  protected readonly decisionError = signal<string | null>(null);
  protected readonly decisionMode = signal<'reject' | 'quarantine'>('reject');
  protected readonly decisionTargetId = signal<string | null>(null);
  protected readonly decisionReason = signal<PharmacyLookupItem | null>(null);
  protected readonly decisionNotes = signal('');

  protected readonly canPrepare = computed(() => this.permissionService.hasPermission('pharmacy:compounding:prepare'));
  protected readonly canRelease = computed(() => this.permissionService.hasPermission('pharmacy:compounding:release'));

  /** Only locations set up for compounding are offered; the server refuses the rest anyway. */
  protected readonly compoundingLocations = computed(() =>
    this.locations().filter((location) => location.allowsCompounding),
  );

  /** Only published versions can be produced from, so only those are offered as a request target. */
  protected readonly producibleVersions = computed(() =>
    this.formulas().flatMap((formula) =>
      formula.versions
        .filter((version) => version.status === 'Published')
        .map((version) => ({ value: version.id, label: `${formula.nameEn} · v${version.version}` })),
    ),
  );

  protected readonly orderColumns = computed<DataTableColumn<CompoundingOrder>[]>(() => {
    this.translate.currentLang();
    return [
      { key: 'number', header: this.translate.instant('compounding.number'), alwaysVisible: true, cell: (row) => row.number },
      { key: 'formula', header: this.translate.instant('compounding.formula'), exportable: false },
      { key: 'patient', header: this.translate.instant('queue.patient'), exportable: false },
      { key: 'quantity', header: this.translate.instant('compounding.quantity'), cell: (row) => String(row.requestedQuantity) },
      { key: 'requiredBy', header: this.translate.instant('compounding.requiredBy'), exportable: false },
      { key: 'status', header: this.translate.instant('common.status'), exportable: false },
    ];
  });

  protected readonly orderRowClass = (row: CompoundingOrder): string => (row.isOverdue ? 'compounding__row--overdue' : '');

  protected readonly orderRowActions = computed<DataTableRowAction<CompoundingOrder>[]>(() => {
    this.translate.currentLang();
    return [
      {
        icon: 'pi pi-external-link',
        label: this.translate.instant('compounding.open'),
        onClick: (row) => this.router.navigate(['/compounding', row.id]),
      },
      {
        icon: 'pi pi-pencil',
        label: this.translate.instant('compounding.record'),
        visible: (row) => this.canPrepare() && (row.status === 'Requested' || row.status === 'InPreparation'),
        onClick: (row) => this.openRecord(row),
      },
      {
        icon: 'pi pi-times',
        label: this.translate.instant('compounding.cancel'),
        severity: 'danger',
        visible: (row) => this.canPrepare() && row.status === 'Requested',
        onClick: (row) => this.cancelOrder(row),
      },
    ];
  });

  protected readonly preparationColumns = computed<DataTableColumn<CompoundedPreparation>[]>(() => {
    this.translate.currentLang();
    return [
      { key: 'batch', header: this.translate.instant('compounding.batch'), alwaysVisible: true, exportable: false },
      { key: 'formula', header: this.translate.instant('compounding.formula'), exportable: false },
      { key: 'yield', header: this.translate.instant('compounding.yield'), exportable: false },
      { key: 'preparedBy', header: this.translate.instant('compounding.preparedBy'), exportable: false },
      { key: 'beyondUseDate', header: this.translate.instant('compounding.beyondUseDate'), exportable: false },
      { key: 'status', header: this.translate.instant('common.status'), exportable: false },
    ];
  });

  protected readonly preparationRowActions = computed<DataTableRowAction<CompoundedPreparation>[]>(() => {
    this.translate.currentLang();
    return [
      {
        icon: 'pi pi-check',
        label: this.translate.instant('compounding.release'),
        visible: (row) => row.status === 'AwaitingCheck' && this.canRelease(),
        onClick: (row) => this.openRelease(row),
      },
      {
        icon: 'pi pi-times',
        label: this.translate.instant('compounding.reject'),
        severity: 'danger',
        visible: (row) => row.status === 'AwaitingCheck' && this.canRelease(),
        onClick: (row) => this.openDecision(row, 'reject'),
      },
      {
        icon: 'pi pi-exclamation-triangle',
        label: this.translate.instant('compounding.quarantine'),
        severity: 'warn',
        visible: (row) => row.status === 'AwaitingCheck' && this.canRelease(),
        onClick: (row) => this.openDecision(row, 'quarantine'),
      },
    ];
  });

  protected readonly ingredientRows = computed(() =>
    this.recordIngredients().map((ingredient, index) => ({ ...ingredient, key: `${ingredient.medicationProductId}-${index}` })),
  );

  protected readonly ingredientColumns = computed<DataTableColumn<PreparationIngredientRow & { key: string }>[]>(() => {
    this.translate.currentLang();
    return [
      { key: 'product', header: this.translate.instant('products.title'), alwaysVisible: true, cell: (row) => row.productName },
      { key: 'quantity', header: this.translate.instant('compounding.quantity'), cell: (row) => String(row.quantity) },
    ];
  });

  protected readonly ingredientRowActions = computed<DataTableRowAction<PreparationIngredientRow & { key: string }>[]>(() => [
    {
      icon: 'pi pi-trash',
      label: this.translate.instant('compounding.remove'),
      severity: 'danger',
      onClick: (row) => this.removeIngredient(row),
    },
  ]);

  constructor() {
    this.loadLocations();
    this.loadProducts();
    this.loadFormulas();
    this.load();
  }

  protected orderTone(status: CompoundingOrderStatus): 'success' | 'warn' | 'info' | 'secondary' {
    switch (status) {
      case 'Completed':
        return 'success';
      case 'InPreparation':
        return 'info';
      case 'Requested':
        return 'warn';
      default:
        return 'secondary';
    }
  }

  protected preparationTone(status: PreparationStatus): 'success' | 'danger' | 'warn' | 'secondary' {
    switch (status) {
      case 'Released':
        return 'success';
      case 'Rejected':
      case 'Destroyed':
        return 'danger';
      case 'AwaitingCheck':
      case 'Quarantined':
        return 'warn';
      default:
        return 'secondary';
    }
  }

  protected onLocationChange(value: string | null): void {
    this.locationId.set(value);
    this.load();
  }

  protected toggleOpenOnly(): void {
    this.openOnly.set(!this.openOnly());
    this.load();
  }

  protected openRequest(): void {
    this.requestError.set(null);
    this.requestVersionId.set(null);
    this.requestLocationId.set(this.locationId() ?? this.compoundingLocations()[0]?.id ?? null);
    this.requestQuantity.set(null);
    this.requestNotes.set('');
    this.requestVisible.set(true);
  }

  protected canSubmitRequest(): boolean {
    return (
      this.requestVersionId() !== null && this.requestLocationId() !== null && (this.requestQuantity() ?? 0) > 0
    );
  }

  protected submitRequest(): void {
    const versionId = this.requestVersionId();
    const locationId = this.requestLocationId();
    const quantity = this.requestQuantity();

    if (!versionId || !locationId || !quantity) {
      return;
    }

    this.compoundingService
      .createOrder(
        {
          compoundingFormulaVersionId: versionId,
          pharmacyLocationId: locationId,
          requestedQuantity: quantity,
          patientId: null,
          encounterId: null,
          pharmacyOrderId: null,
          requiredBy: null,
          notes: this.requestNotes().trim() || null,
        },
        crypto.randomUUID(),
      )
      .subscribe({
        next: () => {
          this.toastService.success(this.translate.instant('compounding.requestedToast'));
          this.requestVisible.set(false);
          this.load();
        },
        error: (error: { message?: string }) =>
          this.requestError.set(error?.message || this.translate.instant('compounding.saveError')),
      });
  }

  protected cancelOrder(order: CompoundingOrder): void {
    this.compoundingService.cancelOrder(order.id, crypto.randomUUID()).subscribe({
      next: () => {
        this.toastService.success(this.translate.instant('compounding.cancelledToast'));
        this.load();
      },
      error: (error: { message?: string }) =>
        this.toastService.error(error?.message || this.translate.instant('compounding.saveError')),
    });
  }

  protected openRecord(order: CompoundingOrder): void {
    this.recordError.set(null);
    this.recordTarget.set(order);
    this.recordYield.set(order.requestedQuantity);
    this.recordWorkArea.set('');
    this.recordNotes.set('');
    this.recordVarianceAcknowledged.set(false);
    this.recordIngredients.set([]);
    this.ingredientProductId.set(null);
    this.ingredientQuantity.set(null);
    this.recordVisible.set(true);
  }

  protected canAddIngredient(): boolean {
    return this.ingredientProductId() !== null && (this.ingredientQuantity() ?? 0) > 0;
  }

  protected addIngredient(): void {
    const productId = this.ingredientProductId();
    const quantity = this.ingredientQuantity();

    if (!productId || !quantity) {
      return;
    }

    const product = this.products().find((row) => row.id === productId);

    this.recordIngredients.set([
      ...this.recordIngredients(),
      { medicationProductId: productId, quantity, stockLotId: null, productName: product?.brandNameEn ?? '' },
    ]);

    this.ingredientProductId.set(null);
    this.ingredientQuantity.set(null);
  }

  protected removeIngredient(row: { key: string }): void {
    const index = Number(row.key.split('-').pop());
    this.recordIngredients.set(this.recordIngredients().filter((_, position) => position !== index));
  }

  protected canSubmitRecord(): boolean {
    return (this.recordYield() ?? 0) > 0 && this.recordIngredients().length > 0;
  }

  protected submitRecord(): void {
    const order = this.recordTarget();
    const actualYield = this.recordYield();

    if (!order || !actualYield || !this.canSubmitRecord()) {
      return;
    }

    this.compoundingService
      .recordPreparation(
        {
          compoundingOrderId: order.id,
          actualYield,
          ingredients: this.recordIngredients().map((ingredient) => ({
            medicationProductId: ingredient.medicationProductId,
            quantity: ingredient.quantity,
            stockLotId: ingredient.stockLotId,
          })),
          workAreaReference: this.recordWorkArea().trim() || null,
          yieldVarianceAcknowledged: this.recordVarianceAcknowledged(),
          notes: this.recordNotes().trim() || null,
        },
        crypto.randomUUID(),
      )
      .subscribe({
        next: () => {
          this.toastService.success(this.translate.instant('compounding.recordedToast'));
          this.recordVisible.set(false);
          this.load();
        },
        error: (error: { message?: string }) =>
          this.recordError.set(error?.message || this.translate.instant('compounding.saveError')),
      });
  }

  protected openRelease(preparation: CompoundedPreparation): void {
    this.releaseError.set(null);
    this.releaseTargetId.set(preparation.id);
    this.releaseNotes.set('');
    this.confirmedChecks.set([]);
    this.releaseVisible.set(true);
  }

  protected isChecked(dimension: PreparationCheckDimension): boolean {
    return this.confirmedChecks().includes(dimension);
  }

  protected toggleCheck(dimension: PreparationCheckDimension): void {
    const current = this.confirmedChecks();

    this.confirmedChecks.set(
      current.includes(dimension) ? current.filter((value) => value !== dimension) : [...current, dimension],
    );
  }

  protected submitRelease(): void {
    const id = this.releaseTargetId();

    if (!id) {
      return;
    }

    this.compoundingService
      .release(id, this.confirmedChecks(), this.releaseNotes().trim() || null, crypto.randomUUID())
      .subscribe({
        next: () => {
          this.toastService.success(this.translate.instant('compounding.releasedToast'));
          this.releaseVisible.set(false);
          this.load();
        },
        error: (error: { message?: string }) =>
          this.releaseError.set(error?.message || this.translate.instant('compounding.saveError')),
      });
  }

  protected openDecision(preparation: CompoundedPreparation, mode: 'reject' | 'quarantine'): void {
    this.decisionError.set(null);
    this.decisionMode.set(mode);
    this.decisionTargetId.set(preparation.id);
    this.decisionReason.set(null);
    this.decisionNotes.set('');
    this.decisionVisible.set(true);
  }

  protected submitDecision(): void {
    const id = this.decisionTargetId();
    const reason = this.decisionReason();

    if (!id || !reason) {
      return;
    }

    const notes = this.decisionNotes().trim() || null;
    const request =
      this.decisionMode() === 'reject'
        ? this.compoundingService.reject(id, reason.id, notes, crypto.randomUUID())
        : this.compoundingService.quarantine(id, reason.id, notes, crypto.randomUUID());

    request.subscribe({
      next: () => {
        this.toastService.success(this.translate.instant('compounding.decisionRecordedToast'));
        this.decisionVisible.set(false);
        this.load();
      },
      error: (error: { message?: string }) =>
        this.decisionError.set(error?.message || this.translate.instant('compounding.saveError')),
    });
  }

  private loadLocations(): void {
    this.locationService.list({ isActive: true }).subscribe({
      next: (rows) => this.locations.set(rows),
      error: () => this.locations.set([]),
    });
  }

  private loadProducts(): void {
    this.productService.list({ isActive: true, limit: 200 }).subscribe({
      next: (rows) => this.products.set(rows),
      error: () => this.products.set([]),
    });
  }

  private loadFormulas(): void {
    this.compoundingService.formulas({ isActive: true }).subscribe({
      next: (rows) => this.formulas.set(rows),
      error: () => this.formulas.set([]),
    });
  }

  protected load(): void {
    this.loading.set(true);
    const pharmacyLocationId = this.locationId() ?? undefined;

    this.compoundingService.orders({ pharmacyLocationId, openOnly: this.openOnly() }).subscribe({
      next: (rows) => {
        this.orders.set(rows);
        this.loading.set(false);
      },
      error: () => {
        this.toastService.error(this.translate.instant('compounding.loadError'));
        this.loading.set(false);
      },
    });

    this.compoundingService.preparations({ pharmacyLocationId }).subscribe({
      next: (rows) => this.preparations.set(rows),
      error: () => this.preparations.set([]),
    });
  }
}
