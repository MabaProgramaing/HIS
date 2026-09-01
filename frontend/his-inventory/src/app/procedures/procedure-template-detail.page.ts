import { ChangeDetectionStrategy, Component, computed, inject, signal } from '@angular/core';
import { DecimalPipe } from '@angular/common';
import { ActivatedRoute, RouterLink } from '@angular/router';
import { FormBuilder, FormsModule, ReactiveFormsModule, Validators } from '@angular/forms';
import {ConfirmDialogService, LocalizedNamePipe, PermissionService, ToastService} from '@greenland/his-shared';
import { TranslateService, TranslatePipe } from '@ngx-translate/core';
import { ButtonModule } from 'primeng/button';
import { CardModule } from 'primeng/card';
import { CheckboxModule } from 'primeng/checkbox';
import { DatePickerModule } from 'primeng/datepicker';
import { DialogModule } from 'primeng/dialog';
import { InputTextModule } from 'primeng/inputtext';
import { MessageModule } from 'primeng/message';
import { SelectModule } from 'primeng/select';
import { TableModule } from 'primeng/table';
import { SkeletonModule } from 'primeng/skeleton';
import { TagModule } from 'primeng/tag';
import { InventoryPageComponent } from '../shared/inventory-page.component';
import { InventoryDetailPageComponent } from '../shared/inventory-detail-page.component';
import { Item } from '../items/item.models';
import { ItemService } from '../items/item.service';
import { Warehouse } from '../warehouses/warehouse.models';
import { WarehouseService } from '../warehouses/warehouse.service';
import {
  LogicalKit,
  ProcedureDemand,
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
    InventoryDetailPageComponent,
    SkeletonModule,
    DecimalPipe,
    ButtonModule,
    CardModule,
    CheckboxModule,
    DatePickerModule,
    DialogModule,
    InputTextModule,
    MessageModule,
    SelectModule,
    TableModule,
    TagModule,
    TranslatePipe,
    LocalizedNamePipe,
  ],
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

              <p-table [value]="demand.lines" styleClass="inventory-table">
                <ng-template #header>
                  <tr>
                    <th>{{ 'common.item' | translate }}</th>
                    <th>{{ 'procedures.required' | translate }}</th>
                    <th>{{ 'procedures.onShelf' | translate }}</th>
                    <th>{{ 'procedures.eligible' | translate }}</th>
                    <th>{{ 'procedures.shortage' | translate }}</th>
                    <th>{{ 'procedures.suggestedLot' | translate }}</th>
                  </tr>
                </ng-template>
                <ng-template #body let-line>
                  <tr>
                    <td>
                      {{ line.itemCode }} — {{ line.itemName | localizedName: line.itemArabicName }}
                      @if (line.fromKitName) {
                        <p-tag severity="info" [value]="line.fromKitName" />
                      }
                      @if (!line.isMandatory) {
                        <p-tag severity="secondary" [value]="'procedures.optional' | translate" />
                      }
                    </td>
                    <td>{{ line.requiredQuantity | number: '1.0-4' }}</td>
                    <td>{{ line.availableQuantity | number: '1.0-4' }}</td>
                    <td>{{ line.eligibleQuantity | number: '1.0-4' }}</td>
                    <td>
                      @if (line.shortageQuantity > 0) {
                        <p-tag
                          [severity]="line.isMandatory ? 'danger' : 'warn'"
                          [value]="line.shortageQuantity"
                        />
                      } @else {
                        —
                      }
                    </td>
                    <td>{{ line.suggestedLotNumber || '—' }}</td>
                  </tr>
                </ng-template>
              </p-table>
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

              <p-table [value]="version.lines" styleClass="inventory-table">
                <ng-template #header>
                  <tr>
                    <th>{{ 'common.item' | translate }}</th>
                    <th>{{ 'procedures.standardQuantity' | translate }}</th>
                    <th>{{ 'procedures.range' | translate }}</th>
                    <th>{{ 'procedures.mandatory' | translate }}</th>
                    <th>{{ 'procedures.substitutes' | translate }}</th>
                    <th>{{ 'procedures.kit' | translate }}</th>
                    <th></th>
                  </tr>
                </ng-template>
                <ng-template #body let-line>
                  <tr>
                    <td>{{ line.itemCode }} — {{ line.itemName | localizedName: line.itemArabicName }}</td>
                    <td>{{ line.standardQuantity | number: '1.0-4' }} {{ line.uomCode }}</td>
                    <td>
                      @if (line.minimumQuantity !== null || line.maximumQuantity !== null) {
                        {{ line.minimumQuantity ?? '—' }} – {{ line.maximumQuantity ?? '—' }}
                      } @else {
                        —
                      }
                    </td>
                    <td>{{ (line.isMandatory ? 'common.yes' : 'common.no') | translate }}</td>
                    <td>{{ 'procedures.substitutePolicy.' + line.substitutePolicy | translate }}</td>
                    <td>{{ line.logicalKitName || '—' }}</td>
                    <td>
                      @if (version.status === 'Draft' && permissionService.hasPermission('inventory:procedure-templates:write')) {
                        <p-button
                          severity="danger"
                          [text]="true"
                          [label]="'common.remove' | translate"
                          (onClick)="removeLine(template, version, line.id)"
                        />
                      }
                    </td>
                  </tr>
                </ng-template>
                <ng-template #emptymessage>
                  <tr>
                    <td colspan="7">
                      <div class="inventory-empty">
                        <p class="inventory-empty__title">{{ 'procedures.noLines' | translate }}</p>
                      </div>
                    </td>
                  </tr>
                </ng-template>
              </p-table>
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

      <p-dialog
        [visible]="addingVersion()"
        (visibleChange)="onVersionDialogVisibleChange($event)"
        [modal]="true"
        [style]="{ width: '28rem' }"
        [header]="'procedures.newVersionDialogTitle' | translate"
      >
        <form [formGroup]="versionForm" (ngSubmit)="submitVersion()" class="procedure-detail__form">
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

          <div class="inventory-dialog-actions">
            <p-button
              type="button"
              severity="secondary"
              [text]="true"
              [label]="'common.cancel' | translate"
              (onClick)="closeVersionDialog()"
            />
            <p-button type="submit" [loading]="acting()" [disabled]="versionForm.invalid" [label]="'common.save' | translate" />
          </div>
        </form>
      </p-dialog>

      <p-dialog
        [visible]="!!addingLineTo()"
        (visibleChange)="onLineDialogVisibleChange($event)"
        [modal]="true"
        [style]="{ width: '32rem' }"
        [header]="'procedures.addLineDialogTitle' | translate"
      >
        <form [formGroup]="lineForm" (ngSubmit)="submitLine()" class="procedure-detail__form">
          <label class="inventory-field" for="line-item">
            {{ 'common.item' | translate }}
            <p-select
              inputId="line-item"
              formControlName="itemId"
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

          <div class="inventory-dialog-actions">
            <p-button
              type="button"
              severity="secondary"
              [text]="true"
              [label]="'common.cancel' | translate"
              (onClick)="closeLineDialog()"
            />
            <p-button type="submit" [loading]="acting()" [disabled]="lineForm.invalid" [label]="'common.save' | translate" />
          </div>
        </form>
      </p-dialog>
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
  protected readonly permissionService = inject(PermissionService);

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
