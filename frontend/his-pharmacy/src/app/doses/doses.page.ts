import { DatePipe } from '@angular/common';
import { ChangeDetectionStrategy, Component, computed, inject, signal } from '@angular/core';
import { FormsModule } from '@angular/forms';
import { ActivatedRoute, RouterLink } from '@angular/router';
import {
  AppShellLayoutComponent,
  DataTableCellDirective,
  DataTableComponent,
  DataTableFiltersDirective,
  PermissionService,
  ToastService,
  type DataTableColumn,
} from '@greenland/his-shared';
import { TranslatePipe, TranslateService } from '@ngx-translate/core';
import { ButtonModule } from 'primeng/button';
import { CheckboxModule } from 'primeng/checkbox';
import { InputNumberModule } from 'primeng/inputnumber';
import { MessageModule } from 'primeng/message';
import { SelectModule } from 'primeng/select';
import { TagModule } from 'primeng/tag';
import { PharmacyNavComponent } from '../shared/pharmacy-nav.component';
import {
  DISPOSITION_ACTIONS,
  DoseBoardList,
  DoseDisposition,
  DoseDispositionAction,
  FirstDoseItem,
  MissedDoseItem,
  doseBoardList,
  hoursOverdue,
  overdueTone,
} from './doses.models';
import { DosesService } from './doses.service';

/**
 * The dose board: three lists that answer three different questions (spec §12, §25, §27; HIS-094,
 * HIS-120, screens by HIS-170).
 *
 * <p>
 * <b>To reconcile</b> — doses the ward recorded an outcome for. The medicine left the pharmacy and did
 * not go into a patient; until somebody says where it went, the dispensed quantity and the ward drawer
 * disagree, and a controlled drug in that state is a legal problem rather than a bookkeeping one. The
 * window is why the list is worth opening: a dose is not chased the minute its time passes, because
 * wards give medicines in a round.
 * </p>
 *
 * <p>
 * <b>First dose</b> — new orders whose first dose has not reached the patient. This is the list an
 * escalation lands on, and it is filled by a sweep rather than by an event handler for a reason: a first
 * dose that is verified, dispensed and then simply never given <em>raises nothing at all</em>.
 * </p>
 *
 * <p>
 * <b>Missed</b> — scheduled doses nobody has said anything about. Deliberately not the reconciliation
 * list: that one is doses somebody answered for, this one is silence, and merging them would hide the
 * one that needs chasing behind the one that needs accounting.
 * </p>
 *
 * <p>
 * <b>The missed list cannot see as much as its name suggests, and the empty state says so.</b> Nothing
 * in this system schedules eMAR slots from a frequency, so the list only sees gaps for doses somebody
 * scheduled by hand. A board that implied completeness it does not have would be worse than no board.
 * </p>
 */
@Component({
  selector: 'his-pharmacy-doses-page',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [
    AppShellLayoutComponent,
    ButtonModule,
    CheckboxModule,
    DataTableCellDirective,
    DataTableComponent,
    DataTableFiltersDirective,
    DatePipe,
    FormsModule,
    InputNumberModule,
    MessageModule,
    PharmacyNavComponent,
    RouterLink,
    SelectModule,
    TagModule,
    TranslatePipe,
  ],
  template: `
    <gl-app-shell-layout>
      <div gl-sidebar-nav>
        <his-pharmacy-nav />
      </div>

      <div class="doses">
        <header class="doses__header">
          <div>
            <h1>{{ 'doses.title' | translate }}</h1>
            <p class="doses__subtitle">{{ 'doses.subtitle' | translate }}</p>
          </div>

          <div class="doses__controls">
            <label for="window">{{ 'doses.window' | translate }}</label>
            <p-inputnumber
              inputId="window"
              [ngModel]="windowMinutes()"
              (ngModelChange)="setWindow($event)"
              [min]="0"
              [max]="1440"
              [showButtons]="true"
              [step]="15"
            />
            <p-button icon="pi pi-refresh" [text]="true" [label]="'queue.refresh' | translate" (onClick)="load()" />
          </div>
        </header>

        @if (error(); as message) {
          <p-message severity="error" [closable]="false">{{ message }}</p-message>
        }

        <!-- Three lists, one board. An escalation notification deep-links straight to the one it is
             about via ?list=firstDose, so the link lands on the work rather than on a page the reader
             then has to navigate. -->
        <div class="doses__lists">
          <p-button
            [text]="list() !== 'reconcile'"
            [label]="'doses.lists.reconcile' | translate"
            (onClick)="showList('reconcile')"
          />
          <p-button
            [text]="list() !== 'firstDose'"
            [label]="'doses.lists.firstDose' | translate"
            [badge]="firstDoseBreachCount() ? firstDoseBreachCount().toString() : undefined"
            badgeSeverity="danger"
            (onClick)="showList('firstDose')"
          />
          <p-button
            [text]="list() !== 'missed'"
            [label]="'doses.lists.missed' | translate"
            (onClick)="showList('missed')"
          />
        </div>

        @if (list() === 'firstDose') {
          <gl-data-table
            [items]="firstDoses()"
            [columns]="firstDoseColumns()"
            [loading]="loading()"
            [lazy]="false"
            [rowKey]="'id'"
            [rowClass]="highlightRowClass"
            [showFiltersButton]="true"
            [activeFilterSummary]="breachedOnlyFilterSummary()"
            (clearFilters)="onBreachedOnlyChange(false)"
          >
            <ng-template glFilters>
              <label class="doses__check" for="doses-breached-only">
                <p-checkbox
                  inputId="doses-breached-only"
                  [binary]="true"
                  [ngModel]="breachedOnly()"
                  (ngModelChange)="onBreachedOnlyChange($event)"
                />
                {{ 'doses.breachedOnly' | translate }}
              </label>
            </ng-template>

            <ng-template glCell="patient" let-row>
              <a [routerLink]="['/queue', row.pharmacyOrderId]">{{ row.patientName }}</a>
              @if (row.patientMrn) {
                <span class="doses__meta">{{ row.patientMrn }}</span>
              }
            </ng-template>
            <ng-template glCell="ward" let-row>
              {{ row.wardName ?? ('doses.noWard' | translate) }}
              @if (row.bedLabel) {
                <span class="doses__meta">{{ row.bedLabel }}</span>
              }
            </ng-template>
            <ng-template glCell="stage" let-row>
              <p-tag severity="secondary" [value]="'doses.stages.' + row.stage | translate" />
              @if (row.escalatedAt) {
                <div class="doses__meta">{{ 'doses.escalated' | translate }}</div>
              }
            </ng-template>
            <ng-template glCell="waiting" let-row>
              {{ row.elapsedMinutes }} {{ 'analytics.minutes' | translate }}
              @if (row.slaMinutes !== null) {
                <p-tag
                  [severity]="row.isSlaBreached ? 'danger' : 'success'"
                  [value]="'doses.ofSla' | translate: { minutes: row.slaMinutes }"
                />
              }
            </ng-template>
            <!-- Which side the delay sits on, from the server's own flag. A pharmacist who cannot
                 tell whether to chase the ward or the bench chases neither. -->
            <ng-template glCell="whoseSide" let-row>
              {{ (row.isPharmacySide ? 'doses.pharmacySide' : 'doses.wardSide') | translate }}
            </ng-template>
          </gl-data-table>
        }

        @if (list() === 'missed') {
          <gl-data-table [items]="missed()" [columns]="missedColumns()" [loading]="loading()" [lazy]="false" [rowKey]="'medicationAdministrationId'">
            <ng-template glCell="patient" let-row>
              {{ row.patientName }}
              @if (row.patientMrn) {
                <span class="doses__meta">{{ row.patientMrn }}</span>
              }
            </ng-template>
            <ng-template glCell="ward" let-row>
              {{ row.wardName ?? ('doses.noWard' | translate) }}
              @if (row.bedLabel) {
                <span class="doses__meta">{{ row.bedLabel }}</span>
              }
            </ng-template>
            <ng-template glCell="medication" let-row>
              {{ row.medicationName }}
              @if (row.dose) {
                <span class="doses__meta">{{ row.dose }}</span>
              }
            </ng-template>
            <ng-template glCell="scheduled" let-row>
              {{ row.scheduledAt | date: 'short' }}
            </ng-template>
            <ng-template glCell="late" let-row>
              {{ row.minutesLate }} {{ 'analytics.minutes' | translate }}
              <!-- Late AND never delivered is pharmacy's problem before it is the ward's. -->
              @if (row.hasUndeliveredDispense) {
                <p-tag severity="danger" [value]="'doses.undelivered' | translate" />
              }
            </ng-template>
          </gl-data-table>
        }

        @if (list() === 'reconcile') {
          <p-message severity="info" [closable]="false">{{ 'doses.notice' | translate }}</p-message>

          <gl-data-table [items]="rows()" [columns]="reconcileColumns()" [loading]="loading()" [lazy]="false" [rowKey]="'id'">
            <ng-template glCell="patient" let-row>
              <a [routerLink]="['/queue', row.pharmacyOrderId]">{{ row.patientName }}</a>
              @if (row.mrn) {
                <span class="doses__meta">{{ row.mrn }}</span>
              }
            </ng-template>
            <ng-template glCell="scheduled" let-row>
              {{ row.scheduledAt | date: 'short' }}
              <p-tag [severity]="toneOf(hoursOf(row))" [value]="'doses.overdueHours' | translate: { hours: hoursOf(row) }" />
            </ng-template>
            <ng-template glCell="wardSaid" let-row>
              <p-tag severity="warn" [value]="'doses.statuses.' + row.administrationStatus | translate" />
            </ng-template>
            <ng-template glCell="action" let-row>
              @if (canReconcile()) {
                <div class="doses__decide">
                  <p-select
                    [options]="actions"
                    [ngModel]="pending[row.id] ?? null"
                    (ngModelChange)="pending[row.id] = $event"
                    [placeholder]="'doses.choose' | translate"
                    optionLabel="label"
                    optionValue="value"
                    [appendTo]="'body'"
                  />
                  <p-button
                    [label]="'doses.record' | translate"
                    [disabled]="!pending[row.id]"
                    size="small"
                    (onClick)="record(row)"
                  />
                </div>
              } @else {
                <span class="doses__meta">{{ 'doses.readOnly' | translate }}</span>
              }
            </ng-template>
          </gl-data-table>
        }
      </div>
    </gl-app-shell-layout>
  `,
  styleUrl: './doses.page.scss',
})
export class DosesPage {
  private readonly doses = inject(DosesService);
  private readonly route = inject(ActivatedRoute);
  private readonly permissions = inject(PermissionService);
  private readonly toastService = inject(ToastService);
  private readonly translate = inject(TranslateService);

  protected readonly rows = signal<DoseDisposition[]>([]);
  protected readonly firstDoses = signal<FirstDoseItem[]>([]);
  protected readonly missed = signal<MissedDoseItem[]>([]);
  protected readonly loading = signal(false);
  protected readonly error = signal<string | null>(null);
  protected readonly windowMinutes = signal(60);
  protected readonly breachedOnly = signal(false);

  /** Which list is showing. Set from `?list=` so an escalation can link straight to it. */
  protected readonly list = signal<DoseBoardList>('reconcile');

  /** The row an escalation link named, highlighted so the reader does not have to hunt for it. */
  protected readonly highlightId = signal<string | null>(null);

  protected readonly highlightRowClass = (row: FirstDoseItem): string => (row.id === this.highlightId() ? 'doses__row--linked' : '');

  /**
   * Breaches on the first-dose list, shown on its button.
   *
   * On the button rather than only inside the list, because the point of the badge is to be seen while
   * looking at a different list: a first-dose breach is not something to discover on arrival.
   */
  protected readonly firstDoseBreachCount = computed(
    () => this.firstDoses().filter((row) => row.isSlaBreached && !row.resolvedAt).length,
  );

  /** The chosen action per row, so one open select does not apply to every dose on the list. */
  protected pending: Record<string, DoseDispositionAction | null> = {};

  protected readonly canReconcile = computed(() => this.permissions.hasPermission('pharmacy:doses:reconcile'));

  protected readonly actions = DISPOSITION_ACTIONS.map((value) => ({
    label: this.translate.instant('doses.actions.' + value),
    value,
  }));

  protected readonly hoursOf = (row: DoseDisposition) => hoursOverdue(row.scheduledAt);
  protected readonly toneOf = overdueTone;

  protected readonly firstDoseColumns = computed<DataTableColumn<FirstDoseItem>[]>(() => {
    this.translate.currentLang();
    return [
      { key: 'patient', header: this.translate.instant('doses.patient'), alwaysVisible: true },
      { key: 'ward', header: this.translate.instant('doses.ward') },
      { key: 'medicationDisplay', header: this.translate.instant('doses.medication') },
      { key: 'stage', header: this.translate.instant('doses.stage') },
      { key: 'waiting', header: this.translate.instant('doses.waiting') },
      { key: 'whoseSide', header: this.translate.instant('doses.whoseSide') },
    ];
  });

  protected readonly breachedOnlyFilterSummary = computed(() => {
    this.translate.currentLang();
    return this.breachedOnly() ? [this.translate.instant('doses.breachedOnly')] : [];
  });

  protected readonly missedColumns = computed<DataTableColumn<MissedDoseItem>[]>(() => {
    this.translate.currentLang();
    return [
      { key: 'patient', header: this.translate.instant('doses.patient'), alwaysVisible: true },
      { key: 'ward', header: this.translate.instant('doses.ward') },
      { key: 'medication', header: this.translate.instant('doses.medication') },
      { key: 'scheduled', header: this.translate.instant('doses.scheduled') },
      { key: 'late', header: this.translate.instant('doses.late') },
    ];
  });

  protected readonly reconcileColumns = computed<DataTableColumn<DoseDisposition>[]>(() => {
    this.translate.currentLang();
    return [
      { key: 'patient', header: this.translate.instant('doses.patient'), alwaysVisible: true },
      { key: 'ward', header: this.translate.instant('doses.ward'), cell: (row) => row.wardName ?? this.translate.instant('doses.noWard') },
      { key: 'medicationDisplay', header: this.translate.instant('doses.medication') },
      { key: 'scheduled', header: this.translate.instant('doses.scheduled') },
      { key: 'wardSaid', header: this.translate.instant('doses.wardSaid') },
      { key: 'action', header: this.translate.instant('doses.action'), exportable: false },
    ];
  });

  constructor() {
    // The deep link an escalation notification carries: ?list=firstDose&id=<tracking id>. Read once,
    // before the first load, so the page opens on the right list rather than switching under the reader.
    const params = this.route.snapshot.queryParamMap;

    this.list.set(doseBoardList(params.get('list')));
    this.highlightId.set(params.get('id'));

    this.load();
  }

  protected showList(list: DoseBoardList): void {
    this.list.set(list);

    // A highlight belongs to the link that asked for it; keeping it across a manual switch would leave
    // a row emphasised for no reason the reader can see.
    this.highlightId.set(null);
  }

  protected onBreachedOnlyChange(value: boolean): void {
    this.breachedOnly.set(value);
    this.loadFirstDose();
  }

  protected setWindow(minutes: number | null): void {
    this.windowMinutes.set(minutes ?? 0);
    this.load();
  }

  protected load(): void {
    this.loading.set(true);
    this.error.set(null);

    this.doses.toReconcile(null, this.windowMinutes()).subscribe({
      next: (rows) => {
        this.rows.set(rows);
        this.loading.set(false);
      },
      error: () => {
        this.error.set(this.translate.instant('doses.loadFailed'));
        this.loading.set(false);
      },
    });

    this.loadFirstDose();

    // The window is the reconciliation list's control; the missed list takes the same figure because
    // both are asking "how late is late enough to chase?" of the same ward round.
    this.doses.missed({ windowMinutes: this.windowMinutes() }).subscribe({
      next: (rows) => this.missed.set(rows),
      error: () => this.missed.set([]),
    });
  }

  /**
   * Its own method because the breached-only filter re-reads only this list. The badge on its button
   * is always the unfiltered breach count, which is why the filter does not change what that shows
   * once the list has been read unfiltered.
   */
  private loadFirstDose(): void {
    this.doses.firstDose({ breachedOnly: this.breachedOnly() }).subscribe({
      next: (rows) => this.firstDoses.set(rows),
      error: () => this.firstDoses.set([]),
    });
  }

  protected record(row: DoseDisposition): void {
    const action = this.pending[row.id];
    if (!action) {
      return;
    }

    // A returned dose is recorded on the return itself, which moves the stock; saying "returned"
    // here without that return would clear the row and leave the medicine unaccounted for.
    if (action === 'Returned') {
      this.toastService.warning(this.translate.instant('doses.returnedElsewhere'));
      return;
    }

    this.doses.recordDisposition(row.id, { action }).subscribe({
      next: () => {
        this.toastService.success(this.translate.instant('doses.recorded'));
        this.pending[row.id] = null;
        this.load();
      },
      error: () => this.toastService.error(this.translate.instant('doses.recordFailed')),
    });
  }
}
