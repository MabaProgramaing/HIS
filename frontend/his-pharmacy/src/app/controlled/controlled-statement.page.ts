import { DecimalPipe } from '@angular/common';
import { ChangeDetectionStrategy, Component, computed, inject, signal } from '@angular/core';
import { FormsModule } from '@angular/forms';
import { AppShellLayoutComponent, DataTableCellDirective, DataTableComponent, PermissionService, ToastService, type DataTableColumn } from '@greenland/his-shared';
import { TranslatePipe, TranslateService } from '@ngx-translate/core';
import { ButtonModule } from 'primeng/button';
import { DatePickerModule } from 'primeng/datepicker';
import { MessageModule } from 'primeng/message';
import { SelectModule } from 'primeng/select';
import { PharmacyLocation } from '../locations/location.models';
import { LocationService } from '../locations/location.service';
import { PharmacyLookupComponent } from '../shared/pharmacy-lookup.component';
import { PharmacyLookupItem } from '../shared/pharmacy-reference.service';
import { PharmacyNavComponent } from '../shared/pharmacy-nav.component';
import { ControlledPeriodStatement, ControlledStatementLine, ControlledStatementMismatch } from './controlled.models';
import { ControlledDrugService } from './controlled.service';

/**
 * The controlled-drug period statement (spec §22; HIS-116).
 *
 * Two things this page exists to show. The arithmetic closes — opening plus inbound minus outbound
 * equals closing, with the columns kept apart so a regulator can see what actually happened. And a
 * disagreement with Inventory is **listed**, never netted: silently correcting the register to match
 * the shelf is how a diversion becomes a rounding difference.
 */
@Component({
  selector: 'his-pharmacy-controlled-statement-page',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [
    AppShellLayoutComponent,
    ButtonModule,
    DataTableCellDirective,
    DataTableComponent,
    DatePickerModule,
    DecimalPipe,
    FormsModule,
    MessageModule,
    PharmacyLookupComponent,
    PharmacyNavComponent,
    SelectModule,
    TranslatePipe,
  ],
  template: `
    <gl-app-shell-layout>
      <div gl-sidebar-nav>
        <his-pharmacy-nav />
      </div>

      <div class="statement">
        <header class="statement__header">
          <div>
            <h1>{{ 'statement.title' | translate }}</h1>
            <p class="statement__subtitle">{{ 'statement.subtitle' | translate }}</p>
          </div>
          @if (canExport()) {
            <p-button
              icon="pi pi-download"
              [label]="'statement.export' | translate"
              [disabled]="!statement() || exporting()"
              (onClick)="exportStatement()"
            />
          }
        </header>

        @if (error(); as message) {
          <p-message severity="error" [closable]="false">{{ message }}</p-message>
        }

        <div class="statement__filters">
          <label class="statement__field" for="statement-location">
            {{ 'statement.location' | translate }}
            <p-select
              inputId="statement-location"
              [options]="locations()"
              [ngModel]="locationId()"
              (ngModelChange)="locationId.set($event)"
              optionLabel="nameEn"
              optionValue="id"
              appendTo="body"
              [placeholder]="'statement.selectLocation' | translate"
            />
          </label>

          <label class="statement__field" for="statement-start">
            {{ 'statement.periodStart' | translate }}
            <p-datepicker inputId="statement-start" [ngModel]="periodStart()" (ngModelChange)="periodStart.set($event)" dateFormat="yy-mm-dd" appendTo="body" />
          </label>

          <label class="statement__field" for="statement-end">
            {{ 'statement.periodEnd' | translate }}
            <p-datepicker inputId="statement-end" [ngModel]="periodEnd()" (ngModelChange)="periodEnd.set($event)" dateFormat="yy-mm-dd" appendTo="body" />
          </label>

          <his-pharmacy-lookup
            catalog="controlled-category"
            [label]="'statement.schedule' | translate"
            [(selected)]="schedule"
          />

          <p-button [label]="'statement.run' | translate" [disabled]="!canRun()" (onClick)="run()" />
        </div>

        @if (statement(); as report) {
          @if (report.isReconciled) {
            <p-message severity="success" [closable]="false">{{ 'statement.reconciled' | translate }}</p-message>
          } @else {
            <p-message severity="error" [closable]="false">{{ 'statement.notReconciled' | translate }}</p-message>
          }

          <p class="statement__meta">
            {{ report.pharmacyLocationName }} ·
            {{ report.periodStart.slice(0, 10) }} – {{ report.periodEnd.slice(0, 10) }}
            @if (report.controlledCategoryName) {
              · {{ report.controlledCategoryName }}
            }
          </p>

          <gl-data-table [items]="report.lines" [columns]="lineColumns()" [lazy]="false" [rowKey]="'medicationProductId'">
            <ng-template glCell="medication" let-line>
              {{ line.medicationName }}
              <div class="statement__meta">{{ line.productName }} · {{ line.entryCount }} {{ 'statement.entries' | translate }}</div>
            </ng-template>
            <ng-template glCell="inbound" let-line>
              {{ line.totalInbound | number: '1.0-4' }}
              <!-- The columns stay apart: 40 received and 40 wasted is not "nothing moved". -->
              <div class="statement__meta">
                {{ 'statement.received' | translate }} {{ line.received | number: '1.0-4' }} ·
                {{ 'statement.returned' | translate }} {{ line.returnedIn | number: '1.0-4' }} ·
                {{ 'statement.transferredIn' | translate }} {{ line.transferredIn | number: '1.0-4' }}
              </div>
            </ng-template>
            <ng-template glCell="outbound" let-line>
              {{ line.totalOutbound | number: '1.0-4' }}
              <div class="statement__meta">
                {{ 'statement.issuedPatients' | translate }} {{ line.issuedToPatients | number: '1.0-4' }} ·
                {{ 'statement.issuedWards' | translate }} {{ line.issuedToWards | number: '1.0-4' }} ·
                {{ 'statement.wasted' | translate }} {{ line.wasted | number: '1.0-4' }} ·
                {{ 'statement.destroyed' | translate }} {{ line.destroyed | number: '1.0-4' }} ·
                {{ 'statement.transferredOut' | translate }} {{ line.transferredOut | number: '1.0-4' }}
              </div>
            </ng-template>
          </gl-data-table>

          @if (report.mismatches.length > 0) {
            <h2>{{ 'statement.mismatches' | translate }}</h2>
            <p class="statement__meta">{{ 'statement.mismatchesHint' | translate }}</p>

            <gl-data-table [items]="report.mismatches" [columns]="mismatchColumns()" [lazy]="false" [rowKey]="'medicationProductId'">
              <ng-template glCell="difference" let-mismatch>
                <span class="statement__alert">{{ mismatch.difference | number: '1.0-4' }}</span>
              </ng-template>
            </gl-data-table>
          }

          @if (exportedHash(); as hash) {
            <p-message severity="info" [closable]="false">
              {{ 'statement.exported' | translate }}
              <span class="statement__hash">{{ hash }}</span>
            </p-message>
          }
        } @else {
          <p class="statement__empty">{{ 'statement.none' | translate }}</p>
        }
      </div>
    </gl-app-shell-layout>
  `,
  styleUrl: './controlled-statement.page.scss',
  providers: [DecimalPipe],
})
export class ControlledStatementPage {
  private readonly controlledService = inject(ControlledDrugService);
  private readonly locationService = inject(LocationService);
  private readonly permissionService = inject(PermissionService);
  private readonly toastService = inject(ToastService);
  private readonly translate = inject(TranslateService);
  private readonly decimalPipe = inject(DecimalPipe);

  protected readonly locations = signal<PharmacyLocation[]>([]);
  protected readonly statement = signal<ControlledPeriodStatement | null>(null);
  protected readonly locationId = signal<string | null>(null);
  protected readonly periodStart = signal<Date | null>(null);
  protected readonly periodEnd = signal<Date | null>(null);
  protected readonly schedule = signal<PharmacyLookupItem | null>(null);
  protected readonly error = signal<string | null>(null);
  protected readonly exporting = signal(false);
  protected readonly exportedHash = signal<string | null>(null);

  protected readonly canExport = computed(() => this.permissionService.hasPermission('pharmacy:controlled:export'));

  protected readonly lineColumns = computed<DataTableColumn<ControlledStatementLine>[]>(() => {
    this.translate.currentLang();
    return [
      { key: 'medication', header: this.translate.instant('products.medication'), alwaysVisible: true, exportable: false },
      { key: 'schedule', header: this.translate.instant('statement.schedule'), cell: (row) => row.controlledCategoryName ?? '—' },
      { key: 'opening', header: this.translate.instant('statement.opening'), cell: (row) => this.decimalPipe.transform(row.openingBalance, '1.0-4') ?? '' },
      { key: 'inbound', header: this.translate.instant('statement.inbound'), exportable: false },
      { key: 'outbound', header: this.translate.instant('statement.outbound'), exportable: false },
      { key: 'adjustments', header: this.translate.instant('statement.adjustments'), cell: (row) => this.decimalPipe.transform(row.adjustments, '1.0-4') ?? '' },
      { key: 'closing', header: this.translate.instant('statement.closing'), cell: (row) => this.decimalPipe.transform(row.closingBalance, '1.0-4') ?? '' },
    ];
  });

  protected readonly mismatchColumns = computed<DataTableColumn<ControlledStatementMismatch>[]>(() => {
    this.translate.currentLang();
    return [
      { key: 'medication', header: this.translate.instant('products.medication'), alwaysVisible: true, cell: (row) => row.productName },
      { key: 'register', header: this.translate.instant('statement.register'), cell: (row) => this.decimalPipe.transform(row.registerClosingBalance, '1.0-4') ?? '' },
      { key: 'onHand', header: this.translate.instant('statement.onHand'), cell: (row) => this.decimalPipe.transform(row.inventoryOnHand, '1.0-4') ?? '' },
      { key: 'difference', header: this.translate.instant('statement.difference'), exportable: false },
      { key: 'notes', header: this.translate.instant('common.notes'), cell: (row) => row.explanation },
    ];
  });

  constructor() {
    // Only locations authorized to hold controlled drugs can have a register to report on.
    this.locationService.list().subscribe({
      next: (rows) => this.locations.set(rows.filter((l) => l.allowsControlledDrugs)),
      error: () => this.locations.set([]),
    });

    // Last calendar month, which is the period a regulator asks for.
    const now = new Date();
    this.periodStart.set(new Date(now.getFullYear(), now.getMonth() - 1, 1));
    this.periodEnd.set(new Date(now.getFullYear(), now.getMonth(), 0, 23, 59, 59));
  }

  protected canRun(): boolean {
    return this.locationId() !== null && this.periodStart() !== null && this.periodEnd() !== null;
  }

  protected run(): void {
    const locationId = this.locationId();
    const start = this.periodStart();
    const end = this.periodEnd();

    if (!locationId || !start || !end) {
      return;
    }

    this.error.set(null);
    this.exportedHash.set(null);

    this.controlledService
      .periodStatement(locationId, start.toISOString(), end.toISOString(), this.schedule()?.id ?? null)
      .subscribe({
        next: (report) => this.statement.set(report),
        error: (error: { message?: string }) => {
          this.statement.set(null);
          this.error.set(error?.message || this.translate.instant('statement.loadError'));
        },
      });
  }

  protected exportStatement(): void {
    const locationId = this.locationId();
    const start = this.periodStart();
    const end = this.periodEnd();

    if (!locationId || !start || !end) {
      return;
    }

    this.exporting.set(true);
    this.error.set(null);

    this.controlledService
      .exportPeriodStatement(locationId, start.toISOString(), end.toISOString(), this.schedule()?.id ?? null)
      .subscribe({
        next: (result) => {
          // The digest is shown rather than hidden: it is what answers "is this the file your system
          // issued?", and a person filing the statement needs to be able to quote it.
          this.exportedHash.set(result.contentHash);
          this.statement.set(result.statement);
          this.exporting.set(false);
          this.toastService.success(this.translate.instant('statement.exportedToast'));
        },
        error: (error: { message?: string }) => {
          this.exporting.set(false);
          this.error.set(error?.message || this.translate.instant('statement.exportError'));
        },
      });
  }
}
