import { DecimalPipe } from '@angular/common';
import { ChangeDetectionStrategy, Component, computed, inject, signal } from '@angular/core';
import { FormsModule } from '@angular/forms';
import { AppShellLayoutComponent, PermissionService, ToastService } from '@greenland/his-shared';
import { TranslatePipe, TranslateService } from '@ngx-translate/core';
import { AutoCompleteCompleteEvent, AutoCompleteModule } from 'primeng/autocomplete';
import { ButtonModule } from 'primeng/button';
import { DatePickerModule } from 'primeng/datepicker';
import { DialogModule } from 'primeng/dialog';
import { InputTextModule } from 'primeng/inputtext';
import { MessageModule } from 'primeng/message';
import { SelectModule } from 'primeng/select';
import { SortIcon, TableModule } from 'primeng/table';
import { TagModule } from 'primeng/tag';
import { TextareaModule } from 'primeng/textarea';
import { MedicationConceptLookup } from '../medications/medication.models';
import { MedicationService } from '../medications/medication.service';
import { PharmacyLookupComponent } from '../shared/pharmacy-lookup.component';
import { PharmacyLookupItem } from '../shared/pharmacy-reference.service';
import { PharmacyNavComponent } from '../shared/pharmacy-nav.component';
import { SHORTAGE_SEVERITIES, ShortageBoardRow, ShortageSeverity } from './shortage.models';
import { coverSortValue, coverTone } from './stock-cover';
import { ShortageService } from './shortage.service';

/**
 * The medication shortage board (spec §40).
 *
 * A shortage is a decision, not a stock reading: Inventory already knows how many units are left, and
 * that number is shown beside the declaration rather than in place of it. The alternatives column is
 * the one that matters — an alternative that is itself short is shown as unusable, because a board
 * that offers a substitute nobody can dispense is worse than one that offers none.
 */
@Component({
  selector: 'his-pharmacy-shortage-board-page',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [
    AppShellLayoutComponent,
    DecimalPipe,
    FormsModule,
    PharmacyNavComponent,
    PharmacyLookupComponent,
    AutoCompleteModule,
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

        <p-dialog
          [(visible)]="declareVisible"
          [modal]="true"
          [style]="{ width: '38rem' }"
          [header]="'shortages.declare' | translate"
        >
          <div class="shortages__form">
            <label class="shortages__field" for="shortage-medication">
              {{ 'products.medication' | translate }} <span aria-hidden="true">*</span>
              <p-autocomplete
                inputId="shortage-medication"
                [ngModel]="medication()"
                (ngModelChange)="onMedicationChange($event)"
                [suggestions]="medicationSuggestions()"
                (completeMethod)="searchMedications($event)"
                [forceSelection]="true"
                [delay]="250"
                [showClear]="true"
                optionLabel="genericNameEn"
                fluid
              />
            </label>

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
              <label class="shortages__field" for="shortage-start">
                {{ 'shortages.startDate' | translate }} <span aria-hidden="true">*</span>
                <p-datepicker inputId="shortage-start" [(ngModel)]="startDate" dateFormat="yy-mm-dd" appendTo="body" />
              </label>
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
              <p-button [disabled]="!canDeclare()" [label]="'common.save' | translate" (onClick)="declare()" />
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
  private readonly medicationService = inject(MedicationService);
  private readonly permissionService = inject(PermissionService);
  private readonly toastService = inject(ToastService);
  private readonly translate = inject(TranslateService);

  protected readonly rows = signal<ShortageBoardRow[]>([]);
  protected readonly loading = signal(false);
  protected readonly errorMessage = signal<string | null>(null);

  protected readonly declareVisible = signal(false);
  protected readonly medication = signal<MedicationConceptLookup | null>(null);
  protected readonly medicationSuggestions = signal<MedicationConceptLookup[]>([]);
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

  protected searchMedications(event: AutoCompleteCompleteEvent): void {
    this.medicationService.search(event.query, { limit: 20 }).subscribe({
      next: (rows) => this.medicationSuggestions.set(rows),
      error: () => this.medicationSuggestions.set([]),
    });
  }

  protected onMedicationChange(value: MedicationConceptLookup | string | null): void {
    this.medication.set(typeof value === 'string' ? null : value);
  }

  protected openDeclare(): void {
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

  protected canDeclare(): boolean {
    return this.medication() !== null && this.reason() !== null && this.startDate() !== null;
  }

  protected declare(): void {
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
