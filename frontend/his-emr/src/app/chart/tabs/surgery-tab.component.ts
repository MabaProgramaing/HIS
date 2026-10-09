import { TranslatePipe, TranslateService } from '@ngx-translate/core';
import { ChangeDetectionStrategy, Component, Input, OnInit, computed, inject, signal } from '@angular/core';
import { DatePipe } from '@angular/common';
import { FormBuilder, ReactiveFormsModule, Validators } from '@angular/forms';
import { SelectModule } from 'primeng/select';
import { TableModule } from 'primeng/table';
import { CheckboxModule } from 'primeng/checkbox';
import { TextareaModule } from 'primeng/textarea';
import { InputNumberModule } from 'primeng/inputnumber';
import {
  AuthService,
  ButtonComponent,
  ConfirmDialogService,
  InputComponent,
  PermissionService,
  ToastService,
} from '@greenland/his-shared';
import { ClinicalLookupComponent } from '../../clinical-reference/clinical-lookup.component';
import { ClinicalLookupItem, ClinicalLookupSource } from '../../clinical-reference/clinical-reference.service';
import { ConsentService, PatientConsent } from '../../consents/consent.service';
import { Encounter } from '../../encounters/encounter.models';
import { EncounterService } from '../../encounters/encounter.service';
import { SectionCardComponent } from '../../shared/section-card.component';
import { StatusBadgeComponent } from '../../shared/status-badge.component';
import { EmptyStateComponent } from '../../shared/empty-state.component';
import { WristbandCheckComponent } from '../../shared/wristband-check.component';
import { AnaesthesiaRecordComponent } from '../../surgery/anaesthesia-record.component';
import { SurgeryService } from '../../surgery/surgery.service';
import {
  LATERALITY_OPTIONS,
  Laterality,
  PROCEDURE_OUTCOME_OPTIONS,
  ProcedureOutcome,
  SurgeryCase,
  surgeryStage,
} from '../../surgery/surgery.models';
import { EmrEnumPipe } from '../../shared/enum-label';
import { localDateTime, localDay } from '../../shared/local-time';

/**
 * The operative workspace (spec §29). A surgical case is not one form: it is booked, prepared,
 * performed, recovered and finally signed, by different people at different times. The workspace
 * therefore shows only the stage the case has actually reached, and the stage that follows is
 * unreachable until the current one is recorded -- an operation cannot be started without both
 * consent and the safety checklist, and a case cannot be closed without an operative report.
 */
@Component({
  selector: 'his-emr-surgery-tab',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [EmrEnumPipe, TranslatePipe, 
    ReactiveFormsModule,
    InputNumberModule,
    DatePipe,
    ButtonComponent,
    InputComponent,
    SelectModule,
    TableModule,
    CheckboxModule,
    TextareaModule,
    ClinicalLookupComponent,
    SectionCardComponent,
    StatusBadgeComponent,
    EmptyStateComponent,
    WristbandCheckComponent,
    AnaesthesiaRecordComponent,
  ],
  template: `
    <div class="surgery-tab">
      <his-emr-section [heading]="'emr.s.surgicalCases' | translate" [count]="loading() ? null : cases().length">
        @if (canWrite()) {
          <gl-button section-actions variant="secondary" (pressed)="bookOpen.set(!bookOpen())">
            {{ bookOpen() ? ('emr.s.cancel' | translate) : ('emr.s.bookCase' | translate) }}
          </gl-button>
        }

        @if (bookOpen()) {
          <form [formGroup]="bookForm" (ngSubmit)="book()">
            <his-emr-clinical-lookup
              [source]="procedureSource"
              [label]="'emr.s.plannedProcedure' | translate"
              [required]="true"
              [item]="plannedProcedureItem()"
              (itemChange)="plannedProcedureItem.set($event)"
            />

            <label class="surgery-tab__field" for="surgery-tab-scheduled">
              {{ 'emr.s.scheduledFor' | translate }}
              <input id="surgery-tab-scheduled" type="datetime-local" formControlName="scheduledFor" class="surgery-tab__datetime" />
            </label>

            <label class="surgery-tab__field" for="surgery-tab-laterality">
              {{ 'emr.s.laterality' | translate }}
              <p-select inputId="surgery-tab-laterality" formControlName="laterality" [options]="lateralityOptions">
                <ng-template #item let-option>{{ option | emrEnum }}</ng-template>
                <ng-template #selectedItem let-option>{{ option | emrEnum }}</ng-template>
              </p-select>
            </label>

            <his-emr-clinical-lookup
              [source]="siteSource"
              [label]="'emr.s.surgicalSite' | translate"
              [item]="siteItem()"
              (itemChange)="siteItem.set($event)"
            />

            <his-emr-clinical-lookup
              [source]="diagnosisSource"
              [label]="'emr.s.preOperativeDiagnosis' | translate"
              [item]="preOpDiagnosisItem()"
              (itemChange)="preOpDiagnosisItem.set($event)"
            />

            @if (encounters().length > 0) {
              <label class="surgery-tab__field" for="surgery-tab-encounter">
                {{ 'emr.s.encounter' | translate }}
                <p-select
                  inputId="surgery-tab-encounter"
                  formControlName="encounterId"
                  [options]="encounterOptions()"
                  optionLabel="label"
                  optionValue="value"
                  [placeholder]="'emr.s.noEncounter' | translate"
                  [showClear]="true"
                />
              </label>
            }

            <his-emr-clinical-lookup
              [source]="userSource"
              [label]="'emr.s.primarySurgeon' | translate"
              [placeholder]="'emr.s.yourselfUnlessSomeoneElseIsPicked' | translate"
              [item]="surgeonItem()"
              (itemChange)="surgeonItem.set($event)"
            />
            <gl-input [label]="'emr.s.assistants' | translate" formControlName="assistants" />
            <gl-input [label]="'emr.s.theatre' | translate" formControlName="theatreLocation" />

            <div class="surgery-tab__form-actions">
              <gl-button [loading]="acting()" [disabled]="!canBook()" (pressed)="book()">{{ 'emr.s.bookCase' | translate }}</gl-button>
            </div>
          </form>
        }

        @if (loading()) {
          <p class="surgery-tab__meta">{{ 'emr.s.loadingSurgicalCases' | translate }}</p>
        } @else if (cases().length === 0) {
          <his-emr-empty
            [message]="'emr.s.noSurgicalCaseOnThisChart' | translate"
            [hint]="'emr.s.bookedCasesAppearOnTheTheatreListOnceTheyExi' | translate"
            [actionLabel]="canWrite() && !bookOpen() ? ('emr.s.bookCase' | translate) : null"
            (action)="bookOpen.set(true)"
          />
        } @else {
          <p-table [value]="cases()" styleClass="gl-dense">
            <ng-template #header>
              <tr>
                <th>{{ 'emr.s.scheduled' | translate }}</th>
                <th>{{ 'emr.s.procedure' | translate }}</th>
                <th>{{ 'emr.s.site' | translate }}</th>
                <th>{{ 'emr.s.surgeon' | translate }}</th>
                <th>{{ 'emr.s.report' | translate }}</th>
                <th>{{ 'emr.s.status' | translate }}</th>
                <th class="surgery-tab__actions-col">{{ 'emr.s.actions' | translate }}</th>
              </tr>
            </ng-template>
            <ng-template #body let-surgeryCase>
              <tr
                [class.gl-row--inactive]="surgeryCase.status === 'Cancelled'"
                [class.gl-row--warning]="surgeryCase.status === 'InTheatre' || surgeryCase.status === 'InRecovery'"
              >
                <td>{{ surgeryCase.scheduledFor | date: 'short' }}</td>
                <td class="surgery-tab__name">{{ surgeryCase.plannedProcedureName }}</td>
                <td>{{ siteLabel(surgeryCase) }}</td>
                <td>{{ surgeryCase.primarySurgeonName ?? '—' }}</td>
                <td>{{ surgeryCase.reportSignedAt ? ('emr.s.signed' | translate) : (surgeryCase.operativeReport ? ('emr.s.unsigned' | translate) : '—') }}</td>
                <td><his-emr-status-badge [value]="surgeryCase.status" /></td>
                <td class="surgery-tab__actions-col">
                  <gl-button variant="secondary" (pressed)="open(surgeryCase)">{{ 'emr.s.open' | translate }}</gl-button>
                  @if (canWrite() && (surgeryCase.status === 'Booked' || surgeryCase.status === 'InTheatre')) {
                    <gl-button variant="danger" (pressed)="cancel(surgeryCase)">{{ 'emr.s.cancel' | translate }}</gl-button>
                  }
                </td>
              </tr>
            </ng-template>
          </p-table>
        }
      </his-emr-section>

      @if (selected(); as surgeryCase) {
        <his-emr-section
          [heading]="surgeryCase.plannedProcedureName"
          [subtitle]="stageLabel(surgeryCase)"
        >
          <div section-actions class="surgery-tab__case-actions">
            <his-emr-status-badge [value]="surgeryCase.status" />
            <gl-button variant="secondary" (pressed)="selected.set(null)">{{ 'emr.s.close' | translate }}</gl-button>
          </div>

          @if (stage(surgeryCase) === 'pre') {
            <form [formGroup]="preOpForm" (ngSubmit)="savePreOperative(surgeryCase.id)">
              <label class="surgery-tab__field" for="surgery-tab-consent">
                {{ 'emr.s.consent' | translate }}
                <p-select
                  inputId="surgery-tab-consent"
                  formControlName="consentId"
                  [options]="consentOptions()"
                  optionLabel="label"
                  optionValue="value"
                  [placeholder]="'emr.s.selectTheRecordedConsent' | translate"
                  [showClear]="true"
                />
              </label>

              <label class="surgery-tab__field surgery-tab__field--inline" for="surgery-tab-checklist">
                <p-checkbox inputId="surgery-tab-checklist" formControlName="safetyChecklistCompleted" [binary]="true" />
                {{ 'emr.s.surgicalSafetyChecklistCompleted' | translate }}
              </label>

              <his-emr-clinical-lookup
                [source]="asaSource"
                [label]="'emr.s.asaPhysicalStatus' | translate"
                [item]="asaItem()"
                (itemChange)="asaItem.set($event)"
              />

              <gl-input [label]="'emr.s.preOperativeAssessment' | translate" formControlName="preOperativeAssessment" />
              <gl-input [label]="'emr.s.preOperativeRisks' | translate" formControlName="preOperativeRisks" />

              @if (!readyToStart()) {
                <p class="surgery-tab__gap-notice">
                  {{ readinessNotice() }}
                </p>
              }

              @if (canWrite()) {
                @if (patientMrn()) {
                  <his-emr-wristband-check
                    class="surgery-tab__wristband"
                    [expectedMrn]="patientMrn()"
                    [patientLabel]="patientLabel()"
                    (verifiedChange)="identityVerified.set($event)"
                  />
                }

                <div class="surgery-tab__form-actions">
                  <gl-button variant="secondary" [loading]="acting()" (pressed)="savePreOperative(surgeryCase.id)">{{ 'emr.s.savePreOperativeRecord' | translate }}</gl-button>
                  <gl-button
                    [loading]="acting()"
                    [disabled]="!readyToStart() || (!!patientMrn() && !identityVerified())"
                    (pressed)="start(surgeryCase)"
                  >{{ 'emr.s.startOperation' | translate }}</gl-button>
                </div>
              }
            </form>
          }

          @if (stage(surgeryCase) === 'intra') {
            <form [formGroup]="intraOpForm" (ngSubmit)="saveIntraOperative(surgeryCase.id)">
              <his-emr-clinical-lookup
                [source]="procedureSource"
                [label]="'emr.s.procedureActuallyPerformed' | translate"
                [item]="performedProcedureItem()"
                (itemChange)="performedProcedureItem.set($event)"
              />

              <label class="surgery-tab__field surgery-tab__field--wide" for="surgery-tab-findings">
                {{ 'emr.s.operativeFindings' | translate }}
                <textarea id="surgery-tab-findings" pTextarea formControlName="operativeFindings" rows="4"></textarea>
              </label>

              <gl-input [label]="'emr.s.implantsUsed' | translate" formControlName="implantsUsed" />
              <gl-input [label]="'emr.s.materialsUsed2' | translate" formControlName="materialsUsed" />
              <label class="surgery-tab__field" for="surgery-tab-ebl">
                {{ 'emr.s.estimatedBloodLossMl' | translate }}
                <p-inputnumber inputId="surgery-tab-ebl" formControlName="estimatedBloodLossMl" [min]="0" [max]="50000" />
              </label>
              <gl-input [label]="'emr.s.intraOperativeComplications' | translate" formControlName="intraOperativeComplications" />

              @if (canWrite()) {
                <div class="surgery-tab__form-actions">
                  <gl-button variant="secondary" [loading]="acting()" (pressed)="saveIntraOperative(surgeryCase.id)">{{ 'emr.s.saveIntraOperativeRecord' | translate }}</gl-button>
                  <gl-button [loading]="acting()" (pressed)="moveToRecovery(surgeryCase.id)">{{ 'emr.s.moveToRecovery' | translate }}</gl-button>
                </div>
              }
            </form>
          }

          @if (stage(surgeryCase) === 'post') {
            <form [formGroup]="postOpForm" (ngSubmit)="savePostOperative(surgeryCase.id)">
              <his-emr-clinical-lookup
                [source]="diagnosisSource"
                [label]="'emr.s.postOperativeDiagnosis' | translate"
                [item]="postOpDiagnosisItem()"
                (itemChange)="postOpDiagnosisItem.set($event)"
              />

              <label class="surgery-tab__field" for="surgery-tab-outcome">
                {{ 'emr.s.outcome' | translate }}
                <p-select
                  inputId="surgery-tab-outcome"
                  formControlName="outcome"
                  [options]="outcomeOptions"
                  [placeholder]="'emr.s.selectOutcome' | translate"
                  [showClear]="true">
                  <ng-template #item let-option>{{ option | emrEnum }}</ng-template>
                  <ng-template #selectedItem let-option>{{ option | emrEnum }}</ng-template>
                </p-select>
              </label>

              <gl-input [label]="'emr.s.recoveryNotes' | translate" formControlName="recoveryNotes" />
              <gl-input [label]="'emr.s.postOperativeInstructions' | translate" formControlName="postOperativeInstructions" />

              <label class="surgery-tab__field surgery-tab__field--wide" for="surgery-tab-report">
                {{ 'emr.s.operativeReport' | translate }}
                <textarea id="surgery-tab-report" pTextarea formControlName="operativeReport" rows="8"></textarea>
              </label>

              @if (canWrite()) {
                <div class="surgery-tab__form-actions">
                  <gl-button variant="secondary" [loading]="acting()" (pressed)="savePostOperative(surgeryCase.id)">{{ 'emr.s.savePostOperativeRecord' | translate }}</gl-button>
                  @if (canSign()) {
                    <gl-button [loading]="acting()" [disabled]="!hasReport()" (pressed)="signReport(surgeryCase)">{{ 'emr.s.signOperativeReport' | translate }}</gl-button>
                  }
                </div>
              }

              @if (!hasReport()) {
                <p class="surgery-tab__gap-notice">
                  {{ 'emr.s.theCaseCannotBeClosedUntilTheOperativeReport' | translate }}
                </p>
              }
            </form>
          }

          @if (stage(surgeryCase) === 'closed') {
            <dl class="surgery-tab__summary">
              <div><dt>{{ 'emr.s.performed' | translate }}</dt><dd>{{ surgeryCase.performedProcedureName ?? surgeryCase.plannedProcedureName }}</dd></div>
              <div><dt>{{ 'emr.s.started' | translate }}</dt><dd>{{ surgeryCase.startedAt ? (surgeryCase.startedAt | date: 'short') : '—' }}</dd></div>
              <div><dt>{{ 'emr.s.ended' | translate }}</dt><dd>{{ surgeryCase.endedAt ? (surgeryCase.endedAt | date: 'short') : '—' }}</dd></div>
              <div><dt>{{ 'emr.s.outcome' | translate }}</dt><dd>{{ surgeryCase.outcome ?? '—' }}</dd></div>
              <div><dt>{{ 'emr.s.bloodLoss' | translate }}</dt><dd>{{ surgeryCase.estimatedBloodLoss ?? '—' }}</dd></div>
              <div><dt>{{ 'emr.s.complications' | translate }}</dt><dd>{{ surgeryCase.intraOperativeComplications ?? ('emr.s.noneRecorded' | translate) }}</dd></div>
              <div><dt>{{ 'emr.s.implants' | translate }}</dt><dd>{{ surgeryCase.implantsUsed ?? ('emr.s.noneRecorded' | translate) }}</dd></div>
              <div>
                <dt>{{ 'emr.s.reportSigned' | translate }}</dt>
                <dd>{{ surgeryCase.reportSignedAt ? (surgeryCase.reportSignedAt | date: 'short') : ('emr.s.notSigned' | translate) }}</dd>
              </div>
              @if (surgeryCase.cancellationReason) {
                <div><dt>{{ 'emr.s.cancelledBecause' | translate }}</dt><dd>{{ surgeryCase.cancellationReason }}</dd></div>
              }
            </dl>

            @if (surgeryCase.operativeFindings) {
              <h4 class="surgery-tab__heading">{{ 'emr.s.operativeFindings' | translate }}</h4>
              <p class="surgery-tab__text">{{ surgeryCase.operativeFindings }}</p>
            }

            @if (surgeryCase.operativeReport) {
              <h4 class="surgery-tab__heading">{{ 'emr.s.operativeReport' | translate }}</h4>
              <p class="surgery-tab__text">{{ surgeryCase.operativeReport }}</p>
            }

            @if (surgeryCase.postOperativeInstructions) {
              <h4 class="surgery-tab__heading">{{ 'emr.s.postOperativeInstructions' | translate }}</h4>
              <p class="surgery-tab__text">{{ surgeryCase.postOperativeInstructions }}</p>
            }
          }
        </his-emr-section>

        @if (canReadAnaesthesia()) {
          <his-emr-anaesthesia-record [surgeryCaseId]="surgeryCase.id" />
        }
      }
    </div>
  `,
})
export class SurgeryTabComponent implements OnInit {
  @Input({ required: true }) patientId!: string;
  @Input() patientMrnValue = '';
  @Input() patientLabelValue = '';

  private readonly surgeryService = inject(SurgeryService);
  private readonly consentService = inject(ConsentService);
  private readonly encounterService = inject(EncounterService);
  private readonly toastService = inject(ToastService);
  private readonly translate = inject(TranslateService);
  private readonly confirmDialogService = inject(ConfirmDialogService);
  private readonly permissionService = inject(PermissionService);
  private readonly authService = inject(AuthService);
  private readonly formBuilder = inject(FormBuilder);

  protected readonly cases = signal<SurgeryCase[]>([]);
  protected readonly consents = signal<PatientConsent[]>([]);
  protected readonly encounters = signal<Encounter[]>([]);
  protected readonly selected = signal<SurgeryCase | null>(null);
  protected readonly loading = signal(false);
  protected readonly acting = signal(false);
  protected readonly bookOpen = signal(false);
  protected readonly identityVerified = signal(false);

  protected readonly canWrite = computed(() => this.permissionService.hasPermission('emr:surgery:write'));
  protected readonly canSign = computed(() => this.permissionService.hasPermission('emr:surgery:sign'));
  protected readonly canReadAnaesthesia = computed(() => this.permissionService.hasPermission('emr:anaesthesia:read'));

  protected readonly lateralityOptions = LATERALITY_OPTIONS;
  protected readonly outcomeOptions = PROCEDURE_OUTCOME_OPTIONS;

  protected readonly procedureSource: ClinicalLookupSource = { kind: 'procedures' };
  protected readonly diagnosisSource: ClinicalLookupSource = { kind: 'diagnoses' };
  protected readonly siteSource: ClinicalLookupSource = { kind: 'catalog', catalog: 'anatomical-site' };
  protected readonly asaSource: ClinicalLookupSource = { kind: 'catalog', catalog: 'asa-classification' };

  protected readonly plannedProcedureItem = signal<ClinicalLookupItem | null>(null);
  protected readonly performedProcedureItem = signal<ClinicalLookupItem | null>(null);
  protected readonly preOpDiagnosisItem = signal<ClinicalLookupItem | null>(null);
  protected readonly postOpDiagnosisItem = signal<ClinicalLookupItem | null>(null);
  protected readonly siteItem = signal<ClinicalLookupItem | null>(null);
  protected readonly surgeonItem = signal<ClinicalLookupItem | null>(null);
  protected readonly userSource: ClinicalLookupSource = { kind: 'users' };
  protected readonly asaItem = signal<ClinicalLookupItem | null>(null);

  /** Only an active consent can be attached; a withdrawn one is not consent. */
  protected readonly consentOptions = computed(() =>
    this.consents()
      .filter((consent) => consent.status === 'Active')
      .map((consent) => ({
        label: `${consent.consentTypeName} — ${localDay(consent.consentedAt)}`,
        value: consent.id,
      })),
  );

  protected readonly encounterOptions = computed(() =>
    this.encounters().map((encounter) => ({
      label: `${localDay(encounter.startedAt)} — ${encounter.reason}`,
      value: encounter.id,
    })),
  );

  protected readonly bookForm = this.formBuilder.nonNullable.group({
    scheduledFor: ['', Validators.required],
    laterality: ['NotApplicable' as Laterality, Validators.required],
    encounterId: [null as string | null],
    primarySurgeonId: [''],
    assistants: [''],
    theatreLocation: [''],
  });

  protected readonly preOpForm = this.formBuilder.nonNullable.group({
    consentId: [null as string | null],
    safetyChecklistCompleted: [false],
    preOperativeAssessment: [''],
    preOperativeRisks: [''],
  });

  protected readonly intraOpForm = this.formBuilder.nonNullable.group({
    operativeFindings: [''],
    implantsUsed: [''],
    materialsUsed: [''],
    estimatedBloodLossMl: [null as number | null],
    intraOperativeComplications: [''],
  });

  protected readonly postOpForm = this.formBuilder.nonNullable.group({
    outcome: [null as ProcedureOutcome | null],
    recoveryNotes: [''],
    postOperativeInstructions: [''],
    operativeReport: [''],
  });

  ngOnInit(): void {
    this.load();

    this.bookForm.patchValue({ primarySurgeonId: this.authService.currentUser()?.userId ?? '' });

    this.consentService.listForPatient(this.patientId).subscribe((consents) => this.consents.set(consents));

    this.encounterService.listForPatient(this.patientId, null, 50).subscribe((page) => {
      this.encounters.set([...page.items]);
    });
  }

  protected patientMrn(): string {
    return this.patientMrnValue;
  }

  protected patientLabel(): string {
    return this.patientLabelValue;
  }

  protected stage(surgeryCase: SurgeryCase): 'pre' | 'intra' | 'post' | 'closed' {
    return surgeryStage(surgeryCase.status);
  }

  protected stageLabel(surgeryCase: SurgeryCase): string {
    switch (this.stage(surgeryCase)) {
      case 'pre':
        return this.translate.instant('emr.s.stagePreOperativePreparation');
      case 'intra':
        return this.translate.instant('emr.s.stageInTheatre');
      case 'post':
        return this.translate.instant('emr.s.stageRecoveryAndOperativeReport');
      default:
        return surgeryCase.status === 'Cancelled' ? this.translate.instant('emr.s.stageCancelled') : this.translate.instant('emr.s.stageClosedRecord');
    }
  }

  protected siteLabel(surgeryCase: SurgeryCase): string {
    const laterality = surgeryCase.laterality === 'NotApplicable' ? null : surgeryCase.laterality;
    return [laterality, surgeryCase.anatomicalSite].filter(Boolean).join(' ') || '—';
  }

  protected canBook(): boolean {
    return this.bookForm.valid && this.plannedProcedureItem() !== null;
  }

  protected readyToStart(): boolean {
    const value = this.preOpForm.getRawValue();
    const surgeryCase = this.selected();

    const consentRecorded = value.consentId !== null || surgeryCase?.consentId !== null;
    const checklistDone = value.safetyChecklistCompleted || surgeryCase?.safetyChecklistCompleted === true;

    return consentRecorded && checklistDone;
  }

  protected readinessNotice(): string {
    const value = this.preOpForm.getRawValue();
    const surgeryCase = this.selected();
    const missingConsent = value.consentId === null && surgeryCase?.consentId === null;
    const missingChecklist = !value.safetyChecklistCompleted && surgeryCase?.safetyChecklistCompleted !== true;

    if (missingConsent && missingChecklist) {
      return this.translate.instant('emr.s.cannotStartWithoutConsentAndChecklist');
    }

    return this.translate.instant(missingConsent ? 'emr.s.cannotStartWithoutConsent' : 'emr.s.cannotStartWithoutChecklist');
  }

  protected hasReport(): boolean {
    return this.postOpForm.getRawValue().operativeReport.trim().length > 0 || (this.selected()?.operativeReport ?? '') !== '';
  }

  protected book(): void {
    if (!this.canBook()) {
      return;
    }

    const value = this.bookForm.getRawValue();
    this.acting.set(true);

    this.surgeryService
      .book({
        patientId: this.patientId,
        scheduledFor: new Date(value.scheduledFor).toISOString(),
        primarySurgeonId: this.surgeonItem()?.id ?? this.authService.currentUser()?.userId ?? value.primarySurgeonId,
        laterality: value.laterality,
        plannedProcedureDefinitionId: this.plannedProcedureItem()?.id ?? null,
        plannedProcedureName: null,
        encounterId: value.encounterId,
        admissionId: null,
        preOperativeDiagnosisId: this.preOpDiagnosisItem()?.id ?? null,
        preOperativeDiagnosisText: null,
        anatomicalSiteItemId: this.siteItem()?.id ?? null,
        anatomicalSite: this.siteItem()?.nameEn ?? null,
        assistants: value.assistants || null,
        theatreLocation: value.theatreLocation || null,
      })
      .subscribe({
        next: () => {
          this.toastService.success(this.translate.instant('emr.s.surgicalCaseBooked'));
          this.acting.set(false);
          this.bookOpen.set(false);
          this.plannedProcedureItem.set(null);
          this.preOpDiagnosisItem.set(null);
          this.siteItem.set(null);
          this.surgeonItem.set(null);
          this.bookForm.reset({
            scheduledFor: '',
            laterality: 'NotApplicable',
            encounterId: null,
            primarySurgeonId: this.authService.currentUser()?.userId ?? '',
            assistants: '',
            theatreLocation: '',
          });
          this.load();
        },
        error: () => {
          this.toastService.error(this.translate.instant('emr.s.failedToBookCaseNothingSaved'));
          this.acting.set(false);
        },
      });
  }

  protected open(surgeryCase: SurgeryCase): void {
    this.identityVerified.set(false);
    this.selected.set(surgeryCase);
    this.asaItem.set(null);
    this.performedProcedureItem.set(null);
    this.postOpDiagnosisItem.set(null);

    this.preOpForm.reset({
      consentId: surgeryCase.consentId,
      safetyChecklistCompleted: surgeryCase.safetyChecklistCompleted,
      preOperativeAssessment: surgeryCase.preOperativeAssessment ?? '',
      preOperativeRisks: surgeryCase.preOperativeRisks ?? '',
    });

    this.intraOpForm.reset({
      operativeFindings: surgeryCase.operativeFindings ?? '',
      implantsUsed: surgeryCase.implantsUsed ?? '',
      materialsUsed: surgeryCase.materialsUsed ?? '',
      estimatedBloodLossMl: surgeryCase.estimatedBloodLossMl ?? null,
      intraOperativeComplications: surgeryCase.intraOperativeComplications ?? '',
    });

    this.postOpForm.reset({
      outcome: surgeryCase.outcome,
      recoveryNotes: surgeryCase.recoveryNotes ?? '',
      postOperativeInstructions: surgeryCase.postOperativeInstructions ?? '',
      operativeReport: surgeryCase.operativeReport ?? '',
    });
  }

  protected savePreOperative(id: string): void {
    const value = this.preOpForm.getRawValue();
    this.acting.set(true);

    this.surgeryService
      .recordPreOperative(id, {
        consentId: value.consentId,
        safetyChecklistCompleted: value.safetyChecklistCompleted,
        preOperativeAssessment: value.preOperativeAssessment || null,
        asaClassificationItemId: this.asaItem()?.id ?? null,
        asaClassification: this.asaItem()?.nameEn ?? null,
        preOperativeRisks: value.preOperativeRisks || null,
      })
      .subscribe({
        next: () => {
          this.toastService.success(this.translate.instant('emr.s.preOperativeRecordSaved'));
          this.acting.set(false);
          this.reloadSelected(id);
        },
        error: () => {
          this.toastService.error(this.translate.instant('emr.s.failedToSavePreOperativeRecord'));
          this.acting.set(false);
        },
      });
  }

  protected start(surgeryCase: SurgeryCase): void {
    this.confirmDialogService
      .confirm({
        title: this.translate.instant('emr.s.startThisOperation'),
        message: this.translate.instant('emr.s.startOperationConfirmMessage', {
          procedure: surgeryCase.plannedProcedureName,
          site: this.siteLabel(surgeryCase),
        }),
        confirmLabel: 'Start',
      })
      .then((confirmed) => {
        if (!confirmed) {
          return;
        }

        this.acting.set(true);

        this.surgeryService.start(surgeryCase.id).subscribe({
          next: () => {
            this.toastService.success(this.translate.instant('emr.s.operationStarted'));
            this.acting.set(false);
            this.reloadSelected(surgeryCase.id);
          },
          error: () => {
            this.toastService.error(this.translate.instant('emr.s.failedToStartOperationCheckConsent'));
            this.acting.set(false);
          },
        });
      });
  }

  protected saveIntraOperative(id: string): void {
    const value = this.intraOpForm.getRawValue();
    this.acting.set(true);

    this.surgeryService
      .recordIntraOperative(id, {
        performedProcedureDefinitionId: this.performedProcedureItem()?.id ?? null,
        performedProcedureName: this.performedProcedureItem()?.nameEn ?? null,
        operativeFindings: value.operativeFindings || null,
        implantsUsed: value.implantsUsed || null,
        materialsUsed: value.materialsUsed || null,
        estimatedBloodLossMl: value.estimatedBloodLossMl,
        estimatedBloodLoss: null,
        intraOperativeComplications: value.intraOperativeComplications || null,
      })
      .subscribe({
        next: () => {
          this.toastService.success(this.translate.instant('emr.s.intraOperativeRecordSaved'));
          this.acting.set(false);
          this.reloadSelected(id);
        },
        error: () => {
          this.toastService.error(this.translate.instant('emr.s.failedToSaveIntraOperativeRecord'));
          this.acting.set(false);
        },
      });
  }

  protected moveToRecovery(id: string): void {
    this.acting.set(true);

    this.surgeryService.moveToRecovery(id).subscribe({
      next: () => {
        this.toastService.success(this.translate.instant('emr.s.caseMovedToRecovery'));
        this.acting.set(false);
        this.reloadSelected(id);
      },
      error: () => {
        this.toastService.error(this.translate.instant('emr.s.failedToMoveCaseToRecovery'));
        this.acting.set(false);
      },
    });
  }

  protected savePostOperative(id: string): void {
    const value = this.postOpForm.getRawValue();
    this.acting.set(true);

    this.surgeryService
      .recordPostOperative(id, {
        postOperativeDiagnosisId: this.postOpDiagnosisItem()?.id ?? null,
        postOperativeDiagnosisText: null,
        recoveryNotes: value.recoveryNotes || null,
        postOperativeInstructions: value.postOperativeInstructions || null,
        outcome: value.outcome,
        operativeReport: value.operativeReport || null,
      })
      .subscribe({
        next: () => {
          this.toastService.success(this.translate.instant('emr.s.postOperativeRecordSaved'));
          this.acting.set(false);
          this.reloadSelected(id);
        },
        error: () => {
          this.toastService.error(this.translate.instant('emr.s.failedToSavePostOperativeRecord'));
          this.acting.set(false);
        },
      });
  }

  protected signReport(surgeryCase: SurgeryCase): void {
    this.confirmDialogService
      .confirm({
        title: this.translate.instant('emr.s.signOperativeReportTitle'),
        message: this.translate.instant('emr.s.signOperativeReportMessage'),
        confirmLabel: 'Sign',
      })
      .then((confirmed) => {
        if (!confirmed) {
          return;
        }

        this.acting.set(true);

        this.surgeryService.signReport(surgeryCase.id).subscribe({
          next: () => {
            this.toastService.success(this.translate.instant('emr.s.operativeReportSigned'));
            this.acting.set(false);
            this.reloadSelected(surgeryCase.id);
          },
          error: () => {
            this.toastService.error(this.translate.instant('emr.s.failedToSignOperativeReport'));
            this.acting.set(false);
          },
        });
      });
  }

  protected cancel(surgeryCase: SurgeryCase): void {
    this.confirmDialogService
      .confirm({
        title: this.translate.instant('emr.s.cancelThisCase'),
        message: this.translate.instant('emr.s.cancelCaseConfirmMessage', {
          procedure: surgeryCase.plannedProcedureName,
          time: localDateTime(surgeryCase.scheduledFor),
        }),
        confirmLabel: this.translate.instant('emr.s.cancelCase'),
      })
      .then((confirmed) => {
        if (!confirmed) {
          return;
        }

        this.surgeryService.cancel(surgeryCase.id, 'Cancelled by the surgical team').subscribe({
          next: () => {
            this.toastService.success(this.translate.instant('emr.s.caseCancelled'));
            this.load();
          },
          error: () => this.toastService.error(this.translate.instant('emr.s.failedToCancelCaseNoChange')),
        });
      });
  }

  private reloadSelected(id: string): void {
    this.surgeryService.getById(id).subscribe((surgeryCase) => {
      this.open(surgeryCase);
      this.cases.update((current) => current.map((existing) => (existing.id === id ? surgeryCase : existing)));
    });
  }

  private load(): void {
    this.loading.set(true);

    this.surgeryService.listForPatient(this.patientId).subscribe({
      next: (cases) => {
        this.cases.set(cases);
        this.loading.set(false);
      },
      error: () => {
        this.toastService.error(this.translate.instant('emr.s.failedToLoadSurgicalCases'));
        this.loading.set(false);
      },
    });
  }
}
