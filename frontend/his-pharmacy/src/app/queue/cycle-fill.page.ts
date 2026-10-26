import { DatePipe, DecimalPipe } from '@angular/common';
import { ChangeDetectionStrategy, Component, computed, inject, signal } from '@angular/core';
import { FormsModule } from '@angular/forms';
import {
  AppShellLayoutComponent,
  DataTableCellDirective,
  DataTableComponent,
  PermissionService,
  ToastService,
  type DataTableColumn,
} from '@greenland/his-shared';
import { TranslatePipe, TranslateService } from '@ngx-translate/core';
import { AutoCompleteCompleteEvent, AutoCompleteModule } from 'primeng/autocomplete';
import { ButtonModule } from 'primeng/button';
import { InputNumberModule } from 'primeng/inputnumber';
import { MessageModule } from 'primeng/message';
import { SelectModule } from 'primeng/select';
import { TagModule } from 'primeng/tag';
import { LocationService } from '../locations/location.service';
import { PharmacyLocation } from '../locations/location.models';
import { PharmacyNavComponent } from '../shared/pharmacy-nav.component';
import { CycleFillLine, CycleFillManifest, CycleFillManifestLine, CycleFillProposal, PharmacyStaffMember, WardSummary } from './queue.models';
import { QueueService } from './queue.service';

/** One proposal line as the pharmacist sees it: the server's figure plus what they chose to send. */
export interface CycleFillRow extends CycleFillLine {
  selected: boolean;
  quantity: number;
}

/** Rows the fill will send: selected, not excluded, with a positive quantity and a product. */
export function fillableRows(rows: readonly CycleFillRow[]): CycleFillRow[] {
  return rows.filter((row) => row.selected && !row.isExcluded && row.quantity > 0 && row.medicationProductId !== null);
}

/** The proposal becomes rows: every fillable line pre-selected at its proposed quantity, excluded ones unticked. */
export function toRows(proposal: CycleFillProposal): CycleFillRow[] {
  return proposal.lines.map((line) => ({
    ...line,
    selected: !line.isExcluded && line.proposedQuantity > 0,
    quantity: line.proposedQuantity,
  }));
}

/**
 * Unit-dose cycle fill (spec §25, §12; HIS-054): pick a ward and a window, see what is due less what
 * the ward already holds, and fill it as one batch under one delivery manifest. Controlled and
 * high-alert medications are listed but not fillable here -- they keep the double-check path -- and
 * the reason is on the row rather than the row being hidden, so a pharmacist sees what the cycle
 * did not cover.
 */
@Component({
  selector: 'his-pharmacy-cycle-fill-page',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [
    AppShellLayoutComponent,
    AutoCompleteModule,
    ButtonModule,
    DataTableCellDirective,
    DataTableComponent,
    DatePipe,
    DecimalPipe,
    FormsModule,
    InputNumberModule,
    MessageModule,
    PharmacyNavComponent,
    SelectModule,
    TagModule,
    TranslatePipe,
  ],
  // DecimalPipe is also used from the columns' cell callbacks (not only the template).
  providers: [DecimalPipe],
  styleUrl: './cycle-fill.page.scss',
  template: `
    <gl-app-shell-layout>
      <div gl-sidebar-nav>
        <his-pharmacy-nav />
      </div>

      <div class="cycle">
        <header class="cycle__header">
          <div>
            <h1>{{ 'cycleFill.title' | translate }}</h1>
            <p class="cycle__subtitle">{{ 'cycleFill.subtitle' | translate }}</p>
          </div>
        </header>

        <section class="cycle__filters">
          <label class="cycle__field" for="cycle-ward">
            {{ 'cycleFill.ward' | translate }}
            <p-select
              inputId="cycle-ward"
              [ngModel]="wardId()"
              (ngModelChange)="wardId.set($event)"
              [options]="wards()"
              optionValue="id"
              optionLabel="nameEn"
              [placeholder]="'cycleFill.pickWard' | translate"
            />
          </label>
          <label class="cycle__field" for="cycle-location">
            {{ 'cycleFill.location' | translate }}
            <p-select
              inputId="cycle-location"
              [ngModel]="locationId()"
              (ngModelChange)="locationId.set($event)"
              [options]="locations()"
              optionValue="id"
              optionLabel="nameEn"
              [placeholder]="'cycleFill.pickLocation' | translate"
            />
          </label>
          <label class="cycle__field cycle__field--narrow" for="cycle-window">
            {{ 'cycleFill.window' | translate }}
            <p-inputnumber inputId="cycle-window" [ngModel]="windowHours()" (ngModelChange)="windowHours.set($event ?? 24)" [min]="1" [max]="168" suffix=" h" />
          </label>
          <p-button icon="pi pi-search" [label]="'cycleFill.propose' | translate" [disabled]="!wardId() || !locationId() || loading()" (onClick)="propose()" />
        </section>

        @if (errorMessage(); as message) {
          <p-message severity="error" [closable]="false">{{ message }}</p-message>
        }

        @if (manifest(); as manifest) {
          <section class="cycle__manifest">
            <h2>{{ 'cycleFill.manifestTitle' | translate }} {{ manifest.manifestKey }}</h2>
            <p class="cycle__meta">
              {{ manifest.wardName }} · {{ manifest.windowStart | date: 'yyyy-MM-dd HH:mm' }} – {{ manifest.windowEnd | date: 'HH:mm' }}
              @if (manifest.replayed) {
                · <p-tag severity="info" [value]="'cycleFill.replayed' | translate" />
              }
              @if (manifest.delivered) {
                · <p-tag severity="success" [value]="'cycleFill.delivered' | translate" />
              }
            </p>
            <gl-data-table [items]="manifest.lines" [columns]="manifestColumns()" [lazy]="false" [rowKey]="'dispenseId'">
              <ng-template glCell="patient" let-line>
                {{ line.patientName }} <span class="cycle__meta">{{ line.patientMrn }}</span>
              </ng-template>
              <ng-template glCell="medication" let-line>
                {{ line.medicationDisplay }} <span class="cycle__meta">{{ line.productName }}</span>
              </ng-template>
            </gl-data-table>
            <div class="cycle__actions">
              <p-button [text]="true" icon="pi pi-print" [label]="'labels.print' | translate" (onClick)="print()" />
              <p-button [text]="true" [label]="'cycleFill.newProposal' | translate" (onClick)="reset()" />
            </div>
          </section>
        } @else if (proposal(); as proposal) {
          <section class="cycle__proposal">
            <p class="cycle__meta">
              {{ proposal.wardName }} · {{ proposal.windowStart | date: 'yyyy-MM-dd HH:mm' }} – {{ proposal.windowEnd | date: 'yyyy-MM-dd HH:mm' }}
              · {{ 'cycleFill.summary' | translate: { fillable: fillable().length, excluded: excludedCount() } }}
            </p>
            <gl-data-table
              [items]="rows()"
              [columns]="proposalColumns()"
              [loading]="loading()"
              [lazy]="false"
              [rowKey]="'pharmacyOrderId'"
              [rowClass]="excludedRowClass"
              [selectable]="true"
              [selection]="selectedRows()"
              [selectionDisabled]="isSelectionDisabled"
              (selectionChange)="onSelectionChange($event)"
            >
              <ng-template glCell="patient" let-row>
                {{ row.patientName }} <span class="cycle__meta">{{ row.patientMrn }}</span>
              </ng-template>
              <ng-template glCell="medication" let-row>
                {{ row.medicationDisplay }}
                <span class="cycle__meta">{{ row.productName }}</span>
                @if (row.isExcluded) {
                  <div><p-tag severity="warn" [value]="row.exclusionReason" /></div>
                }
              </ng-template>
              <ng-template glCell="dosesDue" let-row>
                {{ row.dosesDue }}
                @if (row.firstDueAt) {
                  <span class="cycle__meta">{{ 'cycleFill.firstDue' | translate }} {{ row.firstDueAt | date: 'HH:mm' }}</span>
                }
              </ng-template>
              <ng-template glCell="send" let-row>
                @if (row.isExcluded) {
                  —
                } @else {
                  <p-inputnumber [ngModel]="row.quantity" (ngModelChange)="setQuantity(row, $event)" [min]="0" [max]="row.availableQuantity ?? 9999" [showButtons]="true" />
                  @if (row.availableQuantity !== null) {
                    <span class="cycle__meta">{{ 'cycleFill.available' | translate }} {{ row.availableQuantity | number }}</span>
                  }
                }
              </ng-template>
            </gl-data-table>

            <div class="cycle__confirm">
              <label class="cycle__field" for="cycle-receiver">
                {{ 'cycleFill.receivedBy' | translate }}
                <p-autocomplete
                  inputId="cycle-receiver"
                  [ngModel]="receiver()"
                  (ngModelChange)="receiver.set($event)"
                  [suggestions]="staffSuggestions()"
                  (completeMethod)="searchStaff($event)"
                  [forceSelection]="true"
                  [delay]="250"
                  [showClear]="true"
                  fluid
                  optionLabel="name"
                />
                <span class="cycle__meta">{{ 'cycleFill.receivedByHint' | translate }}</span>
              </label>
              <p-button
                icon="pi pi-check"
                [label]="'cycleFill.fill' | translate: { count: fillable().length }"
                [disabled]="!canFill() || fillable().length === 0 || filling()"
                (onClick)="fill()"
              />
            </div>
          </section>
        }
      </div>
    </gl-app-shell-layout>
  `,
})
export class CycleFillPage {
  private readonly queueService = inject(QueueService);
  private readonly locationService = inject(LocationService);
  private readonly permissionService = inject(PermissionService);
  private readonly toastService = inject(ToastService);
  private readonly translate = inject(TranslateService);
  private readonly decimalPipe = inject(DecimalPipe);

  protected readonly wards = signal<WardSummary[]>([]);
  protected readonly locations = signal<PharmacyLocation[]>([]);
  protected readonly wardId = signal<string | null>(null);
  protected readonly locationId = signal<string | null>(null);
  protected readonly windowHours = signal(24);

  protected readonly proposal = signal<CycleFillProposal | null>(null);
  protected readonly rows = signal<CycleFillRow[]>([]);
  protected readonly manifest = signal<CycleFillManifest | null>(null);
  protected readonly receiver = signal<PharmacyStaffMember | null>(null);
  protected readonly staffSuggestions = signal<PharmacyStaffMember[]>([]);
  protected readonly loading = signal(false);
  protected readonly filling = signal(false);
  protected readonly errorMessage = signal<string | null>(null);

  protected readonly canFill = computed(() => this.permissionService.hasPermission('pharmacy:dispensing:dispense'));
  protected readonly fillable = computed(() => fillableRows(this.rows()));
  protected readonly excludedCount = computed(() => this.rows().filter((row) => row.isExcluded).length);
  protected readonly selectedRows = computed(() => this.rows().filter((row) => row.selected));

  /** A line the cycle already excluded (controlled, high-alert, no product) cannot be picked up here. */
  protected readonly isSelectionDisabled = (row: CycleFillRow): boolean => row.isExcluded;

  protected readonly excludedRowClass = (row: CycleFillRow): string => (row.isExcluded ? 'cycle__row--excluded' : '');

  protected readonly manifestColumns = computed<DataTableColumn<CycleFillManifestLine>[]>(() => {
    this.translate.currentLang();
    return [
      { key: 'bedCode', header: this.translate.instant('cycleFill.bed'), alwaysVisible: true },
      { key: 'patient', header: this.translate.instant('cycleFill.patient') },
      { key: 'medication', header: this.translate.instant('products.medication') },
      { key: 'quantity', header: this.translate.instant('cycleFill.quantity'), cell: (row) => this.decimalPipe.transform(row.quantity) ?? '' },
      { key: 'lotNumber', header: this.translate.instant('review.lot'), cell: (row) => row.lotNumber ?? '—' },
      { key: 'dispenseNumber', header: this.translate.instant('review.dispenseNumber') },
    ];
  });

  protected readonly proposalColumns = computed<DataTableColumn<CycleFillRow>[]>(() => {
    this.translate.currentLang();
    return [
      { key: 'bedCode', header: this.translate.instant('cycleFill.bed'), alwaysVisible: true },
      { key: 'patient', header: this.translate.instant('cycleFill.patient') },
      { key: 'medication', header: this.translate.instant('products.medication') },
      { key: 'dosesDue', header: this.translate.instant('cycleFill.dosesDue') },
      { key: 'onWard', header: this.translate.instant('cycleFill.onWard'), cell: (row) => this.decimalPipe.transform(row.onWard) ?? '' },
      { key: 'send', header: this.translate.instant('cycleFill.send'), exportable: false },
      { key: 'lotNumber', header: this.translate.instant('review.lot'), cell: (row) => row.lotNumber ?? '—' },
    ];
  });

  constructor() {
    this.queueService.wards().subscribe({
      next: (wards) => this.wards.set(wards.filter((w) => w.isActive)),
      error: () => this.toastService.error(this.translate.instant('cycleFill.loadError')),
    });
    this.locationService.list({ isActive: true }).subscribe({
      next: (locations) => {
        this.locations.set(locations);
        if (locations.length === 1) {
          this.locationId.set(locations[0].id);
        }
      },
      error: () => this.toastService.error(this.translate.instant('cycleFill.loadError')),
    });
  }

  protected propose(): void {
    const wardId = this.wardId();
    const locationId = this.locationId();
    if (!wardId || !locationId) {
      return;
    }

    this.loading.set(true);
    this.errorMessage.set(null);
    this.manifest.set(null);

    this.queueService.cycleFillProposal(wardId, locationId, this.windowHours()).subscribe({
      next: (proposal) => {
        this.proposal.set(proposal);
        this.rows.set(toRows(proposal));
        this.loading.set(false);
      },
      error: (error: { error?: { detail?: string } }) => {
        this.errorMessage.set(error?.error?.detail ?? this.translate.instant('cycleFill.loadError'));
        this.loading.set(false);
      },
    });
  }

  protected onSelectionChange(selection: CycleFillRow[]): void {
    const selectedIds = new Set(selection.map((row) => row.pharmacyOrderId));
    this.rows.update((rows) => rows.map((row) => ({ ...row, selected: selectedIds.has(row.pharmacyOrderId) })));
  }

  protected setQuantity(row: CycleFillRow, quantity: number | null): void {
    this.rows.update((rows) => rows.map((r) => (r.pharmacyOrderId === row.pharmacyOrderId ? { ...r, quantity: quantity ?? 0 } : r)));
  }

  protected searchStaff(event: AutoCompleteCompleteEvent): void {
    this.queueService.searchStaff(event.query).subscribe({
      next: (staff) => this.staffSuggestions.set(staff),
      error: () => this.staffSuggestions.set([]),
    });
  }

  protected fill(): void {
    const proposal = this.proposal();
    const lines = this.fillable();
    if (!proposal || lines.length === 0) {
      return;
    }

    this.filling.set(true);
    this.errorMessage.set(null);

    this.queueService
      .executeCycleFill(
        {
          wardId: proposal.wardId,
          pharmacyLocationId: proposal.pharmacyLocationId,
          windowStart: proposal.windowStart,
          windowHours: this.windowHours(),
          lines: lines.map((row) => ({
            pharmacyOrderId: row.pharmacyOrderId,
            medicationProductId: row.medicationProductId as string,
            quantity: row.quantity,
            stockLotId: row.stockLotId,
          })),
          receivedByUserId: this.receiver()?.id ?? null,
          checkedByUserId: null,
        },
        crypto.randomUUID(),
      )
      .subscribe({
        next: (manifest) => {
          this.manifest.set(manifest);
          this.filling.set(false);
          this.toastService.success(this.translate.instant(manifest.replayed ? 'cycleFill.replayedToast' : 'cycleFill.filledToast', { count: manifest.lines.length }));
        },
        error: (error: { error?: { detail?: string } }) => {
          this.errorMessage.set(error?.error?.detail ?? this.translate.instant('cycleFill.fillError'));
          this.filling.set(false);
        },
      });
  }

  protected reset(): void {
    this.manifest.set(null);
    this.proposal.set(null);
    this.rows.set([]);
    this.receiver.set(null);
  }

  protected print(): void {
    window.print();
  }
}
