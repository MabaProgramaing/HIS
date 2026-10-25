import { ChangeDetectionStrategy, Component, computed, inject, signal } from '@angular/core';
import { DecimalPipe } from '@angular/common';
import { ActivatedRoute, RouterLink } from '@angular/router';
import { FormBuilder, FormsModule, ReactiveFormsModule, Validators } from '@angular/forms';
import {
  ConfirmDialogService, DataTableCellDirective, DataTableComponent, LocalizedNamePipe, PermissionService, ToastService,
  type DataTableColumn,
} from '@greenland/his-shared';
import { TranslateService, TranslatePipe } from '@ngx-translate/core';
import { ButtonModule } from 'primeng/button';
import { CardModule } from 'primeng/card';
import { CheckboxModule } from 'primeng/checkbox';
import { DatePickerModule } from 'primeng/datepicker';
import { InputTextModule } from 'primeng/inputtext';
import { MessageModule } from 'primeng/message';
import { SelectModule } from 'primeng/select';
import { SkeletonModule } from 'primeng/skeleton';
import { TagModule } from 'primeng/tag';
import { InventoryFormDialogComponent } from '../shared/inventory-form-dialog.component';
import { InventoryPageComponent } from '../shared/inventory-page.component';
import { InventoryDetailPageComponent } from '../shared/inventory-detail-page.component';
import { Item } from '../items/item.models';
import { ItemService } from '../items/item.service';
import { Warehouse } from '../warehouses/warehouse.models';
import { WarehouseService } from '../warehouses/warehouse.service';
import {
  LogicalKit,
  ProcedureBomLine,
  ProcedureDemand,
  ProcedureDemandLine,
  ProcedureTemplate,
  ProcedureTemplateVersion,
  SUBSTITUTE_POLICIES,
  SubstitutePolicy,
} from './procedure.models';
import { LogicalKitService, ProcedureTemplateService } from './procedure.service';

@Component({
  selector: 'his-inventory-procedure-template-detail-page',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [
    FormsModule,
    ReactiveFormsModule,
    RouterLink,
    InventoryPageComponent,
    InventoryFormDialogComponent,
    InventoryDetailPageComponent,
    SkeletonModule,
    DecimalPipe,
    ButtonModule,
    CardModule,
    CheckboxModule,
    DatePickerModule,
    InputTextModule,
    MessageModule,
    SelectModule,
    DataTableCellDirective,
    DataTableComponent,
    TagModule,
    TranslatePipe,
    LocalizedNamePipe,
  ],
  // DecimalPipe is also used from the columns' cell callbacks (not only the template).
  providers: [DecimalPipe],
  template: `
    <his-inventory-page bare>
      <div class="procedure-detail">
        @if (loading()) {
          <div class="inventory-skeleton" aria-busy="true">
            <p-skeleton height="2rem" width="24rem" />
            <p-skeleton height="4rem" />
            <p-skeleton height="20rem" />
          </div>
        } @else if (template(); as template) {
          <his-inventory-detail-page
            [title]="template.name | localizedName: template.arabicName"
            [subtitle]="template.departmentWarehouseName || ('procedures.hospitalWide' | translate)"
            backLink="/procedure-templates"
            [backLabel]="'nav.procedureTemplates' | translate"
          >
            <p-tag detail-status severity="secondary" [value]="template.procedureCode" />

            <div detail-actions>
              @if (permissionService.hasPermission('inventory:procedure-templates:write') && !hasDraft(template)) {
                <p-button [label]="'procedures.newVersion' | translate" (onClick)="openNewVersion()" />
              }
            </div>

          <p-card [header]="'procedures.demandHeader' | translate">
            <div class="procedure-detail__demand-controls">
              <label class="inventory-field" for="demand-warehouse">
                {{ 'common.warehouse' | translate }}
                <p-select
                  inputId="demand-warehouse"
                  [ngModel]="demandWarehouseId()"
                  (ngModelChange)="demandWarehouseId.set($event)"
                  [options]="warehouseOptions()"
                  optionLabel="label"
                  optionValue="value"
                />
              </label>

              <label class="inventory-field" for="demand-multiplier">
                {{ 'procedures.caseCount' | translate }}
                <input
                  id="demand-multiplier"
                  pInputText
                  type="number"
                  min="1"
                  [ngModel]="demandMultiplier()"
                  (ngModelChange)="demandMultiplier.set($event)"
                />
              </label>

              <p-button
                [loading]="calculating()"
                [disabled]="!demandWarehouseId()"
                [label]="'procedures.calculate' | translate"
                (onClick)="calculateDemand(template)"
              />

              @if (demand() && permissionService.hasPermission('inventory:reservations:write')) {
                <p-button
                  severity="secondary"
                  [outlined]="true"
                  [loading]="reserving()"
                  [label]="'procedures.reserve' | translate"
                  (onClick)="reserve(template)"
                />
              }
            </div>

            @if (demand(); as demand) {
              @if (demand.hasMandatoryShortage) {
                <p-message severity="error" [closable]="false">
                  {{ 'procedures.mandatoryShortageNotice' | translate }}
                </p-message>
              } @else if (demand.shortageCount > 0) {
                <p-message severity="warn" [closable]="false">
                  {{ 'procedures.optionalShortageNotice' | translate }}
                </p-message>
              }

              <p class="procedure-detail__demand-meta">
                {{ 'procedures.usingVersion' | translate }} v{{ demand.templateVersionNumber }}
                ({{ demand.versionEffectiveDate }})
              </p>

              <gl-data-table [items]="demand.lines" [columns]="demandColumns()" [lazy]="false" [rowKey]="'itemId'">
                <ng-template glCell="item" let-line>
                  {{ line.itemCode }} — {{ line.itemName | localizedName: line.itemArabicName }}
                  @if (line.fromKitName) {
                    <p-tag severity="info" [value]="line.fromKitName" />
                  }
                  @if (!line.isMandatory) {
                    <p-tag severity="secondary" [value]="'procedures.optional' | translate" />
                  }
                </ng-template>
                <ng-template glCell="shortage" let-line>
                  @if (line.shortageQuantity > 0) {
                    <p-tag
                      [severity]="line.isMandatory ? 'danger' : 'warn'"
                      [value]="line.shortageQuantity"
                    />
                  } @else {
                    —
                  }
                </ng-template>
              </gl-data-table>
            }
          </p-card>

          @for (version of template.versions; track version.id) {
            <p-card>
              <ng-template #header>
                <div class="procedure-detail__version-header">
                  <span>
                    <strong>v{{ version.versionNumber }}</strong>
                    &middot; {{ 'procedures.effective' | translate }} {{ version.effectiveDate }}
                  </span>
                  <p-tag
                    [severity]="versionSeverity(version)"
                    [value]="'procedures.versionStatus.' + version.status | translate"
                  />

                  @if (version.status === 'Draft' && permissionService.hasPermission('inventory:procedure-templates:write')) {
                    <p-button
                      size="small"
                      [text]="true"
                      [label]="'procedures.addLine' | translate"
                      (onClick)="openAddLine(version)"
                    />
                  }

                  @if (version.status === 'Draft' && permissionService.hasPermission('inventory:procedure-templates:publish')) {
                    <p-button
                      size="small"
                      [loading]="acting()"
                      [label]="'procedures.publish' | translate"
                      (onClick)="publish(template, version)"
                    />
                  }
                </div>
              </ng-template>

              <gl-data-table [items]="version.lines" [columns]="versionLineColumns(version)" [lazy]="false" [rowKey]="'id'">
                <ng-template glCell="item" let-line>
                  {{ line.itemCode }} — {{ line.itemName | localizedName: line.itemArabicName }}
                </ng-template>
                <ng-template glCell="standardQuantity" let-line>
                  {{ line.standardQuantity | number: '1.0-4' }} {{ line.uomCode }}
                </ng-template>
                <ng-template glCell="range" let-line>
                  @if (line.minimumQuantity !== null || line.maximumQuantity !== null) {
                    {{ line.minimumQuantity ?? '—' }} – {{ line.maximumQuantity ?? '—' }}
                  } @else {
                    —
                  }
                </ng-template>
                <ng-template glCell="actions" let-line>
                  @if (version.status === 'Draft' && permissionService.hasPermission('inventory:procedure-templates:write')) {
                    <p-button
                      severity="danger"
                      [text]="true"
                      [label]="'common.remove' | translate"
                      (onClick)="removeLine(template, version, line.id)"
                    />
                  }
                </ng-template>
              </gl-data-table>
            </p-card>
          }
          </his-inventory-detail-page>
        } @else {
          <div class="inventory-empty">
            <p class="inventory-empty__title">{{ 'procedures.notFound' | translate }}</p>
            <a routerLink="/procedure-templates">{{ 'nav.procedureTemplates' | translate }}</a>
          </div>
        }
      </div>

      <his-inventory-form-dialog
        [visible]="addingVersion()"
        (visibleChange)="onVersionDialogVisibleChange($event)"
        [header]="'procedures.newVersionDialogTitle' | translate"
        [saving]="acting()"
        [submitDisabled]="versionForm.invalid"
        (submitted)="submitVersion()"
        (cancelled)="closeVersionDialog()"
      >
        <div [formGroup]="versionForm" class="procedure-detail__form">
          <p-message severity="info" [closable]="false">
            {{ 'procedures.versionHint' | translate }}
          </p-message>

          <label class="inventory-field" for="version-effective">
            {{ 'procedures.effectiveDate' | translate }}
            <p-datepicker inputId="version-effective" formControlName="effectiveDate" dateFormat="yy-mm-dd" />
          </label>

          <label class="inventory-field" for="version-summary">
            {{ 'procedures.changeSummary' | translate }}
            <input id="version-summary" pInputText formControlName="changeSummary" />
          </label>
        </div>
      </his-inventory-form-dialog>

      <his-inventory-form-dialog
        [visible]="!!addingLineTo()"
        (visibleChange)="onLineDialogVisibleChange($event)"
        [header]="'procedures.addLineDialogTitle' | translate"
        [saving]="acting()"
        [submitDisabled]="lineForm.invalid"
        (submitted)="submitLine()"
        (cancelled)="closeLineDialog()"
      >
        <div [formGroup]="lineForm" class="procedure-detail__form">
          <label class="inventory-field" for="line-item">
            {{ 'common.item' | translate }}
            <p-select
              inputId="line-item"
              formControlName="itemId"
              [placeholder]="'common.itemPlaceholder' | translate"
              [options]="itemOptions()"
              optionLabel="label"
              optionValue="value"
              [filter]="true"
              filterBy="label"
            />
          </label>

          <label class="inventory-field" for="line-quantity">
            {{ 'procedures.standardQuantity' | translate }}
            <input id="line-quantity" pInputText type="number" min="0" formControlName="standardQuantity" />
          </label>

          <label class="inventory-field" for="line-kit">
            {{ 'procedures.kit' | translate }}
            <p-select
              inputId="line-kit"
              formControlName="logicalKitId"
              [options]="kitOptions()"
              optionLabel="label"
              optionValue="value"
              [showClear]="true"
              [placeholder]="'procedures.noKit' | translate"
            />
          </label>

          <p-message severity="info" [closable]="false">
            {{ 'procedures.kitHint' | translate }}
          </p-message>

          <label class="inventory-checkbox" for="line-mandatory">
            <p-checkbox inputId="line-mandatory" formControlName="isMandatory" [binary]="true" />
            {{ 'procedures.mandatory' | translate }}
          </label>

          <label class="inventory-field" for="line-substitute">
            {{ 'procedures.substitutes' | translate }}
            <p-select
              inputId="line-substitute"
              formControlName="substitutePolicy"
              [options]="substituteOptions()"
              optionLabel="label"
              optionValue="value"
            />
          </label>
        </div>
      </his-inventory-form-dialog>
    </his-inventory-page>
  `,
  styleUrl: './procedure-template-detail.page.scss',
})
export class ProcedureTemplateDetailPage {
  private readonly templateService = inject(ProcedureTemplateService);
  private readonly kitService = inject(LogicalKitService);
  private readonly itemService = inject(ItemService);
  private readonly warehouseService = inject(WarehouseService);
  private readonly route = inject(ActivatedRoute);
  private readonly toastService = inject(ToastService);
  private readonly confirmDialogService = inject(ConfirmDialogService);
  private readonly translate = inject(TranslateService);
  private readonly formBuilder = inject(FormBuilder);
  private readonly decimalPipe = inject(DecimalPipe);
  protected readonly permissionService = inject(PermissionService);

  protected readonly demandColumns = computed<DataTableColumn<ProcedureDemandLine>[]>(() => {
    this.translate.currentLang();
    return [
      { key: 'item', header: this.translate.instant('common.item'), alwaysVisible: true },
      {
        key: 'requiredQuantity',
        header: this.translate.instant('procedures.required'),
        cell: (row) => this.decimalPipe.transform(row.requiredQuantity, '1.0-4') ?? '',
      },
      {
        key: 'availableQuantity',
        header: this.translate.instant('procedures.onShelf'),
        cell: (row) => this.decimalPipe.transform(row.availableQuantity, '1.0-4') ?? '',
      },
      {
        key: 'eligibleQuantity',
        header: this.translate.instant('procedures.eligible'),
        cell: (row) => this.decimalPipe.transform(row.eligibleQuantity, '1.0-4') ?? '',
      },
      { key: 'shortage', header: this.translate.instant('procedures.shortage') },
      {
        key: 'suggestedLot',
        header: this.translate.instant('procedures.suggestedLot'),
        cell: (row) => row.suggestedLotNumber || '—',
      },
    ];
  });

  /**
   * Whether the remove-line action is relevant varies per version (only a Draft can still be edited),
   * so this is a plain method rather than a `computed()` -- each version in the `@for` needs its own
   * answer, not one shared array.
   */
  protected versionLineColumns(version: ProcedureTemplateVersion): DataTableColumn<ProcedureBomLine>[] {
    const canRemove = version.status === 'Draft' && this.permissionService.hasPermission('inventory:procedure-templates:write');

    return [
      { key: 'item', header: this.translate.instant('common.item'), alwaysVisible: true },
      { key: 'standardQuantity', header: this.translate.instant('procedures.standardQuantity') },
      { key: 'range', header: this.translate.instant('procedures.range') },
      {
        key: 'mandatory',
        header: this.translate.instant('procedures.mandatory'),
        cell: (row) => this.translate.instant(row.isMandatory ? 'common.yes' : 'common.no'),
      },
      {
        key: 'substitutes',
        header: this.translate.instant('procedures.substitutes'),
        cell: (row) => this.translate.instant('procedures.substitutePolicy.' + row.substitutePolicy),
      },
      {
        key: 'kit',
        header: this.translate.instant('procedures.kit'),
        cell: (row) => row.logicalKitName || '—',
      },
      ...(canRemove ? [{ key: 'actions', header: '', exportable: false }] : []),
    ];
  }

  protected readonly template = signal<ProcedureTemplate | null>(null);
  protected readonly demand = signal<ProcedureDemand | null>(null);
  protected readonly items = signal<Item[]>([]);
  protected readonly kits = signal<LogicalKit[]>([]);
  protected readonly warehouses = signal<Warehouse[]>([]);

  protected readonly loading = signal(true);
  protected readonly acting = signal(false);
  protected readonly calculating = signal(false);
  protected readonly reserving = signal(false);
  protected readonly addingVersion = signal(false);
  protected readonly addingLineTo = signal<ProcedureTemplateVersion | null>(null);

  protected readonly demandWarehouseId = signal<string | null>(null);
  protected readonly demandMultiplier = signal(1);

  protected readonly versionForm = this.formBuilder.nonNullable.group({
    effectiveDate: this.formBuilder.control<Date | null>(new Date(), [Validators.required]),
    changeSummary: [''],
  });

  protected readonly lineForm = this.formBuilder.nonNullable.group({
    itemId: ['', [Validators.required]],
    standardQuantity: [1 as number | null, [Validators.required, Validators.min(0.0001)]],
    logicalKitId: [null as string | null],
    isMandatory: [true],
    substitutePolicy: ['None' as SubstitutePolicy],
  });

  protected readonly itemOptions = computed(() =>
    this.items().map((item) => ({ value: item.id, label: `${item.code} — ${item.name}` })),
  );

  protected readonly kitOptions = computed(() =>
    this.kits().map((kit) => ({ value: kit.id, label: `${kit.code} — ${kit.name}` })),
  );

  protected readonly warehouseOptions = computed(() =>
    this.warehouses().map((warehouse) => ({ value: warehouse.id, label: warehouse.name })),
  );

  protected readonly substituteOptions = computed(() =>
    SUBSTITUTE_POLICIES.map((value) => ({ value, label: this.translate.instant(`procedures.substitutePolicy.${value}`) })),
  );

  constructor() {
    const id = this.route.snapshot.paramMap.get('id');

    if (id) {
      this.load(id);
    } else {
      this.loading.set(false);
    }

    this.itemService.list(null, null).subscribe((page) => this.items.set([...page.items]));
    this.kitService.list().subscribe((kits) => this.kits.set([...kits]));
    this.warehouseService.list().subscribe((warehouses) => this.warehouses.set([...warehouses]));
  }

  protected versionSeverity(version: ProcedureTemplateVersion): 'success' | 'info' | 'secondary' {
    return version.status === 'Published' ? 'success' : version.status === 'Draft' ? 'info' : 'secondary';
  }

  /** Only one draft at a time, so the new-version button hides while one is open. */
  protected hasDraft(template: ProcedureTemplate): boolean {
    return template.versions.some((v) => v.status === 'Draft');
  }

  protected openNewVersion(): void {
    this.versionForm.reset({ effectiveDate: new Date(), changeSummary: '' });
    this.addingVersion.set(true);
  }

  protected closeVersionDialog(): void {
    this.addingVersion.set(false);
  }

  protected onVersionDialogVisibleChange(visible: boolean): void {
    if (!visible) {
      this.closeVersionDialog();
    }
  }

  protected submitVersion(): void {
    const template = this.template();
    const value = this.versionForm.getRawValue();

    if (!template || !value.effectiveDate) {
      return;
    }

    this.acting.set(true);

    this.templateService
      .addVersion(
        template.id,
        { effectiveDate: this.toDateOnlyString(value.effectiveDate), changeSummary: value.changeSummary || null },
        crypto.randomUUID(),
      )
      .subscribe({
        next: () => {
          this.toastService.success(this.translate.instant('procedures.versionAddedToast'));
          this.acting.set(false);
          this.closeVersionDialog();
          this.load(template.id);
        },
        error: (error: { error?: { detail?: string } }) => {
          this.toastService.error(error.error?.detail ?? this.translate.instant('procedures.versionError'));
          this.acting.set(false);
        },
      });
  }

  protected openAddLine(version: ProcedureTemplateVersion): void {
    this.lineForm.reset({
      itemId: '',
      standardQuantity: 1,
      logicalKitId: null,
      isMandatory: true,
      substitutePolicy: 'None',
    });
    this.addingLineTo.set(version);
  }

  protected closeLineDialog(): void {
    this.addingLineTo.set(null);
  }

  protected onLineDialogVisibleChange(visible: boolean): void {
    if (!visible) {
      this.closeLineDialog();
    }
  }

  protected submitLine(): void {
    const template = this.template();
    const version = this.addingLineTo();

    if (!template || !version || this.lineForm.invalid) {
      return;
    }

    const value = this.lineForm.getRawValue();
    const item = this.items().find((i) => i.id === value.itemId);

    if (!item) {
      return;
    }

    this.acting.set(true);

    this.templateService
      .addLine(
        template.id,
        version.versionNumber,
        {
          itemId: value.itemId,
          standardQuantity: value.standardQuantity ?? 0,
          // The line is measured in the item's own base unit; conversions belong to the item, not here.
          uomId: item.baseUomId,
          isMandatory: value.isMandatory,
          substitutePolicy: value.substitutePolicy,
          minimumQuantity: null,
          maximumQuantity: null,
          logicalKitId: value.logicalKitId,
          note: null,
        },
        crypto.randomUUID(),
      )
      .subscribe({
        next: () => {
          this.toastService.success(this.translate.instant('procedures.lineAddedToast'));
          this.acting.set(false);
          this.closeLineDialog();
          this.load(template.id);
        },
        error: (error: { error?: { detail?: string } }) => {
          this.toastService.error(error.error?.detail ?? this.translate.instant('procedures.lineError'));
          this.acting.set(false);
        },
      });
  }

  protected removeLine(template: ProcedureTemplate, version: ProcedureTemplateVersion, lineId: string): void {
    this.templateService.removeLine(template.id, version.versionNumber, lineId).subscribe({
      next: () => {
        this.toastService.success(this.translate.instant('procedures.lineRemovedToast'));
        this.load(template.id);
      },
      error: (error: { error?: { detail?: string } }) => {
        this.toastService.error(error.error?.detail ?? this.translate.instant('procedures.lineError'));
      },
    });
  }

  protected async publish(template: ProcedureTemplate, version: ProcedureTemplateVersion): Promise<void> {
    const confirmed = await this.confirmDialogService.confirm({
      title: this.translate.instant('procedures.publishConfirmTitle'),
      message: this.translate.instant('procedures.publishConfirmMessage'),
      confirmLabel: this.translate.instant('procedures.publish'),
    });

    if (!confirmed) {
      return;
    }

    this.acting.set(true);

    this.templateService.publish(template.id, version.versionNumber, crypto.randomUUID()).subscribe({
      next: () => {
        this.toastService.success(this.translate.instant('procedures.publishedToast'));
        this.acting.set(false);
        this.load(template.id);
      },
      error: (error: { error?: { detail?: string } }) => {
        this.toastService.error(error.error?.detail ?? this.translate.instant('procedures.publishError'));
        this.acting.set(false);
      },
    });
  }

  protected calculateDemand(template: ProcedureTemplate): void {
    const warehouseId = this.demandWarehouseId();

    if (!warehouseId) {
      return;
    }

    this.calculating.set(true);

    this.templateService.calculateDemand(template.id, warehouseId, this.demandMultiplier()).subscribe({
      next: (demand) => {
        this.demand.set(demand);
        this.calculating.set(false);
      },
      error: (error: { error?: { detail?: string } }) => {
        this.toastService.error(error.error?.detail ?? this.translate.instant('procedures.demandError'));
        this.calculating.set(false);
      },
    });
  }

  protected reserve(template: ProcedureTemplate): void {
    const warehouseId = this.demandWarehouseId();

    if (!warehouseId) {
      return;
    }

    this.reserving.set(true);

    this.templateService
      .reserve(
        template.id,
        {
          warehouseId,
          templateVersionNumber: null,
          procedureReferenceId: null,
          expiresAt: null,
          multiplier: this.demandMultiplier(),
          mandatoryOnly: true,
        },
        crypto.randomUUID(),
      )
      .subscribe({
        next: () => {
          this.toastService.success(this.translate.instant('procedures.reservedToast'));
          this.reserving.set(false);
          this.calculateDemand(template);
        },
        error: (error: { error?: { detail?: string } }) => {
          this.toastService.error(error.error?.detail ?? this.translate.instant('procedures.reserveError'));
          this.reserving.set(false);
        },
      });
  }

  private toDateOnlyString(date: Date): string {
    const month = `${date.getMonth() + 1}`.padStart(2, '0');
    const day = `${date.getDate()}`.padStart(2, '0');

    return `${date.getFullYear()}-${month}-${day}`;
  }

  private load(id: string): void {
    this.loading.set(true);

    this.templateService.getById(id).subscribe({
      next: (template) => {
        this.template.set(template);
        this.loading.set(false);
      },
      error: () => {
        this.toastService.error(this.translate.instant('procedures.loadError'));
        this.template.set(null);
        this.loading.set(false);
      },
    });
  }
}
