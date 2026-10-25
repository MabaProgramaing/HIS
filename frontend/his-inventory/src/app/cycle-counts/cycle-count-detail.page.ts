import { ChangeDetectionStrategy, Component, computed, inject, signal } from '@angular/core';
import { DatePipe } from '@angular/common';
import { FormBuilder, FormsModule, ReactiveFormsModule, Validators } from '@angular/forms';
import { ActivatedRoute, Router } from '@angular/router';
import {
  DataTableCellDirective,
  DataTableComponent,
  LocalizedNamePipe,
  PermissionService,
  PrintableDocumentComponent,
  SelectComponent,
  ToastService,
  type DataTableColumn,
} from '@greenland/his-shared';
import { TranslateService, TranslatePipe } from '@ngx-translate/core';
import { ButtonModule } from 'primeng/button';
import { DatePickerModule } from 'primeng/datepicker';
import { InputTextModule } from 'primeng/inputtext';
import { MessageModule } from 'primeng/message';
import { TagModule } from 'primeng/tag';
import { InventoryFormDialogComponent } from '../shared/inventory-form-dialog.component';
import { InventoryPageComponent } from '../shared/inventory-page.component';
import { InventoryDetailPageComponent } from '../shared/inventory-detail-page.component';
import { RecordActionsComponent } from '../shared/record-actions.component';
import { RecordActions } from '../shared/record-actions';
import { WarehouseLocation } from '../warehouses/warehouse.models';
import { WarehouseService } from '../warehouses/warehouse.service';
import { CycleCount, CycleCountLine, CycleCountStatus, RfidSeedException, RfidSeedResult } from './cycle-count.models';
import { CycleCountService } from './cycle-count.service';

const STATUS_SEVERITY: Record<CycleCountStatus, 'info' | 'warn' | 'success' | 'danger'> = {
  Planned: 'info',
  InProgress: 'warn',
  Completed: 'success',
  Cancelled: 'danger',
};

@Component({
  selector: 'his-inventory-cycle-count-detail-page',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [
    InventoryPageComponent,
    InventoryDetailPageComponent,
    InventoryFormDialogComponent,
    RecordActionsComponent,
    SelectComponent,
    MessageModule,
    DatePipe,
    FormsModule,
    ReactiveFormsModule,
    ButtonModule,
    DataTableCellDirective,
    DataTableComponent,
    DatePickerModule,
    InputTextModule,
    TagModule,
    PrintableDocumentComponent,
    TranslatePipe,
    LocalizedNamePipe,
  ],
  // DatePipe is also used from the columns' cell callbacks (not only the template).
  providers: [DatePipe],
  template: `
    <his-inventory-page bare>
      @if (cycleCount(); as cycleCount) {
        <div class="cycle-count-detail no-print">
          <his-inventory-detail-page
            [title]="cycleCount.number"
            backLink="/cycle-counts"
            [backLabel]="'cycleCounts.form.back' | translate"
          >
            <p-tag detail-status [severity]="statusSeverity(cycleCount.status)" [value]="statusLabel(cycleCount.status)" />

            <his-inventory-record-actions detail-actions [actions]="actions()" />

            <ng-container detail-facts>
              <div class="inventory-facts__item">
                <span class="inventory-facts__label">{{ 'common.warehouse' | translate }}</span>
                <span class="inventory-facts__value">
                  {{ cycleCount.warehouseName | localizedName: cycleCount.warehouseArabicName }}
                </span>
              </div>
              <div class="inventory-facts__item">
                <span class="inventory-facts__label">{{ 'cycleCounts.form.scheduledDate' | translate }}</span>
                <span class="inventory-facts__value">{{ cycleCount.scheduledDate | date: 'mediumDate' }}</span>
              </div>
              <div class="inventory-facts__item">
                <span class="inventory-facts__label">{{ 'warehouseTransfers.detail.created' | translate }}</span>
                <span class="inventory-facts__value">{{ cycleCount.createdAt | date: 'medium' }}</span>
              </div>
              <div class="inventory-facts__item">
                <span class="inventory-facts__label">{{ 'cycleCounts.detail.countSheet' | translate }}</span>
                <span class="inventory-facts__value">{{ countedCount() }} / {{ lineRows().length }}</span>
              </div>
              @if (cycleCount.notes) {
                <div class="inventory-facts__item">
                  <span class="inventory-facts__label">{{ 'cycleCounts.form.notes' | translate }}</span>
                  <span class="inventory-facts__value">{{ cycleCount.notes }}</span>
                </div>
              }
            </ng-container>

            <!-- Why the primary is disabled, said out loud. Previously the button simply sat greyed
                 with the explanation in muted text three elements away. -->
            <ng-container detail-banners>
              @if (cycleCount.status === 'InProgress' && !allLinesCounted()) {
                <p-message severity="info" [closable]="false">
                  {{ 'cycleCounts.detail.allLinesRequiredHint' | translate }}
                </p-message>
              }
            </ng-container>

            @if (rfidSeedResult(); as seed) {
              <!-- What the portal session did to the sheet, kept on screen until the next load: the
                   exceptions are the counter's worklist, and a toast would be gone before they read it. -->
              <section class="inventory-section">
                <h2 class="inventory-section-title">{{ 'cycleCounts.rfid.resultTitle' | translate }}</h2>

                <p-message [severity]="seed.exceptions.length ? 'warn' : 'success'" [closable]="false">
                  {{
                    'cycleCounts.rfid.resultSummary'
                      | translate
                        : {
                            reads: seed.readsInWindow,
                            tags: seed.tagsMatched,
                            updated: seed.linesUpdated,
                            added: seed.linesAdded,
                            exceptions: seed.exceptions.length
                          }
                  }}
                </p-message>

                @if (seed.exceptions.length) {
                  <gl-data-table [items]="seed.exceptions" [columns]="exceptionColumns()" [lazy]="false" [rowKey]="'epc'">
                    <ng-template glCell="epc" let-exception>
                      <code class="cycle-count-detail__epc">{{ exception.epc }}</code>
                    </ng-template>
                  </gl-data-table>
                }
              </section>
            }

            <section class="inventory-section">
              <h2 class="inventory-section-title">{{ 'cycleCounts.detail.countSheet' | translate }}</h2>

              <gl-data-table [items]="lineRows()" [columns]="lineColumns()" [lazy]="false" [rowKey]="'id'">
                <ng-template glCell="item" let-line>
                  <div class="inventory-identity">
                    <span class="inventory-identity__primary">{{ line.itemCode }}</span>
                    <span class="inventory-identity__secondary">{{ line.itemName | localizedName: line.itemArabicName }}</span>
                    @if (line.lotNumber || line.serialNumber) {
                      <span class="inventory-identity__secondary">
                        @if (line.lotNumber) { {{ 'recalls.lotNumber' | translate }} {{ line.lotNumber }} }
                        @if (line.serialNumber) { {{ 'barcodes.serial' | translate }} {{ line.serialNumber }} }
                      </span>
                    }
                  </div>
                </ng-template>
                <ng-template glCell="countedQuantity" let-line>
                  @if (cycleCount.status === 'InProgress' && permissionService.hasPermission('inventory:cycle-counts:write')) {
                    <input
                      pInputText
                      type="number"
                      class="cycle-count-detail__counted-input"
                      [attr.aria-label]="'cycleCounts.detail.countedQuantity' | translate"
                      [ngModel]="countedInputs()[line.id]"
                      (ngModelChange)="onCountedChange(line.id, $event)"
                      [ngModelOptions]="{ standalone: true }"
                    />
                  } @else {
                    {{ line.countedQuantity ?? '&mdash;' }}
                  }
                </ng-template>
                <ng-template glCell="variance" let-line>
                  <span
                    [class.cycle-count-detail__variance--positive]="(line.variance ?? 0) > 0"
                    [class.cycle-count-detail__variance--negative]="(line.variance ?? 0) < 0"
                  >
                    {{ line.variance ?? '&mdash;' }}
                  </span>
                </ng-template>
              </gl-data-table>
            </section>
          </his-inventory-detail-page>
        </div>

        <div class="print-only">
          <gl-printable-document
            [title]="printTitle(cycleCount)"
            [subtitle]="'cycleCounts.detail.printSubtitle' | translate"
          >
            <dl class="cycle-count-detail__print-meta">
              <dt>{{ 'common.warehouse' | translate }}</dt>
              <dd>{{ cycleCount.warehouseName | localizedName: cycleCount.warehouseArabicName }}</dd>
              <dt>{{ 'cycleCounts.form.scheduledDate' | translate }}</dt>
              <dd>{{ cycleCount.scheduledDate | date: 'mediumDate' }}</dd>
            </dl>

            <table class="cycle-count-detail__print-table">
              <thead>
                <tr>
                  <th>{{ 'common.code' | translate }}</th>
                  <th>{{ 'common.name' | translate }}</th>
                  <th>{{ 'cycleCounts.detail.expectedQuantity' | translate }}</th>
                  <th>{{ 'cycleCounts.detail.countedQuantity' | translate }}</th>
                  <th>{{ 'cycleCounts.detail.variance' | translate }}</th>
                </tr>
              </thead>
              <tbody>
                @for (line of lineRows(); track line.id) {
                  <tr>
                    <td>{{ line.itemCode }}</td>
                    <td>{{ line.itemName | localizedName: line.itemArabicName }}</td>
                    <td>{{ line.expectedQuantity }}</td>
                    <td class="cycle-count-detail__print-blank"></td>
                    <td class="cycle-count-detail__print-blank"></td>
                  </tr>
                }
              </tbody>
            </table>
          </gl-printable-document>
        </div>
      } @else if (loadError()) {
        <div class="inventory-empty">
          <span class="inventory-empty__icon"><i class="pi pi-exclamation-triangle" aria-hidden="true"></i></span>
          <p class="inventory-empty__title">{{ 'cycleCounts.detail.loadFailedTitle' | translate }}</p>
          <p class="inventory-empty__subtitle">{{ loadError() }}</p>
          <p-button severity="secondary" [outlined]="true" [label]="'common.retry' | translate" (onClick)="retry()" />
        </div>
      } @else {
        <p>{{ 'common.loading' | translate }}</p>
      }
    </his-inventory-page>

    <!-- Seeding turns a portal session into counted quantities. The location narrows the reads to
         one reader's shelf; without it every read in the warehouse inside the window counts. -->
    <his-inventory-form-dialog
      [(visible)]="seedOpen"
      [header]="'cycleCounts.rfid.seedTitle' | translate"
      [saving]="actionInFlight()"
      [submitDisabled]="seedForm.invalid"
      [submitLabel]="'cycleCounts.rfid.seedSubmit' | translate"
      [error]="seedError()"
      (submitted)="submitSeed()"
    >
      <div [formGroup]="seedForm" class="cycle-count-detail__seed-form">
        <p class="cycle-count-detail__hint">{{ 'cycleCounts.rfid.seedHint' | translate }}</p>

        <gl-select
          formControlName="locationId"
          [label]="'cycleCounts.rfid.location' | translate"
          [options]="locationOptions()"
          optionLabel="label"
          optionValue="value"
          [filter]="true"
          filterBy="label"
          [showClear]="true"
          [placeholder]="'cycleCounts.rfid.wholeWarehouse' | translate"
        />

        <label class="inventory-field" for="cycle-count-seed-from">
          {{ 'cycleCounts.rfid.windowFrom' | translate }} <span aria-hidden="true">*</span>
          <p-datepicker inputId="cycle-count-seed-from" formControlName="from" [showTime]="true" [showIcon]="true" dateFormat="yy-mm-dd" />
        </label>

        <label class="inventory-field" for="cycle-count-seed-to">
          {{ 'cycleCounts.rfid.windowTo' | translate }} <span aria-hidden="true">*</span>
          <p-datepicker inputId="cycle-count-seed-to" formControlName="to" [showTime]="true" [showIcon]="true" dateFormat="yy-mm-dd" />
        </label>
      </div>
    </his-inventory-form-dialog>
  `,
  styleUrl: './cycle-count-detail.page.scss',
})
export class CycleCountDetailPage {
  private readonly cycleCountService = inject(CycleCountService);
  private readonly warehouseService = inject(WarehouseService);
  private readonly formBuilder = inject(FormBuilder);
  private readonly toastService = inject(ToastService);
  private readonly route = inject(ActivatedRoute);
  private readonly router = inject(Router);
  private readonly translate = inject(TranslateService);
  private readonly datePipe = inject(DatePipe);
  protected readonly permissionService = inject(PermissionService);

  protected readonly exceptionColumns = computed<DataTableColumn<RfidSeedException>[]>(() => {
    this.translate.currentLang();
    return [
      { key: 'epc', header: this.translate.instant('rfid.epc'), alwaysVisible: true },
      {
        key: 'reason',
        header: this.translate.instant('cycleCounts.rfid.exceptionReason'),
        cell: (row) => this.translate.instant('cycleCounts.rfid.reason.' + row.reason),
      },
      { key: 'readCount', header: this.translate.instant('cycleCounts.rfid.readCount') },
      {
        key: 'lastReadAt',
        header: this.translate.instant('cycleCounts.rfid.lastReadAt'),
        cell: (row) => this.datePipe.transform(row.lastReadAt, 'short') ?? '',
      },
    ];
  });

  protected readonly lineColumns = computed<DataTableColumn<CycleCountLine>[]>(() => {
    this.translate.currentLang();
    return [
      { key: 'item', header: this.translate.instant('common.item'), alwaysVisible: true },
      { key: 'expectedQuantity', header: this.translate.instant('cycleCounts.detail.expectedQuantity') },
      { key: 'countedQuantity', header: this.translate.instant('cycleCounts.detail.countedQuantity'), exportable: false },
      { key: 'variance', header: this.translate.instant('cycleCounts.detail.variance') },
    ];
  });

  private readonly statusLabelKeyByValue: Record<CycleCountStatus, string> = {
    Planned: 'cycleCounts.list.statusPlanned',
    InProgress: 'cycleCounts.list.statusInProgress',
    Completed: 'cycleCounts.list.statusCompleted',
    Cancelled: 'cycleCounts.list.statusCancelled',
  };

  protected readonly cycleCount = signal<CycleCount | null>(null);
  protected readonly loadError = signal<string | null>(null);
  protected readonly actionInFlight = signal(false);
  protected readonly countedInputs = signal<Record<string, number | null>>({});

  protected readonly seedOpen = signal(false);
  protected readonly seedError = signal<string | null>(null);
  protected readonly rfidSeedResult = signal<RfidSeedResult | null>(null);
  private readonly locations = signal<WarehouseLocation[]>([]);

  protected readonly locationOptions = computed(() =>
    this.locations().map((location) => ({ value: location.id, label: `${location.code} — ${location.name}` })),
  );

  protected readonly seedForm = this.formBuilder.group({
    locationId: this.formBuilder.control<string | null>(null),
    from: this.formBuilder.control<Date | null>(null, Validators.required),
    to: this.formBuilder.control<Date | null>(null, Validators.required),
  });

  protected readonly lineRows = computed<CycleCountLine[]>(() => this.cycleCount()?.lines ?? []);

  protected readonly allLinesCounted = computed(() => {
    const inputs = this.countedInputs();
    return this.lineRows().every((line) => inputs[line.id] !== null && inputs[line.id] !== undefined);
  });

  protected readonly hasUnsavedChanges = computed(() => {
    const inputs = this.countedInputs();
    return this.lineRows().some((line) => (inputs[line.id] ?? null) !== line.countedQuantity);
  });

  private id: string | null = null;

  constructor() {
    this.id = this.route.snapshot.paramMap.get('id');

    if (this.id) {
      this.load(this.id);
    }
  }

  protected statusSeverity(status: CycleCountStatus): 'info' | 'warn' | 'success' | 'danger' {
    return STATUS_SEVERITY[status];
  }

  protected statusLabel(status: CycleCountStatus): string {
    return this.translate.instant(this.statusLabelKeyByValue[status]);
  }

  protected printTitle(cycleCount: CycleCount): string {
    return `${this.translate.instant('cycleCounts.detail.printTitlePrefix')} ${cycleCount.number}`;
  }

  /** How much of the sheet is done, so the header can say so rather than only the disabled button. */
  protected readonly countedCount = computed(
    () => this.lineRows().filter((line) => line.countedQuantity !== null && line.countedQuantity !== undefined).length,
  );

  /**
   * Counting has one shape: start it, save as you go, complete when every line is done.
   *
   * The page previously showed five buttons at once on an in-progress count, two of them filled --
   * a primary Save and a green Complete -- so the two most consequential actions on the screen
   * competed with each other, with Cancel beside them. Save is the thing a counter does repeatedly
   * and Complete is the thing they do once, so Save is the secondary and Complete the primary.
   */
  protected readonly actions = computed<RecordActions>(() => {
    const cycleCount = this.cycleCount();

    if (!cycleCount) {
      return { primary: null, overflow: [] };
    }

    const busy = this.actionInFlight();
    const canWrite = this.permissionService.hasPermission('inventory:cycle-counts:write');

    const print = {
      label: this.translate.instant('cycleCounts.detail.printCountSheet'),
      icon: 'pi pi-print',
      command: () => this.print(),
    };

    const cancel = {
      label: this.translate.instant('common.cancel'),
      icon: 'pi pi-times',
      styleClass: 'inventory-menu-item--danger',
      command: () => this.cancel(),
    };

    if (cycleCount.status === 'Planned' && canWrite) {
      return {
        primary: { labelKey: 'cycleCounts.detail.startCount', icon: 'pi pi-play', busy, run: () => this.start() },
        overflow: [print, cancel],
      };
    }

    if (cycleCount.status === 'InProgress' && canWrite) {
      const seedFromRfid = {
        label: this.translate.instant('cycleCounts.rfid.seedAction'),
        icon: 'pi pi-wifi',
        command: () => this.openSeed(),
      };

      // The handheld layout of this sheet: scan every unit on the shelf (HIS-038).
      const countWithScanner = {
        label: this.translate.instant('scanner.openCount'),
        icon: 'pi pi-barcode',
        command: () => this.router.navigate(['/cycle-counts', cycleCount.id, 'scan']),
      };

      return {
        primary: this.allLinesCounted()
          ? { labelKey: 'cycleCounts.detail.completeCount', icon: 'pi pi-check', busy, run: () => this.complete() }
          : null,
        secondary: this.hasUnsavedChanges()
          ? { labelKey: 'cycleCounts.detail.saveCounts', icon: 'pi pi-save', busy, run: () => this.saveCounts() }
          : undefined,
        overflow: [countWithScanner, seedFromRfid, print, cancel],
      };
    }

    return { primary: null, overflow: [print] };
  });

  protected print(): void {
    window.print();
  }

  protected openSeed(): void {
    const cycleCount = this.cycleCount();

    if (!cycleCount) {
      return;
    }

    // Default to the last hour: a portal session is short, and a window that starts last week
    // would count trolley traffic that has since left the room.
    const now = new Date();
    this.seedForm.reset({ locationId: null, from: new Date(now.getTime() - 60 * 60 * 1000), to: now });
    this.seedError.set(null);
    this.seedOpen.set(true);

    if (this.locations().length === 0) {
      this.warehouseService.listLocations(cycleCount.warehouseId).subscribe({
        next: (locations) => this.locations.set(locations),
        error: () => this.locations.set([]),
      });
    }
  }

  protected submitSeed(): void {
    const id = this.id;
    const { locationId, from, to } = this.seedForm.getRawValue();

    if (!id || this.seedForm.invalid || !from || !to) {
      return;
    }

    if (to <= from) {
      this.seedError.set(this.translate.instant('cycleCounts.rfid.windowOrderError'));
      return;
    }

    this.actionInFlight.set(true);
    this.seedError.set(null);

    this.cycleCountService.seedFromRfidReads(id, { locationId, from: from.toISOString(), to: to.toISOString() }).subscribe({
      next: (result) => {
        this.rfidSeedResult.set(result);
        this.seedOpen.set(false);
        this.toastService.success(
          this.translate.instant('cycleCounts.rfid.seededToast', { tags: result.tagsMatched, exceptions: result.exceptions.length }),
        );
        this.load(id);
      },
      error: (error: { error?: { detail?: string } }) => {
        this.seedError.set(error.error?.detail ?? this.translate.instant('cycleCounts.rfid.seedError'));
        this.actionInFlight.set(false);
      },
    });
  }

  protected retry(): void {
    if (this.id) {
      this.loadError.set(null);
      this.load(this.id);
    }
  }

  protected onCountedChange(lineId: string, value: number | null): void {
    this.countedInputs.update((current) => ({ ...current, [lineId]: value }));
  }

  protected start(): void {
    const id = this.id;

    if (!id) {
      return;
    }

    this.actionInFlight.set(true);

    this.cycleCountService.start(id).subscribe({
      next: () => {
        this.toastService.success(this.translate.instant('cycleCounts.detail.startedToast'));
        this.load(id);
      },
      error: (error: { error?: { detail?: string } }) => {
        this.toastService.error(error.error?.detail ?? this.translate.instant('cycleCounts.detail.startError'));
        this.actionInFlight.set(false);
      },
    });
  }

  protected saveCounts(): void {
    const id = this.id;

    if (!id) {
      return;
    }

    const inputs = this.countedInputs();
    const lines = this.lineRows()
      .filter((line) => inputs[line.id] !== null && inputs[line.id] !== undefined)
      .map((line) => ({ lineId: line.id, countedQuantity: inputs[line.id] as number }));

    if (lines.length === 0) {
      return;
    }

    this.actionInFlight.set(true);

    this.cycleCountService.recordLines(id, lines).subscribe({
      next: () => {
        this.toastService.success(this.translate.instant('cycleCounts.detail.savedToast'));
        this.load(id);
      },
      error: (error: { error?: { detail?: string } }) => {
        this.toastService.error(error.error?.detail ?? this.translate.instant('cycleCounts.detail.saveError'));
        this.actionInFlight.set(false);
      },
    });
  }

  protected complete(): void {
    const id = this.id;

    if (!id) {
      return;
    }

    this.actionInFlight.set(true);

    this.cycleCountService.complete(id, crypto.randomUUID()).subscribe({
      next: () => {
        this.toastService.success(this.translate.instant('cycleCounts.detail.completedToast'));
        this.load(id);
      },
      error: (error: { error?: { detail?: string } }) => {
        this.toastService.error(error.error?.detail ?? this.translate.instant('cycleCounts.detail.completeError'));
        this.actionInFlight.set(false);
      },
    });
  }

  protected cancel(): void {
    const id = this.id;

    if (!id) {
      return;
    }

    this.actionInFlight.set(true);

    this.cycleCountService.cancel(id).subscribe({
      next: () => {
        this.toastService.success(this.translate.instant('cycleCounts.detail.cancelledToast'));
        this.load(id);
      },
      error: (error: { error?: { detail?: string } }) => {
        this.toastService.error(error.error?.detail ?? this.translate.instant('cycleCounts.detail.cancelError'));
        this.actionInFlight.set(false);
      },
    });
  }

  private load(id: string): void {
    this.cycleCountService.getById(id).subscribe({
      next: (cycleCount) => {
        this.cycleCount.set(cycleCount);
        this.countedInputs.set(
          Object.fromEntries(cycleCount.lines.map((line) => [line.id, line.countedQuantity])),
        );
        this.actionInFlight.set(false);
      },
      error: () => {
        this.toastService.error(this.translate.instant('cycleCounts.detail.loadErrorToast'));
        this.actionInFlight.set(false);
        this.loadError.set(this.translate.instant('cycleCounts.detail.loadErrorDetail'));
      },
    });
  }
}
