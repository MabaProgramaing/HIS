import { TranslatePipe, TranslateService } from '@ngx-translate/core';
import {
  ChangeDetectionStrategy,
  Component,
  EventEmitter,
  Input,
  OnInit,
  Output,
  WritableSignal,
  computed,
  inject,
  signal,
} from '@angular/core';
import { DatePipe } from '@angular/common';
import { FormsModule } from '@angular/forms';
import { RouterLink } from '@angular/router';
import { AutoCompleteCompleteEvent, AutoCompleteModule } from 'primeng/autocomplete';
import { PatientService } from '../patients/patient.service';
import { PatientSearchResult } from '../patients/patient.models';
import { FormBuilder, FormGroup, ReactiveFormsModule, Validators } from '@angular/forms';
import { SelectModule } from 'primeng/select';
import { InputNumberModule } from 'primeng/inputnumber';
import { InputTextModule } from 'primeng/inputtext';
import { CheckboxModule } from 'primeng/checkbox';
import { TableModule } from 'primeng/table';
import { ButtonComponent, InputComponent, PermissionService, ToastService } from '@greenland/his-shared';
import { SectionCardComponent } from '../shared/section-card.component';
import { StatusBadgeComponent } from '../shared/status-badge.component';
import {
  BIRTH_OUTCOME_OPTIONS,
  DELIVERY_MODE_OPTIONS,
  LIQUOR_OPTIONS,
  LaborEpisode,
  NEWBORN_SEX_OPTIONS,
  PERINEUM_OPTIONS,
} from './pregnancy-record.models';
import { PregnancyRecordService } from './pregnancy-record.service';
import { EmrEnumPipe } from '../shared/enum-label';

const WIDTH = 760;
const PAD = 46;
const FHR_TOP = 10;
const FHR_BOTTOM = 96;
const DIL_TOP = 122;
const DIL_BOTTOM = 322;
const HEIGHT = 356;

/**
 * The labour workspace (spec §67 remainder). The partograph is the WHO chart: cervical dilation
 * against time with the 1 cm/h alert line and the action line four hours behind it, fetal heart
 * rate above. Every value plotted is a structured observation the midwife entered -- the chart
 * renders, it never infers.
 */
@Component({
  selector: 'his-emr-labor-delivery',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [EmrEnumPipe, TranslatePipe, 
    DatePipe,
    FormsModule,
    RouterLink,
    AutoCompleteModule,
    ReactiveFormsModule,
    SelectModule,
    InputNumberModule,
    InputTextModule,
    CheckboxModule,
    TableModule,
    ButtonComponent,
    InputComponent,
    SectionCardComponent,
    StatusBadgeComponent,
  ],
  template: `
    @if (active(); as episode) {
      <his-emr-section [heading]="'emr.s.labourInProgress' | translate" [subtitle]="'emr.s.startedTime' | translate: { time: (episode.startedAt | date: 'short') }">
        <div section-actions class="labor__head-actions">
          @if (canWrite()) {
            @if (!episode.membranesRupturedAt) {
              <gl-button variant="secondary" [loading]="acting()" (pressed)="recordRupture(episode)">{{ 'emr.s.membranesRupturedNow' | translate }}</gl-button>
            }
            <gl-button variant="secondary" (pressed)="toggle(showCancelForm)">{{ 'emr.s.cancelLabour' | translate }}</gl-button>
            <gl-button (pressed)="toggle(showDeliveryForm)">{{ 'emr.s.recordDelivery' | translate }}</gl-button>
          }
        </div>

        @if (episode.membranesRupturedAt) {
          <p class="labor__meta">{{ 'emr.s.membranesRupturedAt' | translate: { time: (episode.membranesRupturedAt | date: 'short') } }}</p>
        }

        @if (episode.observations.length > 0) {
          <svg class="labor__chart" [attr.viewBox]="'0 0 ' + width + ' ' + height" role="img" [attr.aria-label]="'emr.s.partograph' | translate">
            <text [attr.x]="pad" y="8" class="labor__panel-label">{{ 'emr.s.fhrBpm' | translate }}</text>
            @for (tick of fhrTicks(); track tick.value) {
              <text [attr.x]="pad - 6" [attr.y]="tick.y + 3" class="labor__tick" text-anchor="end">{{ tick.value }}</text>
              <line [attr.x1]="pad" [attr.y1]="tick.y" [attr.x2]="width - 8" [attr.y2]="tick.y" class="labor__grid" />
            }
            @if (fhrPath(); as path) {
              <path [attr.d]="path" class="labor__fhr-line" />
            }
            @for (point of fhrPoints(); track point.id) {
              <circle [attr.cx]="point.x" [attr.cy]="point.y" r="3" class="labor__fhr-point">
                <title>{{ 'emr.s.fhrPointTitle' | translate: { value: point.value, time: (point.at | date: 'HH:mm') } }}</title>
              </circle>
            }

            <text [attr.x]="pad" [attr.y]="dilTop - 8" class="labor__panel-label">{{ 'emr.s.cervicalDilationCm' | translate }}</text>
            @for (tick of dilTicks(); track tick.value) {
              <text [attr.x]="pad - 6" [attr.y]="tick.y + 3" class="labor__tick" text-anchor="end">{{ tick.value }}</text>
              <line [attr.x1]="pad" [attr.y1]="tick.y" [attr.x2]="width - 8" [attr.y2]="tick.y" class="labor__grid" />
            }
            @for (tick of hourTicks(); track tick.value) {
              <text [attr.x]="tick.x" [attr.y]="dilBottom + 16" class="labor__tick" text-anchor="middle">{{ tick.value }}h</text>
            }

            @if (romX(); as x) {
              <line [attr.x1]="x" [attr.y1]="dilTop" [attr.x2]="x" [attr.y2]="dilBottom" class="labor__rom" />
              <text [attr.x]="x + 3" [attr.y]="dilTop + 12" class="labor__rom-label">{{ 'emr.s.romShort' | translate }}</text>
            }
            @if (alertPath(); as path) {
              <path [attr.d]="path.alert" class="labor__alert-line" />
              <text [attr.x]="path.labelX" [attr.y]="path.alertLabelY" class="labor__alert-label">{{ 'emr.s.alertLineLabel' | translate }}</text>
              <path [attr.d]="path.action" class="labor__action-line" />
              <text [attr.x]="path.labelX" [attr.y]="path.actionLabelY" class="labor__action-label">{{ 'emr.s.actionLineLabel' | translate }}</text>
            }
            @if (dilationPath(); as path) {
              <path [attr.d]="path" class="labor__dil-line" />
            }
            @for (point of dilationPoints(); track point.id) {
              <circle [attr.cx]="point.x" [attr.cy]="point.y" r="4" class="labor__dil-point">
                <title>{{ 'emr.s.dilationPointTitle' | translate: { value: point.value, time: (point.at | date: 'HH:mm') } }}</title>
              </circle>
            }
          </svg>
        } @else {
          <p class="labor__meta">{{ 'emr.s.noPartographEntriesYetRecordTheFirstExaminat' | translate }}</p>
        }

        @if (canWrite() && showCancelForm()) {
          <form class="labor__form" [formGroup]="cancelForm" (ngSubmit)="cancelLabor(episode)">
            <gl-input [label]="'emr.s.reasonFalseLabourTransfer' | translate" formControlName="reason" />
            <gl-button variant="danger" [loading]="acting()" [disabled]="cancelForm.invalid" (pressed)="cancelLabor(episode)">{{ 'emr.s.cancelLabour' | translate }}</gl-button>
          </form>
        }

        @if (canWrite() && showDeliveryForm()) {
          <form class="labor__form labor__form--delivery" [formGroup]="deliveryForm" (ngSubmit)="recordDelivery(episode)">
            <h3>{{ 'emr.s.delivery' | translate }}</h3>
            <div class="labor__form-grid">
              <label class="labor__field">
                {{ 'emr.s.deliveredAtBlankNow' | translate }}
                <input pInputText type="datetime-local" formControlName="deliveredAt" />
              </label>
              <label class="labor__field" for="labor-delivery-mode">
                {{ 'emr.s.mode' | translate }}
                <p-select inputId="labor-delivery-mode" [options]="deliveryModeOptions" optionLabel="label" optionValue="value" formControlName="mode" />
              </label>
              <label class="labor__field" for="labor-delivery-perineum">
                {{ 'emr.s.perineum' | translate }}
                <p-select inputId="labor-delivery-perineum" [options]="perineumOptions" optionLabel="label" optionValue="value" formControlName="perineum" />
              </label>
              <label class="labor__field" for="labor-delivery-placenta">
                {{ 'emr.s.placentaComplete' | translate }}
                <p-select inputId="labor-delivery-placenta" [options]="placentaOptions()" optionLabel="label" optionValue="value" formControlName="placenta" />
              </label>
              <label class="labor__field" for="labor-delivery-ebl">
                {{ 'emr.s.estimatedBloodLossMl' | translate }}
                <p-inputnumber inputId="labor-delivery-ebl" formControlName="estimatedBloodLossMl" [min]="0" [max]="10000" />
              </label>
            </div>
            <gl-input [label]="'emr.s.notes' | translate" formControlName="notes" />

            <h3>{{ 'emr.s.newborns' | translate }}</h3>
            @for (group of newbornGroups(); track $index) {
              <div class="labor__newborn-row" [formGroup]="group">
                <span class="labor__newborn-order">#{{ $index + 1 }}</span>
                <label class="labor__field" [for]="'labor-newborn-sex-' + $index">
                  {{ 'emr.s.sex' | translate }}
                  <p-select [inputId]="'labor-newborn-sex-' + $index" [options]="sexOptions" optionLabel="label" optionValue="value" formControlName="sex" />
                </label>
                <label class="labor__field" [for]="'labor-newborn-outcome-' + $index">
                  {{ 'emr.s.outcome' | translate }}
                  <p-select [inputId]="'labor-newborn-outcome-' + $index" [options]="outcomeOptions" optionLabel="label" optionValue="value" formControlName="outcome" />
                </label>
                <label class="labor__field" [for]="'labor-newborn-weight-' + $index">
                  {{ 'emr.s.weightG' | translate }}
                  <p-inputnumber [inputId]="'labor-newborn-weight-' + $index" formControlName="birthWeightGrams" [min]="100" [max]="9999" />
                </label>
                <label class="labor__field" [for]="'labor-newborn-apgar1-' + $index">
                  {{ 'emr.s.apgar1' | translate }}
                  <p-inputnumber [inputId]="'labor-newborn-apgar1-' + $index" formControlName="apgarAt1Minute" [min]="0" [max]="10" />
                </label>
                <label class="labor__field" [for]="'labor-newborn-apgar5-' + $index">
                  {{ 'emr.s.apgar5' | translate }}
                  <p-inputnumber [inputId]="'labor-newborn-apgar5-' + $index" formControlName="apgarAt5Minutes" [min]="0" [max]="10" />
                </label>
                <label class="labor__field labor__field--inline" [for]="'labor-newborn-resus-' + $index">
                  <p-checkbox [inputId]="'labor-newborn-resus-' + $index" formControlName="resuscitationRequired" [binary]="true" />
                  {{ 'emr.s.resuscitated' | translate }}
                </label>
                @if (newbornGroups().length > 1) {
                  <gl-button variant="secondary" (pressed)="removeNewborn($index)">{{ 'emr.s.remove' | translate }}</gl-button>
                }
              </div>
            }
            <div class="labor__form-actions">
              <gl-button variant="secondary" (pressed)="addNewborn()">{{ 'emr.s.addNewbornTwin' | translate }}</gl-button>
              <gl-button [loading]="acting()" [disabled]="deliveryForm.invalid" (pressed)="recordDelivery(episode)">{{ 'emr.s.recordDelivery' | translate }}</gl-button>
            </div>
          </form>
        }

        @if (canWrite() && !showDeliveryForm()) {
          <form class="labor__form" [formGroup]="obsForm" (ngSubmit)="recordObservation(episode)">
            <h3>{{ 'emr.s.newExamination' | translate }}</h3>
            <div class="labor__form-grid">
              <label class="labor__field">
                {{ 'emr.s.observedAtBlankNow' | translate }}
                <input pInputText type="datetime-local" formControlName="observedAt" />
              </label>
              <label class="labor__field" for="labor-obs-dilation">
                {{ 'emr.s.dilationCm' | translate }}
                <p-inputnumber inputId="labor-obs-dilation" formControlName="cervicalDilationCm" [min]="0" [max]="10" />
              </label>
              <label class="labor__field" for="labor-obs-descent">
                {{ 'emr.s.descentFifths' | translate }}
                <p-inputnumber inputId="labor-obs-descent" formControlName="descentFifthsPalpable" [min]="0" [max]="5" />
              </label>
              <label class="labor__field" for="labor-obs-fhr">
                {{ 'emr.s.fhrBpm' | translate }}
                <p-inputnumber inputId="labor-obs-fhr" formControlName="fetalHeartRate" [min]="40" [max]="250" />
              </label>
              <label class="labor__field" for="labor-obs-contractions">
                {{ 'emr.s.contractions10Min' | translate }}
                <p-inputnumber inputId="labor-obs-contractions" formControlName="contractionsPerTenMinutes" [min]="0" [max]="10" />
              </label>
              <label class="labor__field" for="labor-obs-duration">
                {{ 'emr.s.durationS' | translate }}
                <p-inputnumber inputId="labor-obs-duration" formControlName="contractionDurationSeconds" [min]="0" [max]="600" />
              </label>
              <label class="labor__field" for="labor-obs-liquor">
                {{ 'emr.s.liquor' | translate }}
                <p-select inputId="labor-obs-liquor" [options]="liquorOptions" optionLabel="label" optionValue="value" [showClear]="true" formControlName="liquor" />
              </label>
              <label class="labor__field" for="labor-obs-moulding">
                {{ 'emr.s.moulding03' | translate }}
                <p-inputnumber inputId="labor-obs-moulding" formControlName="mouldingGrade" [min]="0" [max]="3" />
              </label>
              <label class="labor__field" for="labor-obs-pulse">
                {{ 'emr.s.maternalPulse' | translate }}
                <p-inputnumber inputId="labor-obs-pulse" formControlName="maternalPulse" [min]="20" [max]="250" />
              </label>
              <label class="labor__field" for="labor-obs-sbp">
                {{ 'emr.s.bpSystolic' | translate }}
                <p-inputnumber inputId="labor-obs-sbp" formControlName="maternalSystolicBp" [min]="40" [max]="300" />
              </label>
              <label class="labor__field" for="labor-obs-dbp">
                {{ 'emr.s.bpDiastolic' | translate }}
                <p-inputnumber inputId="labor-obs-dbp" formControlName="maternalDiastolicBp" [min]="20" [max]="200" />
              </label>
              <label class="labor__field" for="labor-obs-temp">
                {{ 'emr.s.tempCelsius' | translate }}
                <p-inputnumber inputId="labor-obs-temp" formControlName="maternalTemperatureCelsius" [min]="30" [max]="45" [minFractionDigits]="0" [maxFractionDigits]="1" />
              </label>
            </div>
            <gl-input [label]="'emr.s.notes' | translate" formControlName="notes" />
            <gl-button [loading]="acting()" (pressed)="recordObservation(episode)">{{ 'emr.s.recordExamination' | translate }}</gl-button>
          </form>
        }

        @if (episode.observations.length > 0) {
          <p-table [value]="reversedObservations()" styleClass="gl-dense">
            <ng-template #header>
              <tr>
                <th>{{ 'emr.s.time' | translate }}</th>
                <th>{{ 'emr.s.dilation' | translate }}</th>
                <th>{{ 'emr.s.descent' | translate }}</th>
                <th>{{ 'emr.s.fhr' | translate }}</th>
                <th>{{ 'emr.s.contractions' | translate }}</th>
                <th>{{ 'emr.s.liquor' | translate }}</th>
                <th>{{ 'emr.s.pulse' | translate }}</th>
                <th>{{ 'emr.s.bp' | translate }}</th>
                <th>{{ 'emr.s.temp' | translate }}</th>
                <th>{{ 'emr.s.by' | translate }}</th>
              </tr>
            </ng-template>
            <ng-template #body let-row>
              <tr>
                <td>{{ row.observedAt | date: 'HH:mm' }}</td>
                <td>{{ row.cervicalDilationCm ?? '—' }}</td>
                <td>{{ row.descentFifthsPalpable ?? '—' }}</td>
                <td>{{ row.fetalHeartRate ?? '—' }}</td>
                <td>{{ row.contractionsPerTenMinutes ?? '—' }}{{ row.contractionDurationSeconds ? ' × ' + row.contractionDurationSeconds + 's' : '' }}</td>
                <td>{{ row.liquor ?? '—' }}</td>
                <td>{{ row.maternalPulse ?? '—' }}</td>
                <td>{{ row.maternalSystolicBp ?? '—' }}/{{ row.maternalDiastolicBp ?? '—' }}</td>
                <td>{{ row.maternalTemperatureCelsius ?? '—' }}</td>
                <td>{{ row.recordedByName ?? '—' }}</td>
              </tr>
            </ng-template>
          </p-table>
        }
      </his-emr-section>
    } @else if (activePregnancyId && canWrite()) {
      <his-emr-section [heading]="'emr.s.labourAndDelivery' | translate">
        <p class="labor__meta">
          {{ 'emr.s.noLabourRecordForTheCurrentPregnancyStarting' | translate }}
        </p>
        <gl-button [loading]="acting()" (pressed)="startLabor()">{{ 'emr.s.startLabour' | translate }}</gl-button>
      </his-emr-section>
    }

    @for (episode of pastEpisodes(); track episode.id) {
      <his-emr-section [heading]="'emr.s.labourOn' | translate: { date: (episode.startedAt | date: 'mediumDate') }">
        <div section-actions>
          <his-emr-status-badge [value]="episode.status" />
        </div>

        @if (episode.status === 'Cancelled') {
          <p class="labor__meta">{{ 'emr.s.cancelledWithReason' | translate: { reason: episode.cancelledReason } }}</p>
        }

        @if (episode.delivery; as delivery) {
          <p class="labor__meta">
            {{ 'emr.s.deliverySummary' | translate: { mode: delivery.mode, time: (delivery.deliveredAt | date: 'short'), perineum: delivery.perineum } }}
            @if (delivery.estimatedBloodLossMl !== null) {
              · {{ 'emr.s.estimatedBloodLossShort' | translate: { ml: delivery.estimatedBloodLossMl } }}
            }
            @if (delivery.placentaComplete !== null) {
              · {{ (delivery.placentaComplete ? 'emr.s.placentaCompleteState' : 'emr.s.placentaIncompleteState') | translate }}
            }
            · {{ 'emr.s.attendedBy' | translate: { name: delivery.attendedByName ?? '—' } }}
          </p>

          <p-table [value]="delivery.newborns" styleClass="gl-dense">
            <ng-template #header>
              <tr>
                <th>#</th>
                <th>{{ 'emr.s.sex' | translate }}</th>
                <th>{{ 'emr.s.outcome' | translate }}</th>
                <th>{{ 'emr.s.weight' | translate }}</th>
                <th>{{ 'emr.s.apgar1510' | translate }}</th>
                <th>{{ 'emr.s.resuscitated' | translate }}</th>
                <th>{{ 'emr.s.babysChart' | translate }}</th>
              </tr>
            </ng-template>
            <ng-template #body let-newborn>
              <tr>
                <td>{{ newborn.birthOrder }}</td>
                <td>{{ newborn.sex }}</td>
                <td>{{ newborn.outcome | emrEnum }}</td>
                <td>{{ newborn.birthWeightGrams !== null ? newborn.birthWeightGrams + ' g' : '—' }}</td>
                <td>{{ newborn.apgarAt1Minute ?? '—' }} / {{ newborn.apgarAt5Minutes ?? '—' }} / {{ newborn.apgarAt10Minutes ?? '—' }}</td>
                <td>{{ newborn.resuscitationRequired ? ('emr.s.yes' | translate) : ('emr.s.no' | translate) }}</td>
                <td>
                  @if (newborn.newbornPatientId) {
                    <a [routerLink]="['/patients', newborn.newbornPatientId]">{{ 'emr.s.openBabysChart' | translate }}</a>
                  } @else if (canWrite()) {
                    @if (linkingNewbornId() === newborn.id) {
                      <div class="labor__link">
                        <p-autocomplete
                          [inputId]="'labor-link-' + newborn.id"
                          [ariaLabel]="'emr.s.searchPatient' | translate"
                          [ngModel]="null"
                          (ngModelChange)="pickChart($event)"
                          [suggestions]="chartSuggestions()"
                          (completeMethod)="searchCharts($event)"
                          [forceSelection]="true"
                          [delay]="250"
                          [placeholder]="'emr.s.searchPatient' | translate"
                          optionLabel="label"
                          appendTo="body"
                        />
                        @if (chartToLink(); as chart) {
                          <span class="labor__meta">{{ chart.label }}</span>
                        }
                        <gl-button [loading]="linking()" [disabled]="!chartToLink() || linking()" (pressed)="linkChart(newborn.id)">
                          {{ 'emr.s.linkChart' | translate }}
                        </gl-button>
                        <gl-button variant="secondary" (pressed)="linkingNewbornId.set(null)">{{ 'emr.s.cancel' | translate }}</gl-button>
                        <a class="labor__meta" routerLink="/patients/new">{{ 'emr.s.registerBabyFirst' | translate }}</a>
                      </div>
                    } @else {
                      <gl-button variant="secondary" (pressed)="startLink(newborn.id)">{{ 'emr.s.linkChart' | translate }}</gl-button>
                    }
                  } @else {
                    —
                  }
                </td>
              </tr>
            </ng-template>
          </p-table>
        }

        <p class="labor__meta">{{ (episode.observations.length === 1 ? 'emr.s.partographEntryRecorded' : 'emr.s.partographEntriesRecorded') | translate: { count: episode.observations.length } }}</p>
      </his-emr-section>
    }
  `,
})
export class LaborDeliveryComponent implements OnInit {
  @Input({ required: true }) patientId!: string;
  @Input() activePregnancyId: string | null = null;
  @Output() changed = new EventEmitter<void>();

  private readonly pregnancyService = inject(PregnancyRecordService);
  private readonly toastService = inject(ToastService);
  private readonly translate = inject(TranslateService);
  private readonly permissionService = inject(PermissionService);
  private readonly formBuilder = inject(FormBuilder);

  protected readonly width = WIDTH;
  protected readonly height = HEIGHT;
  protected readonly pad = PAD;
  protected readonly dilTop = DIL_TOP;
  protected readonly dilBottom = DIL_BOTTOM;

  protected readonly deliveryModeOptions = DELIVERY_MODE_OPTIONS;
  protected readonly perineumOptions = PERINEUM_OPTIONS;
  protected readonly liquorOptions = LIQUOR_OPTIONS;
  protected readonly sexOptions = NEWBORN_SEX_OPTIONS;
  protected readonly outcomeOptions = BIRTH_OUTCOME_OPTIONS;
  protected readonly placentaOptions = computed(() => {
    this.translate.currentLang();
    return [
      { label: this.translate.instant('emr.s.notAssessed'), value: '' },
      { label: this.translate.instant('emr.s.placentaOptionComplete'), value: 'yes' },
      { label: this.translate.instant('emr.s.placentaOptionIncomplete'), value: 'no' },
    ];
  });

  protected readonly episodes = signal<LaborEpisode[]>([]);
  protected readonly acting = signal(false);
  protected readonly showCancelForm = signal(false);
  protected readonly showDeliveryForm = signal(false);

  protected readonly canWrite = computed(() => this.permissionService.hasPermission('emr:pregnancy:write'));

  private readonly patientService = inject(PatientService);
  /** The newborn whose chart link is being chosen; the baby is registered as a patient after delivery. */
  protected readonly linkingNewbornId = signal<string | null>(null);
  protected readonly chartSuggestions = signal<{ id: string; label: string }[]>([]);
  protected readonly chartToLink = signal<{ id: string; label: string } | null>(null);
  protected readonly linking = signal(false);
  protected readonly active = computed(() => this.episodes().find((episode) => episode.status === 'Active') ?? null);
  protected readonly pastEpisodes = computed(() => this.episodes().filter((episode) => episode.status !== 'Active'));

  protected readonly reversedObservations = computed(() => [...(this.active()?.observations ?? [])].reverse());

  protected readonly obsForm = this.formBuilder.nonNullable.group({
    observedAt: [''],
    cervicalDilationCm: [null as number | null],
    descentFifthsPalpable: [null as number | null],
    fetalHeartRate: [null as number | null],
    contractionsPerTenMinutes: [null as number | null],
    contractionDurationSeconds: [null as number | null],
    liquor: [null as string | null],
    mouldingGrade: [null as number | null],
    maternalPulse: [null as number | null],
    maternalSystolicBp: [null as number | null],
    maternalDiastolicBp: [null as number | null],
    maternalTemperatureCelsius: [null as number | null],
    notes: [''],
  });

  protected readonly cancelForm = this.formBuilder.nonNullable.group({
    reason: ['', [Validators.required, Validators.maxLength(1000)]],
  });

  protected readonly deliveryForm = this.formBuilder.nonNullable.group({
    deliveredAt: [''],
    mode: ['SpontaneousVaginal', Validators.required],
    perineum: ['Intact', Validators.required],
    placenta: [''],
    estimatedBloodLossMl: [null as number | null],
    notes: [''],
    newborns: this.formBuilder.array([this.buildNewbornGroup()]),
  });

  // -- partograph geometry --------------------------------------------------

  private readonly maxHours = computed(() => {
    const episode = this.active();

    if (!episode) {
      return 12;
    }

    const start = new Date(episode.startedAt).getTime();
    const hours = episode.observations.map((o) => (new Date(o.observedAt).getTime() - start) / 3600000);
    return Math.max(12, Math.ceil(Math.max(0, ...hours)) + 2);
  });

  protected readonly hourTicks = computed(() => {
    const max = this.maxHours();
    const step = max <= 14 ? 2 : 4;
    const ticks: { value: number; x: number }[] = [];

    for (let hour = 0; hour <= max; hour += step) {
      ticks.push({ value: hour, x: this.x(hour) });
    }

    return ticks;
  });

  protected readonly dilTicks = computed(() =>
    [0, 2, 4, 6, 8, 10].map((value) => ({ value, y: this.yDil(value) })));

  protected readonly fhrTicks = computed(() =>
    [80, 120, 160, 200].map((value) => ({ value, y: this.yFhr(value) })));

  protected readonly dilationPoints = computed(() => {
    const episode = this.active();

    if (!episode) {
      return [];
    }

    const start = new Date(episode.startedAt).getTime();

    return episode.observations
      .filter((o) => o.cervicalDilationCm !== null)
      .map((o) => ({
        id: o.id,
        at: o.observedAt,
        value: o.cervicalDilationCm as number,
        x: this.x((new Date(o.observedAt).getTime() - start) / 3600000),
        y: this.yDil(o.cervicalDilationCm as number),
      }));
  });

  protected readonly dilationPath = computed(() => {
    const points = this.dilationPoints();

    if (points.length < 2) {
      return null;
    }

    return points.map((p, i) => `${i === 0 ? 'M' : 'L'}${p.x.toFixed(1)},${p.y.toFixed(1)}`).join(' ');
  });

  protected readonly fhrPoints = computed(() => {
    const episode = this.active();

    if (!episode) {
      return [];
    }

    const start = new Date(episode.startedAt).getTime();

    return episode.observations
      .filter((o) => o.fetalHeartRate !== null)
      .map((o) => ({
        id: o.id,
        at: o.observedAt,
        value: o.fetalHeartRate as number,
        x: this.x((new Date(o.observedAt).getTime() - start) / 3600000),
        y: this.yFhr(o.fetalHeartRate as number),
      }));
  });

  protected readonly fhrPath = computed(() => {
    const points = this.fhrPoints();

    if (points.length < 2) {
      return null;
    }

    return points.map((p, i) => `${i === 0 ? 'M' : 'L'}${p.x.toFixed(1)},${p.y.toFixed(1)}`).join(' ');
  });

  /** WHO alert line: 1 cm/h from the first active-phase (≥4 cm) examination; action line 4 h later. */
  protected readonly alertPath = computed(() => {
    const episode = this.active();

    if (!episode) {
      return null;
    }

    const start = new Date(episode.startedAt).getTime();
    const firstActive = episode.observations.find((o) => o.cervicalDilationCm !== null && o.cervicalDilationCm >= 4);

    if (!firstActive) {
      return null;
    }

    const t0 = (new Date(firstActive.observedAt).getTime() - start) / 3600000;
    const line = (offset: number) =>
      `M${this.x(t0 + offset).toFixed(1)},${this.yDil(4).toFixed(1)} L${this.x(t0 + offset + 6).toFixed(1)},${this.yDil(10).toFixed(1)}`;

    return {
      alert: line(0),
      action: line(4),
      labelX: this.x(t0 + 6) + 4,
      alertLabelY: this.yDil(10) + 10,
      actionLabelY: this.yDil(10) + 22,
    };
  });

  protected readonly romX = computed(() => {
    const episode = this.active();

    if (!episode?.membranesRupturedAt) {
      return null;
    }

    const hours = (new Date(episode.membranesRupturedAt).getTime() - new Date(episode.startedAt).getTime()) / 3600000;
    return hours >= 0 && hours <= this.maxHours() ? this.x(hours) : null;
  });

  ngOnInit(): void {
    this.load();
  }

  protected toggle(which: WritableSignal<boolean>): void {
    const opening = !which();
    this.showCancelForm.set(false);
    this.showDeliveryForm.set(false);
    which.set(opening);
  }

  protected newbornGroups(): FormGroup[] {
    return (this.deliveryForm.controls.newborns.controls as FormGroup[]);
  }

  protected addNewborn(): void {
    this.deliveryForm.controls.newborns.push(this.buildNewbornGroup());
  }

  protected removeNewborn(index: number): void {
    this.deliveryForm.controls.newborns.removeAt(index);
  }

  protected startLabor(): void {
    if (!this.activePregnancyId) {
      return;
    }

    this.acting.set(true);

    this.pregnancyService.startLabor(this.activePregnancyId, null, null).subscribe({
      next: () => {
        this.toastService.success(this.translate.instant('emr.s.labourRecordOpened'));
        this.acting.set(false);
        this.load();
      },
      error: () => {
        this.toastService.error(this.translate.instant('emr.s.failedToStartLabourRecord'));
        this.acting.set(false);
      },
    });
  }

  protected recordRupture(episode: LaborEpisode): void {
    this.acting.set(true);

    this.pregnancyService.recordMembraneRupture(episode.id, null).subscribe({
      next: () => {
        this.toastService.success(this.translate.instant('emr.s.membraneRuptureRecorded'));
        this.acting.set(false);
        this.load();
      },
      error: () => {
        this.toastService.error(this.translate.instant('emr.s.failedToRecordMembraneRupture'));
        this.acting.set(false);
      },
    });
  }

  protected recordObservation(episode: LaborEpisode): void {
    const value = this.obsForm.getRawValue();
    this.acting.set(true);

    this.pregnancyService
      .recordObservation(episode.id, {
        observedAt: value.observedAt ? new Date(value.observedAt).toISOString() : null,
        cervicalDilationCm: value.cervicalDilationCm,
        descentFifthsPalpable: value.descentFifthsPalpable,
        fetalHeartRate: value.fetalHeartRate,
        contractionsPerTenMinutes: value.contractionsPerTenMinutes,
        contractionDurationSeconds: value.contractionDurationSeconds,
        liquor: value.liquor,
        mouldingGrade: value.mouldingGrade,
        maternalPulse: value.maternalPulse,
        maternalSystolicBp: value.maternalSystolicBp,
        maternalDiastolicBp: value.maternalDiastolicBp,
        maternalTemperatureCelsius: value.maternalTemperatureCelsius,
        notes: value.notes || null,
      })
      .subscribe({
        next: () => {
          this.toastService.success(this.translate.instant('emr.s.examinationRecorded'));
          this.obsForm.reset({ observedAt: '', notes: '' });
          this.acting.set(false);
          this.load();
        },
        error: (error) => {
          this.toastService.error(error?.error?.detail ?? this.translate.instant('emr.s.failedToRecordExamination'));
          this.acting.set(false);
        },
      });
  }

  protected cancelLabor(episode: LaborEpisode): void {
    if (this.cancelForm.invalid) {
      return;
    }

    this.acting.set(true);

    this.pregnancyService.cancelLabor(episode.id, this.cancelForm.getRawValue().reason).subscribe({
      next: () => {
        this.toastService.success(this.translate.instant('emr.s.labourRecordCancelled'));
        this.acting.set(false);
        this.showCancelForm.set(false);
        this.load();
        this.changed.emit();
      },
      error: () => {
        this.toastService.error(this.translate.instant('emr.s.failedToCancelLabourRecord'));
        this.acting.set(false);
      },
    });
  }

  protected recordDelivery(episode: LaborEpisode): void {
    if (this.deliveryForm.invalid) {
      return;
    }

    const value = this.deliveryForm.getRawValue();
    this.acting.set(true);

    this.pregnancyService
      .recordDelivery(episode.id, {
        deliveredAt: value.deliveredAt ? new Date(value.deliveredAt).toISOString() : null,
        mode: value.mode,
        perineum: value.perineum,
        placentaComplete: value.placenta === '' ? null : value.placenta === 'yes',
        estimatedBloodLossMl: value.estimatedBloodLossMl,
        notes: value.notes || null,
        newborns: value.newborns.map((newborn) => ({
          sex: newborn.sex,
          outcome: newborn.outcome,
          birthWeightGrams: newborn.birthWeightGrams,
          apgarAt1Minute: newborn.apgarAt1Minute,
          apgarAt5Minutes: newborn.apgarAt5Minutes,
          apgarAt10Minutes: newborn.apgarAt10Minutes,
          resuscitationRequired: newborn.resuscitationRequired,
          notes: newborn.notes || null,
        })),
      })
      .subscribe({
        next: () => {
          this.toastService.success(this.translate.instant('emr.s.deliveryRecordedConcluded'));
          this.acting.set(false);
          this.showDeliveryForm.set(false);
          this.load();
          this.changed.emit();
        },
        error: (error) => {
          this.toastService.error(error?.error?.detail ?? this.translate.instant('emr.s.failedToRecordDelivery'));
          this.acting.set(false);
        },
      });
  }

  private buildNewbornGroup() {
    return this.formBuilder.nonNullable.group({
      sex: ['Female', Validators.required],
      outcome: ['LiveBirth', Validators.required],
      birthWeightGrams: [null as number | null],
      apgarAt1Minute: [null as number | null],
      apgarAt5Minutes: [null as number | null],
      apgarAt10Minutes: [null as number | null],
      resuscitationRequired: [false],
      notes: [''],
    });
  }

  private x(hours: number): number {
    return PAD + ((WIDTH - PAD - 14) * hours) / this.maxHours();
  }

  private yDil(cm: number): number {
    return DIL_BOTTOM - ((DIL_BOTTOM - DIL_TOP) * cm) / 10;
  }

  private yFhr(bpm: number): number {
    const min = 60;
    const max = 220;
    const clamped = Math.min(max, Math.max(min, bpm));
    return FHR_BOTTOM - ((FHR_BOTTOM - FHR_TOP) * (clamped - min)) / (max - min);
  }

  protected startLink(newbornId: string): void {
    this.chartToLink.set(null);
    this.chartSuggestions.set([]);
    this.linkingNewbornId.set(newbornId);
  }

  protected searchCharts(event: AutoCompleteCompleteEvent): void {
    const term = event.query.trim();
    if (term.length < 2) {
      this.chartSuggestions.set([]);
      return;
    }
    this.patientService.search(term, null, 10).subscribe({
      next: (page) =>
        this.chartSuggestions.set(
          page.items
            // The mother's own chart is never the baby's.
            .filter((p: PatientSearchResult) => p.id !== this.patientId)
            .map((p: PatientSearchResult) => ({ id: p.id, label: `${p.firstName} ${p.lastName} · ${p.mrn} · ${p.dateOfBirth}` })),
        ),
      error: () => this.chartSuggestions.set([]),
    });
  }

  protected pickChart(value: { id: string; label: string } | string | null): void {
    // forceSelection still streams keystrokes through ngModel; only a real selection counts.
    if (value && typeof value !== 'string') {
      this.chartToLink.set(value);
    }
  }

  protected linkChart(newbornId: string): void {
    const chart = this.chartToLink();
    if (!chart || this.linking()) {
      return;
    }
    this.linking.set(true);
    this.pregnancyService.linkNewbornChart(newbornId, chart.id).subscribe({
      next: () => {
        this.linking.set(false);
        this.linkingNewbornId.set(null);
        this.toastService.success(this.translate.instant('emr.s.newbornChartLinked'));
        this.load();
      },
      error: (error: { message?: string }) => {
        this.linking.set(false);
        this.toastService.error(error?.message || this.translate.instant('emr.s.actionFailed'));
      },
    });
  }

  private load(): void {
    this.pregnancyService.laborWorkspace(this.patientId).subscribe({
      next: (episodes) => this.episodes.set(episodes),
      error: () => this.toastService.error(this.translate.instant('emr.s.failedToLoadLabourWorkspace')),
    });
  }
}
