import { TranslatePipe, TranslateService } from '@ngx-translate/core';
import { ChangeDetectionStrategy, Component, Input, OnInit, computed, inject, signal } from '@angular/core';
import { SlicePipe } from '@angular/common';
import { TableModule } from 'primeng/table';
import { ButtonComponent, ConfirmDialogService, PermissionService, ToastService } from '@greenland/his-shared';
import type { FieldDefinition, FieldOption, FormDefinition } from '@greenland/forms';
import { DynamicFormComponent, FieldRegistryService, buildFormGroup, registerDefaultFields, trackFormInstanceState } from '@greenland/forms';
import {
  ADMISSION_SOURCE_OPTIONS,
  ADMISSION_TYPE_OPTIONS,
  Admission,
  AdmissionSource,
  AdmissionTransfer,
  AdmissionType,
  DISCHARGE_DISPOSITION_OPTIONS,
} from '../../adt/adt.models';
import { AdtService } from '../../adt/adt.service';
import { BedPickerComponent } from '../../adt/bed-picker.component';
import { ClinicalOrderService } from '../../clinical-orders/clinical-order.service';
import { ConsultationService } from '../../consultations/consultation.service';
import { LaboratoryResultService } from '../../laboratory-results/laboratory-result.service';
import { ClinicalNoteService } from '../../clinical-notes/clinical-note.service';
import { ClinicalLookupComponent } from '../../clinical-reference/clinical-lookup.component';
import { ClinicalLookupItem, ClinicalLookupSource } from '../../clinical-reference/clinical-reference.service';
import { SectionCardComponent } from '../../shared/section-card.component';
import { StatusBadgeComponent } from '../../shared/status-badge.component';
import { EmptyStateComponent } from '../../shared/empty-state.component';
import { lengthOfStayDays } from '../patient-chart-context.models';
import { EmrEnumPipe } from '../../shared/enum-label';
import { EmrWhenPipe } from '../../shared/local-time';

interface ReadinessItem {
  label: string;
  outstanding: number;
  detail: string;
}

/**
 * Screens 38, 40 and 41 -- admission, transfer and discharge planning. The stay is one workflow,
 * so it is one screen: where the patient is now, where they are moving to, and what still has to
 * happen before they can leave.
 *
 * Discharge readiness is computed from what is actually outstanding on this chart -- open orders,
 * unanswered consultations, unacknowledged critical results, unsigned notes -- rather than being a
 * checklist the user ticks by hand (spec §47).
 */
@Component({
  selector: 'his-emr-admissions-tab',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [EmrWhenPipe, EmrEnumPipe, TranslatePipe,
    DynamicFormComponent,
    ButtonComponent,
    SlicePipe,
    TableModule,
    ClinicalLookupComponent,
    SectionCardComponent,
    StatusBadgeComponent,
    EmptyStateComponent,
    BedPickerComponent,
  ],
  template: `
    <div class="admissions-tab">
      @if (activeAdmission(); as admission) {
        <his-emr-section
          [heading]="'emr.s.currentAdmission' | translate"
          [subtitle]="'emr.s.dayOfStay' | translate: { day: lengthOfStayDays(admission.admittedAt) + 1 }"
        >
          @if (canWrite()) {
            <div section-actions class="admissions-tab__actions">
              <gl-button variant="secondary" (pressed)="toggleTransferForm()">{{ 'emr.s.transfer' | translate }}</gl-button>
              <gl-button variant="secondary" (pressed)="togglePlanForm()">{{ 'emr.s.planDischarge' | translate }}</gl-button>
              <gl-button variant="secondary" (pressed)="toggleDischargeForm()">{{ 'emr.s.discharge' | translate }}</gl-button>
              <gl-button variant="danger" (pressed)="toggleCancelForm()">{{ 'emr.s.cancelAdmission' | translate }}</gl-button>
            </div>
          }

          <dl class="admissions-tab__detail">
            <div><dt>{{ 'emr.s.location' | translate }}</dt><dd>{{ 'emr.s.wardRoomBed' | translate: { ward: admission.wardNameEn, room: admission.roomCode, bed: admission.bedCode } }}</dd></div>
            <div><dt>{{ 'emr.s.admitted' | translate }}</dt><dd>{{ admission.admittedAt | emrWhen }}</dd></div>
            <div><dt>{{ 'emr.s.type' | translate }}</dt><dd>{{ 'emr.s.admissionType' + admission.admissionType | translate }} ({{ 'emr.s.admissionSource' + admission.source | translate }})</dd></div>
            <div>
              <dt>{{ 'emr.s.admittingDiagnosis' | translate }}</dt>
              <dd>{{ admission.admittingDiagnosisText || ('emr.s.notRecorded' | translate) }}</dd>
            </div>
            <div>
              <dt>{{ 'emr.s.plannedDischarge' | translate }}</dt>
              <dd>{{ admission.plannedDischargeAt ? (admission.plannedDischargeAt | slice: 0 : 10) : ('emr.s.notPlanned' | translate) }}</dd>
            </div>
            <div><dt>{{ 'emr.s.status' | translate }}</dt><dd><his-emr-status-badge [value]="admission.status" /></dd></div>
          </dl>

          @if (showTransferForm()) {
            <form class="admissions-tab__inline-form" (ngSubmit)="submitTransfer(admission.id)">
              <p class="admissions-tab__transfer-from">
                {{ 'emr.s.from' | translate }} <strong>{{ admission.wardNameEn }} · {{ admission.roomCode }} · {{ admission.bedCode }}</strong> {{ 'emr.s.transferToColon' | translate }}
              </p>
              <his-emr-bed-picker idPrefix="admissions-tab-to-bed" (bedChange)="transferForm.controls['toBedId'].setValue($event?.bedId ?? null)" />
              <his-emr-clinical-lookup
                [source]="transferReasonSource"
                [label]="'emr.s.transferReason' | translate"
                [item]="transferReasonItem()"
                (itemChange)="transferReasonItem.set($event)"
              />

              <pf-dynamic-form [definition]="transferFormDefinition()" [form]="transferForm" />

              @if (outstandingSummary(); as summary) {
                <p class="admissions-tab__gap-notice">{{ 'emr.s.outstandingDuringTransfer' | translate: { summary: summary } }}</p>
              }
              <gl-button [loading]="acting()" [disabled]="!transferForm.value.toBedId" (pressed)="submitTransfer(admission.id)">{{ 'emr.s.transferPatient' | translate }}</gl-button>
              <gl-button variant="secondary" (pressed)="showTransferForm.set(false)">{{ 'emr.s.cancel' | translate }}</gl-button>
            </form>
          }

          @if (showPlanForm()) {
            <form class="admissions-tab__inline-form" (ngSubmit)="submitPlan(admission.id)">
              <pf-dynamic-form [definition]="planFormDefinition()" [form]="planForm" />
              <gl-button [loading]="acting()" [disabled]="!planFormState.valid()" (pressed)="submitPlan(admission.id)">{{ 'emr.s.saveExpectedDate' | translate }}</gl-button>
              <gl-button variant="secondary" (pressed)="showPlanForm.set(false)">{{ 'emr.s.cancel' | translate }}</gl-button>
            </form>
          }

          @if (showDischargeForm()) {
            <form class="admissions-tab__inline-form" (ngSubmit)="submitDischarge(admission.id)">
              <pf-dynamic-form [definition]="dischargeFormDefinition()" [form]="dischargeForm" />
              @if (blockingItems().length > 0) {
                <p class="admissions-tab__gap-notice">
                  {{ 'emr.s.notReadyToDischarge' | translate: { summary: outstandingSummary() } }}
                </p>
              }
              <gl-button [loading]="acting()" (pressed)="submitDischarge(admission.id)">{{ 'emr.s.dischargePatient' | translate }}</gl-button>
              <gl-button variant="secondary" (pressed)="showDischargeForm.set(false)">{{ 'emr.s.cancel' | translate }}</gl-button>
            </form>
          }

          @if (showCancelForm()) {
            <form class="admissions-tab__inline-form" (ngSubmit)="submitCancel(admission.id)">
              <pf-dynamic-form [definition]="cancelFormDefinition()" [form]="cancelForm" />
              <gl-button
                variant="danger"
                [loading]="acting()"
                [disabled]="!cancelFormState.valid()"
                (pressed)="submitCancel(admission.id)"
              >{{ 'emr.s.cancelAdmission' | translate }}</gl-button>
              <gl-button variant="secondary" (pressed)="showCancelForm.set(false)">{{ 'emr.s.keepAdmission' | translate }}</gl-button>
            </form>
          }
        </his-emr-section>

        <his-emr-section [heading]="'emr.s.dischargeReadiness' | translate" [subtitle]="readinessSubtitle()">
          @if (loadingReadiness()) {
            <p class="admissions-tab__meta">{{ 'emr.s.checkingWhatIsOutstanding' | translate }}</p>
          } @else {
            <ul class="admissions-tab__readiness">
              @for (item of readiness(); track item.label) {
                <li [class.admissions-tab__readiness--blocked]="item.outstanding > 0">
                  <span class="admissions-tab__readiness-glyph" aria-hidden="true">{{ item.outstanding > 0 ? '▲' : '✓' }}</span>
                  <span class="admissions-tab__readiness-label">{{ item.label }}</span>
                  <span class="admissions-tab__meta">{{ item.detail }}</span>
                </li>
              }
            </ul>
          }
        </his-emr-section>

        @if (transfers().length > 0) {
          <his-emr-section [heading]="'emr.s.movementHistory' | translate" [count]="transfers().length">
            <p-table [value]="transfers()" styleClass="gl-dense">
              <ng-template #header>
                <tr>
                  <th>{{ 'emr.s.when' | translate }}</th>
                  <th>{{ 'emr.s.type' | translate }}</th>
                  <th>{{ 'emr.s.reason' | translate }}</th>
                </tr>
              </ng-template>
              <ng-template #body let-transfer>
                <tr>
                  <td>{{ transfer.transferredAt | emrWhen }}</td>
                  <td>{{ transfer.transferType }}</td>
                  <td>{{ transfer.reason ?? '—' }}</td>
                </tr>
              </ng-template>
            </p-table>
          </his-emr-section>
        }
      } @else {
        <his-emr-section [heading]="'emr.s.admitPatient' | translate">
          @if (!canWrite()) {
            <his-emr-empty [message]="'emr.s.thisPatientIsNotCurrentlyAdmitted' | translate" />
          } @else {
            <form class="admissions-tab__inline-form" (ngSubmit)="admit()">
              <pf-dynamic-form [definition]="admitTypeSourceFieldDefinition()" [form]="admitForm" />

              <his-emr-bed-picker idPrefix="admissions-tab-bed" (bedChange)="admitForm.controls['bedId'].setValue($event?.bedId ?? null)" />

              <his-emr-clinical-lookup
                [source]="diagnosisSource"
                [label]="'emr.s.admittingDiagnosis' | translate"
                [item]="diagnosisItem()"
                (itemChange)="diagnosisItem.set($event)"
              />

              <pf-dynamic-form [definition]="admitDiagnosisFieldDefinition()" [form]="admitForm" />

              <gl-button [loading]="acting()" [disabled]="!admitFormState.valid()" (pressed)="admit()">{{ 'emr.s.admit' | translate }}</gl-button>
            </form>
          }
        </his-emr-section>
      }

      <his-emr-section [heading]="'emr.s.admissionHistory' | translate" [count]="pastAdmissions().length">
        @if (loading()) {
          <p class="admissions-tab__meta">{{ 'emr.s.loadingAdmissions' | translate }}</p>
        } @else if (pastAdmissions().length === 0) {
          <his-emr-empty [message]="'emr.s.noPreviousAdmissionsRecorded' | translate" />
        } @else {
          <p-table [value]="pastAdmissions()" styleClass="gl-dense">
            <ng-template #header>
              <tr>
                <th>{{ 'emr.s.admitted' | translate }}</th>
                <th>{{ 'emr.s.type' | translate }}</th>
                <th>{{ 'emr.s.location' | translate }}</th>
                <th>{{ 'emr.s.discharged' | translate }}</th>
                <th>{{ 'emr.s.disposition' | translate }}</th>
                <th>{{ 'emr.s.status' | translate }}</th>
              </tr>
            </ng-template>
            <ng-template #body let-admission>
              <tr class="gl-row--inactive">
                <td>{{ admission.admittedAt | emrWhen: 'date' }}</td>
                <td>{{ admission.admissionType | emrEnum }}</td>
                <td>{{ admission.wardNameEn }} / {{ admission.roomCode }} / {{ admission.bedCode }}</td>
                <td>{{ admission.dischargedAt ? (admission.dischargedAt | emrWhen: 'date') : '—' }}</td>
                <td>{{ admission.dischargeDisposition ? dispositionLabel(admission.dischargeDisposition) : '—' }}</td>
                <td><his-emr-status-badge [value]="admission.status" /></td>
              </tr>
            </ng-template>
          </p-table>
        }
      </his-emr-section>
    </div>
  `,
})
export class AdmissionsTabComponent implements OnInit {
  @Input({ required: true }) patientId!: string;

  private readonly adtService = inject(AdtService);
  private readonly orderService = inject(ClinicalOrderService);
  private readonly consultationService = inject(ConsultationService);
  private readonly laboratoryResultService = inject(LaboratoryResultService);
  private readonly clinicalNoteService = inject(ClinicalNoteService);
  private readonly toastService = inject(ToastService);
  private readonly confirmDialogService = inject(ConfirmDialogService);
  private readonly permissionService = inject(PermissionService);
  private readonly translate = inject(TranslateService);

  protected readonly admissions = signal<Admission[]>([]);
  protected readonly transfers = signal<AdmissionTransfer[]>([]);
  protected readonly loading = signal(false);
  protected readonly loadingReadiness = signal(false);
  protected readonly acting = signal(false);
  protected readonly showTransferForm = signal(false);
  protected readonly showDischargeForm = signal(false);
  protected readonly showCancelForm = signal(false);
  protected readonly showPlanForm = signal(false);

  protected readonly openOrderCount = signal(0);
  protected readonly pendingConsultationCount = signal(0);
  protected readonly unacknowledgedCriticalCount = signal(0);
  protected readonly unsignedNoteCount = signal(0);

  protected readonly lengthOfStayDays = lengthOfStayDays;

  protected readonly canWrite = computed(() => this.permissionService.hasPermission('emr:adt:write'));

  protected readonly typeFieldOptions = computed<readonly FieldOption[]>(() => {
    this.translate.currentLang();
    return ADMISSION_TYPE_OPTIONS.map((value) => ({ id: value, label: this.translate.instant(`emr.s.admissionType${value}`) }));
  });
  protected readonly sourceFieldOptions = computed<readonly FieldOption[]>(() => {
    this.translate.currentLang();
    return ADMISSION_SOURCE_OPTIONS.map((value) => ({ id: value, label: this.translate.instant(`emr.s.admissionSource${value}`) }));
  });
  protected readonly dispositionFieldOptions = computed<readonly FieldOption[]>(() => {
    this.translate.currentLang();
    return DISCHARGE_DISPOSITION_OPTIONS.map((value) => ({ id: value, label: this.dispositionLabel(value) }));
  });

  protected readonly diagnosisSource: ClinicalLookupSource = { kind: 'diagnoses' };
  protected readonly transferReasonSource: ClinicalLookupSource = { kind: 'catalog', catalog: 'reason-transfer' };
  protected readonly diagnosisItem = signal<ClinicalLookupItem | null>(null);
  protected readonly transferReasonItem = signal<ClinicalLookupItem | null>(null);

  protected readonly activeAdmission = computed(() => this.admissions().find((a) => a.status === 'Active') ?? null);
  protected readonly pastAdmissions = computed(() => this.admissions().filter((a) => a.status !== 'Active'));

  protected readonly readiness = computed<ReadinessItem[]>(() => {
    this.translate.currentLang();
    return [
      {
        label: this.translate.instant('emr.s.ordersResolved'),
        outstanding: this.openOrderCount(),
        detail:
          this.openOrderCount() === 0
            ? this.translate.instant('emr.s.noOrdersInFlight')
            : this.translate.instant('emr.s.ordersStillInFlight', { count: this.openOrderCount() }),
      },
      {
        label: this.translate.instant('emr.s.consultationsAnswered'),
        outstanding: this.pendingConsultationCount(),
        detail:
          this.pendingConsultationCount() === 0
            ? this.translate.instant('emr.s.noConsultationAwaitingAnswer')
            : this.translate.instant('emr.s.consultationsAwaitingAnswer', { count: this.pendingConsultationCount() }),
      },
      {
        label: this.translate.instant('emr.s.criticalResultsAcknowledged'),
        outstanding: this.unacknowledgedCriticalCount(),
        detail:
          this.unacknowledgedCriticalCount() === 0
            ? this.translate.instant('emr.s.nothingOutstanding')
            : this.translate.instant('emr.s.criticalAwaitingAcknowledgement', { count: this.unacknowledgedCriticalCount() }),
      },
      {
        label: this.translate.instant('emr.s.documentationSigned'),
        outstanding: this.unsignedNoteCount(),
        detail:
          this.unsignedNoteCount() === 0
            ? this.translate.instant('emr.s.allNotesSigned')
            : this.translate.instant('emr.s.notesUnsigned', { count: this.unsignedNoteCount() }),
      },
    ];
  });

  protected readonly blockingItems = computed(() => this.readiness().filter((item) => item.outstanding > 0));

  protected readonly readinessSubtitle = computed(() =>
    this.blockingItems().length === 0
      ? this.translate.instant('emr.s.readyToDischarge')
      : this.translate.instant('emr.s.itemsOutstanding', { count: this.blockingItems().length }),
  );

  protected readonly outstandingSummary = computed(() => {
    const blocking = this.blockingItems();
    return blocking.length === 0 ? null : blocking.map((item) => item.detail.toLowerCase()).join('; ');
  });

  private static readonly ADMIT_FORM_FIELDS: readonly FieldDefinition[] = [
    { key: 'admissionType', fieldType: 'select', required: true },
    { key: 'source', fieldType: 'select', required: true },
    { key: 'bedId', fieldType: 'text', required: true },
    { key: 'admittingDiagnosisText', fieldType: 'text' },
  ];

  protected readonly admitForm = buildFormGroup(
    { id: 'admission-admit', fields: AdmissionsTabComponent.ADMIT_FORM_FIELDS },
    { admissionType: 'Emergency' as AdmissionType, source: 'EmergencyDepartment' as AdmissionSource },
  );
  protected readonly admitFormState = trackFormInstanceState(this.admitForm);

  protected readonly admitTypeSourceFieldDefinition = computed<FormDefinition>(() => {
    this.translate.currentLang();
    return {
      id: 'admission-admit',
      fields: [
        { ...AdmissionsTabComponent.ADMIT_FORM_FIELDS[0], label: this.translate.instant('emr.s.admissionType'), props: { options: this.typeFieldOptions() } },
        { ...AdmissionsTabComponent.ADMIT_FORM_FIELDS[1], label: this.translate.instant('emr.s.source'), props: { options: this.sourceFieldOptions() } },
      ],
    };
  });

  protected readonly admitDiagnosisFieldDefinition = computed<FormDefinition>(() => {
    this.translate.currentLang();
    return {
      id: 'admission-admit',
      fields: this.diagnosisItem()
        ? []
        : [{ ...AdmissionsTabComponent.ADMIT_FORM_FIELDS[3], label: this.translate.instant('emr.s.admittingDiagnosisOtherFreeText') }],
    };
  });

  private static readonly TRANSFER_FORM_FIELDS: readonly FieldDefinition[] = [
    { key: 'toBedId', fieldType: 'text' },
    { key: 'reason', fieldType: 'text' },
  ];

  protected readonly transferForm = buildFormGroup({ id: 'admission-transfer', fields: AdmissionsTabComponent.TRANSFER_FORM_FIELDS }, {});
  protected readonly transferFormState = trackFormInstanceState(this.transferForm);

  protected readonly transferFormDefinition = computed<FormDefinition>(() => {
    this.translate.currentLang();
    return {
      id: 'admission-transfer',
      fields: this.transferReasonItem()
        ? []
        : [{ ...AdmissionsTabComponent.TRANSFER_FORM_FIELDS[1], label: this.translate.instant('emr.s.reasonOtherFreeText') }],
    };
  });

  private static readonly DISCHARGE_FORM_FIELDS: readonly FieldDefinition[] = [{ key: 'disposition', fieldType: 'select', required: true }];

  protected readonly dischargeForm = buildFormGroup({ id: 'admission-discharge', fields: AdmissionsTabComponent.DISCHARGE_FORM_FIELDS }, { disposition: 'Home' });
  protected readonly dischargeFormState = trackFormInstanceState(this.dischargeForm);

  protected readonly dischargeFormDefinition = computed<FormDefinition>(() => {
    this.translate.currentLang();
    return {
      id: 'admission-discharge',
      fields: [{ ...AdmissionsTabComponent.DISCHARGE_FORM_FIELDS[0], label: this.translate.instant('emr.s.disposition'), props: { options: this.dispositionFieldOptions() } }],
    };
  });

  private static readonly PLAN_FORM_FIELDS: readonly FieldDefinition[] = [{ key: 'plannedDischargeAt', fieldType: 'date', required: true }];

  protected readonly planForm = buildFormGroup({ id: 'admission-plan', fields: AdmissionsTabComponent.PLAN_FORM_FIELDS }, {});
  protected readonly planFormState = trackFormInstanceState(this.planForm);

  protected readonly planFormDefinition = computed<FormDefinition>(() => {
    this.translate.currentLang();
    return { id: 'admission-plan', fields: [{ ...AdmissionsTabComponent.PLAN_FORM_FIELDS[0], label: this.translate.instant('emr.s.expectedDischargeDate') }] };
  });

  private static readonly CANCEL_FORM_FIELDS: readonly FieldDefinition[] = [{ key: 'reason', fieldType: 'text', required: true }];

  protected readonly cancelForm = buildFormGroup({ id: 'admission-cancel', fields: AdmissionsTabComponent.CANCEL_FORM_FIELDS }, {});
  protected readonly cancelFormState = trackFormInstanceState(this.cancelForm);

  protected readonly cancelFormDefinition = computed<FormDefinition>(() => {
    this.translate.currentLang();
    return { id: 'admission-cancel', fields: [{ ...AdmissionsTabComponent.CANCEL_FORM_FIELDS[0], label: this.translate.instant('emr.s.reason') }] };
  });

  constructor() {
    registerDefaultFields(inject(FieldRegistryService));
  }

  ngOnInit(): void {
    this.load();
  }

  protected toggleTransferForm(): void {
    this.showTransferForm.update((v) => !v);
    this.showDischargeForm.set(false);
    this.showCancelForm.set(false);
    this.showPlanForm.set(false);
  }

  protected togglePlanForm(): void {
    this.planForm.reset({ plannedDischargeAt: this.activeAdmission()?.plannedDischargeAt?.slice(0, 10) ?? '' });
    this.showPlanForm.update((v) => !v);
    this.showTransferForm.set(false);
    this.showDischargeForm.set(false);
    this.showCancelForm.set(false);
  }

  protected toggleDischargeForm(): void {
    this.showDischargeForm.update((v) => !v);
    this.showTransferForm.set(false);
    this.showCancelForm.set(false);
    this.showPlanForm.set(false);
  }

  protected toggleCancelForm(): void {
    this.showCancelForm.update((v) => !v);
    this.showTransferForm.set(false);
    this.showDischargeForm.set(false);
    this.showPlanForm.set(false);
  }

  protected admit(): void {
    if (!this.admitFormState.valid()) {
      return;
    }

    const value = this.admitForm.getRawValue();

    if (!value.bedId) {
      return;
    }

    this.acting.set(true);

    this.adtService
      .admit({
        patientId: this.patientId,
        admissionType: value.admissionType,
        source: value.source,
        bedId: value.bedId,
        admittingDiagnosisId: this.diagnosisItem()?.id ?? null,
        admittingDiagnosisText: this.diagnosisItem() ? null : value.admittingDiagnosisText || null,
      })
      .subscribe({
        next: () => {
          this.toastService.success(this.translate.instant('emr.s.patientAdmitted'));
          this.diagnosisItem.set(null);
          this.admitForm.reset({
            admissionType: 'Emergency',
            source: 'EmergencyDepartment',
            bedId: null,
            admittingDiagnosisText: '',
          });
          this.acting.set(false);
          this.load();
        },
        error: () => {
          this.toastService.error(this.translate.instant('emr.s.failedToAdmitPatient'));
          this.acting.set(false);
        },
      });
  }

  protected submitTransfer(admissionId: string): void {
    const value = this.transferForm.getRawValue();

    if (!value.toBedId) {
      return;
    }

    this.acting.set(true);

    const reasonItem = this.transferReasonItem();

    this.adtService
      .transfer(admissionId, {
        toBedId: value.toBedId,
        reasonItemId: reasonItem?.id ?? null,
        reason: reasonItem ? null : value.reason || null,
      })
      .subscribe({
        next: () => {
          this.toastService.success(this.translate.instant('emr.s.patientTransferred'));
          this.transferReasonItem.set(null);
          this.transferForm.reset({ toBedId: null, reason: '' });
          this.showTransferForm.set(false);
          this.acting.set(false);
          this.load();
        },
        error: () => {
          this.toastService.error(this.translate.instant('emr.s.failedToTransferPatient'));
          this.acting.set(false);
        },
      });
  }

  protected submitPlan(admissionId: string): void {
    if (!this.planFormState.valid()) {
      return;
    }

    this.acting.set(true);

    this.adtService.planDischarge(admissionId, `${this.planForm.getRawValue().plannedDischargeAt}T00:00:00Z`).subscribe({
      next: () => {
        this.toastService.success(this.translate.instant('emr.s.expectedDischargeDateSaved'));
        this.showPlanForm.set(false);
        this.acting.set(false);
        this.load();
      },
      error: () => {
        this.toastService.error(this.translate.instant('emr.s.failedToSaveExpectedDischargeDate'));
        this.acting.set(false);
      },
    });
  }

  protected submitDischarge(admissionId: string): void {
    const blocking = this.blockingItems();
    const message =
      blocking.length === 0
        ? this.translate.instant('emr.s.dischargeConfirmMessage')
        : this.translate.instant('emr.s.dischargeConfirmOutstanding', { summary: this.outstandingSummary() });

    this.confirmDialogService
      .confirm({ title: this.translate.instant('emr.s.dischargeThisPatient'), message, confirmLabel: this.translate.instant('emr.s.discharge') })
      .then((confirmed) => {
        if (!confirmed) {
          return;
        }

        this.acting.set(true);

        this.adtService.discharge(admissionId, this.dischargeForm.getRawValue().disposition).subscribe({
          next: () => {
            this.toastService.success(this.translate.instant('emr.s.patientDischarged'));
            this.showDischargeForm.set(false);
            this.acting.set(false);
            this.load();
          },
          error: () => {
            this.toastService.error(this.translate.instant('emr.s.failedToDischargePatient'));
            this.acting.set(false);
          },
        });
      });
  }

  protected dispositionLabel(value: string): string {
    // Two dispositions share keys the catalogue already had; the rest follow the discharge naming.
    const shared: Record<string, string> = { Other: 'emr.s.admissionTypeOther', LeftWithoutBeingSeen: 'emr.s.leftWithoutBeingSeen' };
    return this.translate.instant(shared[value] ?? `emr.s.dischargeDisposition${value}`);
  }

  protected submitCancel(admissionId: string): void {
    if (!this.cancelFormState.valid()) {
      return;
    }

    this.acting.set(true);

    this.adtService.cancel(admissionId, this.cancelForm.getRawValue().reason).subscribe({
      next: () => {
        this.toastService.success(this.translate.instant('emr.s.admissionCancelled'));
        this.showCancelForm.set(false);
        this.acting.set(false);
        this.load();
      },
      error: () => {
        this.toastService.error(this.translate.instant('emr.s.failedToCancelAdmission'));
        this.acting.set(false);
      },
    });
  }

  private loadReadiness(): void {
    this.loadingReadiness.set(true);

    this.orderService.listForPatient(this.patientId, null, 50).subscribe({
      next: (page) => {
        this.openOrderCount.set(page.items.filter((order) => OPEN_ORDER_STATUSES.has(order.status)).length);
        this.loadingReadiness.set(false);
      },
      error: () => this.loadingReadiness.set(false),
    });

    this.consultationService.listForPatient(this.patientId, null, 50).subscribe({
      next: (page) =>
        this.pendingConsultationCount.set(
          page.items.filter((consultation) => consultation.status === 'Requested' || consultation.status === 'Accepted').length,
        ),
      error: () => this.pendingConsultationCount.set(0),
    });

    this.laboratoryResultService.listForPatient(this.patientId, null, 50).subscribe({
      next: (page) =>
        this.unacknowledgedCriticalCount.set(
          page.items.filter((result) => result.criticalFlag && !result.criticalAcknowledgedAt).length,
        ),
      error: () => this.unacknowledgedCriticalCount.set(0),
    });

    this.clinicalNoteService.listForPatient(this.patientId, null, 50).subscribe({
      next: (page) =>
        this.unsignedNoteCount.set(page.items.filter((note) => note.status === 'Draft' || note.status === 'Completed').length),
      error: () => this.unsignedNoteCount.set(0),
    });
  }

  private load(): void {
    this.loading.set(true);

    this.adtService.listAdmissionsForPatient(this.patientId).subscribe({
      next: (admissions) => {
        this.admissions.set(admissions);
        this.loading.set(false);

        const active = admissions.find((a) => a.status === 'Active');

        if (active) {
          this.adtService.listTransfers(active.id).subscribe((transfers) => this.transfers.set(transfers));
          this.loadReadiness();
        } else {
          this.transfers.set([]);
        }
      },
      error: () => {
        this.toastService.error(this.translate.instant('emr.s.failedToLoadAdmissions'));
        this.loading.set(false);
      },
    });
  }
}

const OPEN_ORDER_STATUSES = new Set(['Draft', 'Placed', 'Accepted', 'Scheduled', 'InProgress']);
