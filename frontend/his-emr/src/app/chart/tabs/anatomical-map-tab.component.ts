import { TranslatePipe, TranslateService } from '@ngx-translate/core';
import { ChangeDetectionStrategy, Component, Input, OnInit, computed, inject, signal } from '@angular/core';
import { FormsModule } from '@angular/forms';
import { SelectModule } from 'primeng/select';
import { InputTextModule } from 'primeng/inputtext';
import { TableModule } from 'primeng/table';
import { ButtonComponent, PermissionService, ToastService } from '@greenland/his-shared';
import { AnatomicalStructure } from '../../anatomical-structures/anatomical-structure.models';
import { AnatomicalStructureService } from '../../anatomical-structures/anatomical-structure.service';
import { ClinicalLookupComponent } from '../../clinical-reference/clinical-lookup.component';
import { ClinicalLookupItem, ClinicalLookupSource } from '../../clinical-reference/clinical-reference.service';
import {
  AnatomicalFinding,
  FINDING_CATEGORY_OPTIONS,
  FINDING_CLINICAL_STATUS_OPTIONS,
  FINDING_SEVERITY_OPTIONS,
  FINDING_VERIFICATION_STATUS_OPTIONS,
  FindingCategory,
  FindingClinicalStatus,
  FindingSeverity,
  FindingVerificationStatus,
  Laterality,
} from '../../anatomical-findings/anatomical-finding.models';
import { AnatomicalFindingService } from '../../anatomical-findings/anatomical-finding.service';
import { DiagnosisService } from '../../diagnoses/diagnosis.service';
import { Diagnosis } from '../../diagnoses/diagnosis.models';
import { AnatomicalAnnotation } from '../../anatomical-annotations/anatomical-annotation.models';
import { AnatomicalAnnotationService } from '../../anatomical-annotations/anatomical-annotation.service';
import { BodyMapComponent } from '../body-map/body-map.component';
import { BodyRegion } from '../body-map/body-map.models';
import { SectionCardComponent } from '../../shared/section-card.component';
import { localDateKey } from '../../appointments/appointment.models';
import { EmrEnumPipe, enumLabel } from '../../shared/enum-label';
import { localDay } from '../../shared/local-time';
import type { FieldDefinition, FieldOption, FormDefinition } from '@greenland/forms';
import { DynamicFormComponent, FieldRegistryService, buildFormGroup, registerDefaultFields, trackFormInstanceState } from '@greenland/forms';

/**
 * v1 simplified body map (blueprint §6): AnteriorBody/PosteriorBody only. The structure
 * dropdown is the universal fallback covering the full catalog, including internal organs that
 * have no honest clickable position on the schematic silhouette (liver, heart, brain, etc.).
 */
@Component({
  selector: 'his-emr-anatomical-map-tab',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [EmrEnumPipe, TranslatePipe, InputTextModule, FormsModule, ButtonComponent, DynamicFormComponent, BodyMapComponent, SelectModule, TableModule, SectionCardComponent, ClinicalLookupComponent],
  template: `
    <div class="anatomical-map-tab">
      <his-emr-section [heading]="'emr.s.bodyMap' | translate" class="anatomical-map-tab__map">
        <div class="anatomical-map-tab__view-toggle">
          <gl-button
            [variant]="view() === 'AnteriorBody' ? 'primary' : 'secondary'"
            (pressed)="setView('AnteriorBody')"
          >{{ 'emr.s.front' | translate }}</gl-button>
          <gl-button
            [variant]="view() === 'PosteriorBody' ? 'primary' : 'secondary'"
            (pressed)="setView('PosteriorBody')"
          >{{ 'emr.s.back' | translate }}</gl-button>
        </div>

        <his-emr-body-map
          [view]="view()"
          [annotations]="annotations()"
          [findingStructureCodes]="findingStructureCodes()"
          [selectedRegion]="selectedRegion()"
          (regionSelected)="onRegionSelected($event)"
          (pointSelected)="selectedPoint.set($event)"
        />

        <label class="anatomical-map-tab__field" for="anatomical-map-tab-structure-picker">
          {{ 'emr.s.orSearchTheFullStructureList' | translate }}
          <p-select
            inputId="anatomical-map-tab-structure-picker"
            [options]="structureOptions()"
            optionLabel="label"
            optionValue="value"
            [ngModel]="structurePickerValue()"
            (ngModelChange)="onStructurePicked($event)"
            [placeholder]="'emr.s.selectStructure' | translate"
          />
        </label>
      </his-emr-section>

      <his-emr-section [heading]="'emr.s.findingsForTheSelectedRegion' | translate" class="anatomical-map-tab__detail">
        @if (selectedStructureId()) {
          <h2>{{ 'emr.s.recordFinding' | translate }} — {{ selectedStructureName() }}</h2>
          <form (ngSubmit)="recordFinding()">
            <pf-dynamic-form [definition]="lateralityCategoryDefinition()" [form]="form" />

            <his-emr-clinical-lookup
              [source]="findingTypeSource"
              [label]="'emr.s.findingType' | translate"
              [item]="findingTypeItem()"
              (itemChange)="onFindingTypeChange($event)"
            />

            <pf-dynamic-form [definition]="detailFieldsDefinition()" [form]="form" />

            <gl-button [loading]="recording()" [disabled]="!formState.valid()" (pressed)="recordFinding()">{{ 'emr.s.recordFinding' | translate }}</gl-button>
          </form>
        } @else {
          <p class="anatomical-map-tab__empty">{{ 'emr.s.clickARegionOnTheBodyMapOrSearchTheStructure' | translate }}</p>
        }

        <h2>{{ 'emr.s.findings' | translate }}</h2>
        @if (loadingFindings()) {
          <p>{{ 'emr.s.loading' | translate }}</p>
        } @else if (findings().length === 0) {
          <p class="anatomical-map-tab__empty">{{ 'emr.s.noAnatomicalFindingsRecorded' | translate }}</p>
        } @else {
          <p-table [value]="findings()">
            <ng-template #header>
              <tr>
                <th>{{ 'emr.s.structure' | translate }}</th><th>{{ 'emr.s.side' | translate }}</th><th>{{ 'emr.s.type' | translate }}</th><th>{{ 'emr.s.severity' | translate }}</th><th>{{ 'emr.s.status' | translate }}</th><th>{{ 'emr.s.diagnoses' | translate }}</th>
                @if (canWrite()) {
                  <th>{{ 'emr.s.actions' | translate }}</th>
                }
              </tr>
            </ng-template>
            <ng-template #body let-finding>
              <tr>
                <td>{{ finding.anatomicalStructureName }}</td>
                <td>{{ finding.laterality | emrEnum }}</td>
                <td>{{ finding.findingTypeName || finding.findingType }}</td>
                <td>{{ finding.severity | emrEnum }}</td>
                <td>
                  {{ finding.clinicalStatus | emrEnum }}
                  @if (finding.clinicalStatus === 'Resolved' && finding.resolutionDate) {
                    <span class="anatomical-map-tab__muted" dir="ltr">({{ finding.resolutionDate }})</span>
                  }
                </td>
                <td>
                  @if (diagnosisLabel(finding.confirmedDiagnosisId); as confirmed) {
                    <div><span class="anatomical-map-tab__muted">{{ 'emr.s.confirmed' | translate }}:</span> {{ confirmed }}</div>
                  }
                  @if (diagnosisLabel(finding.suspectedDiagnosisId); as suspected) {
                    <div><span class="anatomical-map-tab__muted">{{ 'emr.s.suspected' | translate }}:</span> {{ suspected }}</div>
                  }
                  @if (!finding.confirmedDiagnosisId && !finding.suspectedDiagnosisId) {
                    —
                  }
                </td>
                @if (canWrite()) {
                  <td>
                    <gl-button variant="secondary" (pressed)="openStatusForm(finding)">{{ 'emr.s.changeStatus' | translate }}</gl-button>
                    <gl-button variant="secondary" (pressed)="openDiagnosisForm(finding)">{{ 'emr.s.linkDiagnoses' | translate }}</gl-button>
                    @if (annotationFor(finding.id); as marker) {
                      <gl-button variant="secondary" (pressed)="removeMarker(marker.id)">{{ 'emr.s.removeMarker' | translate }}</gl-button>
                    }
                  </td>
                }
              </tr>
            </ng-template>
          </p-table>
        }

        @if (diagnosisTarget(); as finding) {
          <form class="anatomical-map-tab__status-form" (ngSubmit)="saveDiagnoses(finding)">
            <p class="anatomical-map-tab__status-title">
              {{ 'emr.s.linkDiagnoses' | translate }} — {{ finding.anatomicalStructureName }} · {{ finding.findingTypeName || finding.findingType }}
            </p>
            @if (diagnosisOptions().length === 0) {
              <p class="anatomical-map-tab__muted">{{ 'emr.s.noDiagnosesToLink' | translate }}</p>
            } @else {
              <label for="anatomical-map-tab-suspected">{{ 'emr.s.suspected' | translate }}</label>
              <p-select inputId="anatomical-map-tab-suspected" name="suspected" [options]="diagnosisOptions()" optionLabel="label" optionValue="value"
                [showClear]="true" [filter]="true" [ngModel]="suspectedId()" (ngModelChange)="suspectedId.set($event ?? null)" />
              <label for="anatomical-map-tab-confirmed">{{ 'emr.s.confirmed' | translate }}</label>
              <p-select inputId="anatomical-map-tab-confirmed" name="confirmed" [options]="diagnosisOptions()" optionLabel="label" optionValue="value"
                [showClear]="true" [filter]="true" [ngModel]="confirmedId()" (ngModelChange)="confirmedId.set($event ?? null)" />
            }
            <div class="anatomical-map-tab__status-actions">
              <gl-button variant="secondary" (pressed)="diagnosisTarget.set(null)">{{ 'emr.s.cancel' | translate }}</gl-button>
              <gl-button [loading]="savingDiagnoses()" [disabled]="savingDiagnoses() || diagnosisOptions().length === 0" (pressed)="saveDiagnoses(finding)">{{ 'emr.s.save' | translate }}</gl-button>
            </div>
          </form>
        }

        @if (statusTarget(); as finding) {
          <form class="anatomical-map-tab__status-form" (ngSubmit)="saveStatus(finding)">
            <p class="anatomical-map-tab__status-title">
              {{ 'emr.s.changeStatus' | translate }} — {{ finding.anatomicalStructureName }} · {{ finding.findingTypeName || finding.findingType }}
            </p>
            <label for="anatomical-map-tab-status">{{ 'emr.s.status' | translate }}</label>
            <p-select inputId="anatomical-map-tab-status" name="status" [options]="clinicalStatusOptions" [ngModel]="newStatus()" (ngModelChange)="newStatus.set($event)">
              <ng-template #item let-option>{{ option | emrEnum }}</ng-template>
              <ng-template #selectedItem let-option>{{ option | emrEnum }}</ng-template>
            </p-select>
            @if (newStatus() === 'Resolved') {
              <label for="anatomical-map-tab-resolved">{{ 'emr.s.resolutionDate' | translate }} *</label>
              <input pInputText id="anatomical-map-tab-resolved" name="resolutionDate" type="date" [max]="today" [ngModel]="resolutionDate()" (ngModelChange)="resolutionDate.set($event)" />
            }
            <div class="anatomical-map-tab__status-actions">
              <gl-button variant="secondary" (pressed)="statusTarget.set(null)">{{ 'emr.s.cancel' | translate }}</gl-button>
              <gl-button [loading]="savingStatus()" [disabled]="!canSaveStatus(finding)" (pressed)="saveStatus(finding)">{{ 'emr.s.save' | translate }}</gl-button>
            </div>
          </form>
        }
      </his-emr-section>
    </div>
  `,
  styles: `
    .anatomical-map-tab__muted { color: var(--gl-color-text-muted); font-size: 12px; }
    .anatomical-map-tab__status-form {
      display: grid;
      gap: 8px;
      max-width: 420px;
      margin-top: 12px;
      padding: 14px;
      border: 1px solid var(--gl-color-border);
      border-radius: 10px;
    }
    .anatomical-map-tab__status-title { margin: 0; font-weight: 600; }
    .anatomical-map-tab__status-actions { display: flex; flex-wrap: wrap; justify-content: flex-end; gap: 8px; }
  `,
})
export class AnatomicalMapTabComponent implements OnInit {
  @Input({ required: true }) patientId!: string;

  private readonly structureService = inject(AnatomicalStructureService);
  private readonly findingService = inject(AnatomicalFindingService);
  private readonly annotationService = inject(AnatomicalAnnotationService);
  private readonly toastService = inject(ToastService);
  private readonly translate = inject(TranslateService);
  private readonly permissionService = inject(PermissionService);

  protected readonly canWrite = computed(() => this.permissionService.hasPermission('emr:anatomical-findings:write'));
  protected readonly clinicalStatusOptions = FINDING_CLINICAL_STATUS_OPTIONS;
  protected readonly today = localDateKey(new Date());
  protected readonly statusTarget = signal<AnatomicalFinding | null>(null);
  protected readonly newStatus = signal<FindingClinicalStatus>('Active');
  protected readonly resolutionDate = signal('');
  protected readonly savingStatus = signal(false);

  private readonly diagnosisService = inject(DiagnosisService);
  private readonly diagnoses = signal<Diagnosis[]>([]);
  protected readonly diagnosisOptions = computed(() =>
    this.diagnoses().map((d) => ({ label: `${d.codeDisplay || d.clinicalText} (${d.code}) · ${localDay(d.diagnosedAt)}`, value: d.id })),
  );
  protected readonly diagnosisTarget = signal<AnatomicalFinding | null>(null);
  protected readonly suspectedId = signal<string | null>(null);
  protected readonly confirmedId = signal<string | null>(null);
  protected readonly savingDiagnoses = signal(false);

  protected readonly view = signal<'AnteriorBody' | 'PosteriorBody'>('AnteriorBody');
  protected readonly structures = signal<AnatomicalStructure[]>([]);
  protected readonly findings = signal<AnatomicalFinding[]>([]);
  protected readonly annotations = signal<AnatomicalAnnotation[]>([]);
  protected readonly loadingFindings = signal(false);
  protected readonly recording = signal(false);

  protected readonly selectedRegion = signal<BodyRegion | null>(null);
  /** The exact spot clicked on the map; a finding recorded from it gets a marker there. */
  protected readonly selectedPoint = signal<{ x: number; y: number } | null>(null);
  protected readonly selectedStructureId = signal<string | null>(null);
  protected readonly findingTypeItem = signal<ClinicalLookupItem | null>(null);

  protected readonly findingTypeSource: ClinicalLookupSource = { kind: 'catalog', catalog: 'finding-type' };

  protected readonly categoryOptions = FINDING_CATEGORY_OPTIONS;
  protected readonly severityOptions = FINDING_SEVERITY_OPTIONS;
  protected readonly verificationOptions = FINDING_VERIFICATION_STATUS_OPTIONS;
  protected readonly lateralityOptions: Laterality[] = ['Left', 'Right', 'Bilateral'];

  protected readonly lateralityFieldOptions = computed<readonly FieldOption[]>(() => {
    this.translate.currentLang();
    return this.lateralityOptions.map((value) => ({ id: value, label: enumLabel(this.translate, value) }));
  });
  protected readonly categoryFieldOptions = computed<readonly FieldOption[]>(() => {
    this.translate.currentLang();
    return this.categoryOptions.map((value) => ({ id: value, label: enumLabel(this.translate, value) }));
  });
  protected readonly severityFieldOptions = computed<readonly FieldOption[]>(() => {
    this.translate.currentLang();
    return this.severityOptions.map((value) => ({ id: value, label: enumLabel(this.translate, value) }));
  });
  protected readonly verificationFieldOptions = computed<readonly FieldOption[]>(() => {
    this.translate.currentLang();
    return this.verificationOptions.map((value) => ({ id: value, label: enumLabel(this.translate, value) }));
  });

  protected readonly structurePickerValue = signal<string | null>(null);
  protected readonly structureOptions = computed(() =>
    this.structures().map((structure) => ({ label: structure.displayName, value: structure.id })),
  );

  private static readonly FORM_FIELDS: readonly FieldDefinition[] = [
    { key: 'laterality', fieldType: 'select', required: true },
    { key: 'findingCategory', fieldType: 'select', required: true },
    { key: 'findingType', fieldType: 'text' },
    { key: 'description', fieldType: 'text', required: true },
    { key: 'severity', fieldType: 'select', required: true },
    { key: 'verificationStatus', fieldType: 'select', required: true },
    { key: 'onsetDate', fieldType: 'date' },
    { key: 'clinicianNotes', fieldType: 'text' },
  ];

  protected readonly form = buildFormGroup(
    { id: 'anatomical-finding', fields: AnatomicalMapTabComponent.FORM_FIELDS },
    {
      laterality: 'NotApplicable' as Laterality,
      findingCategory: 'Symptom' as FindingCategory,
      findingType: '',
      description: '',
      severity: 'Unknown' as FindingSeverity,
      verificationStatus: 'Unconfirmed' as FindingVerificationStatus,
      onsetDate: '',
      clinicianNotes: '',
    },
  );
  protected readonly formState = trackFormInstanceState(this.form);

  private readonly fieldsByKey = computed<Record<string, FieldDefinition>>(() => {
    this.translate.currentLang();

    return {
      laterality: { ...AnatomicalMapTabComponent.FORM_FIELDS[0], label: this.translate.instant('emr.s.laterality'), props: { options: this.lateralityFieldOptions() } },
      findingCategory: { ...AnatomicalMapTabComponent.FORM_FIELDS[1], label: this.translate.instant('emr.s.category'), props: { options: this.categoryFieldOptions() } },
      findingType: { ...AnatomicalMapTabComponent.FORM_FIELDS[2], label: this.translate.instant('emr.s.findingTypeOtherNotInCatalog') },
      description: { ...AnatomicalMapTabComponent.FORM_FIELDS[3], label: this.translate.instant('emr.s.description') },
      severity: { ...AnatomicalMapTabComponent.FORM_FIELDS[4], label: this.translate.instant('emr.s.severity'), props: { options: this.severityFieldOptions() } },
      verificationStatus: { ...AnatomicalMapTabComponent.FORM_FIELDS[5], label: this.translate.instant('emr.s.verification'), props: { options: this.verificationFieldOptions() } },
      onsetDate: { ...AnatomicalMapTabComponent.FORM_FIELDS[6], label: this.translate.instant('emr.s.onsetDate') },
      clinicianNotes: { ...AnatomicalMapTabComponent.FORM_FIELDS[7], label: this.translate.instant('emr.s.clinicianNotes') },
    };
  });

  protected readonly lateralityCategoryDefinition = computed<FormDefinition>(() => {
    const keys = this.selectedStructureSupportsLaterality() ? ['laterality', 'findingCategory'] : ['findingCategory'];
    return { id: 'anatomical-finding-main', fields: keys.map((key) => this.fieldsByKey()[key]) };
  });

  protected readonly detailFieldsDefinition = computed<FormDefinition>(() => {
    const keys = this.findingTypeItem()
      ? ['description', 'severity', 'verificationStatus', 'onsetDate', 'clinicianNotes']
      : ['findingType', 'description', 'severity', 'verificationStatus', 'onsetDate', 'clinicianNotes'];
    return { id: 'anatomical-finding-detail', fields: keys.map((key) => this.fieldsByKey()[key]) };
  });

  protected findingStructureCodes(): Set<string> {
    const structureCodeById = new Map(this.structures().map((s) => [s.id, s.code]));
    const codes = this.findings()
      .map((f) => structureCodeById.get(f.anatomicalStructureId))
      .filter((code): code is string => code !== undefined);

    return new Set(codes);
  }

  protected selectedStructureName(): string {
    return this.structures().find((s) => s.id === this.selectedStructureId())?.displayName ?? '';
  }

  protected selectedStructureSupportsLaterality(): boolean {
    return this.structures().find((s) => s.id === this.selectedStructureId())?.supportsLaterality ?? false;
  }

  constructor() {
    registerDefaultFields(inject(FieldRegistryService));
  }

  ngOnInit(): void {
    this.structureService.list().subscribe((structures) => this.structures.set(structures));
    this.loadFindings();
    this.loadAnnotations();
    this.loadDiagnoses();
  }

  protected setView(view: 'AnteriorBody' | 'PosteriorBody'): void {
    this.view.set(view);
    this.selectedRegion.set(null);
    this.selectedPoint.set(null);
    this.loadAnnotations();
  }

  protected onRegionSelected(region: BodyRegion): void {
    this.selectedRegion.set(region);
    this.structurePickerValue.set(null);

    const structure = this.structures().find((s) => s.code === region.code);

    if (!structure) {
      this.toastService.error(this.translate.instant('emr.s.noCatalogEntryForRegion', { code: region.code }));
      return;
    }

    this.selectedStructureId.set(structure.id);
    this.form.patchValue({ laterality: region.laterality });
  }

  protected onStructurePicked(structureId: string | null): void {
    if (!structureId) {
      return;
    }

    this.selectedPoint.set(null);

    this.structurePickerValue.set(structureId);
    this.selectedRegion.set(null);
    this.selectedStructureId.set(structureId);
    this.form.patchValue({ laterality: 'NotApplicable' });
  }

  /**
   * Picking from the catalog clears the typed fallback, so a finding never carries two different
   * answers to "what is it" -- the catalog term wins and the free-text box goes away.
   */
  protected onFindingTypeChange(item: ClinicalLookupItem | null): void {
    this.findingTypeItem.set(item);

    if (item) {
      this.form.controls['findingType'].setValue('');
    }
  }

  protected recordFinding(): void {
    const structureId = this.selectedStructureId();

    if (!structureId || !this.formState.valid()) {
      return;
    }

    const value = this.form.getRawValue();
    this.recording.set(true);

    this.findingService
      .record({
        patientId: this.patientId,
        anatomicalStructureId: structureId,
        laterality: value.laterality,
        findingCategory: value.findingCategory,
        findingTypeItemId: this.findingTypeItem()?.id ?? null,
        findingType: this.findingTypeItem()?.nameEn ?? value.findingType,
        description: value.description,
        severity: value.severity,
        verificationStatus: value.verificationStatus,
        encounterId: null,
        position: null,
        surface: null,
        depth: null,
        clinicianNotes: value.clinicianNotes || null,
        codeSystem: null,
        code: null,
        codeDisplay: null,
        onsetDate: value.onsetDate || null,
      })
      .subscribe({
        next: ({ id }) => {
          this.addMarker(id);
          this.toastService.success(this.translate.instant('emr.s.anatomicalFindingRecorded'));
          this.findingTypeItem.set(null);
          this.form.reset({
            laterality: 'NotApplicable',
            findingCategory: 'Symptom',
            findingType: '',
            description: '',
            severity: 'Unknown',
            verificationStatus: 'Unconfirmed',
            onsetDate: '',
            clinicianNotes: '',
          });
          this.recording.set(false);
          this.loadFindings();
        },
        error: () => {
          this.toastService.error(this.translate.instant('emr.s.failedToRecordAnatomicalFinding'));
          this.recording.set(false);
        },
      });
  }

  /** The marker of a finding on the view being shown, if it has one. */
  protected annotationFor(findingId: string): AnatomicalAnnotation | null {
    return this.annotations().find((annotation) => annotation.anatomicalFindingId === findingId) ?? null;
  }

  protected removeMarker(annotationId: string): void {
    this.annotationService.remove(annotationId).subscribe({
      next: () => {
        this.toastService.success(this.translate.instant('emr.s.markerRemovedFromBodyMap'));
        this.loadAnnotations();
      },
      error: () => this.toastService.error(this.translate.instant('emr.s.failedToRemoveMarker')),
    });
  }

  /** A finding recorded by clicking the map keeps the clicked spot; one picked from the list has none. */
  private addMarker(findingId: string): void {
    const point = this.selectedPoint();
    if (!point || !this.selectedRegion()) {
      return;
    }

    this.annotationService
      .add({ anatomicalFindingId: findingId, bodyMapView: this.view(), coordinateX: point.x, coordinateY: point.y, regionId: this.selectedRegion()?.code ?? null })
      .subscribe({
        next: () => this.loadAnnotations(),
        error: () => this.toastService.error(this.translate.instant('emr.s.findingRecordedMarkerNotPlaced')),
      });
    this.selectedPoint.set(null);
  }

  protected diagnosisLabel(id: string | null): string | null {
    if (!id) {
      return null;
    }
    const diagnosis = this.diagnoses().find((d) => d.id === id);
    return diagnosis ? `${diagnosis.codeDisplay || diagnosis.clinicalText} (${diagnosis.code})` : null;
  }

  /** Only this patient's recorded diagnoses can be linked -- the server enforces the same. */
  protected openDiagnosisForm(finding: AnatomicalFinding): void {
    this.statusTarget.set(null);
    this.suspectedId.set(finding.suspectedDiagnosisId);
    this.confirmedId.set(finding.confirmedDiagnosisId);
    this.diagnosisTarget.set(finding);
  }

  protected saveDiagnoses(finding: AnatomicalFinding): void {
    if (this.savingDiagnoses()) {
      return;
    }
    this.savingDiagnoses.set(true);
    this.findingService.linkDiagnoses(finding.id, this.suspectedId(), this.confirmedId()).subscribe({
      next: () => {
        this.toastService.success(this.translate.instant('emr.s.diagnosesLinkedToFinding'));
        this.savingDiagnoses.set(false);
        this.diagnosisTarget.set(null);
        this.loadFindings();
      },
      error: (error: { message?: string }) => {
        this.toastService.error(error?.message || this.translate.instant('emr.s.failedToLinkDiagnoses'));
        this.savingDiagnoses.set(false);
      },
    });
  }

  private loadDiagnoses(): void {
    this.diagnosisService.listForPatient(this.patientId, null, 100).subscribe({
      next: (page) => this.diagnoses.set([...page.items]),
      error: () => this.diagnoses.set([]),
    });
  }

  protected openStatusForm(finding: AnatomicalFinding): void {
    this.diagnosisTarget.set(null);
    this.newStatus.set(finding.clinicalStatus);
    this.resolutionDate.set(finding.resolutionDate ?? this.today);
    this.statusTarget.set(finding);
  }

  /** The domain requires a resolution date for Resolved; saving the unchanged status is a no-op, so it is refused. */
  protected canSaveStatus(finding: AnatomicalFinding): boolean {
    if (this.savingStatus() || this.newStatus() === finding.clinicalStatus) {
      return false;
    }
    return this.newStatus() !== 'Resolved' || this.resolutionDate().length > 0;
  }

  protected saveStatus(finding: AnatomicalFinding): void {
    if (!this.canSaveStatus(finding)) {
      return;
    }

    this.savingStatus.set(true);
    const resolutionDate = this.newStatus() === 'Resolved' ? this.resolutionDate() : null;

    this.findingService.updateStatus(finding.id, this.newStatus(), resolutionDate).subscribe({
      next: () => {
        this.toastService.success(this.translate.instant('emr.s.findingStatusUpdated'));
        this.savingStatus.set(false);
        this.statusTarget.set(null);
        this.loadFindings();
      },
      error: (error: { message?: string }) => {
        this.toastService.error(error?.message || this.translate.instant('emr.s.failedToUpdateFindingStatus'));
        this.savingStatus.set(false);
      },
    });
  }

  private loadFindings(): void {
    this.loadingFindings.set(true);

    this.findingService.listForPatient(this.patientId).subscribe({
      next: (findings) => {
        this.findings.set(findings);
        this.loadingFindings.set(false);
      },
      error: () => {
        this.toastService.error(this.translate.instant('emr.s.failedToLoadAnatomicalFindings'));
        this.loadingFindings.set(false);
      },
    });
  }

  private loadAnnotations(): void {
    this.annotationService.listForView(this.patientId, this.view()).subscribe({
      next: (annotations) => this.annotations.set(annotations),
      error: () => this.toastService.error(this.translate.instant('emr.s.failedToLoadBodyMapAnnotations')),
    });
  }
}
