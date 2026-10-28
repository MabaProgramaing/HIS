import { TranslatePipe, TranslateService } from '@ngx-translate/core';
import { ChangeDetectionStrategy, Component, Input, OnInit, computed, inject, signal } from '@angular/core';
import { TableModule } from 'primeng/table';
import { ButtonComponent, PermissionService, ToastService } from '@greenland/his-shared';
import type { FieldDefinition, FieldOption, FormDefinition } from '@greenland/forms';
import { DynamicFormComponent, FieldRegistryService, buildFormGroup, registerDefaultFields, trackFormInstanceState } from '@greenland/forms';
import { TriageAssessment, TriageService } from '../../triage/triage.service';
import { Encounter } from '../../encounters/encounter.models';
import { EncounterService } from '../../encounters/encounter.service';
import { ClinicalLookupComponent } from '../../clinical-reference/clinical-lookup.component';
import { ClinicalLookupItem, ClinicalLookupSource } from '../../clinical-reference/clinical-reference.service';
import { SectionCardComponent } from '../../shared/section-card.component';
import { EmptyStateComponent } from '../../shared/empty-state.component';
import { EmrWhenPipe, localDay } from '../../shared/local-time';

const ACUITY_LABELS: Record<number, string> = {
  1: 'emr.s.acuityResuscitation',
  2: 'emr.s.acuityEmergent',
  3: 'emr.s.acuityUrgent',
  4: 'emr.s.acuityLessUrgent',
  5: 'emr.s.acuityNonUrgent',
};

/**
 * Screen 44 -- emergency triage. Optimised for speed: acuity is picked from five large buttons
 * rather than a dropdown, the current triage stays visible at the top, and nothing is asked for
 * that does not change the immediate decision (spec §50).
 *
 * Acuity is the whole point of the screen, so it is the loudest thing on it -- a level 1 or 2 is
 * unmistakable in the current-triage panel and in the history.
 */
@Component({
  selector: 'his-emr-triage-tab',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [EmrWhenPipe, TranslatePipe,
    DynamicFormComponent,
    ButtonComponent,
    TableModule,
    ClinicalLookupComponent,
    SectionCardComponent,
    EmptyStateComponent,
  ],
  template: `
    <div class="triage-tab">
      <his-emr-section [heading]="'emr.s.currentTriage' | translate">
        @if (canWrite()) {
          <gl-button section-actions variant="secondary" (pressed)="formOpen.set(!formOpen())">
            {{ formOpen() ? ('emr.s.cancel' | translate) : ('emr.s.recordTriage' | translate) }}
          </gl-button>
        }

        @if (loading()) {
          <p class="triage-tab__meta">{{ 'emr.s.loadingTriageAssessments' | translate }}</p>
        } @else if (latest(); as triage) {
          <div class="triage-tab__current" [class]="'triage-tab__current--acuity-' + triage.acuityLevel">
            <div class="triage-tab__acuity-badge">
              <span class="triage-tab__acuity-number">{{ triage.acuityLevel }}</span>
              <span class="triage-tab__acuity-label">{{ acuityLabel(triage.acuityLevel) }}</span>
            </div>
            <dl class="triage-tab__detail">
              <div><dt>{{ 'emr.s.presentingComplaint' | translate }}</dt><dd>{{ triage.presentingComplaint }}</dd></div>
              <div><dt>{{ 'emr.s.triaged' | translate }}</dt><dd>{{ triage.triagedAt | emrWhen }}</dd></div>
              <div><dt>{{ 'emr.s.pain' | translate }}</dt><dd>{{ triage.painScore !== null ? triage.painScore + '/10' : '—' }}</dd></div>
              <div><dt>{{ 'emr.s.consciousness' | translate }}</dt><dd>{{ triage.consciousnessLevel || '—' }}</dd></div>
              <div><dt>{{ 'emr.s.immediateRisks' | translate }}</dt><dd>{{ triage.immediateRisks || ('emr.s.noneRecorded' | translate) }}</dd></div>
              <div>
                <dt>{{ 'emr.s.isolation' | translate }}</dt>
                <dd>{{ triage.isolationRequired ? triage.isolationReason || ('emr.s.required' | translate) : ('emr.s.notRequired' | translate) }}</dd>
              </div>
            </dl>
          </div>
        } @else {
          <his-emr-empty
            [message]="'emr.s.thisPatientHasNotBeenTriaged' | translate"
            [hint]="'emr.s.triageSetsTheAcuityThatDrivesWhoIsSeenFirst' | translate"
            [actionLabel]="canWrite() && !formOpen() ? ('emr.s.recordTriage' | translate) : null"
            (action)="formOpen.set(true)"
          />
        }

        @if (formOpen()) {
          @if (encounters().length === 0) {
            <p class="triage-tab__gap-notice">
              {{ 'emr.s.triageIsRecordedAgainstAnEncounterOpenAnEmer' | translate }}
            </p>
          } @else {
            <form class="triage-tab__inline-form" (ngSubmit)="record()">
              <pf-dynamic-form [definition]="encounterFieldDefinition()" [form]="form" />

              <fieldset class="triage-tab__acuity-picker">
                <legend>{{ 'emr.s.acuity' | translate }}</legend>
                @for (level of acuityOptions; track level) {
                  <button
                    type="button"
                    class="triage-tab__acuity-option"
                    [class]="'triage-tab__acuity-option--' + level"
                    [class.triage-tab__acuity-option--selected]="form.value.acuityLevel === level"
                    [attr.aria-pressed]="form.value.acuityLevel === level"
                    (click)="form.patchValue({ acuityLevel: level })"
                  >
                    <span class="triage-tab__acuity-number">{{ level }}</span>
                    <span class="triage-tab__acuity-label">{{ acuityLabel(level) }}</span>
                  </button>
                }
              </fieldset>

              <his-emr-clinical-lookup
                [source]="symptomSource"
                [label]="'emr.s.presentingComplaint' | translate"
                [required]="true"
                [item]="complaintItem()"
                (itemChange)="complaintItem.set($event)"
              />

              <his-emr-clinical-lookup
                [source]="consciousnessSource"
                [label]="'emr.s.consciousnessLevel' | translate"
                [item]="consciousnessItem()"
                (itemChange)="consciousnessItem.set($event)"
              />

              <pf-dynamic-form [definition]="formDefinition()" [form]="form" />

              <gl-button [loading]="recording()" [disabled]="!canRecord()" (pressed)="record()">{{ 'emr.s.recordTriage' | translate }}</gl-button>
            </form>
          }
        }
      </his-emr-section>

      @if (history().length > 0) {
        <his-emr-section [heading]="'emr.s.triageHistory' | translate" [count]="history().length">
          <p-table [value]="history()" styleClass="gl-dense">
            <ng-template #header>
              <tr>
                <th>{{ 'emr.s.time' | translate }}</th>
                <th>{{ 'emr.s.acuity' | translate }}</th>
                <th>{{ 'emr.s.complaint' | translate }}</th>
                <th>{{ 'emr.s.pain' | translate }}</th>
                <th>{{ 'emr.s.consciousness' | translate }}</th>
                <th>{{ 'emr.s.isolation' | translate }}</th>
              </tr>
            </ng-template>
            <ng-template #body let-triage>
              <tr [class.gl-row--critical]="triage.acuityLevel <= 2" [class.gl-row--warning]="triage.acuityLevel === 3">
                <td>{{ triage.triagedAt | emrWhen }}</td>
                <td class="triage-tab__acuity-cell">{{ triage.acuityLevel }} · {{ acuityLabel(triage.acuityLevel) }}</td>
                <td>{{ triage.presentingComplaint }}</td>
                <td class="gl-numeric">{{ triage.painScore ?? '—' }}</td>
                <td>{{ triage.consciousnessLevel ?? '—' }}</td>
                <td>{{ triage.isolationRequired ? (triage.isolationReason ?? ('emr.s.required' | translate)) : ('emr.s.no' | translate) }}</td>
              </tr>
            </ng-template>
          </p-table>
        </his-emr-section>
      }
    </div>
  `,
})
export class TriageTabComponent implements OnInit {
  @Input({ required: true }) patientId!: string;

  private readonly triageService = inject(TriageService);
  private readonly encounterService = inject(EncounterService);
  private readonly toastService = inject(ToastService);
  private readonly permissionService = inject(PermissionService);
  private readonly translate = inject(TranslateService);

  protected readonly assessments = signal<TriageAssessment[]>([]);
  protected readonly encounters = signal<Encounter[]>([]);
  protected readonly loading = signal(false);
  protected readonly recording = signal(false);
  protected readonly formOpen = signal(false);

  protected readonly canWrite = computed(() => this.permissionService.hasPermission('emr:triage:write'));

  private readonly sortedAssessments = computed(() =>
    [...this.assessments()].sort((a, b) => b.triagedAt.localeCompare(a.triagedAt)),
  );

  protected readonly latest = computed(() => this.sortedAssessments()[0] ?? null);
  protected readonly history = computed(() => this.sortedAssessments().slice(1));

  protected readonly acuityOptions = [1, 2, 3, 4, 5];
  protected readonly symptomSource: ClinicalLookupSource = { kind: 'catalog', catalog: 'symptom' };
  protected readonly consciousnessSource: ClinicalLookupSource = { kind: 'catalog', catalog: 'consciousness-level' };
  protected readonly complaintItem = signal<ClinicalLookupItem | null>(null);
  protected readonly consciousnessItem = signal<ClinicalLookupItem | null>(null);

  protected readonly encounterOptions = computed(() =>
    this.encounters().map((encounter) => ({
      label:
        encounter.status === 'InProgress'
          ? this.translate.instant('emr.s.openEncounterOption', { date: localDay(encounter.startedAt), reason: encounter.reason })
          : `${localDay(encounter.startedAt)} — ${encounter.reason}`,
      value: encounter.id,
    })),
  );
  protected readonly encounterFieldOptions = computed<readonly FieldOption[]>(() =>
    this.encounterOptions().map((option) => ({ id: option.value, label: option.label })),
  );

  private static readonly ENCOUNTER_FIELD: readonly FieldDefinition[] = [{ key: 'encounterId', fieldType: 'select', required: true }];

  private static readonly FORM_FIELDS: readonly FieldDefinition[] = [
    { key: 'presentingComplaint', fieldType: 'text' },
    { key: 'painScore', fieldType: 'number' },
    { key: 'immediateRisks', fieldType: 'text' },
    { key: 'isolationRequired', fieldType: 'checkbox' },
    { key: 'isolationReason', fieldType: 'text' },
  ];

  protected readonly form = buildFormGroup(
    { id: 'triage-record', fields: [...TriageTabComponent.ENCOUNTER_FIELD, ...TriageTabComponent.FORM_FIELDS, { key: 'acuityLevel', fieldType: 'number' }] },
    { acuityLevel: 3 },
  );
  protected readonly formState = trackFormInstanceState(this.form);
  protected readonly isolationRequiredValue = signal(false);

  protected readonly encounterFieldDefinition = computed<FormDefinition>(() => ({
    id: 'triage-encounter',
    fields: [
      { ...TriageTabComponent.ENCOUNTER_FIELD[0], label: this.translate.instant('emr.s.encounter'), props: { options: this.encounterFieldOptions(), placeholder: this.translate.instant('emr.s.selectEncounter') } },
    ],
  }));

  protected readonly formDefinition = computed<FormDefinition>(() => {
    this.translate.currentLang();

    const fieldsByKey: Record<string, FieldDefinition> = {
      presentingComplaint: { ...TriageTabComponent.FORM_FIELDS[0], label: this.translate.instant('emr.s.presentingComplaintOtherFreeText') },
      painScore: { ...TriageTabComponent.FORM_FIELDS[1], label: this.translate.instant('emr.s.painScore010') },
      immediateRisks: { ...TriageTabComponent.FORM_FIELDS[2], label: this.translate.instant('emr.s.immediateRisks') },
      isolationRequired: { ...TriageTabComponent.FORM_FIELDS[3], label: this.translate.instant('emr.s.isolationRequired') },
      isolationReason: { ...TriageTabComponent.FORM_FIELDS[4], label: this.translate.instant('emr.s.isolationReason') },
    };

    const keys = [
      ...(this.complaintItem() ? [] : ['presentingComplaint']),
      'painScore',
      'immediateRisks',
      'isolationRequired',
      ...(this.isolationRequiredValue() ? ['isolationReason'] : []),
    ];

    return { id: 'triage-record', fields: keys.map((key) => fieldsByKey[key]) };
  });

  constructor() {
    registerDefaultFields(inject(FieldRegistryService));
    this.form.controls['isolationRequired'].valueChanges.subscribe((value) => this.isolationRequiredValue.set(value));
  }

  ngOnInit(): void {
    this.load();

    this.encounterService.listForPatient(this.patientId, null, 50).subscribe((page) => {
      const encounters = [...page.items];
      this.encounters.set(encounters);

      const openEncounter = encounters.find((encounter) => encounter.status === 'InProgress');

      if (openEncounter && !this.form.getRawValue().encounterId) {
        this.form.patchValue({ encounterId: openEncounter.id });
      }
    });
  }

  protected acuityLabel(level: number): string {
    return this.translate.instant(ACUITY_LABELS[level] ?? 'emr.s.sexUnknown');
  }

  protected canRecord(): boolean {
    const value = this.form.getRawValue();
    const hasComplaint = this.complaintItem() !== null || value.presentingComplaint.trim().length > 0;
    const isolationOk = !value.isolationRequired || value.isolationReason.trim().length > 0;
    return this.form.valid && hasComplaint && isolationOk;
  }

  protected record(): void {
    if (!this.canRecord()) {
      return;
    }

    const value = this.form.getRawValue();

    if (!value.encounterId) {
      return;
    }

    this.recording.set(true);

    this.triageService
      .record({
        patientId: this.patientId,
        encounterId: value.encounterId,
        acuityLevel: value.acuityLevel,
        presentingComplaint: this.complaintItem() ? null : value.presentingComplaint,
        presentingComplaintItemId: this.complaintItem()?.id ?? null,
        painScore: value.painScore,
        consciousnessLevelItemId: this.consciousnessItem()?.id ?? null,
        immediateRisks: value.immediateRisks || null,
        isolationRequired: value.isolationRequired,
        isolationReason: value.isolationRequired ? value.isolationReason : null,
      })
      .subscribe({
        next: () => {
          this.toastService.success(this.translate.instant('emr.s.triageRecorded'));
          this.complaintItem.set(null);
          this.consciousnessItem.set(null);
          this.form.reset({
            encounterId: value.encounterId,
            acuityLevel: 3,
            presentingComplaint: '',
            painScore: null,
            immediateRisks: '',
            isolationRequired: false,
            isolationReason: '',
          });
          this.recording.set(false);
          this.formOpen.set(false);
          this.load();
        },
        error: () => {
          this.toastService.error(this.translate.instant('emr.s.failedToRecordTriage'));
          this.recording.set(false);
        },
      });
  }

  private load(): void {
    this.loading.set(true);

    this.triageService.listForPatient(this.patientId).subscribe({
      next: (assessments) => {
        this.assessments.set(assessments);
        this.loading.set(false);
      },
      error: () => {
        this.toastService.error(this.translate.instant('emr.s.failedToLoadTriageAssessments'));
        this.loading.set(false);
      },
    });
  }
}
