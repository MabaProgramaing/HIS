import { TranslatePipe, TranslateService } from '@ngx-translate/core';
import { ChangeDetectionStrategy, Component, Input, OnInit, computed, inject, output, signal } from '@angular/core';
import { TableModule } from 'primeng/table';
import { ButtonComponent, PermissionService, ToastService } from '@greenland/his-shared';
import {
  ENCOUNTER_DISPOSITION_OPTIONS,
  ENCOUNTER_TYPE_OPTIONS,
  Encounter,
  EncounterDispositionType,
  EncounterType,
} from '../../encounters/encounter.models';
import { EncounterService } from '../../encounters/encounter.service';
import { ClinicalLookupComponent } from '../../clinical-reference/clinical-lookup.component';
import { ClinicalLookupItem, ClinicalLookupSource, ClinicalReferenceService } from '../../clinical-reference/clinical-reference.service';
import { defaultDepartment, defaultFacility } from '../../encounters/encounter-defaults';
import { SectionCardComponent } from '../../shared/section-card.component';
import { StatusBadgeComponent } from '../../shared/status-badge.component';
import { EmptyStateComponent } from '../../shared/empty-state.component';
import { EmrWhenPipe } from '../../shared/local-time';
import { OutcomeInstrumentEntry, OutcomeMeasure, bandByCode, bilingual } from '../../outcome-measures/outcome-measure.models';
import { OutcomeMeasureService } from '../../outcome-measures/outcome-measure.service';
import type { FieldDefinition, FieldOption, FormDefinition } from '@greenland/forms';
import { DynamicFormComponent, FieldRegistryService, buildFormGroup, registerDefaultFields, trackFormInstanceState } from '@greenland/forms';

/**
 * Screen 06 -- the encounter history. The encounter the patient is in right now is a different
 * thing from the twenty they had before, so it gets its own panel with its full context and its
 * actions; the rest is a dense history table (spec §15, §79).
 */
@Component({
  selector: 'his-emr-encounters-tab',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [EmrWhenPipe, TranslatePipe,
    DynamicFormComponent,
    ButtonComponent,
    TableModule,
    ClinicalLookupComponent,
    SectionCardComponent,
    StatusBadgeComponent,
    EmptyStateComponent,
  ],
  template: `
    <div class="encounters-tab">
      <his-emr-section [heading]="'emr.s.currentEncounter' | translate">
        @if (canWrite()) {
          <gl-button section-actions variant="secondary" (pressed)="formOpen.set(!formOpen())">
            {{ formOpen() ? ('emr.s.cancel' | translate) : ('emr.s.openEncounter2' | translate) }}
          </gl-button>
        }

        @if (formOpen()) {
          <form class="encounters-tab__inline-form" (ngSubmit)="openEncounter()">
            <pf-dynamic-form [definition]="encounterTypeDefinition()" [form]="form" />
            <his-emr-clinical-lookup
              [source]="departmentSource"
              [label]="'emr.s.department' | translate"
              [item]="department()"
              (itemChange)="changeDepartment($event)"
            />
            @if (reasonSource(); as source) {
              <his-emr-clinical-lookup
                [source]="source"
                [label]="'emr.s.reason' | translate"
                [required]="true"
                [item]="reason()"
                (itemChange)="reason.set($event)"
              />
            } @else {
              <p class="encounters-tab__meta">{{ 'emr.s.chooseDepartmentFirst' | translate }}</p>
            }
            @if (facilityMissing()) {
              <p class="encounters-tab__meta">{{ 'emr.s.facilityNotConfigured' | translate }}</p>
            }
            <pf-dynamic-form [definition]="chiefComplaintDefinition()" [form]="form" />
            <gl-button [loading]="opening()" [disabled]="!canOpen()" (pressed)="openEncounter()">{{ 'emr.s.openEncounter' | translate }}</gl-button>
          </form>
        }

        @if (loading() && encounters().length === 0) {
          <p class="encounters-tab__meta">{{ 'emr.s.loadingEncounters' | translate }}</p>
        } @else if (openEncounters().length === 0) {
          <his-emr-empty
            [message]="'emr.s.noOpenEncounter' | translate"
            [hint]="'emr.s.encounterEmptyHint' | translate"
            [actionLabel]="canWrite() && !formOpen() ? ('emr.s.openEncounter2' | translate) : null"
            (action)="formOpen.set(true)"
          />
        } @else {
          @for (encounter of openEncounters(); track encounter.id) {
            <div class="encounters-tab__current">
              <div class="encounters-tab__current-head">
                <span class="encounters-tab__name">{{ 'emr.s.encounterType' + encounter.encounterType | translate }} — {{ encounter.reason }}</span>
                <his-emr-status-badge [value]="encounter.status" />
              </div>
              <dl class="encounters-tab__detail">
                <div><dt>{{ 'emr.s.started' | translate }}</dt><dd>{{ encounter.startedAt | emrWhen }}</dd></div>
                <div><dt>{{ 'emr.s.facility' | translate }}</dt><dd>{{ encounter.facility }}</dd></div>
                <div><dt>{{ 'emr.s.department' | translate }}</dt><dd>{{ encounter.department || '—' }}</dd></div>
                <div><dt>{{ 'emr.s.provider' | translate }}</dt><dd>{{ encounter.providerName || '—' }}</dd></div>
                <div><dt>{{ 'emr.s.location' | translate }}</dt><dd>{{ encounter.location || '—' }}</dd></div>
                <div><dt>{{ 'emr.s.chiefComplaint2' | translate }}</dt><dd>{{ encounter.chiefComplaint || '—' }}</dd></div>
              </dl>
              @if (canReadOutcomes()) {
                <div class="encounters-tab__outcomes">
                  <span class="encounters-tab__meta">{{ 'emr.om.inThisVisit' | translate }}</span>
                  <div class="encounters-tab__measures">
                    @for (chip of measuresFor(encounter.id); track chip.id) {
                      <span class="encounters-tab__measure" [title]="chip.band">{{ chip.label }}</span>
                    } @empty {
                      <span class="encounters-tab__meta">{{ 'emr.om.noneInVisit' | translate }}</span>
                    }
                    <button type="button" class="pf-link" (click)="openTab.emit('outcomeMeasures')">{{ 'emr.om.openOutcomes' | translate }}</button>
                  </div>
                </div>
              }
              @if (canWrite()) {
                <div class="encounters-tab__actions">
                  <gl-button variant="secondary" (pressed)="complete(encounter)">{{ 'emr.s.complete' | translate }}</gl-button>
                  @if (encounter.encounterType === 'Inpatient') {
                    <gl-button variant="secondary" (pressed)="openTransferForm(encounter)">{{ 'emr.s.transfer' | translate }}</gl-button>
                  }
                  <gl-button variant="danger" (pressed)="openCancelForm(encounter)">{{ 'emr.s.cancel' | translate }}</gl-button>
                </div>
              }
            </div>
          }
        }
      </his-emr-section>

      <his-emr-section [heading]="'emr.s.encounterHistory' | translate" [count]="pastEncounters().length">
        @if (pastEncounters().length === 0) {
          <his-emr-empty [message]="'emr.s.noPreviousEncountersRecorded' | translate" />
        } @else {
          <p-table [value]="pastEncounters()" styleClass="gl-dense">
            <ng-template #header>
              <tr>
                <th>{{ 'emr.s.date' | translate }}</th>
                <th>{{ 'emr.s.type' | translate }}</th>
                <th>{{ 'emr.s.department' | translate }}</th>
                <th>{{ 'emr.s.provider' | translate }}</th>
                <th>{{ 'emr.s.reason' | translate }}</th>
                <th>{{ 'emr.s.chiefComplaint2' | translate }}</th>
                <th>{{ 'emr.s.disposition' | translate }}</th>
                @if (canReadOutcomes()) {
                  <th>{{ 'emr.om.outcomeMeasures' | translate }}</th>
                }
                <th>{{ 'emr.s.status' | translate }}</th>
              </tr>
            </ng-template>
            <ng-template #body let-encounter>
              <tr class="gl-row--inactive">
                <td>{{ encounter.startedAt | emrWhen: 'date' }}</td>
                <td>{{ 'emr.s.encounterType' + encounter.encounterType | translate }}</td>
                <td>{{ encounter.department || '—' }}</td>
                <td>{{ encounter.providerName || '—' }}</td>
                <td>{{ encounter.reason }}</td>
                <td>{{ encounter.chiefComplaint || '—' }}</td>
                <td>{{ encounter.disposition ? dispositionLabel(encounter.disposition) : '—' }}</td>
                @if (canReadOutcomes()) {
                  <td>
                    <div class="encounters-tab__measures">
                      @for (chip of measuresFor(encounter.id); track chip.id) {
                        <span class="encounters-tab__measure" [title]="chip.band">{{ chip.label }}</span>
                      } @empty {
                        —
                      }
                    </div>
                  </td>
                }
                <td><his-emr-status-badge [value]="encounter.status" /></td>
              </tr>
            </ng-template>
          </p-table>
          @if (hasMore()) {
            <gl-button variant="secondary" [loading]="loading()" (pressed)="loadMore()">{{ 'emr.s.loadOlderEncounters' | translate }}</gl-button>
          }
        }
      </his-emr-section>

      @if (cancellingEncounter(); as encounter) {
        <his-emr-section [heading]="'emr.s.cancelEncounterHeading' | translate: { reason: encounter.reason }">
          <form class="encounters-tab__inline-form" (ngSubmit)="submitCancel(encounter.id)">
            <his-emr-clinical-lookup
              [source]="cancelReasonSource"
              [label]="'emr.s.reason' | translate"
              [required]="true"
              [item]="cancelReasonItem()"
              (itemChange)="cancelReasonItem.set($event)"
            />
            <pf-dynamic-form [definition]="cancelFieldDefinition()" [form]="cancelForm" />
            <gl-button variant="danger" [loading]="cancelling()" [disabled]="!canCancel()" (pressed)="submitCancel(encounter.id)">{{ 'emr.s.cancelEncounter' | translate }}</gl-button>
            <gl-button variant="secondary" (pressed)="cancellingEncounter.set(null)">{{ 'emr.s.keepEncounter' | translate }}</gl-button>
          </form>
        </his-emr-section>
      }

      @if (transferringEncounter(); as encounter) {
        <his-emr-section
          [heading]="'emr.s.transferEncounter' | translate"
          [subtitle]="(encounter.department || ('emr.s.unassigned' | translate)) + ' / ' + (encounter.location || ('emr.s.unassigned' | translate))"
        >
          <form class="encounters-tab__inline-form" (ngSubmit)="submitTransfer(encounter.id)">
            <pf-dynamic-form [definition]="transferFormDefinition()" [form]="transferForm" />
            <gl-button [loading]="transferring()" [disabled]="!transferFormState.valid()" (pressed)="submitTransfer(encounter.id)">{{ 'emr.s.transfer' | translate }}</gl-button>
            <gl-button variant="secondary" (pressed)="transferringEncounter.set(null)">{{ 'emr.s.cancel' | translate }}</gl-button>
          </form>
        </his-emr-section>
      }

      @if (completingEncounter(); as encounter) {
        <his-emr-section [heading]="'emr.s.completeEncounterHeading' | translate: { reason: encounter.reason }">
          <form class="encounters-tab__inline-form" (ngSubmit)="submitComplete(encounter.id)">
            <pf-dynamic-form [definition]="completeFormDefinition()" [form]="completeForm" />
            <gl-button [loading]="completing()" (pressed)="submitComplete(encounter.id)">{{ 'emr.s.completeEncounter' | translate }}</gl-button>
            <gl-button variant="secondary" (pressed)="completingEncounter.set(null)">{{ 'emr.s.cancel' | translate }}</gl-button>
          </form>
        </his-emr-section>
      }
    </div>
  `,
})
export class EncountersTabComponent implements OnInit {
  @Input({ required: true }) patientId!: string;

  private readonly encounterService = inject(EncounterService);
  private readonly outcomeMeasureService = inject(OutcomeMeasureService);
  private readonly referenceService = inject(ClinicalReferenceService);

  /** Asks the chart to open another tab (the outcome measures tab). */
  readonly openTab = output<string>();

  protected readonly canReadOutcomes = computed(() => this.permissionService.hasPermission('emr:outcome-measures:read'));
  private readonly outcomeInstruments = signal<OutcomeInstrumentEntry[]>([]);
  private readonly outcomeMeasures = signal<OutcomeMeasure[]>([]);

  /** The outcome measures taken in each visit ("Berg 42 / 56"), entered-in-error ones left out. */
  private readonly measuresByVisit = computed(() => {
    const arabic = this.translate.currentLang() === 'ar';
    const byVisit = new Map<string, { id: string; label: string; band: string }[]>();
    for (const measure of this.outcomeMeasures()) {
      const instrument = this.outcomeInstruments().find((e) => e.definition.code === measure.instrumentCode)?.definition;
      if (!measure.encounterId || measure.enteredInErrorAt || !instrument) {
        continue;
      }
      const band = bandByCode(instrument, measure.bandCode);
      const value =
        measure.total === null
          ? this.translate.instant('emr.om.gradedCount', { count: measure.responses.length })
          : instrument.kind === 'Timed'
            ? `${measure.total} s`
            : `${measure.total} / ${instrument.max}`;
      const chips = byVisit.get(measure.encounterId) ?? [];
      chips.push({ id: measure.id, label: `${instrument.shortName} \u2066${value}\u2069`, band: band ? bilingual(arabic, band.labelEn, band.labelAr) : '' });
      byVisit.set(measure.encounterId, chips);
    }
    return byVisit;
  });
  private readonly toastService = inject(ToastService);
  private readonly translate = inject(TranslateService);
  private readonly permissionService = inject(PermissionService);

  protected readonly encounters = signal<Encounter[]>([]);
  protected readonly loading = signal(false);
  protected readonly opening = signal(false);
  protected readonly hasMore = signal(false);
  protected readonly formOpen = signal(false);
  protected readonly transferringEncounter = signal<Encounter | null>(null);
  protected readonly cancellingEncounter = signal<Encounter | null>(null);
  protected readonly cancelling = signal(false);
  protected readonly cancelReasonSource: ClinicalLookupSource = { kind: 'catalog', catalog: 'reason-cancellation' };
  protected readonly cancelReasonItem = signal<ClinicalLookupItem | null>(null);
  protected readonly transferring = signal(false);
  protected readonly completingEncounter = signal<Encounter | null>(null);
  protected readonly completing = signal(false);

  protected readonly canWrite = computed(() => this.permissionService.hasPermission('emr:encounters:write'));

  protected readonly openEncounters = computed(() =>
    this.encounters().filter((encounter) => encounter.status === 'InProgress' || encounter.status === 'Planned'),
  );

  protected readonly pastEncounters = computed(() =>
    this.encounters().filter((encounter) => encounter.status !== 'InProgress' && encounter.status !== 'Planned'),
  );

  protected readonly encounterTypeOptions = computed(() => {
    this.translate.currentLang();
    return ENCOUNTER_TYPE_OPTIONS.map((value) => ({ value, label: this.translate.instant(`emr.s.encounterType${value}`) }));
  });
  protected readonly encounterTypeFieldOptions = computed<readonly FieldOption[]>(() =>
    this.encounterTypeOptions().map((option) => ({ id: option.value, label: option.label })),
  );
  protected readonly dispositionOptions = computed(() => {
    this.translate.currentLang();
    return ENCOUNTER_DISPOSITION_OPTIONS.map((value) => ({ value, label: this.dispositionLabel(value) }));
  });
  protected readonly dispositionFieldOptions = computed<readonly FieldOption[]>(() =>
    this.dispositionOptions().map((option) => ({ id: option.value, label: option.label })),
  );

  private nextCursor: string | null = null;

  private static readonly OPEN_FORM_FIELDS: readonly FieldDefinition[] = [
    { key: 'encounterType', fieldType: 'select', required: true },
    { key: 'chiefComplaint', fieldType: 'text' },
  ];

  protected readonly form = buildFormGroup(
    { id: 'encounter-open', fields: EncountersTabComponent.OPEN_FORM_FIELDS },
    { encounterType: 'Outpatient' as EncounterType, chiefComplaint: '' },
  );

  protected readonly encounterTypeDefinition = computed<FormDefinition>(() => ({
    id: 'encounter-open-type',
    fields: [{ ...EncountersTabComponent.OPEN_FORM_FIELDS[0], label: this.translate.instant('emr.s.type'), props: { options: this.encounterTypeFieldOptions() } }],
  }));

  protected readonly chiefComplaintDefinition = computed<FormDefinition>(() => ({
    id: 'encounter-open-chief-complaint',
    fields: [{ ...EncountersTabComponent.OPEN_FORM_FIELDS[1], label: this.translate.instant('emr.s.chiefComplaint') }],
  }));

  protected readonly department = signal<ClinicalLookupItem | null>(null);
  /** Fixed: the hospital has one facility (see encounter-defaults). */
  protected readonly facility = signal<ClinicalLookupItem | null>(null);
  protected readonly facilityMissing = signal(false);
  protected readonly reason = signal<ClinicalLookupItem | null>(null);

  protected readonly departmentSource: ClinicalLookupSource = { kind: 'catalog', catalog: 'department' };

  /** Reasons for the chosen department only; there is no meaningful list before one is picked. */
  protected readonly reasonSource = computed<ClinicalLookupSource | null>(() => {
    const departmentCode = this.department()?.code;

    return departmentCode
      ? { kind: 'catalog', catalog: 'visit-reason', parentCode: departmentCode }
      : null;
  });

  protected canOpen(): boolean {
    return this.form.valid && this.facility() !== null && this.reason() !== null;
  }

  /** A reason belongs to one department, so it cannot survive a change of department. */
  protected changeDepartment(department: ClinicalLookupItem | null): void {
    this.department.set(department);
    this.reason.set(null);
  }

  private static readonly CANCEL_FORM_FIELDS: readonly FieldDefinition[] = [{ key: 'reason', fieldType: 'text' }];

  protected readonly cancelForm = buildFormGroup({ id: 'encounter-cancel', fields: EncountersTabComponent.CANCEL_FORM_FIELDS }, {});

  protected readonly cancelFieldDefinition = computed<FormDefinition>(() => {
    const field: FieldDefinition = { ...EncountersTabComponent.CANCEL_FORM_FIELDS[0], label: this.translate.instant('emr.s.reasonOtherFreeText') };
    return { id: 'encounter-cancel', fields: this.cancelReasonItem() ? [] : [field] };
  });

  private static readonly TRANSFER_FORM_FIELDS: readonly FieldDefinition[] = [
    { key: 'department', fieldType: 'text' },
    { key: 'location', fieldType: 'text' },
    { key: 'reason', fieldType: 'text', required: true },
  ];

  protected readonly transferForm = buildFormGroup({ id: 'encounter-transfer', fields: EncountersTabComponent.TRANSFER_FORM_FIELDS }, {});
  protected readonly transferFormState = trackFormInstanceState(this.transferForm);

  protected readonly transferFormDefinition = computed<FormDefinition>(() => ({
    id: 'encounter-transfer',
    fields: [
      { ...EncountersTabComponent.TRANSFER_FORM_FIELDS[0], label: this.translate.instant('emr.s.newDepartment') },
      { ...EncountersTabComponent.TRANSFER_FORM_FIELDS[1], label: this.translate.instant('emr.s.newLocation') },
      { ...EncountersTabComponent.TRANSFER_FORM_FIELDS[2], label: this.translate.instant('emr.s.reason') },
    ],
  }));

  private static readonly COMPLETE_FORM_FIELDS: readonly FieldDefinition[] = [
    { key: 'disposition', fieldType: 'select' },
    { key: 'dispositionNotes', fieldType: 'text' },
  ];

  protected readonly completeForm = buildFormGroup(
    { id: 'encounter-complete', fields: EncountersTabComponent.COMPLETE_FORM_FIELDS },
    { disposition: '' as EncounterDispositionType | '' },
  );

  protected readonly completeFormDefinition = computed<FormDefinition>(() => ({
    id: 'encounter-complete',
    fields: [
      { ...EncountersTabComponent.COMPLETE_FORM_FIELDS[0], label: this.translate.instant('emr.s.disposition'), props: { options: this.dispositionFieldOptions() } },
      { ...EncountersTabComponent.COMPLETE_FORM_FIELDS[1], label: this.translate.instant('emr.s.dispositionNotes') },
    ],
  }));

  constructor() {
    registerDefaultFields(inject(FieldRegistryService));
  }

  ngOnInit(): void {
    this.load(true);

    defaultFacility(this.referenceService).subscribe((item) => {
      this.facility.set(item);
      this.facilityMissing.set(item === null);
    });
    defaultDepartment(this.referenceService).subscribe((item) => this.department.update((chosen) => chosen ?? item));

    if (this.canReadOutcomes()) {
      this.outcomeMeasureService.instruments().subscribe({
        next: (instruments) => this.outcomeInstruments.set(instruments),
        error: () => this.outcomeInstruments.set([]),
      });
      this.outcomeMeasureService.forPatient(this.patientId).subscribe({
        next: (measures) => this.outcomeMeasures.set(measures),
        error: () => this.outcomeMeasures.set([]),
      });
    }
  }

  protected measuresFor(encounterId: string): { id: string; label: string; band: string }[] {
    return this.measuresByVisit().get(encounterId) ?? [];
  }

  protected loadMore(): void {
    this.load(false);
  }

  protected openEncounter(): void {
    if (!this.canOpen()) {
      return;
    }

    const value = this.form.getRawValue();
    this.opening.set(true);

    this.encounterService
      .open({
        patientId: this.patientId,
        encounterType: value.encounterType,
        // Derived from the chosen catalog entry rather than typed, so the wording is controlled
        // even while the encounter still stores the reason as text.
        reason: this.reason()?.nameEn ?? '',
        facility: this.facility()?.nameEn ?? '',
        chiefComplaint: value.chiefComplaint || null,
        facilityItemId: this.facility()?.id ?? null,
        department: null,
        departmentItemId: this.department()?.id ?? null,
        providerId: null,
        location: null,
      })
      .subscribe({
        next: () => {
          this.toastService.success(this.translate.instant('emr.s.encounterOpened'));
          // Facility and department are kept: the next encounter opened from this chart is almost
          // always in the same place. The reason is not -- it is what changes per visit.
          this.form.reset({ encounterType: 'Outpatient', chiefComplaint: '' });
          this.reason.set(null);
          this.opening.set(false);
          this.formOpen.set(false);
          this.load(true);
        },
        error: () => {
          this.toastService.error(this.translate.instant('emr.s.failedToOpenEncounter'));
          this.opening.set(false);
        },
      });
  }

  protected dispositionLabel(value: string): string {
    // Two dispositions share keys the catalogue already had; the rest follow the discharge naming.
    const shared: Record<string, string> = { Other: 'emr.s.admissionTypeOther', LeftWithoutBeingSeen: 'emr.s.leftWithoutBeingSeen' };
    return this.translate.instant(shared[value] ?? `emr.s.dischargeDisposition${value}`);
  }

  protected complete(encounter: Encounter): void {
    if (encounter.encounterType === 'Emergency' || encounter.encounterType === 'Inpatient') {
      this.completeForm.reset({ disposition: '', dispositionNotes: '' });
      this.completingEncounter.set(encounter);
      return;
    }

    this.encounterService.complete(encounter.id).subscribe({
      next: () => {
        this.toastService.success(this.translate.instant('emr.s.encounterCompleted'));
        this.load(true);
      },
      error: () => this.toastService.error(this.translate.instant('emr.s.failedToCompleteEncounter')),
    });
  }

  protected submitComplete(id: string): void {
    const value = this.completeForm.getRawValue();
    this.completing.set(true);

    this.encounterService.complete(id, value.disposition || null, value.dispositionNotes || null).subscribe({
      next: () => {
        this.toastService.success(this.translate.instant('emr.s.encounterCompleted'));
        this.completing.set(false);
        this.completingEncounter.set(null);
        this.load(true);
      },
      error: () => {
        this.toastService.error(this.translate.instant('emr.s.failedToCompleteEncounter'));
        this.completing.set(false);
      },
    });
  }

  protected openCancelForm(encounter: Encounter): void {
    this.cancelForm.reset({ reason: '' });
    this.cancelReasonItem.set(null);
    this.cancellingEncounter.set(encounter);
    this.transferringEncounter.set(null);
  }

  protected canCancel(): boolean {
    return this.cancelReasonItem() !== null || this.cancelForm.getRawValue().reason.trim().length > 0;
  }

  protected submitCancel(id: string): void {
    if (!this.canCancel()) {
      return;
    }

    this.cancelling.set(true);

    const reason = this.cancelReasonItem()?.nameEn ?? this.cancelForm.getRawValue().reason;

    this.encounterService.cancel(id, reason).subscribe({
      next: () => {
        this.toastService.success(this.translate.instant('emr.s.encounterCancelled'));
        this.cancelling.set(false);
        this.cancellingEncounter.set(null);
        this.load(true);
      },
      error: () => {
        this.toastService.error(this.translate.instant('emr.s.failedToCancelEncounter'));
        this.cancelling.set(false);
      },
    });
  }

  protected openTransferForm(encounter: Encounter): void {
    this.transferForm.reset({ department: '', location: '', reason: '' });
    this.transferringEncounter.set(encounter);
    this.cancellingEncounter.set(null);
  }

  protected submitTransfer(id: string): void {
    if (!this.transferFormState.valid()) {
      return;
    }

    const value = this.transferForm.getRawValue();
    this.transferring.set(true);

    this.encounterService.transfer(id, value.department || null, value.location || null, value.reason).subscribe({
      next: () => {
        this.toastService.success(this.translate.instant('emr.s.encounterTransferred'));
        this.transferring.set(false);
        this.transferringEncounter.set(null);
        this.load(true);
      },
      error: () => {
        this.toastService.error(this.translate.instant('emr.s.failedToTransferEncounter'));
        this.transferring.set(false);
      },
    });
  }

  private load(reset: boolean): void {
    if (reset) {
      this.nextCursor = null;
      this.encounters.set([]);
    }

    this.loading.set(true);

    this.encounterService.listForPatient(this.patientId, this.nextCursor).subscribe({
      next: (page) => {
        this.encounters.update((current) => [...current, ...page.items]);
        this.nextCursor = page.nextCursor;
        this.hasMore.set(page.hasMore);
        this.loading.set(false);
      },
      error: () => {
        this.toastService.error(this.translate.instant('emr.s.failedToLoadEncounters'));
        this.loading.set(false);
      },
    });
  }
}
