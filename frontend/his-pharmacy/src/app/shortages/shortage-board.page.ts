import { DecimalPipe } from '@angular/common';
import { ChangeDetectionStrategy, Component, computed, inject, signal } from '@angular/core';
import { FormsModule } from '@angular/forms';
import { AppShellLayoutComponent, PermissionService, ToastService } from '@greenland/his-shared';
import { TranslatePipe, TranslateService } from '@ngx-translate/core';
import { ButtonModule } from 'primeng/button';
import { DatePickerModule } from 'primeng/datepicker';
import { DialogModule } from 'primeng/dialog';
import { InputTextModule } from 'primeng/inputtext';
import { MessageModule } from 'primeng/message';
import { SelectModule } from 'primeng/select';
import { SortIcon, TableModule } from 'primeng/table';
import { TagModule } from 'primeng/tag';
import { TextareaModule } from 'primeng/textarea';
import { PharmacyLocation } from '../locations/location.models';
import { LocationService } from '../locations/location.service';
import { MedicationConceptLookup } from '../medications/medication.models';
import { PharmacyLookupComponent } from '../shared/pharmacy-lookup.component';
import { PharmacyLookupItem } from '../shared/pharmacy-reference.service';
import { MedicationPickerComponent } from '../shared/medication-picker.component';
import { PharmacyNavComponent } from '../shared/pharmacy-nav.component';
import {
  MedicationShortage,
  ProjectedShortage,
  SHORTAGE_SEVERITIES,
  ShortageBoardRow,
  ShortageSeverity,
  projectionTone,
  unresolvedReason,
} from './shortage.models';
import { coverSortValue, coverTone } from './stock-cover';
import { ShortageService } from './shortage.service';

/**
 * The medication shortage board (spec §40), and beneath it the projection of what will bite next
 * (spec §9; HIS-125, screen by HIS-170).
 *
 * A shortage is a decision, not a stock reading: Inventory already knows how many units are left, and
 * that number is shown beside the declaration rather than in place of it. The alternatives column is
 * the one that matters — an alternative that is itself short is shown as unusable, because a board
 * that offers a substitute nobody can dispense is worse than one that offers none.
 *
 * <p>
 * <b>The projection is a SECOND TABLE, not a column on the first, and that was a decision.</b> A
 * declared shortage is a governance fact about a supplier; a projection is a reading of this store's
 * shelves against its own demand. They have different keys — a declaration is per medication concept
 * and a projection is per item in one location — different lifetimes, and different readers. A column
 * would have implied the two rows were about the same thing, and the rows would not have lined up
 * anyway. The backend says the same in its own comment: <em>"beside the declared-shortage board above,
 * never folded into it"</em>.
 * </p>
 *
 * <p>
 * The projection needs a location and has no meaningful all-locations answer, so it shows only once one
 * is chosen — which the endpoint's non-nullable <c>pharmacyLocationId</c> already said.
 * </p>
 */
@Component({
  selector: 'his-pharmacy-shortage-board-page',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [
    AppShellLayoutComponent,
    DecimalPipe,
    FormsModule,
    MedicationPickerComponent,
    PharmacyNavComponent,
    PharmacyLookupComponent,
    ButtonModule,
    DatePickerModule,
    DialogModule,
    InputTextModule,
    MessageModule,
    SelectModule,
    SortIcon,
    TableModule,
    TagModule,
    TextareaModule,
    TranslatePipe,
  ],
  template: `
    <gl-app-shell-layout>
      <div gl-sidebar-nav>
        <his-pharmacy-nav />
      </div>

      <div class="shortages">
        <header class="shortages__header">
          <div>
            <h1>{{ 'shortages.title' | translate }}</h1>
            <p class="shortages__subtitle">{{ 'shortages.subtitle' | translate }}</p>
          </div>
          <div class="shortages__header-actions">
            @if (canManage()) {
              <p-button icon="pi pi-plus" [label]="'shortages.declare' | translate" (onClick)="openDeclare()" />
            }
            <p-button icon="pi pi-refresh" [text]="true" [label]="'queue.refresh' | translate" (onClick)="load()" />
          </div>
        </header>

        <p-table
          [value]="rows()"
          dataKey="shortage.id"
          [rowHover]="true"
          [loading]="loading()"
          [customSort]="true"
          (sortFunction)="sortRows($event)"
          styleClass="pharmacy-table"
        >
          <ng-template #header>
            <tr>
              <th>{{ 'products.medication' | translate }}</th>
              <th>{{ 'shortages.severity' | translate }}</th>
              <th>{{ 'shortages.onHand' | translate }}</th>
              <th pSortableColumn="coverDays">
                {{ 'shortages.cover' | translate }}
                <p-sort-icon field="coverDays" />
              </th>
              <th pSortableColumn="supplierLeadTimeDays">
                {{ 'shortages.leadTime' | translate }}
                <p-sort-icon field="supplierLeadTimeDays" />
              </th>
              <th>{{ 'shortages.openOrders' | translate }}</th>
              <th>{{ 'shortages.alternatives' | translate }}</th>
              <th>{{ 'shortages.reason' | translate }}</th>
              <th>{{ 'common.actions' | translate }}</th>
            </tr>
          </ng-template>
          <ng-template #body let-row>
            <tr>
              <td>
                {{ row.shortage.medicationName }}
                <div class="shortages__meta">
                  {{ row.shortage.medicationCode }}
                  @if (row.shortage.productBrandName) {
                    · {{ row.shortage.productBrandName }}
                  }
                  @if (row.shortage.pharmacyLocationName) {
                    · {{ row.shortage.pharmacyLocationName }}
                  }
                </div>
              </td>
              <td>
                <p-tag
                  [severity]="severityTone(row.shortage.severity)"
                  [value]="'shortages.severities.' + row.shortage.severity | translate"
                />
              </td>
              <td>{{ row.onHandQuantity }}</td>
              <td>
                @if (row.coverDays !== null) {
                  <p-tag
                    [severity]="coverTone(row.coverStatus)"
                    [value]="'shortages.coverDays' | translate: { days: row.coverDays | number: '1.0-1' }"
                  />
                  <div class="shortages__meta">{{ 'shortages.coverStatus.' + row.coverStatus | translate }}</div>
                } @else {
                  <span [title]="'shortages.coverNoUse' | translate">—</span>
                }
              </td>
              <td>
                @if (row.supplierLeadTimeDays !== null) {
                  {{ 'shortages.leadTimeDays' | translate: { days: row.supplierLeadTimeDays } }}
                } @else {
                  <span class="shortages__meta">{{ 'shortages.noLeadTime' | translate }}</span>
                }
              </td>
              <td>
                {{ row.openOrderCount }}
                <div class="shortages__meta">
                  {{ row.affectedPatientCount }} {{ 'shortages.patients' | translate }}
                </div>
              </td>
              <td>
                @if (unresolvedReasonOf(row); as reason) {
                  <p-tag severity="danger" [value]="'shortages.unresolved.' + reason | translate" />
                }

                @if (row.shortage.alternatives.length === 0) {
                  <p-tag severity="danger" [value]="'shortages.noAlternative' | translate" />
                } @else {
                  @for (alternative of row.shortage.alternatives; track alternative.alternativeConceptId) {
                    <div class="shortages__alternative">
                      {{ alternative.alternativeName }}
                      @if (alternative.isAlsoShort) {
                        <p-tag severity="danger" [value]="'shortages.alsoShort' | translate" />
                      } @else if (alternative.requiresPrescriberApproval) {
                        <p-tag severity="warn" [value]="'shortages.needsPrescriber' | translate" />
                      }
                    </div>
                  }

                  <div class="shortages__meta">
                    {{ 'shortages.eligible' | translate: { count: row.eligibleAlternativeCount } }}
                  </div>
                }
              </td>
              <td>
                {{ row.shortage.reasonName }}
                @if (row.shortage.guidance) {
                  <div class="shortages__meta">{{ row.shortage.guidance }}</div>
                }
              </td>
              <td>
                @if (canManage()) {
                  <p-button [text]="true" [label]="'shortages.edit' | translate" (onClick)="openEdit(row)" />
                  <p-button [text]="true" [label]="'shortages.resolve' | translate" (onClick)="openResolve(row)" />
                }
              </td>
            </tr>
          </ng-template>
          <ng-template #emptymessage>
            <tr>
              <td colspan="9" class="shortages__empty">{{ 'shortages.empty' | translate }}</td>
            </tr>
          </ng-template>
        </p-table>

        <!-- The projection: a second table, never a column on the one above. See the class comment. -->
        <section class="shortages__projection">
          <header class="shortages__header-actions">
            <h2>{{ 'projection.title' | translate }}</h2>
            <label class="shortages__field" for="projection-location">
              {{ 'destruction.location' | translate }}
              <p-select
                inputId="projection-location"
                [ngModel]="projectionLocationId()"
                (ngModelChange)="onProjectionLocationChange($event)"
                [options]="locations()"
                optionLabel="nameEn"
                optionValue="id"
                [showClear]="true"
                [placeholder]="'projection.chooseLocation' | translate"
                appendTo="body"
              />
            </label>
          </header>

          @if (!projectionLocationId()) {
            <!-- Not an empty table: there is no all-locations projection to show, and a blank grid
                 would read as "nothing at risk". -->
            <p class="shortages__meta">{{ 'projection.needsLocation' | translate }}</p>
          } @else if (projection(); as report) {
            <p class="shortages__meta">
              {{ 'projection.horizon' | translate: { days: report.horizonDays } }} ·
              {{ 'projection.alreadyShort' | translate }} <strong>{{ report.alreadyShortCount }}</strong> ·
              {{ 'projection.imminent' | translate }} <strong>{{ report.imminentCount }}</strong> ·
              {{ 'projection.soon' | translate }} <strong>{{ report.soonCount }}</strong> ·
              <!-- Counted separately because "no rate to project from" is not a mild grade. -->
              {{ 'projection.unknown' | translate }} <strong>{{ report.unknownCount }}</strong>
            </p>

            <p-table [value]="report.rows" dataKey="inventoryItemId" styleClass="pharmacy-table">
              <ng-template #header>
                <tr>
                  <th>{{ 'products.medication' | translate }}</th>
                  <th class="shortages__num">{{ 'projection.supply' | translate }}</th>
                  <th class="shortages__num">{{ 'projection.dailyUse' | translate }}</th>
                  <th class="shortages__num">{{ 'projection.daysLeft' | translate }}</th>
                  <th>{{ 'projection.grade' | translate }}</th>
                  <th>{{ 'projection.reading' | translate }}</th>
                </tr>
              </ng-template>
              <ng-template #body let-row>
                <tr>
                  <td>
                    {{ row.medicationName }}
                    <!-- Declared AND projected is worth seeing at a glance: the row above and the row
                         here are about the same medicine for different reasons. -->
                    @if (row.hasDeclaredShortage) {
                      <p-tag severity="danger" [value]="'projection.alsoDeclared' | translate" />
                    }
                  </td>
                  <td class="shortages__num">
                    {{ row.projectedSupply | number: '1.0-2' }}
                    <div class="shortages__meta">
                      {{ 'projection.onHand' | translate }} {{ row.availableQuantity | number: '1.0-2' }} ·
                      {{ 'projection.inbound' | translate }} {{ row.openInboundQuantity | number: '1.0-2' }}
                    </div>
                  </td>
                  <td class="shortages__num">{{ row.averageDailyConsumption | number: '1.0-2' }}</td>
                  <td class="shortages__num">
                    <!-- Null is printed as "no rate", never as a big number: a sort by time-to-shortage
                         would otherwise bury a real risk under an item nobody has touched. -->
                    @if (row.daysUntilShortage === null) {
                      <span class="shortages__meta">{{ 'projection.noRate' | translate }}</span>
                    } @else {
                      {{ row.daysUntilShortage | number: '1.0-1' }}
                    }
                  </td>
                  <td>
                    <p-tag [severity]="projectionToneOf(row.grade)" [value]="'projection.grades.' + row.grade | translate" />
                  </td>
                  <td class="shortages__meta">{{ row.explanation }}</td>
                </tr>
              </ng-template>
              <ng-template #emptymessage>
                <tr>
                  <td colspan="6" class="shortages__empty">{{ 'projection.empty' | translate }}</td>
                </tr>
              </ng-template>
            </p-table>
          }
        </section>

        <p-dialog
          [(visible)]="declareVisible"
          [modal]="true"
          [style]="{ width: '38rem' }"
          [header]="(editTarget() ? 'shortages.editTitle' : 'shortages.declare') | translate"
        >
          <div class="shortages__form">
            @if (editTarget(); as target) {
              <!-- What the shortage is about and when it began are its identity; a different medicine is a different shortage. -->
              <p class="shortages__meta">
                <strong>{{ target.medicationName }}</strong> · {{ target.medicationCode }} ·
                {{ 'shortages.startDate' | translate }} <span dir="ltr">{{ target.startDate }}</span>
              </p>
            } @else {
              <his-pharmacy-medication-picker
                [label]="'products.medication' | translate"
                [required]="true"
                [ngModel]="medication()"
                (ngModelChange)="medication.set($event)"
              />
            }

            <div class="shortages__grid">
              <label class="shortages__field" for="shortage-severity">
                {{ 'shortages.severity' | translate }} <span aria-hidden="true">*</span>
                <p-select
                  inputId="shortage-severity"
                  [(ngModel)]="severity"
                  [options]="severityOptions()"
                  optionLabel="label"
                  optionValue="value"
                  appendTo="body"
                />
              </label>
              @if (!editTarget()) {
                <label class="shortages__field" for="shortage-start">
                  {{ 'shortages.startDate' | translate }} <span aria-hidden="true">*</span>
                  <p-datepicker inputId="shortage-start" [(ngModel)]="startDate" dateFormat="yy-mm-dd" appendTo="body" />
                </label>
              }
              <label class="shortages__field" for="shortage-expected">
                {{ 'shortages.expectedResolution' | translate }}
                <p-datepicker
                  inputId="shortage-expected"
                  [(ngModel)]="expectedResolution"
                  dateFormat="yy-mm-dd"
                  [showClear]="true"
                  appendTo="body"
                />
              </label>
            </div>

            <his-pharmacy-lookup
              catalog="reason-medication-shortage"
              [label]="'shortages.reason' | translate"
              [required]="true"
              [(selected)]="reason"
            />

            <label class="shortages__field" for="shortage-source">
              {{ 'shortages.source' | translate }}
              <input id="shortage-source" pInputText [(ngModel)]="source" />
            </label>

            <label class="shortages__field" for="shortage-guidance">
              {{ 'shortages.guidance' | translate }}
              <textarea id="shortage-guidance" pTextarea rows="3" [(ngModel)]="guidance"></textarea>
            </label>

            @if (errorMessage(); as message) {
              <p-message severity="error" [closable]="false">{{ message }}</p-message>
            }

            <div class="shortages__actions">
              <p-button severity="secondary" [text]="true" [label]="'common.cancel' | translate" (onClick)="declareVisible.set(false)" />
              <p-button [disabled]="!canDeclare() || saving()" [loading]="saving()" [label]="'common.save' | translate" (onClick)="save()" />
            </div>
          </div>
        </p-dialog>

        <p-dialog
          [(visible)]="resolveVisible"
          [modal]="true"
          [style]="{ width: '30rem' }"
          [header]="'shortages.resolve' | translate"
        >
          <div class="shortages__form">
            <label class="shortages__field" for="shortage-end">
              {{ 'shortages.endDate' | translate }} <span aria-hidden="true">*</span>
              <p-datepicker inputId="shortage-end" [(ngModel)]="endDate" dateFormat="yy-mm-dd" appendTo="body" />
            </label>

            @if (errorMessage(); as message) {
              <p-message severity="error" [closable]="false">{{ message }}</p-message>
            }

            <div class="shortages__actions">
              <p-button severity="secondary" [text]="true" [label]="'common.cancel' | translate" (onClick)="resolveVisible.set(false)" />
              <p-button [disabled]="endDate() === null" [label]="'common.save' | translate" (onClick)="resolve()" />
            </div>
          </div>
        </p-dialog>
      </div>
    </gl-app-shell-layout>
  `,
  styleUrl: './shortage-board.page.scss',
})
export class ShortageBoardPage {
  private readonly shortageService = inject(ShortageService);
  private readonly locationService = inject(LocationService);
  private readonly permissionService = inject(PermissionService);
  private readonly toastService = inject(ToastService);
  private readonly translate = inject(TranslateService);

  protected readonly rows = signal<ShortageBoardRow[]>([]);
  protected readonly projection = signal<ProjectedShortage | null>(null);
  protected readonly locations = signal<PharmacyLocation[]>([]);

  /** No all-locations projection exists, so this starts unset and the section says why. */
  protected readonly projectionLocationId = signal<string | null>(null);

  protected readonly projectionToneOf = projectionTone;

  /** Why a shortage has no answer, or null when it has one (spec §40; HIS-097). */
  protected readonly unresolvedReasonOf = unresolvedReason;
  protected readonly loading = signal(false);
  protected readonly errorMessage = signal<string | null>(null);

  protected readonly declareVisible = signal(false);
  /** The shortage being edited, or null while declaring a new one. */
  protected readonly editTarget = signal<MedicationShortage | null>(null);
  protected readonly saving = signal(false);
  protected readonly medication = signal<MedicationConceptLookup | null>(null);
  protected readonly severity = signal<ShortageSeverity>('Critical');
  protected readonly startDate = signal<Date | null>(null);
  protected readonly expectedResolution = signal<Date | null>(null);
  protected readonly reason = signal<PharmacyLookupItem | null>(null);
  protected readonly source = signal('');
  protected readonly guidance = signal('');

  protected readonly resolveVisible = signal(false);
  protected readonly endDate = signal<Date | null>(null);
  private readonly resolveTargetId = signal<string | null>(null);

  protected readonly canManage = computed(() => this.permissionService.hasPermission('pharmacy:shortages:manage'));

  protected readonly severityOptions = computed(() => {
    this.translate.currentLang();
    return SHORTAGE_SEVERITIES.map((value) => ({
      value,
      label: this.translate.instant(`shortages.severities.${value}`),
    }));
  });

  constructor() {
    this.load();

    this.locationService.list({ isActive: true }).subscribe({
      next: (locations) => this.locations.set(locations),
      error: () => this.locations.set([]),
    });
  }

  protected onProjectionLocationChange(locationId: string | null): void {
    this.projectionLocationId.set(locationId);
    this.loadProjection();
  }

  /**
   * Its own request, and only when a location is chosen. The declared-shortage board above is not
   * re-read: the two tables answer different questions and one control should not refresh both.
   */
  private loadProjection(): void {
    const locationId = this.projectionLocationId();

    if (!locationId) {
      this.projection.set(null);
      return;
    }

    this.shortageService.projection(locationId).subscribe({
      next: (report) => this.projection.set(report),
      error: () => this.projection.set(null),
    });
  }

  protected readonly coverTone = coverTone;

  /**
   * Cover and lead time sort on their numbers, with the rows that have no figure last -- a shelf
   * nobody draws from, or a supplier never measured, is not what the board is for.
   */
  protected sortRows(event: { field?: string; order?: number; data?: ShortageBoardRow[] }): void {
    const rows = event.data;
    if (!rows || !event.field) {
      return;
    }

    const direction = event.order ?? 1;
    const value = (row: ShortageBoardRow): number =>
      event.field === 'coverDays'
        ? coverSortValue(row.coverDays)
        : (row.supplierLeadTimeDays ?? Number.MAX_SAFE_INTEGER);

    rows.sort((a, b) => {
      const av = value(a);
      const bv = value(b);
      // A missing figure stays last whichever way the column is sorted.
      if (av === Number.MAX_SAFE_INTEGER || bv === Number.MAX_SAFE_INTEGER) {
        return av === bv ? 0 : av === Number.MAX_SAFE_INTEGER ? 1 : -1;
      }
      return (av - bv) * direction;
    });
  }

  protected severityTone(severity: ShortageSeverity): 'danger' | 'warn' | 'info' {
    switch (severity) {
      case 'Unavailable':
        return 'danger';
      case 'Critical':
        return 'warn';
      default:
        return 'info';
    }
  }

  protected openDeclare(): void {
    this.editTarget.set(null);
    this.errorMessage.set(null);
    this.medication.set(null);
    this.severity.set('Critical');
    this.startDate.set(new Date());
    this.expectedResolution.set(null);
    this.reason.set(null);
    this.source.set('');
    this.guidance.set('');
    this.declareVisible.set(true);
  }

  protected openEdit(row: ShortageBoardRow): void {
    const shortage = row.shortage;
    this.editTarget.set(shortage);
    this.errorMessage.set(null);
    this.severity.set(shortage.severity);
    this.expectedResolution.set(shortage.expectedResolutionDate ? fromIsoDate(shortage.expectedResolutionDate) : null);
    this.reason.set({ id: shortage.reasonItemId, code: '', nameEn: shortage.reasonName ?? '', nameAr: null });
    this.source.set(shortage.source ?? '');
    this.guidance.set(shortage.guidance ?? '');
    this.declareVisible.set(true);
  }

  protected canDeclare(): boolean {
    if (this.editTarget()) {
      return this.reason() !== null;
    }

    return this.medication() !== null && this.reason() !== null && this.startDate() !== null;
  }

  protected save(): void {
    const target = this.editTarget();

    if (target) {
      this.update(target);
    } else {
      this.declare();
    }
  }

  private update(target: MedicationShortage): void {
    const reason = this.reason();

    if (!reason) {
      return;
    }

    this.saving.set(true);
    this.shortageService
      .update(target.id, {
        severity: this.severity(),
        reasonItemId: reason.id,
        expectedResolutionDate: toIsoDate(this.expectedResolution()),
        source: this.source().trim() || null,
        guidance: this.guidance().trim() || null,
      })
      .subscribe({
        next: () => {
          this.saving.set(false);
          this.toastService.success(this.translate.instant('shortages.updatedToast'));
          this.declareVisible.set(false);
          this.load();
        },
        error: (error: { message?: string }) => {
          this.saving.set(false);
          this.errorMessage.set(error?.message || this.translate.instant('shortages.saveError'));
        },
      });
  }

  private declare(): void {
    const medication = this.medication();
    const reason = this.reason();
    const startDate = toIsoDate(this.startDate());

    if (!medication || !reason || !startDate) {
      return;
    }

    this.shortageService
      .declare(
        {
          medicationConceptId: medication.id,
          severity: this.severity(),
          startDate,
          reasonItemId: reason.id,
          medicationProductId: null,
          pharmacyLocationId: null,
          expectedResolutionDate: toIsoDate(this.expectedResolution()),
          source: this.source().trim() || null,
          guidance: this.guidance().trim() || null,
        },
        crypto.randomUUID(),
      )
      .subscribe({
        next: () => {
          this.toastService.success(this.translate.instant('shortages.declaredToast'));
          this.declareVisible.set(false);
          this.load();
        },
        error: (error: { message?: string }) =>
          this.errorMessage.set(error?.message || this.translate.instant('shortages.saveError')),
      });
  }

  protected openResolve(row: ShortageBoardRow): void {
    this.errorMessage.set(null);
    this.resolveTargetId.set(row.shortage.id);
    this.endDate.set(new Date());
    this.resolveVisible.set(true);
  }

  protected resolve(): void {
    const id = this.resolveTargetId();
    const endDate = toIsoDate(this.endDate());

    if (!id || !endDate) {
      return;
    }

    this.shortageService.resolve(id, endDate).subscribe({
      next: () => {
        this.toastService.success(this.translate.instant('shortages.resolvedToast'));
        this.resolveVisible.set(false);
        this.load();
      },
      error: (error: { message?: string }) =>
        this.errorMessage.set(error?.message || this.translate.instant('shortages.saveError')),
    });
  }

  protected load(): void {
    this.loading.set(true);

    this.shortageService.board().subscribe({
      next: (rows) => {
        this.rows.set(rows);
        this.loading.set(false);
      },
      error: () => {
        this.toastService.error(this.translate.instant('shortages.loadError'));
        this.loading.set(false);
      },
    });
  }
}

/** The picker yields a local Date; the API takes a plain calendar date. */
function toIsoDate(value: Date | null): string | null {
  if (!value) {
    return null;
  }

  const month = `${value.getMonth() + 1}`.padStart(2, '0');
  const day = `${value.getDate()}`.padStart(2, '0');

  return `${value.getFullYear()}-${month}-${day}`;
}

/** A plain calendar date from the API as a local Date for the picker -- never through UTC. */
function fromIsoDate(value: string): Date {
  const [year, month, day] = value.split('-').map(Number);
  return new Date(year, month - 1, day);
}
