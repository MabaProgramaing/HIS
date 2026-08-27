import { ChangeDetectionStrategy, Component, Input, OnInit, computed, inject, signal } from '@angular/core';
import { SlicePipe } from '@angular/common';
import { FormBuilder, ReactiveFormsModule, Validators } from '@angular/forms';
import { SelectModule } from 'primeng/select';
import { InputTextModule } from 'primeng/inputtext';
import { TableModule } from 'primeng/table';
import { ButtonComponent, InputComponent, ToastService } from '@greenland/his-shared';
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
import { ClinicalLookupComponent } from '../../clinical-reference/clinical-lookup.component';
import { ClinicalLookupItem, ClinicalLookupSource } from '../../clinical-reference/clinical-reference.service';

@Component({
  selector: 'his-emr-admissions-tab',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [InputTextModule, ReactiveFormsModule, ButtonComponent, InputComponent, SlicePipe, SelectModule, TableModule, ClinicalLookupComponent],
  template: `
    <div class="admissions-tab">
      @if (activeAdmission(); as admission) {
        <section class="admissions-tab__active">
          <h2>Active Admission</h2>
          <p>
            <strong>{{ admission.wardNameEn }}</strong> — Room {{ admission.roomCode }} / Bed {{ admission.bedCode }}
            · {{ admission.admissionType }} ({{ admission.source }}) · since {{ admission.admittedAt | slice: 0 : 16 }}
          </p>
          @if (admission.admittingDiagnosisText) {
            <p>Admitting diagnosis: {{ admission.admittingDiagnosisText }}</p>
          }

          <div class="admissions-tab__actions">
            <gl-button variant="secondary" (pressed)="toggleTransferForm()">Transfer</gl-button>
            <gl-button variant="secondary" (pressed)="toggleDischargeForm()">Discharge</gl-button>
            <gl-button variant="danger" (pressed)="toggleCancelForm()">Cancel Admission</gl-button>
          </div>

          @if (showTransferForm()) {
            <form [formGroup]="transferForm" (ngSubmit)="submitTransfer(admission.id)" class="admissions-tab__form">
              <h3>Transfer</h3>
              <label class="admissions-tab__field" for="admissions-tab-to-bed">
                Target Bed
                <p-select
                  inputId="admissions-tab-to-bed"
                  formControlName="toBedId"
                  [options]="bedOptions()"
                  optionLabel="label"
                  optionValue="value"
                  placeholder="Select an available bed..."
                />
              </label>
              <his-emr-clinical-lookup [source]="transferReasonSource" label="Transfer Reason"
                [item]="transferReasonItem()" (itemChange)="transferReasonItem.set($event)" />
              @if (!transferReasonItem()) {
                <gl-input label="Reason (other — free text)" formControlName="reason" />
              }
              <gl-button [loading]="acting()" [disabled]="!transferForm.value.toBedId" (pressed)="submitTransfer(admission.id)">Submit Transfer</gl-button>
            </form>
          }

          @if (showDischargeForm()) {
            <form [formGroup]="dischargeForm" (ngSubmit)="submitDischarge(admission.id)" class="admissions-tab__form">
              <h3>Discharge</h3>
              <label class="admissions-tab__field" for="admissions-tab-disposition">
                Disposition
                <p-select inputId="admissions-tab-disposition" formControlName="disposition" [options]="dispositionOptions" />
              </label>
              <gl-button [loading]="acting()" (pressed)="submitDischarge(admission.id)">Discharge Patient</gl-button>
            </form>
          }

          @if (showCancelForm()) {
            <form [formGroup]="cancelForm" (ngSubmit)="submitCancel(admission.id)" class="admissions-tab__form">
              <h3>Cancel Admission</h3>
              <gl-input label="Reason" formControlName="reason" />
              <gl-button [loading]="acting()" [disabled]="cancelForm.invalid" variant="danger" (pressed)="submitCancel(admission.id)">Cancel Admission</gl-button>
            </form>
          }

          @if (transfers().length > 0) {
            <h3>Movement History</h3>
            <p-table [value]="transfers()">
              <ng-template #header>
                <tr><th>When</th><th>Type</th><th>Reason</th></tr>
              </ng-template>
              <ng-template #body let-transfer>
                <tr>
                  <td>{{ transfer.transferredAt | slice: 0 : 16 }}</td>
                  <td>{{ transfer.transferType }}</td>
                  <td>{{ transfer.reason ?? '—' }}</td>
                </tr>
              </ng-template>
            </p-table>
          }
        </section>
      } @else {
        <section class="admissions-tab__form">
          <h2>Admit Patient</h2>
          <form [formGroup]="admitForm" (ngSubmit)="admit()">
            <label class="admissions-tab__field" for="admissions-tab-type">
              Admission Type
              <p-select inputId="admissions-tab-type" formControlName="admissionType" [options]="typeOptions" />
            </label>

            <label class="admissions-tab__field" for="admissions-tab-source">
              Source
              <p-select inputId="admissions-tab-source" formControlName="source" [options]="sourceOptions" />
            </label>

            <label class="admissions-tab__field" for="admissions-tab-bed">
              Bed
              <p-select
                inputId="admissions-tab-bed"
                formControlName="bedId"
                [options]="bedOptions()"
                optionLabel="label"
                optionValue="value"
                placeholder="Select an available bed..."
              />
            </label>

            <his-emr-clinical-lookup [source]="diagnosisSource" label="Admitting Diagnosis"
              [item]="diagnosisItem()" (itemChange)="diagnosisItem.set($event)" />
            @if (!diagnosisItem()) {
              <gl-input label="Admitting Diagnosis (other — free text)" formControlName="admittingDiagnosisText" />
            }

            <gl-button [loading]="acting()" [disabled]="admitForm.invalid" (pressed)="admit()">Admit</gl-button>
          </form>
        </section>
      }

      <section>
        <h2>Admission History</h2>
        @if (loading()) {
          <p>Loading...</p>
        } @else if (admissions().length === 0) {
          <p class="admissions-tab__empty">No admissions recorded.</p>
        } @else {
          <p-table [value]="admissions()">
            <ng-template #header>
              <tr><th>Admitted</th><th>Type</th><th>Location</th><th>Status</th><th>Discharged</th></tr>
            </ng-template>
            <ng-template #body let-admission>
              <tr>
                <td>{{ admission.admittedAt | slice: 0 : 10 }}</td>
                <td>{{ admission.admissionType }}</td>
                <td>{{ admission.wardNameEn }} / {{ admission.roomCode }} / {{ admission.bedCode }}</td>
                <td>{{ admission.status }}{{ admission.dischargeDisposition ? ' — ' + admission.dischargeDisposition : '' }}</td>
                <td>{{ admission.dischargedAt ? (admission.dischargedAt | slice: 0 : 10) : '—' }}</td>
              </tr>
            </ng-template>
          </p-table>
        }
      </section>
    </div>
  `,
})
export class AdmissionsTabComponent implements OnInit {
  @Input({ required: true }) patientId!: string;

  private readonly adtService = inject(AdtService);
  private readonly toastService = inject(ToastService);
  private readonly formBuilder = inject(FormBuilder);

  protected readonly admissions = signal<Admission[]>([]);
  protected readonly transfers = signal<AdmissionTransfer[]>([]);
  protected readonly availableBeds = signal<AvailableBed[]>([]);
  protected readonly loading = signal(false);
  protected readonly acting = signal(false);
  protected readonly showTransferForm = signal(false);
  protected readonly showDischargeForm = signal(false);
  protected readonly showCancelForm = signal(false);

  protected readonly typeOptions = ADMISSION_TYPE_OPTIONS;
  protected readonly sourceOptions = ADMISSION_SOURCE_OPTIONS;
  protected readonly dispositionOptions = DISCHARGE_DISPOSITION_OPTIONS;

  protected readonly diagnosisSource: ClinicalLookupSource = { kind: 'diagnoses' };
  protected readonly transferReasonSource: ClinicalLookupSource = { kind: 'catalog', catalog: 'reason-transfer' };
  protected readonly diagnosisItem = signal<ClinicalLookupItem | null>(null);
  protected readonly transferReasonItem = signal<ClinicalLookupItem | null>(null);

  protected readonly activeAdmission = computed(() => this.admissions().find((a) => a.status === 'Active') ?? null);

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
    this.loadBeds();
  }

  protected toggleDischargeForm(): void {
    this.showDischargeForm.update((v) => !v);
    this.showTransferForm.set(false);
    this.showCancelForm.set(false);
  }

  protected toggleCancelForm(): void {
    this.showCancelForm.update((v) => !v);
    this.showTransferForm.set(false);
    this.showDischargeForm.set(false);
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
        admittingDiagnosisText: this.diagnosisItem() ? null : (value.admittingDiagnosisText || null),
      })
      .subscribe({
        next: () => {
          this.toastService.success('Patient admitted.');
          this.diagnosisItem.set(null);
          this.admitForm.reset({ admissionType: 'Emergency', source: 'EmergencyDepartment', bedId: null, admittingDiagnosisText: '' });
          this.acting.set(false);
          this.load();
        },
        error: () => {
          this.toastService.error('Failed to admit patient.');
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
        reason: reasonItem ? null : (value.reason || null),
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
          this.toastService.error('Failed to transfer patient.');
          this.acting.set(false);
        },
      });
  }

  protected submitDischarge(admissionId: string): void {
    this.acting.set(true);

    this.adtService.discharge(admissionId, this.dischargeForm.getRawValue().disposition).subscribe({
      next: () => {
        this.toastService.success('Patient discharged.');
        this.showDischargeForm.set(false);
        this.acting.set(false);
        this.load();
      },
      error: () => {
        this.toastService.error('Failed to discharge patient.');
        this.acting.set(false);
      },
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
        this.toastService.error('Failed to cancel admission.');
        this.acting.set(false);
      },
    });
  }

  private loadBeds(): void {
    this.adtService.listAvailableBeds().subscribe((beds) => this.availableBeds.set(beds));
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
        } else {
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
