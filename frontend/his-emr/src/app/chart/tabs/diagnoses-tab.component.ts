import { TranslatePipe, TranslateService } from '@ngx-translate/core';
import { ChangeDetectionStrategy, Component, Input, OnInit, computed, inject, signal } from '@angular/core';
import { ButtonComponent, PermissionService, ToastService } from '@greenland/his-shared';
import { TableModule } from 'primeng/table';
import { DiagnosisStatus, DIAGNOSIS_TYPE_OPTIONS, Diagnosis, DiagnosisType } from '../../diagnoses/diagnosis.models';
import { DiagnosisService } from '../../diagnoses/diagnosis.service';
import { ClinicalLookupComponent } from '../../clinical-reference/clinical-lookup.component';
import { ClinicalLookupItem, ClinicalLookupSource } from '../../clinical-reference/clinical-reference.service';
import { Encounter } from '../../encounters/encounter.models';
import { EncounterService } from '../../encounters/encounter.service';
import { SectionCardComponent } from '../../shared/section-card.component';
import { StatusBadgeComponent } from '../../shared/status-badge.component';
import { EmptyStateComponent } from '../../shared/empty-state.component';
import { EmrEnumPipe, enumLabel } from '../../shared/enum-label';
import { EmrWhenPipe, localDay } from '../../shared/local-time';
import type { FieldDefinition, FieldOption, FormDefinition } from '@greenland/forms';
import { DynamicFormComponent, FieldRegistryService, buildFormGroup, registerDefaultFields, trackFormInstanceState } from '@greenland/forms';

/**
 * Screen 08 -- encounter diagnoses. Distinct from the problem list: these are what was concluded
 * during a specific encounter, so each row stays tied to its encounter and diagnosis type
 * (working, admission, discharge, final...). Active conclusions lead; resolved and ruled-out ones
 * remain visible but demoted (spec §17, §79).
 */
@Component({
  selector: 'his-emr-diagnoses-tab',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [EmrWhenPipe, EmrEnumPipe, TranslatePipe,
    DynamicFormComponent,
    ButtonComponent,
    TableModule,
    ClinicalLookupComponent,
    SectionCardComponent,
    StatusBadgeComponent,
    EmptyStateComponent,
  ],
  template: `
    <div class="diagnoses-tab">
      <his-emr-section [heading]="'emr.s.activeDiagnoses' | translate" [count]="loading() ? null : activeDiagnoses().length">
        @if (canWrite()) {
          <gl-button section-actions variant="secondary" (pressed)="formOpen.set(!formOpen())">
            {{ formOpen() ? ('emr.s.cancel' | translate) : ('emr.s.addDiagnosis2' | translate) }}
          </gl-button>
        }

        @if (formOpen()) {
          @if (encounters().length === 0) {
            <p class="diagnoses-tab__gap-notice">
              {{ 'emr.s.aDiagnosisBelongsToAnEncounterOpenAnEncounte' | translate }}
            </p>
          } @else {
            <form class="diagnoses-tab__inline-form" (ngSubmit)="addDiagnosis()">
              <his-emr-clinical-lookup
                [source]="diagnosisSource"
                [label]="'emr.s.diagnosisIcd' | translate"
                [required]="true"
                [item]="diagnosisItem()"
                (itemChange)="diagnosisItem.set($event)"
              />

              <pf-dynamic-form [definition]="formDefinition()" [form]="form" />

              <gl-button [loading]="adding()" [disabled]="!canAdd()" (pressed)="addDiagnosis()">{{ 'emr.s.addDiagnosis' | translate }}</gl-button>
            </form>
          }
        }

        @if (loading() && diagnoses().length === 0) {
          <p class="diagnoses-tab__meta">{{ 'emr.s.loadingDiagnoses' | translate }}</p>
        } @else if (activeDiagnoses().length === 0) {
          <his-emr-empty
            [message]="'emr.s.noActiveDiagnosesRecorded' | translate"
            [hint]="'emr.s.diagnosesAreRecordedAgainstTheEncounterInWhi' | translate"
            [actionLabel]="canWrite() && !formOpen() ? ('emr.s.addDiagnosis2' | translate) : null"
            (action)="formOpen.set(true)"
          />
        } @else {
          <p-table [value]="activeDiagnoses()" styleClass="gl-dense">
            <ng-template #header>
              <tr>
                <th>{{ 'emr.s.code' | translate }}</th>
                <th>{{ 'emr.s.diagnosis' | translate }}</th>
                <th>{{ 'emr.s.type' | translate }}</th>
                <th>{{ 'emr.s.date' | translate }}</th>
                <th>{{ 'emr.s.encounter' | translate }}</th>
                <th>{{ 'emr.s.status' | translate }}</th>
                <th class="diagnoses-tab__actions-col">{{ 'emr.s.actions' | translate }}</th>
              </tr>
            </ng-template>
            <ng-template #body let-diagnosis>
              <tr>
                <td class="diagnoses-tab__code">{{ diagnosis.codeSystem }}:{{ diagnosis.code }}</td>
                <td class="diagnoses-tab__description">{{ diagnosis.codeDisplay || diagnosis.clinicalText }}</td>
                <td><his-emr-status-badge [value]="diagnosis.diagnosisType" /></td>
                <td>{{ diagnosis.diagnosedAt | emrWhen: 'date' }}</td>
                <td class="diagnoses-tab__meta">{{ encounterLabel(diagnosis.encounterId) }}</td>
                <td><his-emr-status-badge [value]="diagnosis.status" /></td>
                <td class="diagnoses-tab__actions-col">
                  @if (canWrite()) {
                    <gl-button variant="secondary" (pressed)="updateStatus(diagnosis, 'Resolved')">{{ 'emr.s.resolve' | translate }}</gl-button>
                    <gl-button variant="secondary" (pressed)="updateStatus(diagnosis, 'RuledOut')">{{ 'emr.s.ruleOut' | translate }}</gl-button>
                  }
                </td>
              </tr>
            </ng-template>
          </p-table>
        }
      </his-emr-section>

      @if (closedDiagnoses().length > 0) {
        <his-emr-section [heading]="'emr.s.resolvedRuledOut' | translate" [count]="closedDiagnoses().length">
          <gl-button section-actions variant="secondary" (pressed)="showClosed.set(!showClosed())">
            {{ showClosed() ? ('emr.s.hide' | translate) : ('emr.s.show' | translate) }}
          </gl-button>
          @if (showClosed()) {
            <p-table [value]="closedDiagnoses()" styleClass="gl-dense">
              <ng-template #header>
                <tr>
                  <th>{{ 'emr.s.code' | translate }}</th>
                  <th>{{ 'emr.s.diagnosis' | translate }}</th>
                  <th>{{ 'emr.s.type' | translate }}</th>
                  <th>{{ 'emr.s.date' | translate }}</th>
                  <th>{{ 'emr.s.status' | translate }}</th>
                </tr>
              </ng-template>
              <ng-template #body let-diagnosis>
                <tr class="gl-row--inactive">
                  <td class="diagnoses-tab__code">{{ diagnosis.codeSystem }}:{{ diagnosis.code }}</td>
                  <td>{{ diagnosis.codeDisplay || diagnosis.clinicalText }}</td>
                  <td>{{ diagnosis.diagnosisType | emrEnum }}</td>
                  <td>{{ diagnosis.diagnosedAt | emrWhen: 'date' }}</td>
                  <td><his-emr-status-badge [value]="diagnosis.status" /></td>
                </tr>
              </ng-template>
            </p-table>
          }
        </his-emr-section>
      }

      @if (hasMore()) {
        <gl-button variant="secondary" [loading]="loading()" (pressed)="loadMore()">{{ 'emr.s.loadOlderDiagnoses' | translate }}</gl-button>
      }
    </div>
  `,
})
export class DiagnosesTabComponent implements OnInit {
  @Input({ required: true }) patientId!: string;

  private readonly diagnosisService = inject(DiagnosisService);
  private readonly encounterService = inject(EncounterService);
  private readonly toastService = inject(ToastService);
  private readonly permissionService = inject(PermissionService);
  private readonly translate = inject(TranslateService);

  protected readonly diagnoses = signal<Diagnosis[]>([]);
  protected readonly encounters = signal<Encounter[]>([]);
  protected readonly loading = signal(false);
  protected readonly adding = signal(false);
  protected readonly hasMore = signal(false);
  protected readonly formOpen = signal(false);
  protected readonly showClosed = signal(false);

  protected readonly canWrite = computed(() => this.permissionService.hasPermission('emr:diagnoses:write'));

  protected readonly activeDiagnoses = computed(() => this.diagnoses().filter((diagnosis) => diagnosis.status === 'Active'));
  protected readonly closedDiagnoses = computed(() => this.diagnoses().filter((diagnosis) => diagnosis.status !== 'Active'));

  protected readonly diagnosisTypeOptions = DIAGNOSIS_TYPE_OPTIONS;
  protected readonly diagnosisTypeFieldOptions = computed<readonly FieldOption[]>(() => {
    this.translate.currentLang();
    return this.diagnosisTypeOptions.map((value) => ({ id: value, label: enumLabel(this.translate, value) }));
  });

  protected readonly diagnosisSource: ClinicalLookupSource = { kind: 'diagnoses' };
  protected readonly diagnosisItem = signal<ClinicalLookupItem | null>(null);
  protected readonly encounterOptions = computed(() =>
    this.encounters().map((encounter) => ({
      label: `${localDay(encounter.startedAt)} — ${encounter.reason}${encounter.status === 'InProgress' ? ' (open)' : ''}`,
      value: encounter.id,
    })),
  );
  protected readonly encounterFieldOptions = computed<readonly FieldOption[]>(() =>
    this.encounterOptions().map((option) => ({ id: option.value, label: option.label })),
  );

  private nextCursor: string | null = null;

  private static readonly FORM_FIELDS: readonly FieldDefinition[] = [
    { key: 'encounterId', fieldType: 'select', required: true },
    { key: 'diagnosisType', fieldType: 'select', required: true },
    { key: 'codeSystem', fieldType: 'text' },
    { key: 'code', fieldType: 'text' },
    { key: 'codeDisplay', fieldType: 'text' },
    { key: 'clinicalText', fieldType: 'text', required: true },
  ];

  protected readonly form = buildFormGroup({ id: 'diagnosis-add', fields: DiagnosesTabComponent.FORM_FIELDS }, { diagnosisType: 'Working' as DiagnosisType });
  protected readonly formState = trackFormInstanceState(this.form);

  protected readonly formDefinition = computed<FormDefinition>(() => {
    this.translate.currentLang();

    const fieldsByKey: Record<string, FieldDefinition> = {
      encounterId: { ...DiagnosesTabComponent.FORM_FIELDS[0], label: this.translate.instant('emr.s.encounter'), props: { options: this.encounterFieldOptions(), placeholder: this.translate.instant('emr.s.selectEncounter') } },
      diagnosisType: { ...DiagnosesTabComponent.FORM_FIELDS[1], label: this.translate.instant('emr.s.diagnosisType'), props: { options: this.diagnosisTypeFieldOptions() } },
      codeSystem: { ...DiagnosesTabComponent.FORM_FIELDS[2], label: this.translate.instant('emr.s.codeSystemOtherEGIcd11') },
      code: { ...DiagnosesTabComponent.FORM_FIELDS[3], label: this.translate.instant('emr.s.codeOther') },
      codeDisplay: { ...DiagnosesTabComponent.FORM_FIELDS[4], label: this.translate.instant('emr.s.codeDisplayOther') },
      clinicalText: { ...DiagnosesTabComponent.FORM_FIELDS[5], label: this.translate.instant('emr.s.clinicalText') },
    };

    const keys = this.diagnosisItem()
      ? ['encounterId', 'diagnosisType', 'clinicalText']
      : ['encounterId', 'diagnosisType', 'codeSystem', 'code', 'codeDisplay', 'clinicalText'];

    return { id: 'diagnosis-add', fields: keys.map((key) => fieldsByKey[key]) };
  });

  constructor() {
    registerDefaultFields(inject(FieldRegistryService));
  }

  ngOnInit(): void {
    this.load(true);

    this.encounterService.listForPatient(this.patientId, null, 50).subscribe((page) => {
      const encounters = [...page.items];
      this.encounters.set(encounters);

      // Default to the encounter the clinician is most likely documenting against (spec §90).
      const openEncounter = encounters.find((encounter) => encounter.status === 'InProgress');

      if (openEncounter && !this.form.getRawValue().encounterId) {
        this.form.patchValue({ encounterId: openEncounter.id });
      }
    });
  }

  protected encounterLabel(encounterId: string): string {
    const encounter = this.encounters().find((candidate) => candidate.id === encounterId);
    return encounter ? `${localDay(encounter.startedAt)} · ${encounter.encounterType}` : '—';
  }

  protected updateStatus(diagnosis: Diagnosis, status: DiagnosisStatus): void {
    this.diagnosisService.updateStatus(diagnosis.id, status).subscribe({
      next: () => {
        this.toastService.success(status === 'Resolved' ? 'Diagnosis resolved.' : 'Diagnosis ruled out.');
        this.load(true);
      },
      error: () => this.toastService.error('Failed to update the diagnosis status. No change was saved.'),
    });
  }

  protected loadMore(): void {
    this.load(false);
  }

  protected canAdd(): boolean {
    const value = this.form.getRawValue();
    const hasCode =
      this.diagnosisItem() !== null ||
      (value.codeSystem.trim().length > 0 && value.code.trim().length > 0 && value.codeDisplay.trim().length > 0);
    return this.form.valid && hasCode;
  }

  protected addDiagnosis(): void {
    if (!this.canAdd()) {
      return;
    }

    const value = this.form.getRawValue();

    if (!value.encounterId) {
      return;
    }

    this.adding.set(true);

    this.diagnosisService
      .add({
        patientId: this.patientId,
        encounterId: value.encounterId,
        codeSystem: this.diagnosisItem() ? null : value.codeSystem,
        code: this.diagnosisItem() ? null : value.code,
        codeDisplay: this.diagnosisItem() ? null : value.codeDisplay,
        clinicalText: value.clinicalText,
        diagnosisType: value.diagnosisType,
        problemId: null,
        providerId: null,
        diagnosisDefinitionId: this.diagnosisItem()?.id ?? null,
      })
      .subscribe({
        next: () => {
          this.toastService.success('Diagnosis added.');
          this.diagnosisItem.set(null);
          this.form.reset({
            encounterId: value.encounterId,
            diagnosisType: 'Working',
            codeSystem: '',
            code: '',
            codeDisplay: '',
            clinicalText: '',
          });
          this.adding.set(false);
          this.formOpen.set(false);
          this.load(true);
        },
        error: () => {
          this.toastService.error('Failed to add the diagnosis. Nothing was saved — check the details and try again.');
          this.adding.set(false);
        },
      });
  }

  private load(reset: boolean): void {
    if (reset) {
      this.nextCursor = null;
      this.diagnoses.set([]);
    }

    this.loading.set(true);

    this.diagnosisService.listForPatient(this.patientId, this.nextCursor).subscribe({
      next: (page) => {
        this.diagnoses.update((current) => [...current, ...page.items]);
        this.nextCursor = page.nextCursor;
        this.hasMore.set(page.hasMore);
        this.loading.set(false);
      },
      error: () => {
        this.toastService.error('Failed to load diagnoses.');
        this.loading.set(false);
      },
    });
  }
}
