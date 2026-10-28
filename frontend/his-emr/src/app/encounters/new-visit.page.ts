import { ChangeDetectionStrategy, Component, DestroyRef, computed, inject, signal } from '@angular/core';
import { takeUntilDestroyed, toSignal } from '@angular/core/rxjs-interop';
import { FormsModule, Validators } from '@angular/forms';
import { ActivatedRoute, Router, RouterLink } from '@angular/router';
import { TranslatePipe, TranslateService } from '@ngx-translate/core';
import { AppShellLayoutComponent, ButtonComponent, PermissionService, ToastService } from '@greenland/his-shared';
import type { FieldDefinition, FieldOption, FormDefinition } from '@greenland/forms';
import { DynamicFormComponent, FieldRegistryService, buildFormGroup, registerDefaultFields, trackFormInstanceState } from '@greenland/forms';
import { AutoComplete, AutoCompleteCompleteEvent, AutoCompleteModule } from 'primeng/autocomplete';
import { SelectModule } from 'primeng/select';
import { catchError, forkJoin, map, of, startWith, switchMap } from 'rxjs';
import { ClinicalLookupItem, ClinicalLookupSource, ClinicalReferenceService } from '../clinical-reference/clinical-reference.service';
import { ClinicalLookupComponent } from '../clinical-reference/clinical-lookup.component';
import { EmrNavComponent } from '../shared/emr-nav.component';
import {
  BIOLOGICAL_SEX_OPTIONS,
  BiologicalSex,
  CreatePatientRequest,
  PatientSearchResult,
} from '../patients/patient.models';
import { PatientService } from '../patients/patient.service';
import { ENCOUNTER_TYPE_OPTIONS, EncounterType } from '../encounters/encounter.models';
import { EncounterService } from '../encounters/encounter.service';
import { AnatomicalFindingService } from '../anatomical-findings/anatomical-finding.service';
import { Laterality } from '../anatomical-findings/anatomical-finding.models';
import { AnatomicalStructureService } from '../anatomical-structures/anatomical-structure.service';
import { BodyRegionPick, InjuryBodyMapComponent } from './new-visit/injury-body-map.component';
import { defaultDepartment, defaultFacility } from './encounter-defaults';
import { ChartPoint, mirrorPoint } from '../body-chart/body-chart.models';
import { SelectedPatient, SelectedPatientCardComponent } from './new-visit/selected-patient-card.component';
import { VisitStep, VisitStepperComponent } from './new-visit/visit-stepper.component';
import { PhoneInputComponent } from '../shared/phone-input.component';
import { BedPickerComponent } from '../adt/bed-picker.component';
import { AdtService } from '../adt/adt.service';
import { AppointmentService } from '../appointments/appointment.service';
import { QueueService } from '../queue/queue.service';
import { ADMISSION_TYPE_OPTIONS, AdmissionSource, AdmissionType, AvailableBed } from '../adt/adt.models';
import { VisitSummaryComponent, VisitSummaryDetails } from './new-visit/visit-summary.component';
import {
  BodyRegion,
  INJURY_DESCRIPTION_MAX,
  injuryMarks,
  INJURY_LATERALITIES,
  InjuryDraft,
  lateralityKey,
  PAIN_SCORES,
  painBandKey,
  severityForPain,
} from './new-visit/injury.models';

/** A search hit with the display name the picker needs; the API returns the parts, not the whole. */
interface PatientOption extends PatientSearchResult {
  fullName: string;
}

/**
 * Screen: New visit. The one thing a front desk does all day, in one place.
 *
 * Four steps on one screen: the patient, the visit, what hurts, then a summary to confirm. A visit
 * starts with a patient, and the patient either exists or does not -- so the screen asks that first
 * and refuses to guess. Searching before registering is deliberate: registering first and checking
 * later is how a hospital ends up with the same person under three MRNs.
 *
 * Injuries are picked on a body map and recorded as anatomical findings against the new encounter:
 * structure, side, injury type, pain score, swelling and range of motion are all reference data or
 * numbers, and only the description is narrative.
 */
@Component({
  selector: 'his-emr-new-visit-page',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [
    AppShellLayoutComponent,
    RouterLink,
    FormsModule,
    TranslatePipe,
    EmrNavComponent,
    PhoneInputComponent,
    BedPickerComponent,
    ClinicalLookupComponent,
    InjuryBodyMapComponent,
    SelectedPatientCardComponent,
    VisitStepperComponent,
    VisitSummaryComponent,
    ButtonComponent,
    DynamicFormComponent,
    AutoCompleteModule,
    SelectModule,
  ],
  templateUrl: './new-visit.page.html',
  styleUrl: './new-visit.page.scss',
})
export class NewVisitPage {
  private readonly patientService = inject(PatientService);
  private readonly encounterService = inject(EncounterService);
  private readonly findingService = inject(AnatomicalFindingService);
  private readonly toastService = inject(ToastService);
  private readonly translate = inject(TranslateService);
  private readonly router = inject(Router);
  private readonly destroyRef = inject(DestroyRef);
  private readonly adtService = inject(AdtService);
  private readonly permissionService = inject(PermissionService);
  private readonly route = inject(ActivatedRoute);
  private readonly referenceService = inject(ClinicalReferenceService);
  private readonly appointmentService = inject(AppointmentService);
  private readonly queueService = inject(QueueService);

  /** The appointment this visit is for (Start visit on the appointments board); completed once the visit opens. */
  private readonly appointmentId = this.route.snapshot.queryParamMap.get('appointmentId');

  /** The queue place this visit is for (Start visit on the waiting queue); moved to "with the doctor" once open. */
  private readonly queueEntryId = this.route.snapshot.queryParamMap.get('queueEntryId');

  protected readonly textMax = INJURY_DESCRIPTION_MAX;
  protected readonly lateralityKey = lateralityKey;
  protected readonly lateralities = INJURY_LATERALITIES;
  protected readonly steps: readonly VisitStep[] = [
    { index: 1, labelKey: 'emr.s.stepPatient' },
    { index: 2, labelKey: 'emr.s.stepViewDetails' },
    { index: 3, labelKey: 'emr.s.stepExamination' },
    { index: 4, labelKey: 'emr.s.summary' },
  ];

  protected readonly view = signal<'form' | 'summary'>('form');
  protected readonly mode = signal<'existing' | 'new'>('existing');
  protected readonly saving = signal(false);
  protected readonly savingPatient = signal(false);
  protected readonly patientSuggestions = signal<PatientOption[]>([]);
  protected readonly chosenPatient = signal<SelectedPatient | null>(null);
  protected readonly department = signal<ClinicalLookupItem | null>(null);
  /** Fixed: the hospital has one facility (see encounter-defaults). */
  protected readonly facility = signal<ClinicalLookupItem | null>(null);
  /** The facility catalog has nothing to open the visit in; said on the form rather than blocking it silently. */
  protected readonly facilityMissing = signal(false);
  protected readonly provider = signal<ClinicalLookupItem | null>(null);
  protected readonly reason = signal<ClinicalLookupItem | null>(null);

  // --- hospital stay ------------------------------------------------------------------------------
  /** Whether the patient stays overnight; Yes admits them to `bed` once the visit is open. */
  protected readonly stay = signal(false);
  protected readonly admissionType = signal<AdmissionType>('Elective');
  protected readonly bed = signal<AvailableBed | null>(null);
  protected readonly canAdmit = computed(() => this.permissionService.hasPermission('emr:adt:write'));
  protected readonly admissionTypeOptions = computed(() => {
    this.translate.currentLang();
    return ADMISSION_TYPE_OPTIONS.map((type) => ({ value: type, label: this.translate.instant(`emr.s.admissionType${type}`) }));
  });

  protected readonly sexFieldOptions = computed<readonly FieldOption[]>(() => {
    this.translate.currentLang();
    return BIOLOGICAL_SEX_OPTIONS.map((o) => ({ id: o.value, label: this.translate.instant(o.labelKey) }));
  });
  /** Visit types with labels in the UI language, for the searchable visit-type field. */
  protected readonly encounterTypeOptions = computed(() => {
    this.translate.currentLang();
    return ENCOUNTER_TYPE_OPTIONS.map((value) => ({ value, label: this.translate.instant(`emr.s.encounterType${value}`) }));
  });
  protected readonly encounterTypeSuggestions = signal<{ value: EncounterType; label: string }[]>([]);
  private readonly encounterTypeValue = signal<EncounterType>('Outpatient');
  protected readonly encounterTypeOption = computed(
    () => this.encounterTypeOptions().find((option) => option.value === this.encounterTypeValue()) ?? null,
  );
  protected readonly departmentSource: ClinicalLookupSource = { kind: 'catalog', catalog: 'department' };
  protected readonly providerSource: ClinicalLookupSource = { kind: 'users' };
  protected readonly injuryTypeSource: ClinicalLookupSource = { kind: 'catalog', catalog: 'finding-type' };
  protected readonly rangeOfMotionSource: ClinicalLookupSource = { kind: 'catalog', catalog: 'range-of-motion' };

  private static readonly PATIENT_FORM_FIELDS: readonly FieldDefinition[] = [
    { key: 'firstName', fieldType: 'text', required: true },
    { key: 'lastName', fieldType: 'text', required: true },
    { key: 'dateOfBirth', fieldType: 'date', required: true },
    { key: 'biologicalSex', fieldType: 'select', required: true },
    { key: 'nationalId', fieldType: 'text' },
    { key: 'phoneNumber', fieldType: 'text' },
  ];

  protected readonly patientForm = buildFormGroup({ id: 'new-visit-patient', fields: NewVisitPage.PATIENT_FORM_FIELDS }, {});
  protected readonly patientFormState = trackFormInstanceState(this.patientForm);

  protected readonly patientFormDefinition = computed<FormDefinition>(() => {
    this.translate.currentLang();
    return {
      id: 'new-visit-patient',
      fields: [
        { ...NewVisitPage.PATIENT_FORM_FIELDS[0], label: this.translate.instant('emr.s.firstName') },
        { ...NewVisitPage.PATIENT_FORM_FIELDS[1], label: this.translate.instant('emr.s.lastName') },
        { ...NewVisitPage.PATIENT_FORM_FIELDS[2], label: this.translate.instant('emr.s.dateOfBirth') },
        { ...NewVisitPage.PATIENT_FORM_FIELDS[3], label: this.translate.instant('emr.s.biologicalSex'), props: { options: this.sexFieldOptions() } },
        { ...NewVisitPage.PATIENT_FORM_FIELDS[4], label: this.translate.instant('emr.s.nationalId') },
      ],
    };
  });

  // encounterType is driven entirely by the visit-type autocomplete (selectEncounterType()) and
  // chiefComplaint by its own textarea+counter below -- both live in this FormGroup for validity
  // tracking but are never rendered by pf-dynamic-form, same treatment as a bed-picker-driven field.
  private static readonly VISIT_FORM_FIELDS: readonly FieldDefinition[] = [
    { key: 'encounterType', fieldType: 'select', required: true },
    { key: 'chiefComplaint', fieldType: 'textarea', required: true, validators: [Validators.maxLength(INJURY_DESCRIPTION_MAX)] },
  ];

  protected readonly visitForm = buildFormGroup(
    { id: 'new-visit-visit', fields: NewVisitPage.VISIT_FORM_FIELDS },
    { encounterType: 'Outpatient' as EncounterType },
  );

  private readonly visitFormValid = toSignal(
    this.visitForm.statusChanges.pipe(
      startWith(this.visitForm.status),
      map(() => this.visitForm.valid && this.visitForm.controls['chiefComplaint'].value.trim().length > 0),
    ),
    { initialValue: false },
  );

  // --- injury draft -------------------------------------------------------------------------------

  /** Anatomical-structure ids by code, so a map region resolves to a real master row. */
  private readonly structureIds = toSignal(
    inject(AnatomicalStructureService)
      .list()
      .pipe(
        map((structures) => new Map(structures.map((s) => [s.code, s.id] as const))),
        catchError(() => of(new Map<string, string>())),
      ),
    { initialValue: new Map<string, string>() },
  );

  protected readonly availableStructures = computed<ReadonlySet<string>>(() => new Set(this.structureIds().keys()));

  protected readonly injuries = signal<InjuryDraft[]>([]);
  protected readonly region = signal<BodyRegion | null>(null);
  protected readonly laterality = signal<Laterality>('NotApplicable');
  /** Where the injury being written is marked on the body chart. */
  protected readonly point = signal<ChartPoint | null>(null);
  /** One circle per injury already added, then the one being written, numbered in that order. */
  protected readonly injuryMarks = computed(() => injuryMarks([...this.injuries().map((injury) => injury.point), this.point()]));
  protected readonly currentMark = computed(() => (this.point() ? this.injuries().length : null));
  protected readonly injuryType = signal<ClinicalLookupItem | null>(null);
  protected readonly painScore = signal<number | null>(null);
  protected readonly swelling = signal<boolean | null>(null);
  protected readonly rangeOfMotion = signal<ClinicalLookupItem | null>(null);
  protected readonly injuryDescription = signal('');

  protected readonly painOptions = computed(() => {
    // Read for its dependency: the labels are re-translated when the language switches.
    this.translate.currentLang();
    return PAIN_SCORES.map((value) => ({
      value,
      label: `${value} — ${this.translate.instant(painBandKey(value))}`,
    }));
  });

  protected readonly injuryDraftComplete = computed(
    () =>
      this.region() !== null &&
      this.injuryType() !== null &&
      this.painScore() !== null &&
      this.swelling() !== null &&
      this.rangeOfMotion() !== null &&
      this.injuryDescription().trim().length > 0,
  );

  /** A region picked but not finished blocks moving on, so half an injury is never silently dropped. */
  private readonly injuryDraftPending = computed(() => this.region() !== null && !this.injuryDraftComplete());

  /**
   * The reasons a visit can be for, narrowed to the department that will see the patient. There is
   * no useful list before the department is known.
   */
  protected readonly reasonSource = computed<ClinicalLookupSource | null>(() => {
    const departmentCode = this.department()?.code;

    return departmentCode ? { kind: 'catalog', catalog: 'visit-reason', parentCode: departmentCode } : null;
  });

  protected readonly patientChosen = computed(() => this.chosenPatient() !== null);

  private readonly visitDetailsComplete = computed(
    () => this.visitFormValid() && this.facility() !== null && this.provider() !== null && this.reason() !== null,
  );

  protected readonly currentStep = computed(() => {
    if (this.view() === 'summary') {
      return 4;
    }

    if (!this.patientChosen()) {
      return 1;
    }

    return this.visitDetailsComplete() ? 3 : 2;
  });

  protected readonly summaryDetails = computed<VisitSummaryDetails>(() => ({
    encounterType: this.encounterTypeOption()?.label ?? this.visitForm.controls['encounterType'].value,
    department: this.department()?.nameEn ?? null,
    facility: this.facility()?.nameEn ?? null,
    physician: this.provider()?.nameEn ?? null,
    reason: this.reason()?.nameEn ?? null,
    chiefComplaint: this.visitForm.controls['chiefComplaint'].value.trim(),
    stay: this.stayLabel(),
  }));

  private stayLabel(): string {
    const bed = this.bed();

    if (!this.stay() || !bed) {
      return this.translate.instant('emr.s.notAdmittedOutpatient');
    }

    const ward = (this.translate.currentLang() === 'ar' && bed.wardNameAr) || bed.wardNameEn;
    return this.translate.instant('emr.s.admittedTo', { ward, room: bed.roomCode, bed: bed.bedCode });
  }

  protected readonly canReview = computed(
    () =>
      this.patientChosen() &&
      this.visitDetailsComplete() &&
      !this.injuryDraftPending() &&
      (!this.stay() || this.bed() !== null),
  );

  constructor() {
    registerDefaultFields(inject(FieldRegistryService));
    this.prefillFromQuery();
  }

  protected filterEncounterTypes(event: AutoCompleteCompleteEvent): void {
    const query = event.query.trim().toLowerCase();
    this.encounterTypeSuggestions.set(
      this.encounterTypeOptions().filter(
        (option) => !query || option.label.toLowerCase().includes(query) || option.value.toLowerCase().includes(query),
      ),
    );
  }

  /** Only a real option changes the visit type; keystrokes in between leave the last choice standing. */
  protected selectEncounterType(option: { value: EncounterType; label: string } | string | null): void {
    if (option && typeof option !== 'string') {
      this.encounterTypeValue.set(option.value);
      this.visitForm.controls['encounterType'].setValue(option.value);
    }
  }

  protected setStay(stay: boolean): void {
    this.stay.set(stay);

    if (stay && this.visitForm.controls['encounterType'].value === 'Emergency') {
      this.admissionType.set('Emergency');
    }

    if (!stay) {
      this.bed.set(null);
    }
  }

  // --- patient ------------------------------------------------------------------------------------

  protected setMode(mode: 'existing' | 'new'): void {
    if (this.mode() !== mode) {
      this.mode.set(mode);
      this.chosenPatient.set(null);
    }
  }

  protected searchPatients(event: AutoCompleteCompleteEvent): void {
    const term = event.query.trim();

    if (term.length < 2) {
      this.patientSuggestions.set([]);
      return;
    }

    this.patientService.search(term, null, 10).subscribe({
      next: (page) =>
        this.patientSuggestions.set(
          page.items.map((patient) => ({ ...patient, fullName: `${patient.firstName} ${patient.lastName}`.trim() })),
        ),
      error: () => this.patientSuggestions.set([]),
    });
  }

  /** The design's Search button: runs the search on what is typed and opens the results. */
  protected runPatientSearch(autocomplete: AutoComplete): void {
    const input = autocomplete.inputEL()?.nativeElement as HTMLInputElement | undefined;
    autocomplete.search(new Event('input'), input?.value ?? '', 'input');
    input?.focus();
  }

  protected onPatientPicked(value: PatientOption | string | null): void {
    // forceSelection still streams keystrokes through ngModel; only a real selection counts.
    if (value === null || typeof value === 'string') {
      return;
    }

    this.loadSelectedPatient(value.id);
  }

  protected changePatient(): void {
    this.chosenPatient.set(null);
    this.patientSuggestions.set([]);
  }

  /**
   * Registers the patient straight away rather than at the end: the card that follows shows the MRN
   * the chart actually issued, and a visit that then fails to open does not take the registration
   * down with it.
   */
  protected savePatient(): void {
    if (!this.patientFormState.valid() || this.savingPatient()) {
      return;
    }

    this.savingPatient.set(true);
    this.patientService
      .create(this.buildPatient())
      .pipe(
        switchMap(({ id }) => this.patientService.getById(id)),
        takeUntilDestroyed(this.destroyRef),
      )
      .subscribe({
        next: (patient) => {
          this.savingPatient.set(false);
          this.chosenPatient.set(patient);
          this.patientForm.reset();
          this.toastService.success(this.translate.instant('emr.s.patientRegistered'));
        },
        error: (error: { message?: string }) => {
          this.savingPatient.set(false);
          this.toastService.error(error?.message || this.translate.instant('emr.s.patientCreateFailed'));
        },
      });
  }

  // --- visit --------------------------------------------------------------------------------------

  /** A reason belongs to one department, so it cannot survive a change of department. */
  protected changeDepartment(department: ClinicalLookupItem | null): void {
    this.department.set(department);
    this.reason.set(null);
  }

  // --- injuries -----------------------------------------------------------------------------------

  protected pickRegion(pick: BodyRegionPick): void {
    // Re-pointing at the same region only changes the side; anything else starts a fresh injury.
    if (this.region()?.key !== pick.region.key) {
      this.resetInjuryFields();
    }

    this.region.set(pick.region);
    this.laterality.set(pick.laterality);
    this.point.set(pick.point);
  }

  /** Changing the side moves the circle to the patient's other side, so the chart never contradicts the form. */
  protected setLaterality(side: Laterality): void {
    const point = this.point();
    const crosses = (side === 'Left' && this.laterality() === 'Right') || (side === 'Right' && this.laterality() === 'Left');
    if (point && crosses) {
      this.point.set(mirrorPoint(point));
    }
    this.laterality.set(side);
  }

  protected addInjury(): void {
    const draft = this.currentDraft();

    if (draft) {
      this.injuries.update((list) => [...list, draft]);
      this.clearInjuryDraft();
    }
  }

  protected removeInjury(index: number): void {
    this.injuries.update((list) => list.filter((_, i) => i !== index));
  }

  protected clearInjuryDraft(): void {
    this.region.set(null);
    this.laterality.set('NotApplicable');
    this.point.set(null);
    this.resetInjuryFields();
  }

  // --- flow ---------------------------------------------------------------------------------------

  protected review(): void {
    if (!this.canReview()) {
      return;
    }

    // A finished injury still on the form counts; the user should not have to press "add" before "next".
    this.addInjury();
    this.view.set('summary');
  }

  protected cancel(): void {
    this.router.navigate(['/dashboard']);
  }

  protected startVisit(): void {
    const patient = this.chosenPatient();

    if (!patient || !this.canReview() || this.saving()) {
      return;
    }

    this.saving.set(true);
    const value = this.visitForm.getRawValue();

    this.encounterService
      .open({
        patientId: patient.id,
        encounterType: value.encounterType,
        // Derived from the chosen catalog entry rather than typed, so the wording is controlled
        // even while the encounter still stores the reason as text.
        reason: this.reason()?.nameEn ?? '',
        facility: this.facility()?.nameEn ?? '',
        facilityItemId: this.facility()?.id ?? null,
        chiefComplaint: value.chiefComplaint.trim(),
        department: null,
        departmentItemId: this.department()?.id ?? null,
        providerId: this.provider()?.id ?? null,
        location: null,
      })
      .pipe(
        switchMap(({ id: encounterId }) =>
          this.completeAppointment(encounterId).pipe(
            switchMap(() => this.admitIfStaying(patient.id, encounterId, value.encounterType)),
            switchMap((admissionError) =>
              this.recordInjuries(patient.id, encounterId).pipe(map((failedInjuries) => ({ failedInjuries, admissionError }))),
            ),
          ),
        ),
        takeUntilDestroyed(this.destroyRef),
      )
      .subscribe({
        next: ({ failedInjuries, admissionError }) => {
          this.saving.set(false);
          this.toastService.success(this.translate.instant('emr.s.visitStarted'));

          if (admissionError !== null) {
            this.toastService.error(this.translate.instant('emr.s.admissionFailedAfterVisit', { reason: admissionError }));
          } else if (this.stay()) {
            this.toastService.success(this.translate.instant('emr.s.patientAdmitted'));
          }

          if (failedInjuries > 0) {
            this.toastService.error(this.translate.instant('emr.s.injuriesNotSaved', { count: failedInjuries }));
          }

          this.router.navigate(['/patients', patient.id], this.stay() ? { queryParams: { tab: 'admissions' } } : undefined);
        },
        error: (error: { message?: string }) => {
          this.saving.set(false);
          this.toastService.error(error?.message || this.translate.instant('emr.s.visitStartFailed'));
        },
      });
  }

  /**
   * Admits to the chosen bed against the encounter just opened. Like the injuries, a failure does not
   * undo the visit: it is reported (null = admitted or not staying) so it can be redone on the chart.
   */
  private admitIfStaying(patientId: string, encounterId: string, encounterType: EncounterType) {
    const bed = this.bed();

    if (!this.stay() || !bed) {
      return of(null);
    }

    const source: AdmissionSource =
      encounterType === 'Emergency' ? 'EmergencyDepartment' : encounterType === 'Outpatient' ? 'OutpatientClinic' : 'Direct';

    return this.adtService
      .admit({ patientId, encounterId, bedId: bed.bedId, admissionType: this.admissionType(), source })
      .pipe(
        map(() => null),
        catchError((error: { message?: string }) => of(error?.message ?? '')),
      );
  }

  /**
   * One finding per injury, against the encounter just opened. The visit already exists by now, so a
   * failed finding is reported rather than rolled back: it can be re-entered on the chart's body map,
   * and the count says how many to re-enter.
   */
  private recordInjuries(patientId: string, encounterId: string) {
    const structureIds = this.structureIds();
    const requests = this.injuries().map((injury) =>
      this.findingService
        .record({
          patientId,
          encounterId,
          anatomicalStructureId: structureIds.get(injury.region.structureCode) ?? '',
          laterality: injury.laterality,
          findingCategory: 'Injury',
          findingTypeItemId: injury.injuryType.id,
          findingType: injury.injuryType.nameEn,
          description: injury.description,
          severity: severityForPain(injury.painScore),
          verificationStatus: 'Unconfirmed',
          painScore: injury.painScore,
          swelling: injury.swelling,
          rangeOfMotionItemId: injury.rangeOfMotion.id,
          position: null,
          surface: null,
          depth: null,
          clinicianNotes: null,
          codeSystem: null,
          code: null,
          codeDisplay: null,
          onsetDate: null,
        })
        .pipe(
          map(() => 0),
          catchError(() => of(1)),
        ),
    );

    return requests.length
      ? forkJoin(requests).pipe(map((results) => results.reduce((sum, failed) => sum + failed, 0)))
      : of(0);
  }

  private currentDraft(): InjuryDraft | null {
    const region = this.region();
    const injuryType = this.injuryType();
    const painScore = this.painScore();
    const swelling = this.swelling();
    const rangeOfMotion = this.rangeOfMotion();
    const point = this.point();

    if (!this.injuryDraftComplete() || !region || !point || !injuryType || painScore === null || swelling === null || !rangeOfMotion) {
      return null;
    }

    return {
      region,
      point,
      laterality: region.lateral ? this.laterality() : 'NotApplicable',
      injuryType,
      painScore,
      swelling,
      rangeOfMotion,
      description: this.injuryDescription().trim(),
    };
  }

  private resetInjuryFields(): void {
    this.injuryType.set(null);
    this.painScore.set(null);
    this.swelling.set(null);
    this.rangeOfMotion.set(null);
    this.injuryDescription.set('');
  }

  /**
   * Arriving from an appointment (or a chart's "new visit") the patient is already known, and so are
   * the clinic and doctor: they are chosen up front so the desk only confirms them.
   */
  private prefillFromQuery(): void {
    const params = this.route.snapshot.queryParamMap;
    const patientId = params.get('patientId');

    if (patientId) {
      this.loadSelectedPatient(patientId);
    }

    const departmentItemId = params.get('departmentItemId');
    if (departmentItemId) {
      this.preselect(this.departmentSource, departmentItemId, (item) => this.department.set(item));
    } else {
      defaultDepartment(this.referenceService)
        .pipe(takeUntilDestroyed(this.destroyRef))
        .subscribe((item) => this.department.update((chosen) => chosen ?? item));
    }

    defaultFacility(this.referenceService)
      .pipe(takeUntilDestroyed(this.destroyRef))
      .subscribe((item) => {
        this.facility.set(item);
        this.facilityMissing.set(item === null);
      });
    this.preselect({ kind: 'users' }, params.get('providerId'), (item) => this.provider.set(item));
  }

  /** The lookups take a whole item, not an id; small masters (departments, staff) are read once to find it. */
  private preselect(source: ClinicalLookupSource, id: string | null, apply: (item: ClinicalLookupItem) => void): void {
    if (!id) {
      return;
    }

    this.referenceService
      .lookup(source, '', 200)
      .pipe(takeUntilDestroyed(this.destroyRef))
      .subscribe({
        next: (items) => {
          const item = items.find((candidate) => candidate.id === id);
          if (item) {
            apply(item);
          }
        },
        error: () => undefined,
      });
  }

  /**
   * Closes the appointment against the visit just opened. A failure here must not lose the visit, so
   * it is reported and the appointment is left for the desk to close from the board.
   */
  private completeAppointment(encounterId: string) {
    if (!this.appointmentId) {
      return this.startQueueEntry(encounterId);
    }

    return this.appointmentService.complete(this.appointmentId, encounterId).pipe(
      map(() => null),
      catchError(() => {
        this.toastService.error(this.translate.instant('emr.s.appointmentNotClosed'));
        return of(null);
      }),
    );
  }

  /**
   * A walk-in from the queue: the visit is open, so the patient is with the doctor, against this visit.
   * (A booked patient's queue place follows the appointment on the server.) Like the appointment, a
   * failure here is reported and never loses the visit.
   */
  private startQueueEntry(encounterId: string) {
    if (!this.queueEntryId) {
      return of(null);
    }

    return this.queueService.act(this.queueEntryId, 'Start', { encounterId }).pipe(
      map(() => null),
      catchError(() => {
        this.toastService.error(this.translate.instant('emr.s.queueNotUpdated'));
        return of(null);
      }),
    );
  }

  private loadSelectedPatient(id: string): void {
    this.patientService
      .getById(id)
      .pipe(takeUntilDestroyed(this.destroyRef))
      .subscribe({
        next: (patient) => this.chosenPatient.set(patient),
        error: (error: { message?: string }) =>
          this.toastService.error(error?.message || this.translate.instant('emr.s.patientLoadFailed')),
      });
  }

  private buildPatient(): CreatePatientRequest {
    const value = this.patientForm.getRawValue();

    return {
      firstName: value.firstName.trim(),
      lastName: value.lastName.trim(),
      middleName: null,
      dateOfBirth: value.dateOfBirth,
      // Required: create() only runs once the form is valid.
      biologicalSex: value.biologicalSex as BiologicalSex,
      gender: null,
      bloodType: 'Unknown',
      // The phone control writes null when cleared.
      phoneNumber: (value.phoneNumber ?? '').trim() || null,
      email: null,
      addressLine: null,
      city: null,
      nationalId: value.nationalId.trim() || null,
    };
  }
}
