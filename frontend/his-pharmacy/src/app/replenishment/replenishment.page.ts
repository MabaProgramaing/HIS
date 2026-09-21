import { DecimalPipe } from '@angular/common';
import { ChangeDetectionStrategy, Component, computed, inject, signal } from '@angular/core';
import { FormsModule } from '@angular/forms';
import { AppShellLayoutComponent, PermissionService, ToastService } from '@greenland/his-shared';
import { TranslatePipe, TranslateService } from '@ngx-translate/core';
import { ButtonModule } from 'primeng/button';
import { CheckboxModule } from 'primeng/checkbox';
import { DatePickerModule } from 'primeng/datepicker';
import { MessageModule } from 'primeng/message';
import { SelectModule } from 'primeng/select';
import { TableModule } from 'primeng/table';
import { TagModule } from 'primeng/tag';
import { PharmacyLocation } from '../locations/location.models';
import { LocationService } from '../locations/location.service';
import { PharmacyNavComponent } from '../shared/pharmacy-nav.component';
import { ReplenishmentRecommendation, RequisitionPriority, SupplyPriority } from './replenishment.models';
import { ReplenishmentService } from './replenishment.service';

/**
 * The replenishment worklist for one pharmacy (spec §11; HIS-076): what is under its reorder point,
 * how fast it is going out, what it would take to restore par, and the pharmaceutical constraints
 * that travel with the request. Selecting rows creates one Inventory department requisition — the
 * pharmacy asks, Inventory fulfils, and nothing on this screen moves stock.
 */
@Component({
  selector: 'his-pharmacy-replenishment-page',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [
    AppShellLayoutComponent,
    ButtonModule,
    CheckboxModule,
    DatePickerModule,
    DecimalPipe,
    FormsModule,
    MessageModule,
    PharmacyNavComponent,
    SelectModule,
    TableModule,
    TagModule,
    TranslatePipe,
  ],
  template: `
    <gl-app-shell-layout>
      <div gl-sidebar-nav>
        <his-pharmacy-nav />
      </div>

      <div class="replenishment">
        <header class="replenishment__header">
          <div>
            <h1>{{ 'replenishment.title' | translate }}</h1>
            <p class="replenishment__subtitle">{{ 'replenishment.subtitle' | translate }}</p>
          </div>
          <p-button
            icon="pi pi-refresh"
            [text]="true"
            [label]="'replenishment.recalculate' | translate"
            [disabled]="!locationId() || loading()"
            (onClick)="load(true)"
          />
        </header>

        <div class="replenishment__filters">
          <label class="replenishment__field" for="replenishment-location">
            {{ 'locations.title' | translate }}
            <p-select
              inputId="replenishment-location"
              [ngModel]="locationId()"
              (ngModelChange)="onLocationChange($event)"
              [options]="locations()"
              optionLabel="nameEn"
              optionValue="id"
              [placeholder]="'replenishment.chooseLocation' | translate"
              appendTo="body"
            />
          </label>
          <label class="replenishment__check" for="replenishment-requested">
            <p-checkbox
              inputId="replenishment-requested"
              [binary]="true"
              [ngModel]="includeRequested()"
              (ngModelChange)="onIncludeRequestedChange($event)"
            />
            {{ 'replenishment.includeRequested' | translate }}
          </label>
        </div>

        @if (rows().length) {
          <div class="replenishment__request">
            <label class="replenishment__field" for="replenishment-priority">
              {{ 'replenishment.requisitionPriority' | translate }}
              <p-select
                inputId="replenishment-priority"
                [ngModel]="priority()"
                (ngModelChange)="priority.set($event)"
                [options]="priorities"
                optionLabel="label"
                optionValue="value"
                appendTo="body"
              />
            </label>
            <label class="replenishment__field" for="replenishment-needed">
              {{ 'replenishment.neededBy' | translate }}
              <p-datepicker
                inputId="replenishment-needed"
                [ngModel]="neededBy()"
                (ngModelChange)="neededBy.set($event)"
                dateFormat="yy-mm-dd"
                appendTo="body"
              />
            </label>
            <p-button
              icon="pi pi-send"
              [label]="'replenishment.createRequisition' | translate"
              [disabled]="!selectedIds().size || submitting() || !canRequest()"
              (onClick)="createRequisition()"
            />
            <span class="replenishment__selection">
              {{ 'replenishment.selected' | translate: { count: selectedIds().size } }}
            </span>
          </div>
        }

        @if (error(); as message) {
          <p-message severity="error" [closable]="false">{{ message }}</p-message>
        }

        <p-table [value]="rows()" dataKey="id" [rowHover]="true" [loading]="loading()" styleClass="pharmacy-table">
          <ng-template #header>
            <tr>
              <th style="width: 3rem"></th>
              <th>{{ 'products.medication' | translate }}</th>
              <th>{{ 'replenishment.constraints' | translate }}</th>
              <th class="replenishment__num">{{ 'stock.panel.available' | translate }}</th>
              <th class="replenishment__num">{{ 'stock.reorderPoint' | translate }}</th>
              <th class="replenishment__num">{{ 'replenishment.par' | translate }}</th>
              <th class="replenishment__num">{{ 'replenishment.velocity' | translate }}</th>
              <th class="replenishment__num">{{ 'replenishment.cover' | translate }}</th>
              <th class="replenishment__num">{{ 'replenishment.suggested' | translate }}</th>
              <th>{{ 'replenishment.requisition' | translate }}</th>
            </tr>
          </ng-template>
          <ng-template #body let-row>
            <tr>
              <td>
                <p-checkbox
                  [binary]="true"
                  [ngModel]="selectedIds().has(row.id)"
                  (ngModelChange)="toggle(row)"
                  [disabled]="!!row.departmentRequisitionId"
                  [ariaLabel]="row.brandNameEn"
                />
              </td>
              <td>
                {{ row.medicationGenericName }}
                <div class="replenishment__meta">{{ row.productCode }} · {{ row.brandNameEn }}</div>
                <div class="replenishment__flags">
                  <p-tag [severity]="prioritySeverity(row.priority)" [value]="'replenishment.priorities.' + row.priority | translate" />
                  @if (row.shortageSeverity) {
                    <p-tag severity="danger" [value]="'shortages.severities.' + row.shortageSeverity | translate" />
                  }
                  @if (row.isControlled) {
                    <p-tag severity="danger" [value]="'medications.flags.controlled' | translate" />
                  }
                  @if (row.isHighAlert) {
                    <p-tag severity="warn" [value]="'medications.flags.highAlert' | translate" />
                  }
                </div>
              </td>
              <td>
                <div class="replenishment__meta">
                  {{ 'replenishment.substitution.' + row.substitutionAcceptability | translate }}
                </div>
                @if (row.requiredManufacturerName) {
                  <div class="replenishment__meta">{{ row.requiredManufacturerName }}</div>
                }
                @if (row.doseFormName) {
                  <div class="replenishment__meta">{{ row.doseFormName }}</div>
                }
                @if (row.requiresColdChain) {
                  <p-tag severity="info" [value]="'replenishment.coldChain' | translate" />
                }
              </td>
              <td class="replenishment__num">
                {{ row.availableQuantity | number: '1.0-2' }}
                @if (row.reservedQuantity) {
                  <div class="replenishment__meta">{{ 'review.reserved' | translate: { quantity: row.reservedQuantity } }}</div>
                }
              </td>
              <td class="replenishment__num">{{ row.reorderPoint | number: '1.0-2' }}</td>
              <td class="replenishment__num">{{ row.parQuantity | number: '1.0-2' }}</td>
              <td class="replenishment__num">
                {{ row.averageDailyDispensed | number: '1.0-2' }}
                <div class="replenishment__meta">{{ 'replenishment.perDay' | translate }}</div>
              </td>
              <td class="replenishment__num">
                {{ row.coverDays === null ? '—' : (row.coverDays | number: '1.0-1') }}
                @if (row.leadTimeDays !== null) {
                  <div class="replenishment__meta">{{ 'replenishment.leadTime' | translate: { days: row.leadTimeDays } }}</div>
                }
              </td>
              <td class="replenishment__num">
                <strong>{{ row.suggestedQuantity | number: '1.0-2' }}</strong>
                <div class="replenishment__meta">{{ 'replenishment.packs' | translate: { packs: row.suggestedPackages } }}</div>
              </td>
              <td>
                @if (row.departmentRequisitionNumber) {
                  <a class="replenishment__link" [href]="requisitionLink(row)">{{ row.departmentRequisitionNumber }}</a>
                } @else {
                  <span class="replenishment__meta">—</span>
                }
              </td>
            </tr>
          </ng-template>
          <ng-template #emptymessage>
            <tr>
              <td colspan="10" class="replenishment__empty">
                {{ (locationId() ? 'replenishment.none' : 'replenishment.chooseLocation') | translate }}
              </td>
            </tr>
          </ng-template>
        </p-table>
      </div>
    </gl-app-shell-layout>
  `,
  styleUrl: './replenishment.page.scss',
})
export class ReplenishmentPage {
  private readonly replenishmentService = inject(ReplenishmentService);
  private readonly locationService = inject(LocationService);
  private readonly permissionService = inject(PermissionService);
  private readonly toastService = inject(ToastService);
  private readonly translate = inject(TranslateService);

  protected readonly rows = signal<ReplenishmentRecommendation[]>([]);
  protected readonly locations = signal<PharmacyLocation[]>([]);
  protected readonly locationId = signal<string | null>(null);
  protected readonly includeRequested = signal(false);
  protected readonly selectedIds = signal<ReadonlySet<string>>(new Set());
  protected readonly loading = signal(false);
  protected readonly submitting = signal(false);
  protected readonly error = signal<string | null>(null);
  protected readonly priority = signal<RequisitionPriority>('Routine');
  protected readonly neededBy = signal<Date | null>(null);

  protected readonly canRequest = computed(() => this.permissionService.hasPermission('pharmacy:replenishment:request'));

  protected readonly priorities: { label: string; value: RequisitionPriority }[] = [
    { label: this.translate.instant('replenishment.requisitionPriorities.Routine'), value: 'Routine' },
    { label: this.translate.instant('replenishment.requisitionPriorities.Urgent'), value: 'Urgent' },
    { label: this.translate.instant('replenishment.requisitionPriorities.Emergency'), value: 'Emergency' },
  ];

  constructor() {
    this.locationService.list({ isActive: true }).subscribe({
      next: (rows) => {
        this.locations.set(rows);

        if (!this.locationId() && rows.length) {
          this.locationId.set(rows[0].id);
          this.load();
        }
      },
      error: () => this.locations.set([]),
    });
  }

  protected onLocationChange(id: string | null): void {
    this.locationId.set(id);
    this.selectedIds.set(new Set());
    this.load();
  }

  protected onIncludeRequestedChange(value: boolean): void {
    this.includeRequested.set(value);
    this.load();
  }

  protected toggle(row: ReplenishmentRecommendation): void {
    const next = new Set(this.selectedIds());

    if (next.has(row.id)) {
      next.delete(row.id);
    } else {
      next.add(row.id);
    }

    this.selectedIds.set(next);
  }

  protected prioritySeverity(priority: SupplyPriority): 'danger' | 'warn' | 'secondary' {
    if (priority === 'Critical') {
      return 'danger';
    }

    return priority === 'Elevated' ? 'warn' : 'secondary';
  }

  /** The requisition lives in the inventory app; the pharmacy links to it rather than re-rendering it. */
  protected requisitionLink(row: ReplenishmentRecommendation): string {
    return `/inventory/department-requisitions/${row.departmentRequisitionId}`;
  }

  protected load(recalculate = false): void {
    const locationId = this.locationId();

    if (!locationId) {
      this.rows.set([]);
      return;
    }

    this.loading.set(true);
    this.error.set(null);

    this.replenishmentService
      .recommendations(locationId, { includeRequested: this.includeRequested(), recalculate })
      .subscribe({
        next: (rows) => {
          this.rows.set(rows);
          this.selectedIds.set(new Set());
          this.loading.set(false);
        },
        error: (error: { message?: string }) => {
          this.error.set(error?.message || this.translate.instant('replenishment.loadError'));
          this.loading.set(false);
        },
      });
  }

  protected createRequisition(): void {
    const locationId = this.locationId();
    const ids = [...this.selectedIds()];

    if (!locationId || !ids.length) {
      return;
    }

    this.submitting.set(true);
    this.error.set(null);

    this.replenishmentService
      .createRequisition({
        pharmacyLocationId: locationId,
        recommendationIds: ids,
        priority: this.priority(),
        neededByDate: toIsoDate(this.neededBy()),
      })
      .subscribe({
        next: () => {
          this.toastService.success(this.translate.instant('replenishment.requisitionCreated'));
          this.submitting.set(false);
          this.load();
        },
        error: (error: { message?: string }) => {
          // The server names the actual blocker -- no supplying store, a row already requisitioned --
          // and that is what the pharmacist needs to read.
          this.error.set(error?.message || this.translate.instant('replenishment.requisitionError'));
          this.submitting.set(false);
        },
      });
  }
}

function toIsoDate(value: Date | null): string | null {
  if (!value) {
    return null;
  }

  const month = `${value.getMonth() + 1}`.padStart(2, '0');
  const day = `${value.getDate()}`.padStart(2, '0');

  return `${value.getFullYear()}-${month}-${day}`;
}
