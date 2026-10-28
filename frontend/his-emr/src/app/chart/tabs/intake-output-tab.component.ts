import { TranslatePipe, TranslateService } from '@ngx-translate/core';
import { ChangeDetectionStrategy, Component, Input, OnInit, computed, inject, signal } from '@angular/core';
import { forkJoin } from 'rxjs';
import { FormsModule } from '@angular/forms';
import { InputTextModule } from 'primeng/inputtext';
import { TableModule } from 'primeng/table';
import { ButtonComponent, PermissionService, ToastService } from '@greenland/his-shared';
import type { FieldDefinition, FieldOption, FormDefinition } from '@greenland/forms';
import { DynamicFormComponent, FieldRegistryService, buildFormGroup, registerDefaultFields, trackFormInstanceState } from '@greenland/forms';
import {
  INTAKE_CATEGORY_OPTIONS,
  IntakeOutputRecord,
  IntakeOutputTotals,
  IntakeOutputType,
  OUTPUT_CATEGORY_OPTIONS,
} from '../../intake-output-records/intake-output-record.models';
import { IntakeOutputRecordService } from '../../intake-output-records/intake-output-record.service';
import { Encounter } from '../../encounters/encounter.models';
import { EncounterService } from '../../encounters/encounter.service';
import { ClinicalLookupComponent } from '../../clinical-reference/clinical-lookup.component';
import { ClinicalLookupItem, ClinicalLookupSource } from '../../clinical-reference/clinical-reference.service';
import { SectionCardComponent } from '../../shared/section-card.component';
import { EmptyStateComponent } from '../../shared/empty-state.component';
import { EmrEnumPipe, enumLabel } from '../../shared/enum-label';
import { EmrWhenPipe, localDay } from '../../shared/local-time';

interface ShiftTotals {
  label: string;
  intakeMl: number;
  outputMl: number;
  netMl: number;
}

/** Standard three-shift hospital day; records are bucketed by the hour they were recorded. */
const SHIFTS: { label: string; startHour: number; endHour: number }[] = [
  { label: 'emr.s.shiftNightRange', startHour: 23, endHour: 7 },
  { label: 'emr.s.shiftDayRange', startHour: 7, endHour: 15 },
  { label: 'emr.s.shiftEveningRange', startHour: 15, endHour: 23 },
];

/**
 * The [from, to) hour ranges of a shift inside one calendar day. The night shift wraps midnight, so
 * within a day it is two pieces -- the same bucketing the day view has always used.
 */
function shiftRanges(shift: { startHour: number; endHour: number }): [number, number][] {
  return shift.startHour < shift.endHour ? [[shift.startHour, shift.endHour]] : [[0, shift.endHour], [shift.startHour, 24]];
}

/** The instant a local hour of a local calendar day starts, as ISO (hour 24 = next midnight). */
function localInstant(dateKey: string, hour: number): string {
  const [year, month, day] = dateKey.split('-').map(Number);
  return new Date(year, month - 1, day, hour).toISOString();
}

function localDate(value: string): string {
  const date = new Date(value);
  return new Date(date.getTime() - date.getTimezoneOffset() * 60_000).toISOString().slice(0, 10);
}

/**
 * Screen 29 -- fluid balance. The number that matters is the net balance, so it leads, for one day
 * at a time and broken down by shift, which is how a balance chart is actually read at handover
 * (spec §35). The record list below is the audit of how those totals were reached.
 */
@Component({
  selector: 'his-emr-intake-output-tab',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [EmrWhenPipe, EmrEnumPipe, TranslatePipe,
    InputTextModule,
    DynamicFormComponent,
    FormsModule,
    ButtonComponent,
    TableModule,
    ClinicalLookupComponent,
    SectionCardComponent,
    EmptyStateComponent,
  ],
  template: `
    <div class="intake-output-tab">
      <his-emr-section [heading]="'emr.s.fluidBalance' | translate" [subtitle]="selectedDateLabel()">
        <div section-actions class="intake-output-tab__day-controls">
          <gl-button variant="secondary" (pressed)="shiftDay(-1)">{{ 'emr.s.previousDay' | translate }}</gl-button>
          <input pInputText type="date" [ngModel]="selectedDate()" (ngModelChange)="onDateChange($event)" />
          <gl-button variant="secondary" (pressed)="shiftDay(1)">{{ 'emr.s.nextDay' | translate }}</gl-button>
          @if (canWrite()) {
            <gl-button variant="secondary" (pressed)="formOpen.set(!formOpen())">
              {{ formOpen() ? ('emr.s.cancel' | translate) : ('emr.s.record' | translate) }}
            </gl-button>
          }
        </div>

        @if (formOpen()) {
          @if (encounters().length === 0) {
            <p class="intake-output-tab__gap-notice">
              {{ 'emr.s.fluidBalanceIsRecordedAgainstAnEncounterOpen' | translate }}
            </p>
          } @else {
            <form class="intake-output-tab__inline-form" (ngSubmit)="record()">
              <his-emr-clinical-lookup
                [source]="categorySource"
                [label]="'emr.s.categoryCatalog' | translate"
                [item]="categoryItem()"
                (itemChange)="categoryItem.set($event)"
              />

              <pf-dynamic-form [definition]="formDefinition()" [form]="form" />

              <gl-button [loading]="recording()" [disabled]="!formState.valid()" (pressed)="record()">{{ 'emr.s.record' | translate }}</gl-button>
            </form>
          }
        }

        <div class="intake-output-tab__balance">
          <div class="intake-output-tab__balance-metric">
            <span class="intake-output-tab__balance-label">{{ 'emr.s.intake' | translate }}</span>
            <span class="intake-output-tab__balance-value">{{ dayTotals().intakeMl }} mL</span>
          </div>
          <div class="intake-output-tab__balance-metric">
            <span class="intake-output-tab__balance-label">{{ 'emr.s.output' | translate }}</span>
            <span class="intake-output-tab__balance-value">{{ dayTotals().outputMl }} mL</span>
          </div>
          <div
            class="intake-output-tab__balance-metric intake-output-tab__balance-metric--net"
            [class.intake-output-tab__balance-metric--positive]="dayTotals().netMl > 0"
            [class.intake-output-tab__balance-metric--negative]="dayTotals().netMl < 0"
          >
            <span class="intake-output-tab__balance-label">{{ 'emr.s.netBalance' | translate }}</span>
            <span class="intake-output-tab__balance-value">
              {{ dayTotals().netMl > 0 ? '+' : '' }}{{ dayTotals().netMl }} mL
            </span>
          </div>
        </div>

        <p-table [value]="shiftTotals()" styleClass="gl-dense">
          <ng-template #header>
            <tr>
              <th>{{ 'emr.s.shift' | translate }}</th>
              <th>{{ 'emr.s.intakeMl' | translate }}</th>
              <th>{{ 'emr.s.outputMl' | translate }}</th>
              <th>{{ 'emr.s.netMl' | translate }}</th>
            </tr>
          </ng-template>
          <ng-template #body let-shift>
            <tr>
              <td>{{ shift.label | translate }}</td>
              <td class="gl-numeric">{{ shift.intakeMl }}</td>
              <td class="gl-numeric">{{ shift.outputMl }}</td>
              <td class="gl-numeric">{{ shift.netMl > 0 ? '+' : '' }}{{ shift.netMl }}</td>
            </tr>
          </ng-template>
        </p-table>
      </his-emr-section>

      <his-emr-section [heading]="'emr.s.recordsForThisDay' | translate" [count]="dayRecords().length">
        @if (loading() && records().length === 0) {
          <p class="intake-output-tab__meta">{{ 'emr.s.loadingFluidBalanceRecords' | translate }}</p>
        } @else if (dayRecords().length === 0) {
          <his-emr-empty
            [message]="'emr.s.noIntakeOrOutputRecordedForThisDay' | translate"
            [actionLabel]="canWrite() && !formOpen() ? ('emr.s.record' | translate) : null"
            (action)="formOpen.set(true)"
          />
        } @else {
          <p-table [value]="dayRecords()" styleClass="gl-dense">
            <ng-template #header>
              <tr>
                <th>{{ 'emr.s.time' | translate }}</th>
                <th>{{ 'emr.s.type' | translate }}</th>
                <th>{{ 'emr.s.category' | translate }}</th>
                <th>{{ 'emr.s.amountMl' | translate }}</th>
                <th>{{ 'emr.s.notes' | translate }}</th>
              </tr>
            </ng-template>
            <ng-template #body let-record>
              <tr>
                <td>{{ record.recordedAt | emrWhen: 'time' }}</td>
                <td>{{ record.type | emrEnum }}</td>
                <td>{{ record.category | emrEnum }}</td>
                <td class="gl-numeric">{{ record.amountMl }}</td>
                <td>{{ record.notes ?? '—' }}</td>
              </tr>
            </ng-template>
          </p-table>
        }
        @if (hasMore()) {
          <gl-button variant="secondary" [loading]="loading()" (pressed)="loadMore()">{{ 'emr.s.loadOlderRecords' | translate }}</gl-button>
        }
      </his-emr-section>
    </div>
  `,
})
export class IntakeOutputTabComponent implements OnInit {
  @Input({ required: true }) patientId!: string;

  private readonly recordService = inject(IntakeOutputRecordService);
  private readonly encounterService = inject(EncounterService);
  private readonly toastService = inject(ToastService);
  private readonly translate = inject(TranslateService);
  private readonly permissionService = inject(PermissionService);

  protected readonly records = signal<IntakeOutputRecord[]>([]);
  protected readonly encounters = signal<Encounter[]>([]);
  protected readonly loading = signal(false);
  protected readonly recording = signal(false);
  protected readonly hasMore = signal(false);
  protected readonly formOpen = signal(false);
  protected readonly selectedDate = signal(localDate(new Date().toISOString()));
  protected readonly totals = signal<IntakeOutputTotals | null>(null);

  protected readonly canWrite = computed(() => this.permissionService.hasPermission('emr:intake-output:write'));

  protected readonly typeOptions: IntakeOutputType[] = ['Intake', 'Output'];

  protected readonly selectedDateLabel = computed(() => {
    const today = localDate(new Date().toISOString());
    this.translate.currentLang();
    return this.selectedDate() === today ? this.translate.instant('emr.s.dateToday', { date: this.selectedDate() }) : this.selectedDate();
  });

  protected readonly dayRecords = computed(() =>
    this.records()
      .filter((record) => localDate(record.recordedAt) === this.selectedDate())
      .sort((a, b) => a.recordedAt.localeCompare(b.recordedAt)),
  );

  /**
   * The balance comes from the server for the whole day. Summing the loaded records instead only
   * counted the first page (20 entries), so an hourly-charted patient's day -- and any earlier day --
   * showed a net balance short of the truth. The record list below stays paginated.
   */
  private readonly serverTotals = signal<{ date: string; day: ShiftTotals; shifts: ShiftTotals[] } | null>(null);

  protected readonly dayTotals = computed<ShiftTotals>(() => {
    const server = this.serverTotals();
    return server && server.date === this.selectedDate() ? server.day : this.sum(this.dayRecords(), 'Day total');
  });

  protected readonly shiftTotals = computed<ShiftTotals[]>(() => {
    const server = this.serverTotals();
    return server && server.date === this.selectedDate() ? server.shifts : this.clientShiftTotals();
  });

  private readonly clientShiftTotals = computed<ShiftTotals[]>(() =>
    SHIFTS.map((shift) =>
      this.sum(
        this.dayRecords().filter((record) => {
          const hour = new Date(record.recordedAt).getHours();
          return shift.startHour < shift.endHour
            ? hour >= shift.startHour && hour < shift.endHour
            : hour >= shift.startHour || hour < shift.endHour;
        }),
        shift.label,
      ),
    ),
  );

  protected readonly encounterOptions = computed(() => {
    this.translate.currentLang();
    return this.encounters().map((encounter) => ({
      label:
        encounter.status === 'InProgress'
          ? this.translate.instant('emr.s.encounterOptionOpen', { date: localDay(encounter.startedAt), reason: encounter.reason })
          : `${localDay(encounter.startedAt)} — ${encounter.reason}`,
      value: encounter.id,
    }));
  });

  protected readonly encounterFieldOptions = computed<readonly FieldOption[]>(() =>
    this.encounterOptions().map((option) => ({ id: option.value, label: option.label })),
  );

  protected readonly typeFieldOptions = computed<readonly FieldOption[]>(() => {
    this.translate.currentLang();
    return this.typeOptions.map((type) => ({ id: type, label: enumLabel(this.translate, type) }));
  });

  protected readonly categoryOptions = signal<string[]>(INTAKE_CATEGORY_OPTIONS);
  protected readonly categoryFieldOptions = computed<readonly FieldOption[]>(() => {
    this.translate.currentLang();
    return this.categoryOptions().map((category) => ({ id: category, label: enumLabel(this.translate, category) }));
  });
  protected readonly categorySource: ClinicalLookupSource = { kind: 'catalog', catalog: 'io-category' };
  protected readonly categoryItem = signal<ClinicalLookupItem | null>(null);

  private nextCursor: string | null = null;

  private static readonly FORM_FIELDS: readonly FieldDefinition[] = [
    { key: 'encounterId', fieldType: 'select', required: true },
    { key: 'type', fieldType: 'select', required: true },
    { key: 'category', fieldType: 'select', required: true },
    { key: 'amountMl', fieldType: 'number', required: true },
    { key: 'notes', fieldType: 'text' },
  ];

  protected readonly form = buildFormGroup(
    { id: 'intake-output-record', fields: IntakeOutputTabComponent.FORM_FIELDS },
    { type: 'Intake' as IntakeOutputType, category: 'Oral', amountMl: 0 },
  );
  protected readonly formState = trackFormInstanceState(this.form);

  protected readonly formDefinition = computed<FormDefinition>(() => {
    this.translate.currentLang();

    const fieldsByKey: Record<string, FieldDefinition> = {
      encounterId: { ...IntakeOutputTabComponent.FORM_FIELDS[0], label: this.translate.instant('emr.s.encounter'), props: { options: this.encounterFieldOptions(), placeholder: this.translate.instant('emr.s.selectEncounter') } },
      type: { ...IntakeOutputTabComponent.FORM_FIELDS[1], label: this.translate.instant('emr.s.type'), props: { options: this.typeFieldOptions() } },
      category: { ...IntakeOutputTabComponent.FORM_FIELDS[2], label: this.translate.instant('emr.s.categoryOther'), props: { options: this.categoryFieldOptions() } },
      amountMl: { ...IntakeOutputTabComponent.FORM_FIELDS[3], label: this.translate.instant('emr.s.amountMl') },
      notes: { ...IntakeOutputTabComponent.FORM_FIELDS[4], label: this.translate.instant('emr.s.notes') },
    };

    const keys = this.categoryItem()
      ? ['encounterId', 'type', 'amountMl', 'notes']
      : ['encounterId', 'type', 'category', 'amountMl', 'notes'];

    return { id: 'intake-output-record', fields: keys.map((key) => fieldsByKey[key]) };
  });

  constructor() {
    registerDefaultFields(inject(FieldRegistryService));

    this.form.controls['type'].valueChanges.subscribe(() => this.onTypeChange());
  }

  ngOnInit(): void {
    this.load(true);
    this.loadTotals();

    this.encounterService.listForPatient(this.patientId, null, 50).subscribe((page) => {
      const encounters = [...page.items];
      this.encounters.set(encounters);

      const openEncounter = encounters.find((encounter) => encounter.status === 'InProgress');

      if (openEncounter && !this.form.getRawValue().encounterId) {
        this.form.patchValue({ encounterId: openEncounter.id });
      }
    });
  }

  protected shiftDay(days: number): void {
    const date = new Date(`${this.selectedDate()}T00:00:00`);
    date.setDate(date.getDate() + days);
    this.selectedDate.set(localDate(date.toISOString()));
    this.loadTotals();
  }

  protected onDateChange(value: string): void {
    if (value) {
      this.selectedDate.set(value);
      this.loadTotals();
    }
  }

  protected loadMore(): void {
    this.load(false);
  }

  protected onTypeChange(): void {
    const type = this.form.controls['type'].value;
    const options = type === 'Intake' ? INTAKE_CATEGORY_OPTIONS : OUTPUT_CATEGORY_OPTIONS;
    this.categoryOptions.set(options);
    this.form.controls['category'].setValue(options[0]);
  }

  protected record(): void {
    if (this.form.invalid) {
      return;
    }

    const value = this.form.getRawValue();

    if (!value.encounterId) {
      return;
    }

    this.recording.set(true);

    this.recordService
      .record({
        patientId: this.patientId,
        encounterId: value.encounterId,
        type: value.type,
        category: this.categoryItem() ? null : value.category,
        categoryItemId: this.categoryItem()?.id ?? null,
        amountMl: value.amountMl,
        notes: value.notes || null,
      })
      .subscribe({
        next: () => {
          this.toastService.success(this.translate.instant('emr.s.intakeOutputRecorded'));
          this.categoryItem.set(null);
          this.form.reset({ encounterId: value.encounterId, type: value.type, category: value.category, amountMl: 0, notes: '' });
          this.recording.set(false);
          this.load(true);
          this.loadTotals();
        },
        error: () => {
          this.toastService.error(this.translate.instant('emr.s.failedToRecordIntakeOutputNothingSaved'));
          this.recording.set(false);
        },
      });
  }

  private sum(records: IntakeOutputRecord[], label: string): ShiftTotals {
    const intakeMl = records.filter((record) => record.type === 'Intake').reduce((total, record) => total + record.amountMl, 0);
    const outputMl = records.filter((record) => record.type === 'Output').reduce((total, record) => total + record.amountMl, 0);
    return { label, intakeMl, outputMl, netMl: intakeMl - outputMl };
  }

  private loadTotals(): void {
    const date = this.selectedDate();
    const range = (fromHour: number, toHour: number) =>
      this.recordService.getTotals(this.patientId, localInstant(date, fromHour), localInstant(date, toHour));

    forkJoin({
      day: range(0, 24),
      shifts: forkJoin(SHIFTS.map((shift) => forkJoin(shiftRanges(shift).map(([from, to]) => range(from, to))))),
    }).subscribe({
      next: ({ day, shifts }) => {
        if (date !== this.selectedDate()) {
          return;
        }
        this.serverTotals.set({
          date,
          day: this.fromServer('Day total', [day]),
          shifts: SHIFTS.map((shift, index) => this.fromServer(shift.label, shifts[index])),
        });
      },
      // The client-side sum stays on screen; it is exact whenever the day fits in the loaded page.
      error: () => this.serverTotals.set(null),
    });
  }

  private fromServer(label: string, parts: IntakeOutputTotals[]): ShiftTotals {
    const intakeMl = parts.reduce((total, part) => total + part.totalIntakeMl, 0);
    const outputMl = parts.reduce((total, part) => total + part.totalOutputMl, 0);
    return { label, intakeMl, outputMl, netMl: intakeMl - outputMl };
  }

  private load(reset: boolean): void {
    if (reset) {
      this.nextCursor = null;
      this.records.set([]);
    }

    this.loading.set(true);

    this.recordService.listForPatient(this.patientId, this.nextCursor).subscribe({
      next: (page) => {
        this.records.update((current) => [...current, ...page.items]);
        this.nextCursor = page.nextCursor;
        this.hasMore.set(page.hasMore);
        this.loading.set(false);
      },
      error: () => {
        this.toastService.error(this.translate.instant('emr.s.failedToLoadIntakeOutputRecords'));
        this.loading.set(false);
      },
    });
  }
}
