import { TranslatePipe } from '@ngx-translate/core';
import { ChangeDetectionStrategy, Component, Input, OnInit, computed, inject, signal } from '@angular/core';
import { SlicePipe } from '@angular/common';
import { FormBuilder, ReactiveFormsModule, Validators } from '@angular/forms';
import { SelectModule } from 'primeng/select';
import { InputTextModule } from 'primeng/inputtext';
import { TableModule } from 'primeng/table';
import { ButtonComponent, ConfirmDialogService, InputComponent, PermissionService, ToastService } from '@greenland/his-shared';
import {
  ADMISSION_SOURCE_OPTIONS,
  ADMISSION_TYPE_OPTIONS,
  Admission,
  AdmissionSource,
  AdmissionTransfer,
  AdmissionType,
  AvailableBed,
  DISCHARGE_DISPOSITION_OPTIONS,
} from '../../adt/adt.models';
import { AdtService } from '../../adt/adt.service';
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
  imports: [TranslatePipe, 
    InputTextModule,
    ReactiveFormsModule,
    ButtonComponent,
    InputComponent,
    SlicePipe,
    SelectModule,
    TableModule,
    ClinicalLookupComponent,
    SectionCardComponent,
    StatusBadgeComponent,
    EmptyStateComponent,
  ],
  template: `
    <div class="admissions-tab">
      @if (activeAdmission(); as admission) {
        <his-emr-section
          [heading]="'emr.s.currentAdmission' | translate"
          [subtitle]="'day ' + (lengthOfStayDays(admission.admittedAt) + 1) + ' of stay'"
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
            <div><dt>Location</dt><dd>{{ admission.wardNameEn }} · Room {{ admission.roomCode }} · Bed {{ admission.bedCode }}</dd></div>
            <div><dt>Admitted</dt><dd>{{ admission.admittedAt | slice: 0 : 16 }}</dd></div>
            <div><dt>Type</dt><dd>{{ admission.admissionType }} ({{ admission.source }})</dd></div>
            <div>
              <dt>Admitting diagnosis</dt>
              <dd>{{ admission.admittingDiagnosisText || 'Not recorded' }}</dd>
            </div>
            <div>
              <dt>Planned discharge</dt>
              <dd>{{ admission.plannedDischargeAt ? (admission.plannedDischargeAt | slice: 0 : 10) : 'Not planned' }}</dd>
            </div>
            <div><dt>Status</dt><dd><his-emr-status-badge [value]="admission.status" /></dd></div>
          </dl>

          @if (showTransferForm()) {
            <form class="admissions-tab__inline-form" [formGroup]="transferForm" (ngSubmit)="submitTransfer(admission.id)">
              <p class="admissions-tab__transfer-from">
                From <strong>{{ admission.wardNameEn }} · {{ admission.roomCode }} · {{ admission.bedCode }}</strong> to:
              </p>
              <label class="admissions-tab__field" for="admissions-tab-to-bed">
                {{ 'emr.s.destinationBed' | translate }}
                <p-select
                  inputId="admissions-tab-to-bed"
                  formControlName="toBedId"
                  [options]="bedOptions()"
                  optionLabel="label"
                  optionValue="value"
                  [placeholder]="'emr.s.selectAnAvailableBed' | translate"
                />
              </label>
              <his-emr-clinical-lookup
                [source]="transferReasonSource"
                [label]="'emr.s.transferReason' | translate"
                [item]="transferReasonItem()"
                (itemChange)="transferReasonItem.set($event)"
              />
              @if (!transferReasonItem()) {
                <gl-input [label]="'emr.s.reasonOtherFreeText' | translate" formControlName="reason" />
              }
              @if (outstandingSummary(); as summary) {
                <p class="admissions-tab__gap-notice">Outstanding during transfer: {{ summary }}</p>
              }
              <gl-button [loading]="acting()" [disabled]="!transferForm.value.toBedId" (pressed)="submitTransfer(admission.id)">{{ 'emr.s.transferPatient' | translate }}</gl-button>
              <gl-button variant="secondary" (pressed)="showTransferForm.set(false)">{{ 'emr.s.cancel' | translate }}</gl-button>
            </form>
          }

          @if (showPlanForm()) {
            <form class="admissions-tab__inline-form" [formGroup]="planForm" (ngSubmit)="submitPlan(admission.id)">
              <label class="admissions-tab__field">
                {{ 'emr.s.expectedDischargeDate' | translate }}
                <input pInputText type="date" formControlName="plannedDischargeAt" />
              </label>
              <gl-button [loading]="acting()" [disabled]="planForm.invalid" (pressed)="submitPlan(admission.id)">{{ 'emr.s.saveExpectedDate' | translate }}</gl-button>
              <gl-button variant="secondary" (pressed)="showPlanForm.set(false)">{{ 'emr.s.cancel' | translate }}</gl-button>
            </form>
          }

          @if (showDischargeForm()) {
            <form class="admissions-tab__inline-form" [formGroup]="dischargeForm" (ngSubmit)="submitDischarge(admission.id)">
              <label class="admissions-tab__field" for="admissions-tab-disposition">
                {{ 'emr.s.disposition' | translate }}
                <p-select inputId="admissions-tab-disposition" formControlName="disposition" [options]="dispositionOptions" />
              </label>
              @if (blockingItems().length > 0) {
                <p class="admissions-tab__gap-notice">
                  Not ready: {{ outstandingSummary() }}. Discharging now leaves these outstanding.
                </p>
              }
              <gl-button [loading]="acting()" (pressed)="submitDischarge(admission.id)">{{ 'emr.s.dischargePatient' | translate }}</gl-button>
              <gl-button variant="secondary" (pressed)="showDischargeForm.set(false)">{{ 'emr.s.cancel' | translate }}</gl-button>
            </form>
          }

          @if (showCancelForm()) {
            <form class="admissions-tab__inline-form" [formGroup]="cancelForm" (ngSubmit)="submitCancel(admission.id)">
              <gl-input [label]="'emr.s.reason' | translate" formControlName="reason" />
              <gl-button
                variant="danger"
                [loading]="acting()"
                [disabled]="cancelForm.invalid"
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
                  <td>{{ transfer.transferredAt | slice: 0 : 16 }}</td>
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
            <form class="admissions-tab__inline-form" [formGroup]="admitForm" (ngSubmit)="admit()">
              <label class="admissions-tab__field" for="admissions-tab-type">
                {{ 'emr.s.admissionType' | translate }}
                <p-select inputId="admissions-tab-type" formControlName="admissionType" [options]="typeOptions" />
              </label>

              <label class="admissions-tab__field" for="admissions-tab-source">
                {{ 'emr.s.source' | translate }}
                <p-select inputId="admissions-tab-source" formControlName="source" [options]="sourceOptions" />
              </label>

              <label class="admissions-tab__field" for="admissions-tab-bed">
                {{ 'emr.s.bed' | translate }}
                <p-select
                  inputId="admissions-tab-bed"
                  formControlName="bedId"
                  [options]="bedOptions()"
                  optionLabel="label"
                  optionValue="value"
                  [placeholder]="'emr.s.selectAnAvailableBed' | translate"
                />
              </label>

              <his-emr-clinical-lookup
                [source]="diagnosisSource"
                [label]="'emr.s.admittingDiagnosis' | translate"
                [item]="diagnosisItem()"
                (itemChange)="diagnosisItem.set($event)"
              />
              @if (!diagnosisItem()) {
                <gl-input [label]="'emr.s.admittingDiagnosisOtherFreeText' | translate" formControlName="admittingDiagnosisText" />
              }

              <gl-button [loading]="acting()" [disabled]="admitForm.invalid" (pressed)="admit()">{{ 'emr.s.admit' | translate }}</gl-button>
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
                <td>{{ admission.admittedAt | slice: 0 : 10 }}</td>
                <td>{{ admission.admissionType }}</td>
                <td>{{ admission.wardNameEn }} / {{ admission.roomCode }} / {{ admission.bedCode }}</td>
                <td>{{ admission.dischargedAt ? (admission.dischargedAt | slice: 0 : 10) : '—' }}</td>
                <td>{{ admission.dischargeDisposition || '—' }}</td>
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
  private readonly formBuilder = inject(FormBuilder);

  protected readonly admissions = signal<Admission[]>([]);
  protected readonly transfers = signal<AdmissionTransfer[]>([]);
  protected readonly availableBeds = signal<AvailableBed[]>([]);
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

  protected readonly typeOptions = ADMISSION_TYPE_OPTIONS;
  protected readonly sourceOptions = ADMISSION_SOURCE_OPTIONS;
  protected readonly dispositionOptions = DISCHARGE_DISPOSITION_OPTIONS;

  protected readonly diagnosisSource: ClinicalLookupSource = { kind: 'diagnoses' };
  protected readonly transferReasonSource: ClinicalLookupSource = { kind: 'catalog', catalog: 'reason-transfer' };
  protected readonly diagnosisItem = signal<ClinicalLookupItem | null>(null);
  protected readonly transferReasonItem = signal<ClinicalLookupItem | null>(null);

  protected readonly activeAdmission = computed(() => this.admissions().find((a) => a.status === 'Active') ?? null);
  protected readonly pastAdmissions = computed(() => this.admissions().filter((a) => a.status !== 'Active'));

  protected readonly readiness = computed<ReadinessItem[]>(() => [
    {
      label: 'Orders resolved',
      outstanding: this.openOrderCount(),
      detail: this.openOrderCount() === 0 ? 'No orders in flight' : `${this.openOrderCount()} still in flight`,
    },
    {
      label: 'Consultations answered',
      outstanding: this.pendingConsultationCount(),
      detail:
        this.pendingConsultationCount() === 0
          ? 'No consultation awaiting an answer'
          : `${this.pendingConsultationCount()} awaiting an answer`,
    },
    {
      label: 'Critical results acknowledged',
      outstanding: this.unacknowledgedCriticalCount(),
      detail:
        this.unacknowledgedCriticalCount() === 0
          ? 'Nothing outstanding'
          : `${this.unacknowledgedCriticalCount()} awaiting acknowledgement`,
    },
    {
      label: 'Documentation signed',
      outstanding: this.unsignedNoteCount(),
      detail: this.unsignedNoteCount() === 0 ? 'All notes signed' : `${this.unsignedNoteCount()} unsigned`,
    },
  ]);

  protected readonly blockingItems = computed(() => this.readiness().filter((item) => item.outstanding > 0));

  protected readonly readinessSubtitle = computed(() =>
    this.blockingItems().length === 0 ? 'ready to discharge' : `${this.blockingItems().length} item(s) outstanding`,
  );

  protected readonly outstandingSummary = computed(() => {
    const blocking = this.blockingItems();
    return blocking.length === 0 ? null : blocking.map((item) => item.detail.toLowerCase()).join('; ');
  });

  protected readonly bedOptions = computed(() =>
    this.availableBeds().map((bed) => ({
      label: `${bed.wardNameEn} / ${bed.roomCode} / ${bed.bedCode}`,
      value: bed.bedId,
    })),
  );

  protected readonly admitForm = this.formBuilder.nonNullable.group({
    admissionType: ['Emergency' as AdmissionType, Validators.required],
    source: ['EmergencyDepartment' as AdmissionSource, Validators.required],
    bedId: [null as string | null, Validators.required],
    admittingDiagnosisText: [''],
  });

  protected readonly transferForm = this.formBuilder.nonNullable.group({
    toBedId: [null as string | null],
    reason: [''],
  });

  protected readonly dischargeForm = this.formBuilder.nonNullable.group({
    disposition: ['Home', Validators.required],
  });

  protected readonly planForm = this.formBuilder.nonNullable.group({
    plannedDischargeAt: ['', Validators.required],
  });

  protected readonly cancelForm = this.formBuilder.nonNullable.group({
    reason: ['', Validators.required],
  });

  ngOnInit(): void {
    this.load();
  }

  protected toggleTransferForm(): void {
    this.showTransferForm.update((v) => !v);
    this.showDischargeForm.set(false);
    this.showCancelForm.set(false);
    this.showPlanForm.set(false);
    this.loadBeds();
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
    if (this.admitForm.invalid) {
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
          this.toastService.success('Patient admitted.');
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
          this.toastService.error('Failed to admit the patient. Nothing was saved — the bed may have been taken.');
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
          this.toastService.success('Patient transferred.');
          this.transferReasonItem.set(null);
          this.transferForm.reset({ toBedId: null, reason: '' });
          this.showTransferForm.set(false);
          this.acting.set(false);
          this.load();
        },
        error: () => {
          this.toastService.error('Failed to transfer the patient. Nothing was saved — the destination bed may have been taken.');
          this.acting.set(false);
        },
      });
  }

  protected submitPlan(admissionId: string): void {
    if (this.planForm.invalid) {
      return;
    }

    this.acting.set(true);

    this.adtService.planDischarge(admissionId, `${this.planForm.getRawValue().plannedDischargeAt}T00:00:00Z`).subscribe({
      next: () => {
        this.toastService.success('Expected discharge date saved.');
        this.showPlanForm.set(false);
        this.acting.set(false);
        this.load();
      },
      error: () => {
        this.toastService.error('Failed to save the expected discharge date. No change was saved.');
        this.acting.set(false);
      },
    });
  }

  protected submitDischarge(admissionId: string): void {
    const blocking = this.blockingItems();
    const message =
      blocking.length === 0
        ? 'The bed will be released and the admission closed.'
        : `Still outstanding: ${this.outstandingSummary()}. The bed will be released and the admission closed.`;

    this.confirmDialogService
      .confirm({ title: 'Discharge this patient?', message, confirmLabel: 'Discharge' })
      .then((confirmed) => {
        if (!confirmed) {
          return;
        }

        this.acting.set(true);

        this.adtService.discharge(admissionId, this.dischargeForm.getRawValue().disposition).subscribe({
          next: () => {
            this.toastService.success('Patient discharged.');
            this.showDischargeForm.set(false);
            this.acting.set(false);
            this.load();
          },
          error: () => {
            this.toastService.error('Failed to discharge the patient. No change was saved.');
            this.acting.set(false);
          },
        });
      });
  }

  protected submitCancel(admissionId: string): void {
    if (this.cancelForm.invalid) {
      return;
    }

    this.acting.set(true);

    this.adtService.cancel(admissionId, this.cancelForm.getRawValue().reason).subscribe({
      next: () => {
        this.toastService.success('Admission cancelled.');
        this.showCancelForm.set(false);
        this.acting.set(false);
        this.load();
      },
      error: () => {
        this.toastService.error('Failed to cancel the admission. No change was saved.');
        this.acting.set(false);
      },
    });
  }

  private loadBeds(): void {
    this.adtService.listAvailableBeds().subscribe((beds) => this.availableBeds.set(beds));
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
          this.loadBeds();
        }
      },
      error: () => {
        this.toastService.error('Failed to load admissions.');
        this.loading.set(false);
      },
    });
  }
}

const OPEN_ORDER_STATUSES = new Set(['Draft', 'Placed', 'Accepted', 'Scheduled', 'InProgress']);
