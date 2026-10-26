import { ChangeDetectionStrategy, Component, DestroyRef, Input, OnInit, computed, inject, signal } from '@angular/core';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { FormsModule } from '@angular/forms';
import { TranslatePipe, TranslateService } from '@ngx-translate/core';
import { ButtonComponent, PermissionService, SimpleChartComponent, ToastService } from '@greenland/his-shared';
import { SelectModule } from 'primeng/select';
import { forkJoin } from 'rxjs';
import { ClinicalLookupComponent } from '../../clinical-reference/clinical-lookup.component';
import { ClinicalLookupItem, ClinicalLookupSource } from '../../clinical-reference/clinical-reference.service';
import { EmptyStateComponent } from '../../shared/empty-state.component';
import { EmrWhenPipe, localDay } from '../../shared/local-time';
import { SectionCardComponent } from '../../shared/section-card.component';
import {
  OUTCOME_TIMEPOINTS,
  OutcomeBand,
  OutcomeInstrument,
  OutcomeInstrumentEntry,
  OutcomeItem,
  OutcomeMeasure,
  OutcomeTimepoint,
  bandByCode,
  bilingual,
  compare,
  gradeText,
  gradesOf,
  itemsOf,
  previewScore,
} from '../../outcome-measures/outcome-measure.models';
import { OutcomeMeasureService } from '../../outcome-measures/outcome-measure.service';
import { OutcomeRecordRequests } from '../../outcome-measures/outcome-record-request.service';
import { Encounter } from '../../encounters/encounter.models';
import { EncounterService } from '../../encounters/encounter.service';

/**
 * Standardized rehabilitation outcome measures (FIM, Berg, Barthel, TUG). Each instrument shows its latest
 * score with the published interpretation and the change from admission to discharge; the form scores every
 * item from the instrument's own options (no free-typed totals) and the server re-scores what is saved.
 */
@Component({
  selector: 'his-emr-outcome-measures-tab',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [TranslatePipe, FormsModule, SelectModule, ButtonComponent, SimpleChartComponent, ClinicalLookupComponent, EmptyStateComponent, SectionCardComponent, EmrWhenPipe],
  template: `
    <div class="om">
      @if (loading()) {
        <p class="om__muted">{{ 'emr.s.loading' | translate }}</p>
      } @else if (shown().length === 0) {
        <his-emr-empty [message]="'emr.om.noInstruments' | translate" [hint]="'emr.om.noInstrumentsHint' | translate" />
      } @else {
        <div class="om__cards">
          @for (entry of shown(); track entry.definition.code) {
            @let instrument = entry.definition;
            @let latest = latestOf(instrument.code);
            @let comparison = comparisonOf(instrument);
            <article class="om-card pf-card" [class.om-card--selected]="selectedCode() === instrument.code">
              <header class="om-card__head">
                <strong>{{ instrument.shortName }}</strong>
                <span class="om__muted">{{ name(instrument) }}</span>
              </header>

              @if (latest && instrument.kind === 'Profile') {
                <ul class="om-card__grades" role="list">
                  @for (row of profileRows(instrument, latest); track row.code) {
                    <li [attr.data-grade]="row.code">
                      <span>{{ row.name }}</span>
                      <strong dir="ltr">{{ row.grade }}</strong>
                      @if (row.before !== null) {
                        <small class="om__muted" [class.om__up]="row.better" [class.om__down]="row.worse">{{ 'emr.om.wasGrade' | translate: { grade: ltr(row.before) } }}</small>
                      }
                    </li>
                  }
                </ul>
                <p class="om__muted">{{ ('emr.om.timepoint' + latest.timepoint) | translate }} · {{ latest.assessedAt | emrWhen: 'date' }}</p>
              } @else if (latest) {
                @let band = bandByCode(instrument, latest.bandCode);
                <div class="om-card__score">
                  <span class="om-card__total" dir="ltr">{{ display(instrument, latest.total) }}</span>
                  @if (band) {
                    <span class="om-band" [class]="'om-band om-band--' + band.tone.toLowerCase()">{{ bandLabel(band) }}</span>
                  }
                </div>
                <p class="om__muted">{{ ('emr.om.timepoint' + latest.timepoint) | translate }} · {{ latest.assessedAt | emrWhen: 'date' }}</p>
                @if (comparison && comparison.change !== null) {
                  <p class="om-card__change" [class.om-card__change--up]="comparison.improved === true" [class.om-card__change--down]="comparison.improved === false">
                    {{ ('emr.om.timepoint' + comparison.baseline.timepoint) | translate }}
                    <span>{{ ltr(display(instrument, comparison.baseline.total) + ' → ' + display(instrument, comparison.latest.total)) }}</span>
                    ({{ ('emr.om.timepoint' + comparison.latest.timepoint) | translate }})
                    <strong>{{ ltr((comparison.change > 0 ? '+' : '') + comparison.change) }}</strong>
                  </p>
                }
              } @else {
                <p class="om__muted">{{ 'emr.om.notYetRecorded' | translate }}</p>
              }

              @if (!entry.isActive) {
                <p class="om-card__off">{{ (instrument.requiresLicence ? 'emr.om.offLicence' : 'emr.om.off') | translate }}</p>
              }

              <div class="om-card__actions">
                @if (canWrite() && entry.isActive) {
                  <gl-button (pressed)="startRecord(instrument)">{{ 'emr.om.record' | translate }}</gl-button>
                }
                @if (latest) {
                  <gl-button variant="secondary" (pressed)="selectedCode.set(selectedCode() === instrument.code ? null : instrument.code)">
                    {{ (selectedCode() === instrument.code ? 'emr.om.hideHistory' : 'emr.om.history') | translate }}
                  </gl-button>
                }
              </div>
            </article>
          }
        </div>
      }

      @if (recording(); as instrument) {
        <his-emr-section [heading]="'emr.om.recordHeading' | translate: { instrument: name(instrument) }" icon="pi-chart-bar">
          <gl-button section-actions variant="secondary" (pressed)="recording.set(null)">{{ 'emr.s.cancel' | translate }}</gl-button>

          <p class="om__instructions">{{ arabic() ? instrument.instructionsAr : instrument.instructionsEn }}</p>

          <div class="om__form-row">
            <label class="om__field" for="om-timepoint">
              <span>{{ 'emr.om.timepoint' | translate }}</span>
              <p-select
                inputId="om-timepoint"
                [options]="timepointOptions()"
                optionLabel="label"
                optionValue="value"
                [ngModel]="timepoint()"
                (ngModelChange)="timepoint.set($event)"
                appendTo="body"
              />
            </label>
            <label class="om__field" for="om-visit">
              <span>{{ 'emr.om.visit' | translate }}</span>
              <p-select
                inputId="om-visit"
                [options]="visitOptions()"
                optionLabel="label"
                optionValue="value"
                [placeholder]="'emr.om.noVisit' | translate"
                [showClear]="true"
                [ngModel]="encounterId()"
                (ngModelChange)="encounterId.set($event ?? null)"
                appendTo="body"
              />
            </label>
            @if (followUpId()) {
              <p class="om__followup"><i class="pi pi-calendar-plus" aria-hidden="true"></i> {{ 'emr.om.atFollowUp' | translate }}</p>
            }
            @if (instrument.context; as context) {
              <label class="om__field" for="om-context">
                <span>{{ bilingual(arabic(), context.labelEn, context.labelAr) }} <span class="om__req">*</span></span>
                <p-select
                  inputId="om-context"
                  [options]="contextOptions()"
                  optionLabel="label"
                  optionValue="value"
                  [placeholder]="'emr.s.select' | translate"
                  [ngModel]="contextCode()"
                  (ngModelChange)="contextCode.set($event)"
                  appendTo="body"
                />
              </label>
            }
          </div>

          @if (instrument.kind === 'Timed') {
            <div class="om__trials">
              @for (item of items(); track item.code) {
                <label class="om__field">
                  <span>{{ itemName(item) }}</span>
                  <input
                    type="number"
                    class="om__input"
                    dir="ltr"
                    min="0.1"
                    [max]="instrument.timed?.maxSeconds ?? 600"
                    step="0.1"
                    [attr.data-item]="item.code"
                    [ngModel]="values()[item.code] ?? null"
                    (ngModelChange)="setTrial(item, $event)"
                  />
                </label>
              }
            </div>
          } @else {
            @for (section of instrument.sections; track section.code) {
              <h3 class="om__section">{{ bilingual(arabic(), section.nameEn, section.nameAr) }}</h3>
              @for (item of section.items; track item.code) {
                <div class="om-item" [class.om-item--done]="values()[item.code] !== undefined" [attr.data-item]="item.code">
                  <div class="om-item__name">
                    <strong>{{ itemName(item) }}</strong>
                    @if (item.hintEn) {
                      <span class="om__muted">{{ bilingual(arabic(), item.hintEn, item.hintAr) }}</span>
                    }
                  </div>
                  <div class="om-item__options" role="radiogroup" [attr.aria-label]="itemName(item)">
                    @for (option of item.options; track option.value) {
                      <button
                        type="button"
                        role="radio"
                        class="om-option"
                        [class.om-option--on]="values()[item.code] === option.value"
                        [attr.aria-checked]="values()[item.code] === option.value"
                        [title]="bilingual(arabic(), option.labelEn, option.labelAr)"
                        (click)="setValue(item, option.value)"
                      >
                        <span class="om-option__value" dir="ltr">{{ option.display ?? option.value }}</span>
                        <span class="om-option__label">{{ optionText(option.labelEn, option.labelAr) }}</span>
                      </button>
                    }
                  </div>
                  @if (item.modes?.length) {
                    <div class="om-item__modes" role="radiogroup" [attr.aria-label]="('emr.om.mode' | translate) + ' ' + itemName(item)">
                      <span class="om__muted">{{ 'emr.om.mode' | translate }}</span>
                      @for (mode of item.modes; track mode.code) {
                        <button
                          type="button"
                          role="radio"
                          class="om-mode"
                          [class.om-mode--on]="modes()[item.code] === mode.code"
                          [attr.aria-checked]="modes()[item.code] === mode.code"
                          (click)="setMode(item, mode.code)"
                        >
                          {{ bilingual(arabic(), mode.labelEn, mode.labelAr) }}
                        </button>
                      }
                    </div>
                  }
                </div>
              }
            }
          }

          <label class="om__field om__field--wide">
            <span>{{ 'emr.s.notes' | translate }}</span>
            <textarea class="om__input om__notes" rows="2" maxlength="2000" [ngModel]="notes()" (ngModelChange)="notes.set($event)"></textarea>
          </label>

          <div class="om__summary">
            @if (instrument.kind === 'Profile') {
              <span class="om__muted">{{ 'emr.om.gradedCount' | translate: { count: preview().answered } }}</span>
            } @else {
              <span class="om__muted">{{ 'emr.om.answered' | translate: { answered: preview().answered, required: preview().required } }}</span>
            }
            @if (preview().total !== null) {
              <strong class="om__summary-total" dir="ltr">{{ display(instrument, preview().total ?? 0) }}</strong>
              @for (subscore of instrument.subscores; track subscore.code) {
                <span class="om__muted">{{ bilingual(arabic(), subscore.nameEn, subscore.nameAr) }}: <span dir="ltr">{{ preview().subscores[subscore.code] }}</span></span>
              }
              @if (preview().band; as band) {
                <span [class]="'om-band om-band--' + band.tone.toLowerCase()">{{ bandLabel(band) }}</span>
              }
            }
            <gl-button class="om__save" [disabled]="!preview().complete || saving()" (pressed)="save(instrument)">{{ 'emr.om.save' | translate }}</gl-button>
          </div>

          @if (instrument.notice) {
            <p class="om__notice" dir="ltr">{{ instrument.notice }}</p>
          }
        </his-emr-section>
      }

      @if (selected(); as instrument) {
        <his-emr-section [heading]="'emr.om.historyHeading' | translate: { instrument: name(instrument) }" icon="pi-chart-line" [count]="history().length">
          @if (trend().length >= 2) {
            <div class="om__chart">
              <gl-simple-chart type="line" [data]="trend()" [label]="instrument.shortName" [ariaLabel]="'emr.om.trendAria' | translate: { instrument: instrument.shortName }" />
            </div>
          }

          @if (comparisonOf(instrument); as comparison) {
            @if (instrument.kind !== 'Timed') {
              <div class="om__table-wrap">
                <table class="om__table">
                  <thead>
                    <tr>
                      <th scope="col">{{ 'emr.om.item' | translate }}</th>
                      <th scope="col">{{ ('emr.om.timepoint' + comparison.baseline.timepoint) | translate }} <small dir="ltr">{{ comparison.baseline.assessedAt | emrWhen: 'date' }}</small></th>
                      <th scope="col">{{ ('emr.om.timepoint' + comparison.latest.timepoint) | translate }} <small dir="ltr">{{ comparison.latest.assessedAt | emrWhen: 'date' }}</small></th>
                      <th scope="col">{{ 'emr.om.change' | translate }}</th>
                    </tr>
                  </thead>
                  <tbody>
                    @for (row of itemComparison(instrument, comparison.baseline, comparison.latest); track row.code) {
                      <tr>
                        <td>{{ row.name }}</td>
                        <td dir="ltr">{{ row.before }}{{ row.beforeMode ? ' · ' + row.beforeMode : '' }}</td>
                        <td dir="ltr">{{ row.after }}{{ row.afterMode ? ' · ' + row.afterMode : '' }}</td>
                        <td dir="ltr" [class.om__up]="row.better" [class.om__down]="row.worse">{{ row.changeText }}</td>
                      </tr>
                    }
                  </tbody>
                </table>
              </div>
            }
          }

          <div class="om__table-wrap">
            <table class="om__table">
              <thead>
                <tr>
                  <th scope="col">{{ 'emr.om.when' | translate }}</th>
                  <th scope="col">{{ 'emr.om.timepoint' | translate }}</th>
                  <th scope="col">{{ 'emr.om.result' | translate }}</th>
                  <th scope="col">{{ 'emr.om.interpretation' | translate }}</th>
                  <th scope="col">{{ 'emr.om.by' | translate }}</th>
                  <th scope="col"><span class="om__muted">{{ 'emr.s.actions' | translate }}</span></th>
                </tr>
              </thead>
              <tbody>
                @for (measure of history(); track measure.id) {
                  <tr [class.om__withdrawn]="!!measure.enteredInErrorAt">
                    <td>{{ measure.assessedAt | emrWhen }}</td>
                    <td>{{ ('emr.om.timepoint' + measure.timepoint) | translate }}</td>
                    <td>
                      @if (instrument.kind === 'Profile') {
                        @for (grade of grades(instrument, measure); track grade.code) {
                          <small class="om__sub">{{ grade.name }}: <strong dir="ltr">{{ grade.grade }}</strong></small>
                        }
                      } @else {
                        <span dir="ltr">{{ display(instrument, measure.total) }}</span>
                      }
                      @for (subscore of instrument.subscores; track subscore.code) {
                        <small class="om__muted om__sub">{{ bilingual(arabic(), subscore.nameEn, subscore.nameAr) }}: <span dir="ltr">{{ measure.subscores[subscore.code] }}</span></small>
                      }
                      @if (contextLabel(instrument, measure.contextCode); as aid) {
                        <small class="om__muted om__sub">{{ aid }}</small>
                      }
                    </td>
                    <td>
                      @if (bandByCode(instrument, measure.bandCode); as band) {
                        <span [class]="'om-band om-band--' + band.tone.toLowerCase()">{{ bandLabel(band) }}</span>
                      }
                      @if (measure.enteredInErrorAt) {
                        <small class="om__sub om__reason">{{ 'emr.om.enteredInError' | translate }}: {{ measure.enteredInErrorReason }}</small>
                      }
                    </td>
                    <td>{{ measure.assessedByName ?? '—' }}</td>
                    <td>
                      @if (canWrite() && !measure.enteredInErrorAt) {
                        <gl-button variant="secondary" (pressed)="withdrawing.set(measure)">{{ 'emr.om.markEnteredInError' | translate }}</gl-button>
                      }
                    </td>
                  </tr>
                  @if (withdrawing()?.id === measure.id) {
                    <tr>
                      <td colspan="6">
                        <div class="om__withdraw">
                          <his-emr-clinical-lookup
                            class="om__grow"
                            [source]="eieReasonSource"
                            [label]="'emr.s.correctionReason' | translate"
                            [placeholder]="'emr.s.typeToSearch' | translate"
                            [required]="true"
                            [item]="eieReason()"
                            (itemChange)="eieReason.set($event)"
                          />
                          <gl-button variant="danger" [disabled]="!eieReason() || saving()" (pressed)="withdraw(measure)">{{ 'emr.om.markEnteredInError' | translate }}</gl-button>
                          <gl-button variant="secondary" (pressed)="withdrawing.set(null)">{{ 'emr.s.cancel' | translate }}</gl-button>
                        </div>
                      </td>
                    </tr>
                  }
                }
              </tbody>
            </table>
          </div>
        </his-emr-section>
      }
    </div>
  `,
  styles: `
    .om { display: grid; grid-template-columns: minmax(0, 1fr); gap: 16px; }
    .om > * { min-width: 0; }
    .om__muted { color: var(--gl-color-text-muted); font-size: 13px; }
    .om__cards { display: grid; grid-template-columns: repeat(auto-fill, minmax(260px, 1fr)); gap: 12px; }
    .om-card { display: flex; flex-direction: column; gap: 8px; padding: 14px 16px; border: 1px solid var(--gl-color-border); }
    .om-card--selected { border-color: var(--gl-color-primary); box-shadow: 0 0 0 1px var(--gl-color-primary); }
    .om-card__head { display: grid; gap: 2px; }
    .om-card__score { display: flex; flex-wrap: wrap; align-items: center; gap: 10px; }
    .om-card__total { font-size: 28px; font-weight: 700; }
    .om-card__grades { display: grid; gap: 4px; margin: 0; padding: 0; list-style: none; font-size: 13px; }
    .om-card__grades li { display: flex; flex-wrap: wrap; align-items: baseline; gap: 6px; }
    .om-card__grades strong { font-size: 15px; }
    .om-card__change { margin: 0; font-size: 13px; }
    .om-card__change--up strong { color: var(--gl-color-success-fg); }
    .om-card__change--down strong { color: var(--gl-color-danger-fg); }
    .om-card__off { margin: 0; padding: 6px 10px; border-radius: 8px; background: var(--gl-color-warning-bg); color: var(--gl-color-warning-fg); font-size: 13px; }
    .om-card__actions { display: flex; flex-wrap: wrap; gap: 8px; margin-top: auto; }
    .om-band { display: inline-flex; align-items: center; padding: 2px 10px; border-radius: 999px; font-size: 12px; font-weight: 600; border: 1px solid transparent; }
    .om-band--good { background: var(--gl-color-success-bg); color: var(--gl-color-success-fg); border-color: var(--gl-color-success-border); }
    .om-band--caution { background: var(--gl-color-warning-bg); color: var(--gl-color-warning-fg); border-color: var(--gl-color-warning-border); }
    .om-band--danger { background: var(--gl-color-danger-bg); color: var(--gl-color-danger-fg); border-color: var(--gl-color-danger-border); }
    .om__instructions { margin: 0 0 12px; color: var(--gl-color-text-muted); }
    .om__form-row, .om__trials { display: flex; flex-wrap: wrap; gap: 12px 16px; margin-bottom: 12px; }
    .om__field { display: flex; flex-direction: column; gap: 6px; font-size: 13px; font-weight: 600; min-width: 200px; }
    .om__field--wide { width: 100%; margin-top: 12px; }
    .om__req { color: var(--gl-color-danger); }
    .om__followup { align-self: flex-end; margin: 0; padding: 8px 12px; border-radius: 10px; background: var(--gl-color-primary-light, var(--gl-color-bg)); font-size: 13px; font-weight: 600; }
    .om__input { box-sizing: border-box; height: 40px; padding: 0 12px; border-radius: 10px; border: 1px solid var(--gl-color-border); font: inherit; font-weight: 400; }
    .om__notes { height: auto; padding: 8px 12px; resize: vertical; }
    .om__section { margin: 16px 0 8px; font-size: 15px; }
    .om-item { display: grid; gap: 8px; padding: 10px 12px; border: 1px solid var(--gl-color-border); border-inline-start: 4px solid var(--gl-color-border); border-radius: 10px; margin-bottom: 8px; }
    .om-item--done { border-inline-start-color: var(--gl-color-success); }
    .om-item__name { display: grid; gap: 2px; }
    .om-item__options { display: flex; flex-wrap: wrap; gap: 6px; }
    .om-option { display: inline-flex; align-items: center; gap: 6px; max-width: 100%; padding: 6px 10px; border: 1px solid var(--gl-color-border); border-radius: 8px; background: var(--gl-color-bg); color: inherit; font: inherit; font-size: 13px; text-align: start; cursor: pointer; }
    .om-option__value { display: inline-grid; place-items: center; min-width: 24px; height: 24px; border-radius: 6px; background: var(--gl-color-surface-muted, rgba(0,0,0,.05)); font-weight: 700; }
    .om-option--on { border-color: var(--gl-color-primary); background: var(--gl-color-primary); color: #fff; }
    .om-option--on .om-option__value { background: rgba(255,255,255,.2); }
    .om-item__modes { display: flex; flex-wrap: wrap; align-items: center; gap: 6px; }
    .om-mode { padding: 4px 10px; border: 1px solid var(--gl-color-border); border-radius: 999px; background: var(--gl-color-bg); color: inherit; font: inherit; font-size: 12px; cursor: pointer; }
    .om-mode--on { border-color: var(--gl-color-primary); color: var(--gl-color-primary); font-weight: 700; }
    .om__summary { position: sticky; bottom: 0; display: flex; flex-wrap: wrap; align-items: center; gap: 10px 14px; margin-top: 12px; padding: 10px 12px; border-radius: 10px; background: var(--gl-color-bg); border: 1px solid var(--gl-color-border); }
    .om__summary-total { font-size: 20px; }
    .om__save { margin-inline-start: auto; }
    .om__notice { margin: 10px 0 0; font-size: 11px; color: var(--gl-color-text-muted); }
    .om__chart { height: 220px; margin-bottom: 12px; }
    .om__table-wrap { overflow-x: auto; margin-bottom: 12px; }
    .om__table { width: 100%; border-collapse: collapse; font-size: 13px; }
    .om__table th, .om__table td { padding: 8px 10px; border-bottom: 1px solid var(--gl-color-border); text-align: start; vertical-align: top; }
    .om__sub { display: block; }
    .om__up { color: var(--gl-color-success-fg); font-weight: 700; }
    .om__down { color: var(--gl-color-danger-fg); font-weight: 700; }
    .om__withdrawn td { color: var(--gl-color-text-muted); }
    .om__withdrawn td > span[dir='ltr'] { text-decoration: line-through; }
    .om__reason { color: var(--gl-color-danger-fg); }
    .om__withdraw { display: flex; flex-wrap: wrap; align-items: flex-end; gap: 10px; }
    .om__grow { flex: 1 1 260px; }
    /* A phone keeps each score's description beside it (the therapist scores from it), one option per line. */
    @media (max-width: 640px) {
      .om-item__options { flex-direction: column; align-items: stretch; }
      .om-option { padding: 6px 8px; text-align: start; }
    }
  `,
})
export class OutcomeMeasuresTabComponent implements OnInit {
  @Input({ required: true }) patientId!: string;

  private readonly service = inject(OutcomeMeasureService);
  private readonly permissionService = inject(PermissionService);
  private readonly toastService = inject(ToastService);
  private readonly translate = inject(TranslateService);
  private readonly destroyRef = inject(DestroyRef);
  private readonly encounterService = inject(EncounterService);
  private readonly recordRequests = inject(OutcomeRecordRequests);

  protected readonly bandByCode = bandByCode;
  protected readonly bilingual = bilingual;
  protected readonly eieReasonSource: ClinicalLookupSource = { kind: 'catalog', catalog: 'reason-entered-in-error' };

  protected readonly instruments = signal<OutcomeInstrumentEntry[]>([]);
  protected readonly measures = signal<OutcomeMeasure[]>([]);
  protected readonly loading = signal(true);
  protected readonly saving = signal(false);

  protected readonly recording = signal<OutcomeInstrument | null>(null);
  protected readonly timepoint = signal<OutcomeTimepoint>('Admission');
  protected readonly values = signal<Partial<Record<string, number>>>({});
  protected readonly modes = signal<Partial<Record<string, string>>>({});
  protected readonly contextCode = signal<string | null>(null);
  protected readonly notes = signal('');
  protected readonly encounterId = signal<string | null>(null);
  /** Set when the measure is being taken at a follow-up that asked for it. */
  protected readonly followUpId = signal<string | null>(null);
  protected readonly encounters = signal<Encounter[]>([]);

  /** Visits to file the measure under, the open one first. */
  protected readonly visitOptions = computed(() => {
    this.translate.currentLang();
    return this.encounters().map((encounter) => ({
      value: encounter.id,
      label: `${localDay(encounter.startedAt)} — ${encounter.reason}${encounter.status === 'InProgress' ? ` (${this.translate.instant('emr.om.openVisit')})` : ''}`,
    }));
  });

  protected readonly selectedCode = signal<string | null>(null);
  protected readonly withdrawing = signal<OutcomeMeasure | null>(null);
  protected readonly eieReason = signal<ClinicalLookupItem | null>(null);

  protected readonly canWrite = computed(() => this.permissionService.hasPermission('emr:outcome-measures:write'));
  protected readonly arabic = computed(() => this.translate.currentLang() === 'ar');

  /** Instruments the hospital offers, plus any switched off later that this patient still has scores on. */
  protected readonly shown = computed(() =>
    this.instruments().filter((entry) => entry.isActive || this.measures().some((m) => m.instrumentCode === entry.definition.code)),
  );

  protected readonly items = computed(() => {
    const instrument = this.recording();
    return instrument ? itemsOf(instrument) : [];
  });

  protected readonly preview = computed(() => {
    const instrument = this.recording();
    return instrument
      ? previewScore(instrument, this.values(), this.modes(), this.contextCode())
      : { complete: false, answered: 0, required: 0, total: null, subscores: {}, band: null };
  });

  protected readonly timepointOptions = computed(() => {
    this.translate.currentLang();
    return OUTCOME_TIMEPOINTS.map((value) => ({ value, label: this.translate.instant(`emr.om.timepoint${value}`) }));
  });

  protected readonly contextOptions = computed(() => {
    const arabic = this.arabic();
    return (this.recording()?.context?.options ?? []).map((option) => ({ value: option.code, label: bilingual(arabic, option.labelEn, option.labelAr) }));
  });

  protected readonly selected = computed(() => this.instruments().find((e) => e.definition.code === this.selectedCode())?.definition ?? null);

  protected readonly history = computed(() => this.measures().filter((m) => m.instrumentCode === this.selectedCode()));

  protected readonly trend = computed(() =>
    this.history()
      .filter((m) => !m.enteredInErrorAt && m.total !== null)
      .sort((a, b) => a.assessedAt.localeCompare(b.assessedAt))
      .map((m) => ({ label: localDay(m.assessedAt), value: m.total ?? 0 })),
  );

  ngOnInit(): void {
    this.load();
  }

  protected name(instrument: OutcomeInstrument): string {
    return bilingual(this.arabic(), instrument.nameEn, instrument.nameAr);
  }

  protected itemName(item: OutcomeItem): string {
    return bilingual(this.arabic(), item.nameEn, item.nameAr);
  }

  /** The option's description without its leading score ("4 — Independent" shows as "Independent" beside the 4). */
  protected optionText(en: string, ar: string): string {
    return bilingual(this.arabic(), en, ar).replace(/^[\d.]+\+?\s*—\s*/, '');
  }

  protected bandLabel(band: OutcomeBand): string {
    return `${bilingual(this.arabic(), band.labelEn, band.labelAr)} (${this.ltr(band.rangeLabel.replace(/ /g, '\u00a0'))})`;
  }

  /** Keeps a number or range in reading order inside Arabic text (invisible left-to-right isolate). */
  protected ltr(text: string): string {
    return `\u2066${text}\u2069`;
  }

  protected display(instrument: OutcomeInstrument, total: number | null): string {
    if (total === null) {
      return '—';
    }
    return instrument.kind === 'Timed' ? `${total} s` : `${total} / ${instrument.max}`;
  }

  protected grades(instrument: OutcomeInstrument, measure: OutcomeMeasure) {
    return gradesOf(instrument, measure, this.arabic());
  }

  protected contextLabel(instrument: OutcomeInstrument, code: string | null): string | null {
    const context = instrument.context;
    const option = context?.options.find((o) => o.code === code);
    return context && option
      ? `${bilingual(this.arabic(), context.labelEn, context.labelAr)}: ${bilingual(this.arabic(), option.labelEn, option.labelAr)}`
      : null;
  }

  protected latestOf(code: string): OutcomeMeasure | null {
    return this.measures().find((m) => m.instrumentCode === code && !m.enteredInErrorAt) ?? null;
  }

  protected comparisonOf(instrument: OutcomeInstrument) {
    return compare(instrument, this.measures());
  }

  protected itemComparison(instrument: OutcomeInstrument, before: OutcomeMeasure, after: OutcomeMeasure) {
    const arabic = this.arabic();
    const at = (measure: OutcomeMeasure, code: string) => measure.responses.find((r) => r.itemCode === code);
    const modeLabel = (item: OutcomeItem, code: string | null | undefined) => {
      const mode = item.modes?.find((m) => m.code === code);
      return mode ? bilingual(arabic, mode.labelEn, mode.labelAr) : '';
    };

    const profile = instrument.kind === 'Profile';
    return itemsOf(instrument).flatMap((item) => {
      const b = at(before, item.code);
      const a = at(after, item.code);
      // A profile only compares the items examined in either measure.
      if (profile && !a && !b) {
        return [];
      }
      const change = a && b ? Math.round((a.value - b.value) * 10) / 10 : null;
      const better = change !== null && change !== 0 && (instrument.higherIsBetter ? change > 0 : change < 0);
      return [
        {
          code: item.code,
          name: bilingual(arabic, item.nameEn, item.nameAr),
          before: b ? gradeText(instrument, item.code, b.value) : '—',
          after: a ? gradeText(instrument, item.code, a.value) : '—',
          beforeMode: modeLabel(item, b?.mode),
          afterMode: modeLabel(item, a?.mode),
          // Ashworth grades are steps (1+ sits between 1 and 2), so a profile shows the direction, not a difference.
          changeText: change === null ? '' : profile ? (change === 0 ? '=' : change < 0 ? '↓' : '↑') : `${change > 0 ? '+' : ''}${change}`,
          better,
          worse: change !== null && change !== 0 && !better,
        },
      ];
    });
  }

  /**
   * A profile's latest grades, each with the grade the same item had the time before it was examined (Ashworth:
   * this muscle group on this side), and whether it moved the right way.
   */
  protected profileRows(instrument: OutcomeInstrument, latest: OutcomeMeasure) {
    const earlier = this.measures().filter(
      (m) => m.instrumentCode === instrument.code && !m.enteredInErrorAt && m.id !== latest.id && m.assessedAt <= latest.assessedAt,
    );
    return gradesOf(instrument, latest, this.arabic()).map((grade) => {
      const previous = earlier.find((m) => m.responses.some((r) => r.itemCode === grade.code));
      const before = previous?.responses.find((r) => r.itemCode === grade.code)?.value ?? null;
      const change = before === null ? 0 : grade.value - before;
      const better = change !== 0 && (instrument.higherIsBetter ? change > 0 : change < 0);
      return {
        ...grade,
        before: before === null ? null : gradeText(instrument, grade.code, before),
        better,
        worse: change !== 0 && !better,
      };
    });
  }

  protected startRecord(instrument: OutcomeInstrument, timepoint?: OutcomeTimepoint, followUpId: string | null = null): void {
    const hasAdmission = this.measures().some((m) => m.instrumentCode === instrument.code && m.timepoint === 'Admission' && !m.enteredInErrorAt);
    this.timepoint.set(timepoint ?? (hasAdmission ? 'Interim' : 'Admission'));
    this.followUpId.set(followUpId);
    this.encounterId.set(this.encounters().find((e) => e.status === 'InProgress')?.id ?? null);
    this.values.set({});
    this.modes.set({});
    this.contextCode.set(null);
    this.notes.set('');
    this.recording.set(instrument);
  }

  /** Picks a score; on a profile (only the items examined are graded) picking the chosen grade again clears it. */
  protected setValue(item: OutcomeItem, value: number): void {
    const next = { ...this.values() };
    if (this.recording()?.kind === 'Profile' && next[item.code] === value) {
      delete next[item.code];
    } else {
      next[item.code] = value;
    }
    this.values.set(next);
  }

  protected setMode(item: OutcomeItem, mode: string): void {
    this.modes.set({ ...this.modes(), [item.code]: mode });
  }

  protected setTrial(item: OutcomeItem, value: number | string | null): void {
    const next = { ...this.values() };
    const seconds = value === null || value === '' ? NaN : Number(value);
    if (Number.isFinite(seconds) && seconds > 0) {
      next[item.code] = seconds;
    } else {
      delete next[item.code];
    }
    this.values.set(next);
  }

  protected save(instrument: OutcomeInstrument): void {
    if (!this.preview().complete) {
      return;
    }

    const values = this.values();
    const modes = this.modes();
    const responses = itemsOf(instrument)
      .filter((item) => values[item.code] !== undefined)
      .map((item) => ({ itemCode: item.code, value: values[item.code] as number, mode: item.modes?.length ? (modes[item.code] ?? null) : null }));

    this.saving.set(true);
    this.service
      .record({
        patientId: this.patientId,
        instrumentCode: instrument.code,
        timepoint: this.timepoint(),
        responses,
        contextCode: instrument.context ? this.contextCode() : null,
        notes: this.notes().trim() || null,
        encounterId: this.encounterId(),
        followUpId: this.followUpId(),
      })
      .pipe(takeUntilDestroyed(this.destroyRef))
      .subscribe({
        next: () => {
          this.saving.set(false);
          this.recording.set(null);
          this.selectedCode.set(instrument.code);
          this.toastService.success(this.translate.instant('emr.om.saved', { instrument: instrument.shortName }));
          this.load();
        },
        error: (error: { message?: string }) => {
          this.saving.set(false);
          this.toastService.error(error?.message || this.translate.instant('emr.s.actionFailed'));
        },
      });
  }

  protected withdraw(measure: OutcomeMeasure): void {
    const reason = this.eieReason();
    if (!reason) {
      return;
    }

    this.saving.set(true);
    this.service
      .markEnteredInError(measure.id, reason.id)
      .pipe(takeUntilDestroyed(this.destroyRef))
      .subscribe({
        next: () => {
          this.saving.set(false);
          this.withdrawing.set(null);
          this.eieReason.set(null);
          this.toastService.success(this.translate.instant('emr.om.withdrawn'));
          this.load();
        },
        error: (error: { message?: string }) => {
          this.saving.set(false);
          this.toastService.error(error?.message || this.translate.instant('emr.s.actionFailed'));
        },
      });
  }

  /** Opens the form a follow-up or care plan asked for (handed over when it switched to this tab). */
  private takeRequest(): void {
    const request = this.recordRequests.take();
    const entry = request ? this.instruments().find((e) => e.definition.code === request.instrumentCode && e.isActive) : null;
    if (request && entry && this.canWrite()) {
      this.startRecord(entry.definition, request.timepoint, request.followUpId ?? null);
    }
  }

  private load(): void {
    forkJoin({
      instruments: this.service.instruments(),
      measures: this.service.forPatient(this.patientId),
      encounters: this.encounterService.listForPatient(this.patientId, null, 50),
    })
      .pipe(takeUntilDestroyed(this.destroyRef))
      .subscribe({
        next: ({ instruments, measures, encounters }) => {
          this.instruments.set(instruments);
          this.measures.set(measures);
          this.encounters.set([...encounters.items].sort((a, b) => Number(b.status === 'InProgress') - Number(a.status === 'InProgress')));
          this.loading.set(false);
          this.takeRequest();
        },
        error: () => {
          this.loading.set(false);
          this.toastService.error(this.translate.instant('emr.om.loadFailed'));
        },
      });
  }
}
