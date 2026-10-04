import { DecimalPipe } from '@angular/common';
import { ChangeDetectionStrategy, Component, computed, inject, signal } from '@angular/core';
import { FormsModule } from '@angular/forms';
import { AppShellLayoutComponent, PermissionService, ToastService } from '@greenland/his-shared';
import { TranslatePipe, TranslateService } from '@ngx-translate/core';
import { ButtonModule } from 'primeng/button';
import { CheckboxModule } from 'primeng/checkbox';
import { DialogModule } from 'primeng/dialog';
import { InputNumberModule } from 'primeng/inputnumber';
import { MessageModule } from 'primeng/message';
import { TableModule } from 'primeng/table';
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
    DecimalPipe,
    DialogModule,
    FormsModule,
    InputNumberModule,
    MessageModule,
    PharmacyLookupComponent,
    PharmacyNavComponent,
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

          <p-table [value]="areas()" dataKey="id" [rowHover]="true" [loading]="loading()" styleClass="pharmacy-table">
            <ng-template #header>
              <tr>
                <th>{{ 'cleanRoom.area' | translate }}</th>
                <th>{{ 'cleanRoom.location' | translate }}</th>
                <th>{{ 'cleanRoom.limits' | translate }}</th>
                <th>{{ 'cleanRoom.lastReading' | translate }}</th>
                <th>{{ 'common.status' | translate }}</th>
                <th>{{ 'common.actions' | translate }}</th>
              </tr>
            </ng-template>
            <ng-template #body let-area>
              <tr>
                <td>
                  {{ area.code }}
                  <div class="clean-room__meta">
                    {{ area.nameEn }}
                    @if (area.isoClass !== null) {
                      · {{ 'cleanRoom.isoClass' | translate }} {{ area.isoClass }}
                    }
                  </div>
                </td>
                <td>{{ area.pharmacyLocationName }}</td>
                <td>
                  @for (limit of area.limits; track limit.id) {
                    <div class="clean-room__meta">
                      {{ 'cleanRoom.parameters.' + limit.parameter | translate }}:
                      {{ limit.minimum === null ? '—' : (limit.minimum | number: '1.0-2') }} …
                      {{ limit.maximum === null ? '—' : (limit.maximum | number: '1.0-2') }}
                    </div>
                  } @empty {
                    <span class="clean-room__meta">{{ 'cleanRoom.noLimits' | translate }}</span>
                  }
                </td>
                <td>
                  @if (area.lastReadingAt) {
                    {{ area.lastReadingAt.slice(0, 16).replace('T', ' ') }}
                    <div class="clean-room__meta">
                      {{ 'cleanRoom.validFor' | translate }} {{ area.readingValidityMinutes }} {{ 'cleanRoom.minutes' | translate }}
                    </div>
                  } @else {
                    <span class="clean-room__alert">{{ 'cleanRoom.neverRead' | translate }}</span>
                  }
                </td>
                <td>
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
                </td>
                <td>
                  @if (canRecord()) {
                    <p-button [text]="true" [label]="'cleanRoom.recordReading' | translate" (onClick)="openReading(area)" />
                  }
                </td>
              </tr>
            </ng-template>
            <ng-template #emptymessage>
              <tr>
                <td colspan="6" class="clean-room__empty">{{ 'cleanRoom.noAreas' | translate }}</td>
              </tr>
            </ng-template>
          </p-table>
        </section>

        <section class="clean-room__section">
          <h2 class="clean-room__section-title">{{ 'cleanRoom.excursions' | translate }}</h2>

          <p-table [value]="excursions()" dataKey="id" [rowHover]="true" [loading]="loading()" styleClass="pharmacy-table">
            <ng-template #header>
              <tr>
                <th>{{ 'cleanRoom.excursion' | translate }}</th>
                <th>{{ 'cleanRoom.area' | translate }}</th>
                <th>{{ 'cleanRoom.window' | translate }}</th>
                <th class="clean-room__num">{{ 'cleanRoom.batchesCovered' | translate }}</th>
                <th>{{ 'common.status' | translate }}</th>
                <th>{{ 'common.actions' | translate }}</th>
              </tr>
            </ng-template>
            <ng-template #body let-excursion>
              <tr>
                <td>{{ excursion.excursionNumber }}</td>
                <td>
                  {{ excursion.workAreaCode }}
                  <div class="clean-room__meta">{{ excursion.workAreaName }}</div>
                </td>
                <td>
                  {{ excursion.startedAt.slice(0, 16).replace('T', ' ') }}
                  <div class="clean-room__meta">
                    @if (excursion.endedAt) {
                      {{ 'cleanRoom.until' | translate }} {{ excursion.endedAt.slice(0, 16).replace('T', ' ') }}
                    } @else {
                      <span class="clean-room__alert">{{ 'cleanRoom.stillOpen' | translate }}</span>
                    }
                  </div>
                </td>
                <td class="clean-room__num">
                  <span [class.clean-room__alert]="excursion.preparations.length > 0">{{ excursion.preparations.length }}</span>
                </td>
                <td>
                  <p-tag [severity]="decisionSeverity(excursion.decision)" [value]="'cleanRoom.decisions.' + excursion.decision | translate" />
                  @if (excursion.decidedByName) {
                    <div class="clean-room__meta">{{ excursion.decidedByName }}</div>
                  }
                  @if (excursion.decisionNotes) {
                    <div class="clean-room__meta">{{ excursion.decisionNotes }}</div>
                  }
                </td>
                <td>
                  @if (excursion.decision === 'Pending' && canDecide()) {
                    <p-button [text]="true" [label]="'cleanRoom.judge' | translate" (onClick)="openDecision(excursion)" />
                  }
                </td>
              </tr>
            </ng-template>
            <ng-template #emptymessage>
              <tr>
                <td colspan="6" class="clean-room__empty">{{ 'cleanRoom.noExcursions' | translate }}</td>
              </tr>
            </ng-template>
          </p-table>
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

            <p-table [value]="excursion.preparations" dataKey="id" styleClass="pharmacy-table">
              <ng-template #header>
                <tr>
                  <th>{{ 'cleanRoom.batch' | translate }}</th>
                  <th>{{ 'cleanRoom.statusAtSweep' | translate }}</th>
                  <th>{{ 'cleanRoom.statusNow' | translate }}</th>
                </tr>
              </ng-template>
              <ng-template #body let-preparation>
                <tr>
                  <td>{{ preparation.batchNumber }}</td>
                  <td>{{ 'compounding.preparationStatuses.' + preparation.statusAtSweep | translate }}</td>
                  <td>{{ 'compounding.preparationStatuses.' + preparation.currentStatus | translate }}</td>
                </tr>
              </ng-template>
              <ng-template #emptymessage>
                <tr>
                  <td colspan="3" class="clean-room__empty">{{ 'cleanRoom.noBatches' | translate }}</td>
                </tr>
              </ng-template>
            </p-table>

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
