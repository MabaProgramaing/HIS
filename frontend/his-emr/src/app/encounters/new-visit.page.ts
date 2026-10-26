import { ChangeDetectionStrategy, Component, DestroyRef, computed, inject, signal } from '@angular/core';
import { takeUntilDestroyed, toSignal } from '@angular/core/rxjs-interop';
import { FormBuilder, FormsModule, ReactiveFormsModule, Validators } from '@angular/forms';
import { ActivatedRoute, Router, RouterLink } from '@angular/router';
import { TranslatePipe, TranslateService } from '@ngx-translate/core';
import { AppShellLayoutComponent, ButtonComponent, InputComponent, PermissionService, ToastService } from '@greenland/his-shared';
import { AutoComplete, AutoCompleteCompleteEvent, AutoCompleteModule } from 'primeng/autocomplete';
import { SelectModule } from 'primeng/select';
import { catchError, map, of, startWith, switchMap } from 'rxjs';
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
import { PhysioAssessmentFormComponent } from './new-visit/physio-assessment-form.component';
import { emptyPhysioAssessment, PhysioAssessment, toAssessmentRequest } from './new-visit/physio-assessment.models';
import { PhysioAssessmentService } from './new-visit/physio-assessment.service';
import { SelectedPatient, SelectedPatientCardComponent } from './new-visit/selected-patient-card.component';
import { VisitStep, VisitStepperComponent } from './new-visit/visit-stepper.component';
import { PhoneInputComponent } from '../shared/phone-input.component';
import { BedPickerComponent } from '../adt/bed-picker.component';
import { AdtService } from '../adt/adt.service';
import { AppointmentService } from '../appointments/appointment.service';
import { QueueService } from '../queue/queue.service';
import { ADMISSION_TYPE_OPTIONS, AdmissionSource, AdmissionType, AvailableBed } from '../adt/adt.models';
import { VisitSummaryComponent, VisitSummaryDetails } from './new-visit/visit-summary.component';

/** The chief complaint's length limit, as the visit stores it. */
const CHIEF_COMPLAINT_MAX = 500;

/** A search hit with the display name the picker needs; the API returns the parts, not the whole. */
interface PatientOption extends PatientSearchResult {
  fullName: string;
}

/**
 * Screen: New visit. The one thing a front desk does all day, in one place.
 *
 * Four steps on one screen: the patient, the visit, the physiotherapy assessment, then a summary to confirm. A visit
 * starts with a patient, and the patient either exists or does not -- so the screen asks that first
 * and refuses to guess. Searching before registering is deliberate: registering first and checking
 * later is how a hospital ends up with the same person under three MRNs.
 *
 * The assessment (Subjective Examination with the chief complaint, the histories, the objective examination,
 * ICF analysis, goals and plans) is recorded against the new encounter once it is open.
 */
@Component({
  selector: 'his-emr-new-visit-page',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [
    AppShellLayoutComponent,
    RouterLink,
    FormsModule,
    ReactiveFormsModule,
    TranslatePipe,
    EmrNavComponent,
    PhoneInputComponent,
    BedPickerComponent,
    ClinicalLookupComponent,
    PhysioAssessmentFormComponent,
    SelectedPatientCardComponent,
    VisitStepperComponent,
    VisitSummaryComponent,
    ButtonComponent,
    InputComponent,
    AutoCompleteModule,
    SelectModule,
  ],
  templateUrl: './new-visit.page.html',
  styleUrl: './new-visit.page.scss',
})
export class NewVisitPage {
  private readonly patientService = inject(PatientService);
  private readonly encounterService = inject(EncounterService);
  private readonly assessmentService = inject(PhysioAssessmentService);
  private readonly toastService = inject(ToastService);
  private readonly translate = inject(TranslateService);
  private readonly formBuilder = inject(FormBuilder);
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

  protected readonly textMax = CHIEF_COMPLAINT_MAX;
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
  protected readonly facility = signal<ClinicalLookupItem | null>(null);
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

  protected readonly sexOptions = computed(() => {
    this.translate.currentLang();
    return BIOLOGICAL_SEX_OPTIONS.map((o) => ({ value: o.value, label: this.translate.instant(o.labelKey) }));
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
  protected readonly facilitySource: ClinicalLookupSource = { kind: 'catalog', catalog: 'facility' };
  protected readonly providerSource: ClinicalLookupSource = { kind: 'users' };

  protected readonly patientForm = this.formBuilder.nonNullable.group({
    firstName: ['', Validators.required],
    lastName: ['', Validators.required],
    dateOfBirth: ['', Validators.required],
    biologicalSex: [null as BiologicalSex | null, Validators.required],
    nationalId: [''],
    phoneNumber: [''],
  });

  protected readonly visitForm = this.formBuilder.nonNullable.group({
    encounterType: ['Outpatient' as EncounterType, Validators.required],
    chiefComplaint: ['', [Validators.required, Validators.maxLength(CHIEF_COMPLAINT_MAX)]],
  });

  private readonly visitFormValid = toSignal(
    this.visitForm.statusChanges.pipe(
      startWith(this.visitForm.status),
      map(() => this.visitForm.valid && this.visitForm.controls.chiefComplaint.value.trim().length > 0),
    ),
    { initialValue: false },
  );

  /** The physiotherapy assessment, one document the form binds into; read whole when the visit is started. */
  protected readonly assessment = signal<PhysioAssessment>(emptyPhysioAssessment());

  /**
   * The reasons a visit can be for, narrowed to the department that will see the patient. There is
   * no useful list before the department is known.
   */
  protected readonly reasonSource = computed<ClinicalLookupSource | null>(() => {
    const departmentCode = this.department()?.code;

    return departmentCode ? { kind: 'catalog', catalog: 'visit-reason', parentCode: departmentCode } : null;
  });

  protected readonly patientChosen = computed(() => this.chosenPatient() !== null);

  /** Step 2: the visit's own details. The chief complaint now sits in the assessment's Subjective Examination. */
  private readonly visitDetailsComplete = computed(
    () => this.facility() !== null && this.provider() !== null && this.reason() !== null,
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
    encounterType: this.encounterTypeOption()?.label ?? this.visitForm.controls.encounterType.value,
    department: this.department()?.nameEn ?? null,
    facility: this.facility()?.nameEn ?? null,
    physician: this.provider()?.nameEn ?? null,
    reason: this.reason()?.nameEn ?? null,
    chiefComplaint: this.visitForm.controls.chiefComplaint.value.trim(),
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
      this.visitFormValid() &&
      (!this.stay() || this.bed() !== null),
  );

  constructor() {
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
      this.visitForm.controls.encounterType.setValue(option.value);
    }
  }

  protected setStay(stay: boolean): void {
    this.stay.set(stay);

    if (stay && this.visitForm.controls.encounterType.value === 'Emergency') {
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
    if (this.patientForm.invalid || this.savingPatient()) {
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

  // --- flow ---------------------------------------------------------------------------------------

  protected review(): void {
    if (!this.canReview()) {
      return;
    }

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
              this.recordAssessment(encounterId).pipe(map((assessmentFailed) => ({ assessmentFailed, admissionError }))),
            ),
          ),
        ),
        takeUntilDestroyed(this.destroyRef),
      )
      .subscribe({
        next: ({ assessmentFailed, admissionError }) => {
          this.saving.set(false);
          this.toastService.success(this.translate.instant('emr.s.visitStarted'));

          if (admissionError !== null) {
            this.toastService.error(this.translate.instant('emr.s.admissionFailedAfterVisit', { reason: admissionError }));
          } else if (this.stay()) {
            this.toastService.success(this.translate.instant('emr.s.patientAdmitted'));
          }

          if (assessmentFailed) {
            this.toastService.error(this.translate.instant('emr.pa.notSaved'));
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
   * Admits to the chosen bed against the encounter just opened. Like the assessment, a failure does not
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
   * The assessment, against the encounter just opened. The visit already exists by now, so a failure is
   * reported (true) rather than rolled back. Nothing entered records nothing.
   */
  private recordAssessment(encounterId: string) {
    const content = toAssessmentRequest(this.assessment());

    if (content === null) {
      return of(false);
    }

    return this.assessmentService.record(encounterId, content).pipe(
      map(() => false),
      catchError(() => of(true)),
    );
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

    this.preselect(this.departmentSource, params.get('departmentItemId'), (item) => this.department.set(item));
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
