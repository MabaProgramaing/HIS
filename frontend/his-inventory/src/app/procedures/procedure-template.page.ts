import { ChangeDetectionStrategy, Component, computed, inject, signal } from '@angular/core';
import { Observable } from 'rxjs';
import { Router } from '@angular/router';
import { FormBuilder, FormsModule, ReactiveFormsModule, Validators } from '@angular/forms';
import {LocalizedNamePipe, PermissionService, ToastService} from '@greenland/his-shared';
import { TranslateService, TranslatePipe } from '@ngx-translate/core';
import { ButtonModule } from 'primeng/button';
import { CheckboxModule } from 'primeng/checkbox';
import { IconFieldModule } from 'primeng/iconfield';
import { InputIconModule } from 'primeng/inputicon';
import { InputTextModule } from 'primeng/inputtext';
import { SelectModule } from 'primeng/select';
import { TableModule } from 'primeng/table';
import { TabsModule } from 'primeng/tabs';
import { TagModule } from 'primeng/tag';
import { InventoryPageComponent } from '../shared/inventory-page.component';
import { ClickableRowDirective } from '../shared/clickable-row.directive';
import { InventoryFormDialogComponent } from '../shared/inventory-form-dialog.component';
import { InventoryRowActionsComponent } from '../shared/inventory-row-actions.component';
import { Item, UnitOfMeasure } from '../items/item.models';
import { ItemService } from '../items/item.service';
import { Warehouse } from '../warehouses/warehouse.models';
import { WarehouseService } from '../warehouses/warehouse.service';
import { KitComponent, LogicalKit, ProcedureTemplateSummary } from './procedure.models';
import { LogicalKitService, ProcedureTemplateService } from './procedure.service';

@Component({
  selector: 'his-inventory-procedure-template-page',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [
    ClickableRowDirective,
    FormsModule,
    ReactiveFormsModule,
    InventoryPageComponent,
    InventoryFormDialogComponent,
    InventoryRowActionsComponent,
    ButtonModule,
    CheckboxModule,
    IconFieldModule,
    InputIconModule,
    InputTextModule,
    SelectModule,
    TableModule,
    TabsModule,
    TagModule,
    TranslatePipe,
    LocalizedNamePipe,
  ],
  template: `
    <his-inventory-page [title]="'nav.procedureTemplates' | translate"
      [subtitle]="'procedures.subtitle' | translate"
    >
      @if (permissionService.hasPermission('inventory:procedure-templates:write')) {
        <p-button
          actions
          [label]="(activeTab() === 'kits' ? 'procedures.kits.create' : 'procedures.create') | translate"
          (onClick)="activeTab() === 'kits' ? openCreateKit() : openCreate()"
        />
      }

      <!-- Kits are shared across templates rather than owned by one, so they belong beside the
           template list rather than inside a template. The BOM line dialog on the detail page has
           always had a kit picker; until now nothing could put anything in it to pick. -->
      <p-tabs [value]="activeTab()" (valueChange)="activeTab.set($any($event))">
        <p-tablist>
          <p-tab value="templates">{{ 'nav.procedureTemplates' | translate }}</p-tab>
          <p-tab value="kits">
            {{ 'procedures.kits.title' | translate }}
            <span class="inventory-tab-count">{{ kits().length }}</span>
          </p-tab>
        </p-tablist>

        <p-tabpanels>
          <p-tabpanel value="templates">

        <div class="procedure-template__filters">
          <p-iconfield class="procedure-template__search">
            <p-inputicon styleClass="pi pi-search" />
            <input
              pInputText
              [placeholder]="'procedures.searchPlaceholder' | translate"
              [ngModel]="search()"
              (ngModelChange)="onSearchChange($event)"
            />
          </p-iconfield>

          <label class="inventory-checkbox" for="template-include-inactive">
            <p-checkbox
              inputId="template-include-inactive"
              [binary]="true"
              [ngModel]="includeInactive()"
              (ngModelChange)="onIncludeInactiveChange($event)"
            />
            {{ 'procedures.includeInactive' | translate }}
          </label>
        </div>

        <div class="procedure-template__card">
          <p-table [value]="templates()" [loading]="loading()" dataKey="id" styleClass="inventory-table" [rowHover]="true">
            <ng-template #header>
              <tr>
                <th>{{ 'procedures.procedureCode' | translate }}</th>
                <th>{{ 'common.name' | translate }}</th>
                <th>{{ 'procedures.department' | translate }}</th>
                <th>{{ 'procedures.currentVersion' | translate }}</th>
                <th>{{ 'procedures.versions' | translate }}</th>
                <th>{{ 'common.status' | translate }}</th>
              </tr>
            </ng-template>
            <ng-template #body let-row>
              <tr (click)="open(row)" hisInventoryClickableRow (rowActivate)="open(row)" class="procedure-template__row">
                <td>{{ row.procedureCode }}</td>
                <td>{{ row.name | localizedName: row.arabicName }}</td>
                <td>{{ row.departmentWarehouseName || '—' }}</td>
                <td>
                  @if (row.currentVersionNumber !== null) {
                    <p-tag severity="success" [value]="'v' + row.currentVersionNumber" />
                  } @else {
                    <p-tag severity="secondary" [value]="'procedures.noPublishedVersion' | translate" />
                  }
                </td>
                <td>{{ row.versionCount }}</td>
                <td>
                  <p-tag
                    [severity]="row.isActive ? 'success' : 'secondary'"
                    [value]="(row.isActive ? 'common.active' : 'common.inactive') | translate"
                  />
                </td>
              </tr>
            </ng-template>
            <ng-template #emptymessage>
              <tr>
                <td colspan="6">
                  <div class="inventory-empty">
                    <span class="inventory-empty__icon"><i class="pi pi-list-check" aria-hidden="true"></i></span>
                    <p class="inventory-empty__title">{{ 'procedures.emptyTitle' | translate }}</p>
                    <p class="inventory-empty__subtitle">{{ 'procedures.emptySubtitle' | translate }}</p>
                  </div>
                </td>
              </tr>
            </ng-template>
          </p-table>
        </div>
          </p-tabpanel>

          <p-tabpanel value="kits">
            <p class="procedure-template__hint">{{ 'procedures.kits.hint' | translate }}</p>

            <div class="procedure-template__card">
              <p-table [value]="kits()" [loading]="loadingKits()" dataKey="id" styleClass="inventory-table">
                <ng-template #header>
                  <tr>
                    <th>{{ 'common.code' | translate }}</th>
                    <th>{{ 'common.name' | translate }}</th>
                    <th>{{ 'procedures.kits.components' | translate }}</th>
                    <th>{{ 'common.status' | translate }}</th>
                    <th></th>
                  </tr>
                </ng-template>
                <ng-template #body let-kit>
                  <tr>
                    <td>{{ kit.code }}</td>
                    <td>{{ kit.name | localizedName: kit.arabicName }}</td>
                    <td>
                      @if (kit.components.length) {
                        <ul class="procedure-template__components">
                          @for (component of kit.components; track component.id) {
                            <li>
                              <span>
                                {{ component.itemCode }} &mdash; {{ component.quantity }} {{ component.uomCode }}
                                @if (!component.isMandatory) {
                                  <span class="procedure-template__optional">
                                    ({{ 'procedures.optional' | translate }})
                                  </span>
                                }
                              </span>
                              @if (permissionService.hasPermission('inventory:procedure-templates:write')) {
                                <p-button
                                  [text]="true"
                                  size="small"
                                  icon="pi pi-times"
                                  severity="danger"
                                  [ariaLabel]="'procedures.kits.removeComponent' | translate"
                                  (onClick)="removeComponent(kit, component)"
                                />
                              }
                            </li>
                          }
                        </ul>
                      } @else {
                        <span class="procedure-template__optional">{{ 'procedures.kits.noComponents' | translate }}</span>
                      }
                    </td>
                    <td>
                      <p-tag
                        [severity]="kit.isActive ? 'success' : 'secondary'"
                        [value]="(kit.isActive ? 'common.active' : 'common.inactive') | translate"
                      />
                    </td>
                    <td>
                      <his-inventory-row-actions
                        [items]="kitActions(kit)"
                        [label]="'procedures.kits.rowActions' | translate: { kit: kit.code }"
                      />
                    </td>
                  </tr>
                </ng-template>
                <ng-template #emptymessage>
                  <tr>
                    <td colspan="5">
                      <div class="inventory-empty">
                        <span class="inventory-empty__icon"><i class="pi pi-box" aria-hidden="true"></i></span>
                        <p class="inventory-empty__title">{{ 'procedures.kits.emptyTitle' | translate }}</p>
                        <p class="inventory-empty__subtitle">{{ 'procedures.kits.emptySubtitle' | translate }}</p>
                      </div>
                    </td>
                  </tr>
                </ng-template>
              </p-table>
            </div>
          </p-tabpanel>
        </p-tabpanels>
      </p-tabs>
      </his-inventory-page>

      <his-inventory-form-dialog
        [visible]="creating()"
        (visibleChange)="onCreateDialogVisibleChange($event)"
        [header]="'procedures.createDialogTitle' | translate"
        [saving]="submitting()"
        [submitDisabled]="createForm.invalid"
        [submitLabel]="'procedures.create' | translate"
        (submitted)="submitCreate()"
        (cancelled)="closeCreateDialog()"
      >
        <div [formGroup]="createForm" class="procedure-template__form">
          <label class="inventory-field" for="template-code">
            {{ 'procedures.procedureCode' | translate }}
            <input id="template-code" pInputText formControlName="procedureCode" />
          </label>

          <label class="inventory-field" for="template-name">
            {{ 'common.name' | translate }}
            <input id="template-name" pInputText formControlName="name" [placeholder]="'procedures.templateNamePlaceholder' | translate" />
          </label>

          <label class="inventory-field" for="template-arabic-name">
            {{ 'common.arabicName' | translate }}
            <input id="template-arabic-name" pInputText formControlName="arabicName" [placeholder]="'procedures.templateArabicNamePlaceholder' | translate" />
          </label>

          <label class="inventory-field" for="template-department">
            {{ 'procedures.department' | translate }}
            <p-select
              inputId="template-department"
              formControlName="departmentWarehouseId"
              [options]="warehouseOptions()"
              optionLabel="label"
              optionValue="value"
              [showClear]="true"
              [placeholder]="'procedures.hospitalWide' | translate"
            />
          </label>
        </div>
      </his-inventory-form-dialog>

      <his-inventory-form-dialog
        [(visible)]="creatingKit"
        [header]="'procedures.kits.createDialogTitle' | translate"
        [saving]="submittingKit()"
        [submitDisabled]="kitForm.invalid"
        [submitLabel]="'procedures.kits.create' | translate"
        (submitted)="submitCreateKit()"
      >
        <div [formGroup]="kitForm" class="inventory-control-grid">
          <label class="inventory-field" for="kit-code">
            {{ 'common.code' | translate }} <span aria-hidden="true">*</span>
            <input id="kit-code" pInputText formControlName="code" [placeholder]="'procedures.kitCodePlaceholder' | translate" />
          </label>
          <label class="inventory-field" for="kit-name">
            {{ 'common.name' | translate }} <span aria-hidden="true">*</span>
            <input id="kit-name" pInputText formControlName="name" [placeholder]="'procedures.kitNamePlaceholder' | translate" />
          </label>
          <label class="inventory-field" for="kit-arabic-name">
            {{ 'common.arabicName' | translate }}
            <input id="kit-arabic-name" pInputText formControlName="arabicName" [placeholder]="'procedures.kitArabicNamePlaceholder' | translate" />
          </label>
          <label class="inventory-field" for="kit-notes">
            {{ 'common.notes' | translate }}
            <input id="kit-notes" pInputText formControlName="notes" [placeholder]="'common.notesPlaceholder' | translate" />
          </label>
        </div>
      </his-inventory-form-dialog>

      <his-inventory-form-dialog
        [visible]="componentTarget() !== null"
        (visibleChange)="!$event && componentTarget.set(null)"
        [header]="'procedures.kits.addComponent' | translate"
        [saving]="submittingKit()"
        [submitDisabled]="componentForm.invalid"
        [submitLabel]="'procedures.kits.addComponent' | translate"
        (submitted)="submitComponent()"
      >
        <p class="inventory-section-hint">{{ componentTarget()?.code }}</p>

        <div [formGroup]="componentForm" class="inventory-control-grid">
          <label class="inventory-field" for="component-item">
            {{ 'common.item' | translate }} <span aria-hidden="true">*</span>
            <p-select
              inputId="component-item"
              formControlName="itemId"
              [placeholder]="'common.itemPlaceholder' | translate"
              [options]="itemOptions()"
              optionLabel="label"
              optionValue="value"
              [filter]="true"
              filterBy="label"
            />
          </label>
          <label class="inventory-field" for="component-quantity">
            {{ 'common.quantity' | translate }} <span aria-hidden="true">*</span>
            <input id="component-quantity" pInputText type="number" min="0.0001" step="0.0001" formControlName="quantity" [placeholder]="'common.quantityPlaceholder' | translate" />
          </label>
          <label class="inventory-field" for="component-uom">
            {{ 'items.list.columnUom' | translate }} <span aria-hidden="true">*</span>
            <p-select
              inputId="component-uom"
              formControlName="uomId"
              [options]="uomOptions()"
              optionLabel="label"
              optionValue="value"
              [filter]="true"
              filterBy="label"
            />
          </label>
          <label class="inventory-field" for="component-note">
            {{ 'common.notes' | translate }}
            <input id="component-note" pInputText formControlName="note" [placeholder]="'common.notesPlaceholder' | translate" />
          </label>
          <label class="inventory-checkbox" for="component-mandatory">
            <p-checkbox inputId="component-mandatory" formControlName="isMandatory" [binary]="true" />
            {{ 'procedures.mandatory' | translate }}
          </label>
        </div>

        <p class="inventory-section-hint">{{ 'procedures.kits.addComponentHint' | translate }}</p>
      </his-inventory-form-dialog>
      `,
  styleUrl: './procedure-template.page.scss',
})
export class ProcedureTemplatePage {
  private readonly templateService = inject(ProcedureTemplateService);
  private readonly warehouseService = inject(WarehouseService);
  private readonly kitService = inject(LogicalKitService);
  private readonly itemService = inject(ItemService);
  private readonly toastService = inject(ToastService);
  private readonly router = inject(Router);
  private readonly translate = inject(TranslateService);
  private readonly formBuilder = inject(FormBuilder);
  protected readonly permissionService = inject(PermissionService);

  protected readonly templates = signal<ProcedureTemplateSummary[]>([]);
  protected readonly warehouses = signal<Warehouse[]>([]);
  protected readonly search = signal('');
  protected readonly includeInactive = signal(false);
  protected readonly loading = signal(false);
  protected readonly submitting = signal(false);
  protected readonly creating = signal(false);

  protected readonly createForm = this.formBuilder.nonNullable.group({
    procedureCode: ['', [Validators.required, Validators.maxLength(64)]],
    name: ['', [Validators.required, Validators.maxLength(256)]],
    arabicName: [''],
    departmentWarehouseId: [null as string | null],
  });

  protected readonly warehouseOptions = computed(() =>
    this.warehouses().map((warehouse) => ({ value: warehouse.id, label: warehouse.name })),
  );

  private searchDebounce: ReturnType<typeof setTimeout> | undefined;

  constructor() {
    this.load();
    this.loadKits();
    this.warehouseService.list().subscribe((warehouses) => this.warehouses.set([...warehouses]));
    this.itemService.list(null, null).subscribe((page) => this.items.set([...page.items]));
    this.itemService.listUnitsOfMeasure().subscribe((uoms) => this.unitsOfMeasure.set([...uoms]));
  }

  protected onSearchChange(value: string): void {
    this.search.set(value);
    clearTimeout(this.searchDebounce);
    this.searchDebounce = setTimeout(() => this.load(), 300);
  }

  protected onIncludeInactiveChange(value: boolean): void {
    this.includeInactive.set(value);
    this.load();
  }

  protected open(row: ProcedureTemplateSummary): void {
    this.router.navigate(['/procedure-templates', row.id]);
  }

  protected openCreate(): void {
    this.createForm.reset({ procedureCode: '', name: '', arabicName: '', departmentWarehouseId: null });
    this.creating.set(true);
  }

  protected closeCreateDialog(): void {
    this.creating.set(false);
  }

  protected onCreateDialogVisibleChange(visible: boolean): void {
    if (!visible) {
      this.closeCreateDialog();
    }
  }

  protected submitCreate(): void {
    if (this.createForm.invalid) {
      return;
    }

    const value = this.createForm.getRawValue();
    this.submitting.set(true);

    this.templateService
      .create(
        {
          procedureCode: value.procedureCode,
          name: value.name,
          arabicName: value.arabicName || null,
          departmentWarehouseId: value.departmentWarehouseId,
          facilityId: null,
          notes: null,
        },
        crypto.randomUUID(),
      )
      .subscribe({
        next: (created) => {
          this.toastService.success(this.translate.instant('procedures.createdToast'));
          this.submitting.set(false);
          this.closeCreateDialog();
          this.router.navigate(['/procedure-templates', created.id]);
        },
        error: (error: { error?: { detail?: string } }) => {
          this.toastService.error(error.error?.detail ?? this.translate.instant('procedures.createError'));
          this.submitting.set(false);
        },
      });
  }

  // ---- Logical kits ---------------------------------------------------------------------------------
  //
  // `create`, `addComponent` and `removeComponent` were all orphaned, so the kit picker on the BOM
  // line dialog could only ever be empty: the list endpoint it reads had nothing to return, and no
  // screen anywhere could put a kit there. Same permission as a template, so no new gate is needed.

  protected readonly activeTab = signal<'templates' | 'kits'>('templates');
  protected readonly kits = signal<LogicalKit[]>([]);
  protected readonly items = signal<Item[]>([]);
  protected readonly unitsOfMeasure = signal<UnitOfMeasure[]>([]);
  protected readonly loadingKits = signal(false);
  protected readonly submittingKit = signal(false);
  protected readonly creatingKit = signal(false);
  protected readonly componentTarget = signal<LogicalKit | null>(null);

  protected readonly kitForm = this.formBuilder.nonNullable.group({
    code: ['', [Validators.required, Validators.maxLength(64)]],
    name: ['', [Validators.required, Validators.maxLength(256)]],
    arabicName: [''],
    notes: [''],
  });

  protected readonly componentForm = this.formBuilder.nonNullable.group({
    itemId: ['', Validators.required],
    quantity: [1 as number | null, [Validators.required, Validators.min(0.0001)]],
    uomId: ['', Validators.required],
    isMandatory: [true],
    note: [''],
  });

  protected readonly itemOptions = computed(() =>
    this.items().map((item) => ({ value: item.id, label: `${item.code} — ${item.name}` })),
  );

  protected readonly uomOptions = computed(() =>
    this.unitsOfMeasure().map((uom) => ({ value: uom.id, label: `${uom.code} — ${uom.name}` })),
  );

  protected kitActions(kit: LogicalKit) {
    if (!this.permissionService.hasPermission('inventory:procedure-templates:write')) {
      return [];
    }

    return [
      {
        label: this.translate.instant('procedures.kits.addComponent'),
        icon: 'pi pi-plus',
        command: () => this.openAddComponent(kit),
      },
    ];
  }

  protected openCreateKit(): void {
    this.kitForm.reset({ code: '', name: '', arabicName: '', notes: '' });
    this.creatingKit.set(true);
  }

  protected submitCreateKit(): void {
    if (this.kitForm.invalid) {
      return;
    }

    const value = this.kitForm.getRawValue();

    this.runKitAction(
      this.kitService.create(
        {
          code: value.code,
          name: value.name,
          arabicName: value.arabicName || null,
          notes: value.notes || null,
        },
        crypto.randomUUID(),
      ),
      () => this.creatingKit.set(false),
    );
  }

  protected openAddComponent(kit: LogicalKit): void {
    this.componentForm.reset({ itemId: '', quantity: 1, uomId: '', isMandatory: true, note: '' });
    this.componentTarget.set(kit);
  }

  protected submitComponent(): void {
    const kit = this.componentTarget();

    if (!kit || this.componentForm.invalid) {
      return;
    }

    const value = this.componentForm.getRawValue();

    this.runKitAction(
      this.kitService.addComponent(
        kit.id,
        {
          itemId: value.itemId,
          quantity: Number(value.quantity),
          uomId: value.uomId,
          isMandatory: value.isMandatory,
          note: value.note || null,
        },
        crypto.randomUUID(),
      ),
      () => this.componentTarget.set(null),
    );
  }

  protected removeComponent(kit: LogicalKit, component: KitComponent): void {
    this.runKitAction(this.kitService.removeComponent(kit.id, component.id));
  }

  /** One place for "call it, say what happened, reload the kits". */
  private runKitAction(call: Observable<unknown>, onSuccess?: () => void): void {
    this.submittingKit.set(true);

    call.subscribe({
      next: () => {
        this.toastService.success(this.translate.instant('procedures.kits.savedToast'));
        this.submittingKit.set(false);
        onSuccess?.();
        this.loadKits();
      },
      error: (error: { error?: { detail?: string } }) => {
        this.toastService.error(error.error?.detail ?? this.translate.instant('procedures.kits.saveError'));
        this.submittingKit.set(false);
      },
    });
  }

  private loadKits(): void {
    this.loadingKits.set(true);

    this.kitService.list().subscribe({
      next: (kits) => {
        this.kits.set([...kits]);
        this.loadingKits.set(false);
      },
      error: () => {
        this.toastService.error(this.translate.instant('procedures.kits.loadError'));
        this.loadingKits.set(false);
      },
    });
  }

  private load(): void {
    this.loading.set(true);

    this.templateService.list(this.search() || null, this.includeInactive()).subscribe({
      next: (templates) => {
        this.templates.set(templates);
        this.loading.set(false);
      },
      error: () => {
        this.toastService.error(this.translate.instant('procedures.loadError'));
        this.loading.set(false);
      },
    });
  }
}
