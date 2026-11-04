import { DecimalPipe } from '@angular/common';
import { ChangeDetectionStrategy, Component, computed, inject, signal } from '@angular/core';
import { FormsModule } from '@angular/forms';
import {
  AppShellLayoutComponent,
  DataTableCellDirective,
  DataTableComponent,
  PermissionService,
  ToastService,
  type DataTableColumn,
  type DataTableRowAction,
} from '@greenland/his-shared';
import { TranslatePipe, TranslateService } from '@ngx-translate/core';
import { ButtonModule } from 'primeng/button';
import { CheckboxModule } from 'primeng/checkbox';
import { DialogModule } from 'primeng/dialog';
import { InputNumberModule } from 'primeng/inputnumber';
import { MessageModule } from 'primeng/message';
import { TagModule } from 'primeng/tag';
import { TextareaModule } from 'primeng/textarea';
import { PharmacyLookupComponent } from '../shared/pharmacy-lookup.component';
import { PharmacyNavComponent } from '../shared/pharmacy-nav.component';
import { PharmacyLookupItem } from '../shared/pharmacy-reference.service';
import {
  CleanRoomWorkArea,
  ENVIRONMENTAL_PARAMETERS,
  EnvironmentalExcursion,
  EnvironmentalExcursionDecision,
  EnvironmentalExcursionPreparation,
  EnvironmentalParameter,
} from './clean-room.models';
import { CleanRoomService } from './clean-room.service';

/**
 * Clean-room monitoring (spec §34; HIS-112): the work areas the IV room compounds in, what the
 * gauges last said in each, and the excursions waiting on a pharmacist.
 *
 * The two halves are deliberately unequal, the same way cold chain's are. Recording a reading is a
 * technician's job and asks for numbers. Deciding what an out-of-specification period means for the
 * batches made during it is a pharmacist's judgement, and holding a batch asks for the coded reason
 * and the assessment behind it — because that is the one somebody reads in a year.
 */
@Component({
  selector: 'his-pharmacy-clean-room-page',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [
    AppShellLayoutComponent,
    ButtonModule,
    CheckboxModule,
    DataTableCellDirective,
    DataTableComponent,
    DecimalPipe,
    DialogModule,
    FormsModule,
    InputNumberModule,
    MessageModule,
    PharmacyLookupComponent,
    PharmacyNavComponent,
    TagModule,
    TextareaModule,
    TranslatePipe,
  ],
  template: `
    <gl-app-shell-layout>
      <div gl-sidebar-nav>
        <his-pharmacy-nav />
      </div>

      <div class="clean-room">
        <header class="clean-room__header">
          <div>
            <h1>{{ 'cleanRoom.title' | translate }}</h1>
            <p class="clean-room__subtitle">{{ 'cleanRoom.subtitle' | translate }}</p>
          </div>
          <div class="clean-room__header-actions">
            <label class="clean-room__check" for="clean-room-decided">
              <p-checkbox inputId="clean-room-decided" [binary]="true" [ngModel]="includeDecided()" (ngModelChange)="onIncludeDecidedChange($event)" />
              {{ 'cleanRoom.includeDecided' | translate }}
            </label>
            <p-button icon="pi pi-refresh" [text]="true" [label]="'queue.refresh' | translate" (onClick)="load()" />
          </div>
        </header>

        @if (error(); as message) {
          <p-message severity="error" [closable]="false">{{ message }}</p-message>
        }

        <section class="clean-room__section">
          <h2 class="clean-room__section-title">{{ 'cleanRoom.areas' | translate }}</h2>

          <gl-data-table [items]="areas()" [columns]="areaColumns()" [loading]="loading()" [lazy]="false" [rowKey]="'id'" [rowActions]="areaRowActions()">
            <ng-template glCell="area" let-area>
              {{ area.code }}
              <div class="clean-room__meta">
                {{ area.nameEn }}
                @if (area.isoClass !== null) {
                  · {{ 'cleanRoom.isoClass' | translate }} {{ area.isoClass }}
                }
              </div>
            </ng-template>
            <ng-template glCell="limits" let-area>
              @for (limit of area.limits; track limit.id) {
                <div class="clean-room__meta">
                  {{ 'cleanRoom.parameters.' + limit.parameter | translate }}:
                  {{ limit.minimum === null ? '—' : (limit.minimum | number: '1.0-2') }} …
                  {{ limit.maximum === null ? '—' : (limit.maximum | number: '1.0-2') }}
                </div>
              } @empty {
                <span class="clean-room__meta">{{ 'cleanRoom.noLimits' | translate }}</span>
              }
            </ng-template>
            <ng-template glCell="lastReading" let-area>
              @if (area.lastReadingAt) {
                {{ area.lastReadingAt.slice(0, 16).replace('T', ' ') }}
                <div class="clean-room__meta">
                  {{ 'cleanRoom.validFor' | translate }} {{ area.readingValidityMinutes }} {{ 'cleanRoom.minutes' | translate }}
                </div>
              } @else {
                <span class="clean-room__alert">{{ 'cleanRoom.neverRead' | translate }}</span>
              }
            </ng-template>
            <ng-template glCell="status" let-area>
              @if (area.hasOpenExcursion) {
                <p-tag severity="danger" [value]="'cleanRoom.inExcursion' | translate" />
              } @else if (area.lastReadingWithinLimits === false) {
                <p-tag severity="warn" [value]="'cleanRoom.outOfLimits' | translate" />
              } @else if (area.lastReadingWithinLimits === true) {
                <p-tag severity="success" [value]="'cleanRoom.inSpecification' | translate" />
              } @else {
                <p-tag severity="secondary" [value]="'cleanRoom.unknown' | translate" />
              }
              @if (area.blocksReleaseWithoutReading) {
                <div class="clean-room__meta">{{ 'cleanRoom.gatesReleases' | translate }}</div>
              }
            </ng-template>
          </gl-data-table>
        </section>

        <section class="clean-room__section">
          <h2 class="clean-room__section-title">{{ 'cleanRoom.excursions' | translate }}</h2>

          <gl-data-table [items]="excursions()" [columns]="excursionColumns()" [loading]="loading()" [lazy]="false" [rowKey]="'id'" [rowActions]="excursionRowActions()">
            <ng-template glCell="area" let-excursion>
              {{ excursion.workAreaCode }}
              <div class="clean-room__meta">{{ excursion.workAreaName }}</div>
            </ng-template>
            <ng-template glCell="window" let-excursion>
              {{ excursion.startedAt.slice(0, 16).replace('T', ' ') }}
              <div class="clean-room__meta">
                @if (excursion.endedAt) {
                  {{ 'cleanRoom.until' | translate }} {{ excursion.endedAt.slice(0, 16).replace('T', ' ') }}
                } @else {
                  <span class="clean-room__alert">{{ 'cleanRoom.stillOpen' | translate }}</span>
                }
              </div>
            </ng-template>
            <ng-template glCell="batchesCovered" let-excursion>
              <span [class.clean-room__alert]="excursion.preparations.length > 0">{{ excursion.preparations.length }}</span>
            </ng-template>
            <ng-template glCell="status" let-excursion>
              <p-tag [severity]="decisionSeverity(excursion.decision)" [value]="'cleanRoom.decisions.' + excursion.decision | translate" />
              @if (excursion.decidedByName) {
                <div class="clean-room__meta">{{ excursion.decidedByName }}</div>
              }
              @if (excursion.decisionNotes) {
                <div class="clean-room__meta">{{ excursion.decisionNotes }}</div>
              }
            </ng-template>
          </gl-data-table>
        </section>
      </div>

      <p-dialog
        [visible]="!!readingArea()"
        (visibleChange)="$event ? null : closeReading()"
        [modal]="true"
        [style]="{ width: '40rem' }"
        [header]="'cleanRoom.recordReading' | translate"
      >
        @if (readingArea(); as area) {
          <div class="clean-room__dialog">
            <p class="clean-room__meta">{{ area.code }} · {{ area.nameEn }} · {{ area.pharmacyLocationName }}</p>
            <p-message severity="info" [closable]="false">{{ 'cleanRoom.readingHint' | translate }}</p-message>

            @for (parameter of parameters; track parameter) {
              <label class="clean-room__field" [for]="'clean-room-' + parameter">
                {{ 'cleanRoom.parameters.' + parameter | translate }}
                @if (limitFor(area, parameter); as limit) {
                  <span class="clean-room__meta">
                    {{ 'cleanRoom.allowed' | translate }}
                    {{ limit.minimum === null ? '—' : (limit.minimum | number: '1.0-2') }} …
                    {{ limit.maximum === null ? '—' : (limit.maximum | number: '1.0-2') }}
                  </span>
                }
                <p-inputnumber
                  [inputId]="'clean-room-' + parameter"
                  [ngModel]="readingValues()[parameter] ?? null"
                  (ngModelChange)="setValue(parameter, $event)"
                  [maxFractionDigits]="4"
                />
              </label>
            }

            <label class="clean-room__field" for="clean-room-reading-notes">
              {{ 'common.notes' | translate }}
              <textarea
                pTextarea
                id="clean-room-reading-notes"
                rows="2"
                [ngModel]="readingNotes()"
                (ngModelChange)="readingNotes.set($event)"
              ></textarea>
            </label>

            @if (dialogError(); as message) {
              <p-message severity="error" [closable]="false">{{ message }}</p-message>
            }
          </div>
        }

        <ng-template #footer>
          <p-button [text]="true" [label]="'common.cancel' | translate" (onClick)="closeReading()" />
          <p-button [label]="'common.save' | translate" [disabled]="submitting() || !hasAnyValue()" (onClick)="submitReading()" />
        </ng-template>
      </p-dialog>

      <p-dialog
        [visible]="!!selected()"
        (visibleChange)="$event ? null : closeDecision()"
        [modal]="true"
        [style]="{ width: '44rem' }"
        [header]="'cleanRoom.judge' | translate"
      >
        @if (selected(); as excursion) {
          <div class="clean-room__dialog">
            <p class="clean-room__meta">
              {{ excursion.excursionNumber }} · {{ excursion.workAreaCode }} ·
              {{ excursion.startedAt.slice(0, 16).replace('T', ' ') }}
              @if (excursion.endedAt) {
                — {{ excursion.endedAt.slice(0, 16).replace('T', ' ') }}
              }
            </p>

            <gl-data-table [items]="excursion.preparations" [columns]="preparationColumns()" [lazy]="false" [rowKey]="'id'" />

            <his-pharmacy-lookup
              catalog="reason-preparation-rejection"
              [label]="'cleanRoom.reason' | translate"
              [(selected)]="decisionReason"
            />

            <label class="clean-room__field" for="clean-room-notes">
              {{ 'cleanRoom.assessment' | translate }}
              <textarea
                pTextarea
                id="clean-room-notes"
                rows="3"
                [ngModel]="notes()"
                (ngModelChange)="notes.set($event)"
                [placeholder]="'cleanRoom.assessmentHint' | translate"
              ></textarea>
            </label>

            @if (dialogError(); as message) {
              <p-message severity="error" [closable]="false">{{ message }}</p-message>
            }
          </div>
        }

        <ng-template #footer>
          <p-button [text]="true" [label]="'common.cancel' | translate" (onClick)="closeDecision()" />
          <p-button
            severity="warn"
            [label]="'cleanRoom.hold' | translate"
            [disabled]="submitting() || !notes() || decisionReason() === null"
            (onClick)="decide('Quarantined')"
          />
          <p-button [label]="'cleanRoom.release' | translate" [disabled]="submitting()" (onClick)="decide('Released')" />
        </ng-template>
      </p-dialog>
    </gl-app-shell-layout>
  `,
  styleUrl: './clean-room.page.scss',
})
export class CleanRoomPage {
  private readonly cleanRoomService = inject(CleanRoomService);
  private readonly permissionService = inject(PermissionService);
  private readonly toastService = inject(ToastService);
  private readonly translate = inject(TranslateService);

  protected readonly parameters = ENVIRONMENTAL_PARAMETERS;

  protected readonly areas = signal<CleanRoomWorkArea[]>([]);
  protected readonly excursions = signal<EnvironmentalExcursion[]>([]);
  protected readonly selected = signal<EnvironmentalExcursion | null>(null);
  protected readonly readingArea = signal<CleanRoomWorkArea | null>(null);
  protected readonly readingValues = signal<Partial<Record<EnvironmentalParameter, number>>>({});
  protected readonly readingNotes = signal<string | null>(null);
  protected readonly includeDecided = signal(false);
  protected readonly loading = signal(false);
  protected readonly submitting = signal(false);
  protected readonly error = signal<string | null>(null);
  protected readonly dialogError = signal<string | null>(null);
  protected readonly notes = signal<string | null>(null);
  protected readonly decisionReason = signal<PharmacyLookupItem | null>(null);

  protected readonly canRecord = computed(() => this.permissionService.hasPermission('pharmacy:environment:record'));

  protected readonly canDecide = computed(() => this.permissionService.hasPermission('pharmacy:environment:decide'));

  protected readonly hasAnyValue = computed(() => Object.keys(this.readingValues()).length > 0);

  protected readonly areaColumns = computed<DataTableColumn<CleanRoomWorkArea>[]>(() => {
    this.translate.currentLang();
    return [
      { key: 'area', header: this.translate.instant('cleanRoom.area'), alwaysVisible: true, exportable: false },
      { key: 'location', header: this.translate.instant('cleanRoom.location'), cell: (row) => row.pharmacyLocationName },
      { key: 'limits', header: this.translate.instant('cleanRoom.limits'), exportable: false },
      { key: 'lastReading', header: this.translate.instant('cleanRoom.lastReading'), exportable: false },
      { key: 'status', header: this.translate.instant('common.status'), exportable: false },
    ];
  });

  protected readonly areaRowActions = computed<DataTableRowAction<CleanRoomWorkArea>[]>(() => {
    this.translate.currentLang();
    return [
      {
        icon: 'pi pi-pencil',
        label: this.translate.instant('cleanRoom.recordReading'),
        visible: () => this.canRecord(),
        onClick: (row) => this.openReading(row),
      },
    ];
  });

  protected readonly excursionColumns = computed<DataTableColumn<EnvironmentalExcursion>[]>(() => {
    this.translate.currentLang();
    return [
      { key: 'excursion', header: this.translate.instant('cleanRoom.excursion'), alwaysVisible: true, cell: (row) => row.excursionNumber },
      { key: 'area', header: this.translate.instant('cleanRoom.area'), exportable: false },
      { key: 'window', header: this.translate.instant('cleanRoom.window'), exportable: false },
      { key: 'batchesCovered', header: this.translate.instant('cleanRoom.batchesCovered'), exportable: false },
      { key: 'status', header: this.translate.instant('common.status'), exportable: false },
    ];
  });

  protected readonly excursionRowActions = computed<DataTableRowAction<EnvironmentalExcursion>[]>(() => {
    this.translate.currentLang();
    return [
      {
        icon: 'pi pi-gavel',
        label: this.translate.instant('cleanRoom.judge'),
        visible: (row) => row.decision === 'Pending' && this.canDecide(),
        onClick: (row) => this.openDecision(row),
      },
    ];
  });

  protected readonly preparationColumns = computed<DataTableColumn<EnvironmentalExcursionPreparation>[]>(() => {
    this.translate.currentLang();
    return [
      { key: 'batch', header: this.translate.instant('cleanRoom.batch'), alwaysVisible: true, cell: (row) => row.batchNumber },
      { key: 'statusAtSweep', header: this.translate.instant('cleanRoom.statusAtSweep'), cell: (row) => this.translate.instant('compounding.preparationStatuses.' + row.statusAtSweep) },
      { key: 'statusNow', header: this.translate.instant('cleanRoom.statusNow'), cell: (row) => this.translate.instant('compounding.preparationStatuses.' + row.currentStatus) },
    ];
  });

  constructor() {
    this.load();
  }

  protected decisionSeverity(decision: EnvironmentalExcursionDecision): 'success' | 'danger' | 'warn' {
    if (decision === 'Released') {
      return 'success';
    }

    return decision === 'Pending' ? 'warn' : 'danger';
  }

  protected limitFor(area: CleanRoomWorkArea, parameter: EnvironmentalParameter) {
    return area.limits.find((limit) => limit.parameter === parameter) ?? null;
  }

  protected setValue(parameter: EnvironmentalParameter, value: number | null): void {
    const next = { ...this.readingValues() };

    if (value === null || value === undefined) {
      delete next[parameter];
    } else {
      next[parameter] = value;
    }

    this.readingValues.set(next);
  }

  protected onIncludeDecidedChange(value: boolean): void {
    this.includeDecided.set(value);
    this.load();
  }

  protected openReading(area: CleanRoomWorkArea): void {
    this.readingArea.set(area);
    this.readingValues.set({});
    this.readingNotes.set(null);
    this.dialogError.set(null);
  }

  protected closeReading(): void {
    this.readingArea.set(null);
    this.dialogError.set(null);
  }

  protected openDecision(excursion: EnvironmentalExcursion): void {
    this.selected.set(excursion);
    this.notes.set(null);
    this.decisionReason.set(null);
    this.dialogError.set(null);
  }

  protected closeDecision(): void {
    this.selected.set(null);
    this.dialogError.set(null);
  }

  protected load(): void {
    this.loading.set(true);
    this.error.set(null);

    this.cleanRoomService.workAreas().subscribe({
      next: (areas) => this.areas.set(areas),
      error: (error: { message?: string }) => this.error.set(error?.message || this.translate.instant('cleanRoom.loadError')),
    });

    this.cleanRoomService.excursions({ pendingOnly: !this.includeDecided() }).subscribe({
      next: (excursions) => {
        this.excursions.set(excursions);
        this.loading.set(false);
      },
      error: (error: { message?: string }) => {
        this.error.set(error?.message || this.translate.instant('cleanRoom.loadError'));
        this.loading.set(false);
      },
    });
  }

  protected submitReading(): void {
    const area = this.readingArea();
    const values = this.readingValues();

    if (!area) {
      return;
    }

    this.submitting.set(true);
    this.dialogError.set(null);

    this.cleanRoomService
      .recordReading({
        workAreaId: area.id,
        values: (Object.keys(values) as EnvironmentalParameter[]).map((parameter) => ({
          parameter,
          value: values[parameter] as number,
        })),
        notes: this.readingNotes(),
      })
      .subscribe({
        next: (outcome) => {
          // The toast says what the reading did, not merely that it saved: an excursion that just
          // opened over eleven batches is the whole point of having recorded it.
          if (outcome.openedExcursionId) {
            this.toastService.warning(
              this.translate.instant('cleanRoom.excursionOpened', {
                number: outcome.excursionNumber,
                count: outcome.preparationsSwept,
              }),
            );
          } else if (outcome.closedExcursionId) {
            this.toastService.success(this.translate.instant('cleanRoom.excursionClosed', { number: outcome.excursionNumber }));
          } else {
            this.toastService.success(this.translate.instant('cleanRoom.readingSaved'));
          }

          this.submitting.set(false);
          this.closeReading();
          this.load();
        },
        error: (error: { message?: string }) => {
          this.dialogError.set(error?.message || this.translate.instant('cleanRoom.readingError'));
          this.submitting.set(false);
        },
      });
  }

  protected decide(decision: 'Released' | 'Quarantined'): void {
    const excursion = this.selected();

    if (!excursion) {
      return;
    }

    this.submitting.set(true);
    this.dialogError.set(null);

    this.cleanRoomService
      .decide(excursion.id, {
        decision,
        reasonItemId: decision === 'Quarantined' ? (this.decisionReason()?.id ?? null) : null,
        notes: this.notes(),
      })
      .subscribe({
        next: () => {
          this.toastService.success(
            this.translate.instant(decision === 'Released' ? 'cleanRoom.releasedToast' : 'cleanRoom.heldToast'),
          );
          this.submitting.set(false);
          this.closeDecision();
          this.load();
        },
        error: (error: { message?: string }) => {
          this.dialogError.set(error?.message || this.translate.instant('cleanRoom.decisionError'));
          this.submitting.set(false);
        },
      });
  }
}
