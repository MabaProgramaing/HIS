import { ChangeDetectionStrategy, Component, computed, inject, signal } from '@angular/core';
import { DatePipe, DecimalPipe } from '@angular/common';
import { FormBuilder, FormsModule, ReactiveFormsModule, Validators } from '@angular/forms';
import {
  AppShellLayoutComponent,
  ConfirmDialogService,
  LocalizedNamePipe,
  PermissionService,
  ToastService,
} from '@greenland/his-shared';
import { TranslateService, TranslatePipe } from '@ngx-translate/core';
import { ButtonModule } from 'primeng/button';
import { CheckboxModule } from 'primeng/checkbox';
import { DialogModule } from 'primeng/dialog';
import { InputTextModule } from 'primeng/inputtext';
import { MessageModule } from 'primeng/message';
import { SelectModule } from 'primeng/select';
import { TableModule } from 'primeng/table';
import { TabsModule } from 'primeng/tabs';
import { TagModule } from 'primeng/tag';
import { InventoryNavComponent } from '../shared/inventory-nav.component';
import { Item } from '../items/item.models';
import { ItemService } from '../items/item.service';
import { Warehouse } from '../warehouses/warehouse.models';
import { WarehouseService } from '../warehouses/warehouse.service';
import {
  KANBAN_BIN_STATES,
  KanbanBin,
  KanbanBinState,
  REPLENISHMENT_METHODS,
  ReplenishmentMethod,
  ReplenishmentSuggestion,
  StockParLevel,
} from './replenishment.models';
import { ReplenishmentService } from './replenishment.service';

type TagSeverity = 'success' | 'info' | 'warn' | 'danger' | 'secondary';

const BIN_SEVERITY: Record<KanbanBinState, TagSeverity> = {
  InUse: 'success',
  Empty: 'danger',
  Replenishing: 'warn',
};

@Component({
  selector: 'his-inventory-replenishment-page',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [
    AppShellLayoutComponent,
    FormsModule,
    ReactiveFormsModule,
    InventoryNavComponent,
    DatePipe,
    DecimalPipe,
    ButtonModule,
    CheckboxModule,
    DialogModule,
    InputTextModule,
    MessageModule,
    SelectModule,
    TableModule,
    TabsModule,
    TagModule,
    TranslatePipe,
    LocalizedNamePipe,
  ],
  template: `
    <gl-app-shell-layout>
      <div gl-sidebar-nav>
        <his-inventory-nav />
      </div>

      <div class="replenishment">
        <header class="replenishment__header">
          <div>
            <h1>{{ 'nav.replenishment' | translate }}</h1>
            <p class="replenishment__subtitle">{{ 'replenishment.subtitle' | translate }}</p>
          </div>

          @if (permissionService.hasPermission('inventory:parlevels:write')) {
            <p-button [label]="'replenishment.createParLevel' | translate" (onClick)="openCreatePar()" />
          }
        </header>

        <div class="inventory-kpi-grid">
          <div class="inventory-kpi-card inventory-kpi-card--danger">
            <span class="inventory-kpi-card__label">
              <span class="inventory-kpi-card__icon"><i class="pi pi-arrow-down" aria-hidden="true"></i></span>
              {{ 'replenishment.kpiBreached' | translate }}
            </span>
            <span class="inventory-kpi-card__value">{{ breachedCount() }}</span>
          </div>

          <div class="inventory-kpi-card inventory-kpi-card--warning">
            <span class="inventory-kpi-card__label">
              <span class="inventory-kpi-card__icon"><i class="pi pi-inbox" aria-hidden="true"></i></span>
              {{ 'replenishment.kpiEmptyBins' | translate }}
            </span>
            <span class="inventory-kpi-card__value">{{ emptyBinCount() }}</span>
          </div>

          <div class="inventory-kpi-card">
            <span class="inventory-kpi-card__label">
              <span class="inventory-kpi-card__icon"><i class="pi pi-chart-line" aria-hidden="true"></i></span>
              {{ 'replenishment.kpiLevels' | translate }}
            </span>
            <span class="inventory-kpi-card__value">{{ parLevels().length }}</span>
          </div>
        </div>

        <p-tabs [value]="activeTab()" (valueChange)="onTabChange($event)">
          <p-tablist>
            <p-tab value="par-levels">{{ 'replenishment.parLevels' | translate }}</p-tab>
            <p-tab value="kanban">{{ 'replenishment.kanban' | translate }}</p-tab>
            <p-tab value="suggestions">{{ 'replenishment.suggestions' | translate }}</p-tab>
          </p-tablist>

          <p-tabpanels>
            <p-tabpanel value="par-levels">
              <div class="replenishment__filters">
                <p-select
                  [ngModel]="warehouseFilter()"
                  (ngModelChange)="onWarehouseFilterChange($event)"
                  [options]="warehouseOptions()"
                  optionLabel="label"
                  optionValue="value"
                  [showClear]="true"
                  [placeholder]="'common.warehouse' | translate"
                />

                <label class="replenishment__checkbox" for="breached-only">
                  <p-checkbox
                    inputId="breached-only"
                    [ngModel]="breachedOnly()"
                    (ngModelChange)="onBreachedOnlyChange($event)"
                    [binary]="true"
                  />
                  {{ 'replenishment.breachedOnly' | translate }}
                </label>
              </div>

              <p class="replenishment__hint">{{ 'replenishment.parLevelHint' | translate }}</p>

              <div class="replenishment__card">
                <p-table [value]="parLevels()" [loading]="loading()" dataKey="id" styleClass="inventory-table">
                  <ng-template #header>
                    <tr>
                      <th>{{ 'common.item' | translate }}</th>
                      <th>{{ 'common.warehouse' | translate }}</th>
                      <th>{{ 'replenishment.method' | translate }}</th>
                      <th>{{ 'replenishment.onHand' | translate }}</th>
                      <th>{{ 'consignment.reorderPoint' | translate }}</th>
                      <th>{{ 'replenishment.par' | translate }}</th>
                      <th>{{ 'consignment.suggested' | translate }}</th>
                      <th></th>
                    </tr>
                  </ng-template>
                  <ng-template #body let-row>
                    <tr [class.replenishment__row--breached]="row.isBreached">
                      <td>{{ row.itemCode }} — {{ row.itemName | localizedName: row.itemArabicName }}</td>
                      <td>{{ row.warehouseName | localizedName: row.warehouseArabicName }}</td>
                      <td>{{ 'replenishment.methodValue.' + row.method | translate }}</td>
                      <td>
                        {{ row.quantityOnHand | number: '1.0-4' }}
                        @if (row.isBreached) {
                          <p-tag severity="danger" [value]="'replenishment.below' | translate" />
                        }
                      </td>
                      <td>{{ row.reorderPoint | number: '1.0-4' }}</td>
                      <td>{{ row.parQuantity | number: '1.0-4' }}</td>
                      <td><strong>{{ row.suggestedQuantity | number: '1.0-4' }}</strong></td>
                      <td class="replenishment__row-actions">
                        @if (permissionService.hasPermission('inventory:parlevels:write')) {
                          <p-button [text]="true" [label]="'common.edit' | translate" (onClick)="openEditPar(row)" />
                          @if (row.method === 'TwoBinKanban') {
                            <p-button [text]="true" [label]="'replenishment.addBin' | translate" (onClick)="openCreateBin(row)" />
                          }
                          <p-button
                            severity="danger"
                            [text]="true"
                            [label]="'replenishment.deactivate' | translate"
                            (onClick)="deactivate(row)"
                          />
                        }
                      </td>
                    </tr>
                  </ng-template>
                  <ng-template #emptymessage>
                    <tr>
                      <td colspan="8">
                        <div class="inventory-empty">
                          <span class="inventory-empty__icon"><i class="pi pi-chart-line" aria-hidden="true"></i></span>
                          <p class="inventory-empty__title">{{ 'replenishment.emptyTitle' | translate }}</p>
                          <p class="inventory-empty__subtitle">{{ 'replenishment.emptySubtitle' | translate }}</p>
                        </div>
                      </td>
                    </tr>
                  </ng-template>
                </p-table>
              </div>
            </p-tabpanel>

            <p-tabpanel value="kanban">
              <div class="replenishment__filters">
                <p-select
                  [ngModel]="binStateFilter()"
                  (ngModelChange)="onBinStateChange($event)"
                  [options]="binStateOptions()"
                  optionLabel="label"
                  optionValue="value"
                  [showClear]="true"
                  [placeholder]="'common.status' | translate"
                />
              </div>

              <p class="replenishment__hint">{{ 'replenishment.kanbanHint' | translate }}</p>

              <div class="replenishment__card">
                <p-table [value]="bins()" dataKey="id" styleClass="inventory-table">
                  <ng-template #header>
                    <tr>
                      <th>{{ 'replenishment.bin' | translate }}</th>
                      <th>{{ 'common.item' | translate }}</th>
                      <th>{{ 'replenishment.binQuantity' | translate }}</th>
                      <th>{{ 'common.status' | translate }}</th>
                      <th>{{ 'replenishment.emptiedAt' | translate }}</th>
                      <th></th>
                    </tr>
                  </ng-template>
                  <ng-template #body let-row>
                    <tr>
                      <td><strong>{{ row.binCode }}</strong></td>
                      <td>{{ row.itemCode }} — {{ row.itemName | localizedName: row.itemArabicName }}</td>
                      <td>{{ row.binQuantity | number: '1.0-4' }}</td>
                      <td>
                        <p-tag
                          [severity]="binSeverity(row.state)"
                          [value]="'replenishment.binStateValue.' + row.state | translate"
                        />
                      </td>
                      <td>{{ row.emptiedAt ? (row.emptiedAt | date: 'short') : '—' }}</td>
                      <td class="replenishment__row-actions">
                        @if (permissionService.hasPermission('inventory:kanban:signal')) {
                          @if (row.state === 'InUse') {
                            <p-button
                              severity="danger"
                              [text]="true"
                              [label]="'replenishment.flagEmpty' | translate"
                              (onClick)="flagEmpty(row)"
                            />
                          }
                          @if (row.state === 'Empty') {
                            <p-button
                              [text]="true"
                              [label]="'replenishment.markReplenishing' | translate"
                              (onClick)="markReplenishing(row)"
                            />
                          }
                          @if (row.state !== 'InUse') {
                            <p-button [text]="true" [label]="'replenishment.refill' | translate" (onClick)="refill(row)" />
                          }
                        }
                      </td>
                    </tr>
                  </ng-template>
                  <ng-template #emptymessage>
                    <tr>
                      <td colspan="6">
                        <div class="inventory-empty">
                          <span class="inventory-empty__icon"><i class="pi pi-inbox" aria-hidden="true"></i></span>
                          <p class="inventory-empty__title">{{ 'replenishment.noBins' | translate }}</p>
                          <p class="inventory-empty__subtitle">{{ 'replenishment.noBinsSubtitle' | translate }}</p>
                        </div>
                      </td>
                    </tr>
                  </ng-template>
                </p-table>
              </div>
            </p-tabpanel>

            <p-tabpanel value="suggestions">
              <p-message severity="info" [closable]="false">
                {{ 'replenishment.suggestionsExplainer' | translate }}
              </p-message>

              <div class="replenishment__filters">
                @if (permissionService.hasPermission('inventory:replenishment:plan')) {
                  <p-button
                    icon="pi pi-refresh"
                    [label]="'replenishment.generate' | translate"
                    [loading]="generating()"
                    (onClick)="generateSuggestions()"
                  />
                }
              </div>

              <div class="replenishment__card">
                <p-table
                  [value]="suggestions()"
                  [loading]="loadingSuggestions()"
                  dataKey="id"
                  styleClass="inventory-table"
                >
                  <ng-template #header>
                    <tr>
                      <th>{{ 'common.item' | translate }}</th>
                      <th>{{ 'common.warehouse' | translate }}</th>
                      <th class="replenishment__numeric">{{ 'replenishment.onHand' | translate }}</th>
                      <th class="replenishment__numeric">{{ 'replenishment.reorderPoint' | translate }}</th>
                      <th class="replenishment__numeric">{{ 'replenishment.onOrder' | translate }}</th>
                      <th class="replenishment__numeric">{{ 'replenishment.dailyUse' | translate }}</th>
                      <th class="replenishment__numeric">{{ 'replenishment.leadTime' | translate }}</th>
                      <th class="replenishment__numeric">{{ 'replenishment.suggestedQuantity' | translate }}</th>
                      <th></th>
                    </tr>
                  </ng-template>
                  <ng-template #body let-row>
                    <tr>
                      <td>
                        <span class="replenishment__code">{{ row.itemCode }}</span>
                        <span class="replenishment__muted">{{ row.itemName | localizedName: row.itemArabicName }}</span>
                      </td>
                      <td>{{ row.warehouseName | localizedName: row.warehouseArabicName }}</td>
                      <td class="replenishment__numeric">{{ row.quantityOnHand | number }}</td>
                      <td class="replenishment__numeric">{{ row.reorderPoint | number }}</td>
                      <td class="replenishment__numeric">{{ row.onOrderQuantity | number }}</td>
                      <td class="replenishment__numeric">{{ row.averageDailyConsumption | number: '1.0-2' }}</td>
                      <td class="replenishment__numeric">
                        @if (row.leadTimeDays !== null) {
                          {{ row.leadTimeDays }} {{ 'replenishment.days' | translate }}
                        } @else {
                          <span class="replenishment__muted">{{ 'replenishment.noLeadTime' | translate }}</span>
                        }
                      </td>
                      <td class="replenishment__numeric">
                        <strong>{{ row.suggestedQuantity | number }}</strong>
                        @if (row.overriddenQuantity !== null) {
                          <span class="replenishment__muted">
                            {{ 'replenishment.overriddenTo' | translate }} {{ row.overriddenQuantity | number }}
                          </span>
                        }
                      </td>
                      <td>
                        @if (row.status === 'Suggested' && permissionService.hasPermission('inventory:replenishment:plan')) {
                          <p-button
                            size="small"
                            severity="secondary"
                            [label]="'replenishment.dismiss' | translate"
                            (onClick)="dismissSuggestion(row)"
                          />
                        } @else {
                          <p-tag severity="secondary" [value]="'replenishment.suggestionStatus.' + row.status | translate" />
                        }
                      </td>
                    </tr>
                  </ng-template>
                  <ng-template #emptymessage>
                    <tr>
                      <td colspan="9">
                        <div class="inventory-empty">
                          <span class="inventory-empty__icon"><i class="pi pi-check-circle" aria-hidden="true"></i></span>
                          <p class="inventory-empty__title">{{ 'replenishment.noSuggestionsTitle' | translate }}</p>
                          <p class="inventory-empty__subtitle">{{ 'replenishment.noSuggestionsSubtitle' | translate }}</p>
                        </div>
                      </td>
                    </tr>
                  </ng-template>
                </p-table>
              </div>
            </p-tabpanel>
          </p-tabpanels>
        </p-tabs>
      </div>

      <p-dialog
        [visible]="parDialogOpen()"
        (visibleChange)="onParDialogVisibleChange($event)"
        [modal]="true"
        [style]="{ width: '32rem' }"
        [header]="(editing() ? 'replenishment.editParLevel' : 'replenishment.createParLevel') | translate"
      >
        <form [formGroup]="parForm" (ngSubmit)="submitPar()" class="replenishment__form">
          @if (!editing()) {
            <label class="replenishment__field" for="par-item">
              {{ 'common.item' | translate }}
              <p-select
                inputId="par-item"
                formControlName="itemId"
                [options]="itemOptions()"
                optionLabel="label"
                optionValue="value"
                [filter]="true"
                filterBy="label"
              />
            </label>

            <label class="replenishment__field" for="par-warehouse">
              {{ 'common.warehouse' | translate }}
              <p-select
                inputId="par-warehouse"
                formControlName="warehouseId"
                [options]="warehouseOptions()"
                optionLabel="label"
                optionValue="value"
              />
            </label>

            <label class="replenishment__field" for="par-method">
              {{ 'replenishment.method' | translate }}
              <p-select
                inputId="par-method"
                formControlName="method"
                [options]="methodOptions()"
                optionLabel="label"
                optionValue="value"
              />
            </label>
          }

          <label class="replenishment__field" for="par-reorder">
            {{ 'consignment.reorderPoint' | translate }}
            <input id="par-reorder" pInputText type="number" min="0" formControlName="reorderPoint" />
          </label>

          <label class="replenishment__field" for="par-quantity">
            {{ 'replenishment.par' | translate }}
            <input id="par-quantity" pInputText type="number" min="0" formControlName="parQuantity" />
          </label>

          <label class="replenishment__field" for="par-safety">
            {{ 'replenishment.safetyStock' | translate }}
            <input id="par-safety" pInputText type="number" min="0" formControlName="safetyStock" />
          </label>

          <label class="replenishment__field" for="par-notes">
            {{ 'replenishment.notes' | translate }}
            <input id="par-notes" pInputText formControlName="notes" />
          </label>

          <p-message severity="info" [closable]="false">
            {{ 'replenishment.parAboveReorderHint' | translate }}
          </p-message>

          <div class="replenishment__dialog-actions">
            <p-button
              type="button"
              severity="secondary"
              [text]="true"
              [label]="'common.cancel' | translate"
              (onClick)="closeParDialog()"
            />
            <p-button type="submit" [disabled]="parForm.invalid" [label]="'common.save' | translate" />
          </div>
        </form>
      </p-dialog>

      <p-dialog
        [visible]="binFor() !== null"
        (visibleChange)="onBinDialogVisibleChange($event)"
        [modal]="true"
        [style]="{ width: '26rem' }"
        [header]="'replenishment.addBin' | translate"
      >
        <form [formGroup]="binForm" (ngSubmit)="submitBin()" class="replenishment__form">
          <label class="replenishment__field" for="bin-code">
            {{ 'replenishment.binCode' | translate }}
            <input id="bin-code" pInputText formControlName="binCode" />
          </label>

          <label class="replenishment__field" for="bin-quantity">
            {{ 'replenishment.binQuantity' | translate }}
            <input id="bin-quantity" pInputText type="number" min="0" formControlName="binQuantity" />
          </label>

          <p-message severity="info" [closable]="false">
            {{ 'replenishment.binCodeHint' | translate }}
          </p-message>

          <div class="replenishment__dialog-actions">
            <p-button
              type="button"
              severity="secondary"
              [text]="true"
              [label]="'common.cancel' | translate"
              (onClick)="closeBinDialog()"
            />
            <p-button type="submit" [disabled]="binForm.invalid" [label]="'common.save' | translate" />
          </div>
        </form>
      </p-dialog>
    </gl-app-shell-layout>
  `,
  styleUrl: './replenishment.page.scss',
})
export class ReplenishmentPage {
  private readonly replenishmentService = inject(ReplenishmentService);
  private readonly itemService = inject(ItemService);
  private readonly warehouseService = inject(WarehouseService);
  private readonly toastService = inject(ToastService);
  private readonly confirmDialogService = inject(ConfirmDialogService);
  private readonly translate = inject(TranslateService);
  private readonly formBuilder = inject(FormBuilder);
  protected readonly permissionService = inject(PermissionService);

  protected readonly parLevels = signal<StockParLevel[]>([]);
  protected readonly bins = signal<KanbanBin[]>([]);
  protected readonly items = signal<Item[]>([]);
  protected readonly warehouses = signal<Warehouse[]>([]);

  protected readonly activeTab = signal<string>('par-levels');
  protected readonly warehouseFilter = signal<string | null>(null);
  protected readonly breachedOnly = signal(false);
  protected readonly binStateFilter = signal<KanbanBinState | null>(null);
  protected readonly loading = signal(false);
  protected readonly parDialogOpen = signal(false);
  protected readonly editing = signal<StockParLevel | null>(null);
  protected readonly binFor = signal<StockParLevel | null>(null);

  protected readonly suggestions = signal<ReplenishmentSuggestion[]>([]);
  protected readonly loadingSuggestions = signal(false);
  protected readonly generating = signal(false);


  /** The two numbers somebody has to act on: levels breached, and bins waiting to be refilled. */
  protected readonly breachedCount = computed(() => this.parLevels().filter((p) => p.isBreached).length);

  protected readonly emptyBinCount = computed(() => this.bins().filter((b) => b.state === 'Empty').length);

  protected readonly parForm = this.formBuilder.nonNullable.group({
    itemId: ['', [Validators.required]],
    warehouseId: ['', [Validators.required]],
    method: ['ParLevel' as ReplenishmentMethod, [Validators.required]],
    reorderPoint: [0 as number | null, [Validators.required, Validators.min(0)]],
    parQuantity: [0 as number | null, [Validators.required, Validators.min(0)]],
    safetyStock: [null as number | null],
    notes: [''],
  });

  protected readonly binForm = this.formBuilder.nonNullable.group({
    binCode: ['', [Validators.required, Validators.maxLength(32)]],
    binQuantity: [0 as number | null, [Validators.required, Validators.min(0.0001)]],
  });

  protected readonly methodOptions = computed(() =>
    REPLENISHMENT_METHODS.map((value) => ({
      value,
      label: this.translate.instant(`replenishment.methodValue.${value}`),
    })),
  );

  protected readonly binStateOptions = computed(() =>
    KANBAN_BIN_STATES.map((value) => ({
      value,
      label: this.translate.instant(`replenishment.binStateValue.${value}`),
    })),
  );

  protected readonly itemOptions = computed(() =>
    this.items().map((item) => ({ value: item.id, label: `${item.code} — ${item.name}` })),
  );

  protected readonly warehouseOptions = computed(() =>
    this.warehouses().map((warehouse) => ({ value: warehouse.id, label: warehouse.name })),
  );

  constructor() {
    this.loadParLevels();
    this.itemService.list(null, null).subscribe((page) => this.items.set([...page.items]));
    this.warehouseService.list().subscribe((warehouses) => this.warehouses.set([...warehouses]));
  }

  protected binSeverity(state: KanbanBinState): TagSeverity {
    return BIN_SEVERITY[state];
  }

  protected onTabChange(value: string | number | undefined): void {
    const tab = String(value ?? 'par-levels');
    this.activeTab.set(tab);

    if (tab === 'kanban') {
      this.loadBins();
    }

    if (tab === 'suggestions') {
      this.loadSuggestions();
    }
  }

  protected generateSuggestions(): void {
    this.generating.set(true);

    this.replenishmentService.generateSuggestions(this.warehouseFilter(), crypto.randomUUID()).subscribe({
      next: (result) => {
        this.toastService.success(this.translate.instant('replenishment.generated', { count: result.count }));
        this.generating.set(false);
        this.loadSuggestions();
      },
      error: () => {
        this.toastService.error(this.translate.instant('replenishment.generateError'));
        this.generating.set(false);
      },
    });
  }

  protected dismissSuggestion(suggestion: ReplenishmentSuggestion): void {
    // A dismissal has to say why, so the same recommendation is not simply re-read next run.
    const reason = window.prompt(this.translate.instant('replenishment.dismissPrompt'));

    if (!reason?.trim()) {
      return;
    }

    this.replenishmentService.dismissSuggestion(suggestion.id, reason.trim(), crypto.randomUUID()).subscribe({
      next: () => {
        this.toastService.success(this.translate.instant('replenishment.dismissed'));
        this.loadSuggestions();
      },
      error: () => this.toastService.error(this.translate.instant('replenishment.dismissError')),
    });
  }

  private loadSuggestions(): void {
    this.loadingSuggestions.set(true);

    this.replenishmentService.listSuggestions(this.warehouseFilter(), null).subscribe({
      next: (suggestions) => {
        this.suggestions.set(suggestions);
        this.loadingSuggestions.set(false);
      },
      error: () => {
        this.toastService.error(this.translate.instant('replenishment.loadError'));
        this.loadingSuggestions.set(false);
      },
    });
  }

  protected onWarehouseFilterChange(value: string | null): void {
    this.warehouseFilter.set(value);
    this.loadParLevels();
  }

  protected onBreachedOnlyChange(value: boolean): void {
    this.breachedOnly.set(value);
    this.loadParLevels();
  }

  protected onBinStateChange(value: KanbanBinState | null): void {
    this.binStateFilter.set(value);
    this.loadBins();
  }

  protected openCreatePar(): void {
    this.editing.set(null);
    this.parForm.reset({
      itemId: '',
      warehouseId: '',
      method: 'ParLevel',
      reorderPoint: 0,
      parQuantity: 0,
      safetyStock: null,
      notes: '',
    });
    this.parDialogOpen.set(true);
  }

  protected openEditPar(row: StockParLevel): void {
    this.editing.set(row);
    this.parForm.reset({
      itemId: row.itemId,
      warehouseId: row.warehouseId,
      method: row.method,
      reorderPoint: row.reorderPoint,
      parQuantity: row.parQuantity,
      safetyStock: row.safetyStock,
      notes: row.notes ?? '',
    });
    this.parDialogOpen.set(true);
  }

  protected closeParDialog(): void {
    this.parDialogOpen.set(false);
    this.editing.set(null);
  }

  protected onParDialogVisibleChange(visible: boolean): void {
    if (!visible) {
      this.closeParDialog();
    }
  }

  protected submitPar(): void {
    if (this.parForm.invalid) {
      return;
    }

    const value = this.parForm.getRawValue();
    const existing = this.editing();

    const request$ = existing
      ? this.replenishmentService.updateParLevel(existing.id, {
          reorderPoint: value.reorderPoint ?? 0,
          parQuantity: value.parQuantity ?? 0,
          safetyStock: value.safetyStock,
          notes: value.notes || null,
        })
      : this.replenishmentService.createParLevel(
          {
            itemId: value.itemId,
            warehouseId: value.warehouseId,
            reorderPoint: value.reorderPoint ?? 0,
            parQuantity: value.parQuantity ?? 0,
            method: value.method,
            locationId: null,
            safetyStock: value.safetyStock,
            notes: value.notes || null,
          },
          crypto.randomUUID(),
        );

    request$.subscribe({
      next: () => {
        this.toastService.success(this.translate.instant('replenishment.savedToast'));
        this.closeParDialog();
        this.loadParLevels();
      },
      error: (error: { error?: { detail?: string } }) => {
        this.toastService.error(error.error?.detail ?? this.translate.instant('replenishment.saveError'));
      },
    });
  }

  protected async deactivate(row: StockParLevel): Promise<void> {
    const confirmed = await this.confirmDialogService.confirm({
      title: this.translate.instant('replenishment.deactivateConfirmTitle'),
      message: this.translate.instant('replenishment.deactivateConfirmMessage'),
      confirmLabel: this.translate.instant('replenishment.deactivate'),
    });

    if (!confirmed) {
      return;
    }

    this.replenishmentService.deactivateParLevel(row.id, crypto.randomUUID()).subscribe({
      next: () => {
        this.toastService.success(this.translate.instant('replenishment.deactivatedToast'));
        this.loadParLevels();
      },
      error: (error: { error?: { detail?: string } }) => {
        this.toastService.error(error.error?.detail ?? this.translate.instant('replenishment.saveError'));
      },
    });
  }

  protected openCreateBin(row: StockParLevel): void {
    this.binForm.reset({ binCode: '', binQuantity: row.parQuantity / 2 });
    this.binFor.set(row);
  }

  protected closeBinDialog(): void {
    this.binFor.set(null);
  }

  protected onBinDialogVisibleChange(visible: boolean): void {
    if (!visible) {
      this.closeBinDialog();
    }
  }

  protected submitBin(): void {
    const parLevel = this.binFor();
    if (!parLevel || this.binForm.invalid) {
      return;
    }

    const value = this.binForm.getRawValue();

    this.replenishmentService
      .createBin(
        { stockParLevelId: parLevel.id, binCode: value.binCode, binQuantity: value.binQuantity ?? 0 },
        crypto.randomUUID(),
      )
      .subscribe({
        next: () => {
          this.toastService.success(this.translate.instant('replenishment.binAddedToast'));
          this.closeBinDialog();
          this.loadBins();
        },
        error: (error: { error?: { detail?: string } }) => {
          this.toastService.error(error.error?.detail ?? this.translate.instant('replenishment.saveError'));
        },
      });
  }

  protected flagEmpty(row: KanbanBin): void {
    this.actOnBin(this.replenishmentService.emptyBin(row.id, crypto.randomUUID()), 'replenishment.flaggedEmptyToast');
  }

  protected markReplenishing(row: KanbanBin): void {
    this.actOnBin(
      this.replenishmentService.markReplenishing(row.id, null, crypto.randomUUID()),
      'replenishment.replenishingToast',
    );
  }

  protected refill(row: KanbanBin): void {
    this.actOnBin(this.replenishmentService.refillBin(row.id, crypto.randomUUID()), 'replenishment.refilledToast');
  }

  private actOnBin(action: ReturnType<ReplenishmentService['refillBin']>, successKey: string): void {
    action.subscribe({
      next: () => {
        this.toastService.success(this.translate.instant(successKey));
        this.loadBins();
      },
      error: (error: { error?: { detail?: string } }) => {
        this.toastService.error(error.error?.detail ?? this.translate.instant('replenishment.saveError'));
      },
    });
  }

  private loadParLevels(): void {
    this.loading.set(true);

    this.replenishmentService
      .listParLevels({ warehouseId: this.warehouseFilter(), breachedOnly: this.breachedOnly() })
      .subscribe({
        next: (rows) => {
          this.parLevels.set([...rows]);
          this.loading.set(false);
        },
        error: () => {
          this.toastService.error(this.translate.instant('replenishment.loadError'));
          this.loading.set(false);
        },
      });
  }

  private loadBins(): void {
    this.replenishmentService.listBins(this.warehouseFilter(), this.binStateFilter()).subscribe({
      next: (rows) => this.bins.set([...rows]),
      error: () => this.toastService.error(this.translate.instant('replenishment.loadError')),
    });
  }
}
