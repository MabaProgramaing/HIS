import { ChangeDetectionStrategy, Component, Input, OnInit, computed, inject, signal } from '@angular/core';
import { FormBuilder, ReactiveFormsModule, Validators } from '@angular/forms';
import { SelectModule } from 'primeng/select';
import { TableModule } from 'primeng/table';
import { ButtonComponent, InputComponent, ToastService } from '@greenland/his-shared';
import { CONSULTATION_PRIORITY_OPTIONS, Consultation, ConsultationPriority } from '../../consultations/consultation.models';
import { ConsultationService } from '../../consultations/consultation.service';
import { ClinicalLookupComponent } from '../../clinical-reference/clinical-lookup.component';
import { ClinicalLookupItem, ClinicalLookupSource } from '../../clinical-reference/clinical-reference.service';
import { Encounter } from '../../encounters/encounter.models';
import { EncounterService } from '../../encounters/encounter.service';

@Component({
  selector: 'his-emr-consultations-tab',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [ReactiveFormsModule, ButtonComponent, InputComponent, SelectModule, TableModule, ClinicalLookupComponent],
  template: `
    <div class="consultations-tab">
      <section class="consultations-tab__form">
        <h2>Request Consultation</h2>
        @if (encounters().length === 0) {
          <p class="consultations-tab__empty">Open an encounter first before requesting a consultation.</p>
        } @else {
          <form [formGroup]="form" (ngSubmit)="request()">
            <label class="consultations-tab__field" for="consultations-tab-encounter">
              Encounter
              <p-select
                inputId="consultations-tab-encounter"
                formControlName="encounterId"
                [options]="encounterOptions()"
                optionLabel="label"
                optionValue="value"
                placeholder="Select encounter..."
              />
            </label>

            <his-emr-clinical-lookup [source]="specialtySource" label="Requested Specialty" [required]="true"
              [item]="specialtyItem()" (itemChange)="specialtyItem.set($event)" />
            @if (!specialtyItem()) {
              <gl-input label="Specialty (other — free text)" formControlName="requestedSpecialty" />
            }
            <gl-input label="Clinical Question" formControlName="clinicalQuestion" />

            <label class="consultations-tab__field" for="consultations-tab-priority">
              Priority
              <p-select inputId="consultations-tab-priority" formControlName="priority" [options]="priorityOptions" />
            </label>

            <gl-button [loading]="requesting()" [disabled]="!canRequest()" (pressed)="request()">Request Consultation</gl-button>
          </form>
        }
      </section>

      <section>
        <h2>Consultations</h2>
        @if (loading()) {
          <p>Loading...</p>
        } @else if (consultations().length === 0) {
          <p class="consultations-tab__empty">No consultations recorded.</p>
        } @else {
          <p-table [value]="consultations()">
            <ng-template #header>
              <tr><th>Specialty</th><th>Question</th><th>Priority</th><th>Status</th><th>Response</th><th>Actions</th></tr>
            </ng-template>
            <ng-template #body let-consultation>
              <tr>
                <td>{{ consultation.requestedSpecialty }}</td>
                <td>{{ consultation.clinicalQuestion }}</td>
                <td>{{ consultation.priority }}</td>
                <td>{{ consultation.status }}</td>
                <td>{{ consultation.response ?? '—' }}</td>
                <td>
                  @if (consultation.status === 'Requested') {
                    <gl-button variant="secondary" (pressed)="openAcceptForm(consultation)">Accept</gl-button>
                    <gl-button variant="danger" (pressed)="openReasonForm(consultation, 'decline')">Decline</gl-button>
                  }
                  @if (consultation.status === 'Requested' || consultation.status === 'Accepted') {
                    <gl-button variant="secondary" (pressed)="openCompleteForm(consultation)">Complete</gl-button>
                    <gl-button variant="danger" (pressed)="openReasonForm(consultation, 'cancel')">Cancel</gl-button>
                  }
                </td>
              </tr>
            </ng-template>
          </p-table>
          @if (hasMore()) {
            <gl-button variant="secondary" [loading]="loading()" (pressed)="loadMore()">Load more</gl-button>
          }
        }
      </section>

      @if (acceptingConsultation(); as consultation) {
        <section class="consultations-tab__inline-form">
          <h3>Accept Consultation — {{ consultation.requestedSpecialty }}</h3>
          <form [formGroup]="acceptForm" (ngSubmit)="submitAccept(consultation.id)">
            <gl-input label="Consultant User ID" formControlName="consultantId" />
            <gl-button [loading]="accepting()" [disabled]="acceptForm.invalid" (pressed)="submitAccept(consultation.id)">Submit</gl-button>
            <gl-button variant="secondary" (pressed)="acceptingConsultation.set(null)">Close</gl-button>
          </form>
        </section>
      }

      @if (reasonTarget(); as target) {
        <section class="consultations-tab__inline-form">
          <h3>{{ reasonAction() === 'decline' ? 'Decline' : 'Cancel' }} Consultation — {{ target.requestedSpecialty }}</h3>
          <form [formGroup]="reasonForm" (ngSubmit)="submitReason(target.id)">
            <his-emr-clinical-lookup [source]="reasonSource" label="Reason" [required]="true"
              [item]="reasonItem()" (itemChange)="reasonItem.set($event)" />
            @if (!reasonItem()) {
              <gl-input label="Reason (other — free text)" formControlName="reason" />
            }
            <gl-button [loading]="submittingReason()" [disabled]="!canSubmitReason()" (pressed)="submitReason(target.id)">Submit</gl-button>
            <gl-button variant="secondary" (pressed)="reasonTarget.set(null)">Close</gl-button>
          </form>
        </section>
      }

      @if (completingConsultation(); as consultation) {
        <section class="consultations-tab__inline-form">
          <h3>Complete Consultation — {{ consultation.requestedSpecialty }}</h3>
          <form [formGroup]="completeForm" (ngSubmit)="submitComplete(consultation.id)">
            <gl-input label="Response" formControlName="response" />
            <gl-input label="Recommendations" formControlName="recommendations" />
            <gl-input label="Follow-Up Instructions" formControlName="followUpInstructions" />
            <gl-button [loading]="completing()" [disabled]="completeForm.invalid" (pressed)="submitComplete(consultation.id)">
              Submit
            </gl-button>
            <gl-button variant="secondary" (pressed)="completingConsultation.set(null)">Cancel</gl-button>
          </form>
        </section>
      }
    </div>
  `,
})
export class ConsultationsTabComponent implements OnInit {
  @Input({ required: true }) patientId!: string;

  private readonly consultationService = inject(ConsultationService);
  private readonly encounterService = inject(EncounterService);
  private readonly toastService = inject(ToastService);
  private readonly formBuilder = inject(FormBuilder);

  protected readonly consultations = signal<Consultation[]>([]);
  protected readonly encounters = signal<Encounter[]>([]);
  protected readonly loading = signal(false);
  protected readonly requesting = signal(false);
  protected readonly hasMore = signal(false);
  protected readonly completingConsultation = signal<Consultation | null>(null);
  protected readonly completing = signal(false);

  protected readonly priorityOptions = CONSULTATION_PRIORITY_OPTIONS;

  protected readonly specialtySource: ClinicalLookupSource = { kind: 'catalog', catalog: 'specialty' };
  protected readonly reasonSource: ClinicalLookupSource = { kind: 'catalog', catalog: 'reason-cancellation' };
  protected readonly specialtyItem = signal<ClinicalLookupItem | null>(null);
  protected readonly reasonItem = signal<ClinicalLookupItem | null>(null);
  protected readonly reasonTarget = signal<Consultation | null>(null);
  protected readonly reasonAction = signal<'decline' | 'cancel'>('decline');
  protected readonly submittingReason = signal(false);
  protected readonly acceptingConsultation = signal<Consultation | null>(null);
  protected readonly accepting = signal(false);

  protected readonly encounterOptions = computed(() =>
    this.encounters().map((encounter) => ({ label: `${encounter.startedAt.slice(0, 10)} — ${encounter.reason}`, value: encounter.id })),
  );

  private nextCursor: string | null = null;

  protected readonly form = this.formBuilder.nonNullable.group({
    encounterId: [null as string | null, Validators.required],
    requestedSpecialty: [''],
    clinicalQuestion: ['', Validators.required],
    priority: ['Routine' as ConsultationPriority, Validators.required],
  });

  protected readonly completeForm = this.formBuilder.nonNullable.group({
    response: ['', Validators.required],
    recommendations: [''],
    followUpInstructions: [''],
  });

  protected readonly reasonForm = this.formBuilder.nonNullable.group({
    reason: [''],
  });

  protected readonly acceptForm = this.formBuilder.nonNullable.group({
    consultantId: ['', Validators.required],
  });

  protected canRequest(): boolean {
    const hasSpecialty = this.specialtyItem() !== null || this.form.getRawValue().requestedSpecialty.trim().length > 0;
    return this.form.valid && hasSpecialty;
  }

  protected canSubmitReason(): boolean {
    return this.reasonItem() !== null || this.reasonForm.getRawValue().reason.trim().length > 0;
  }

  ngOnInit(): void {
    this.load(true);
    this.encounterService.listForPatient(this.patientId, null, 50).subscribe((page) => {
      this.encounters.set([...page.items]);
    });
  }

  protected loadMore(): void {
    this.load(false);
  }

  protected request(): void {
    if (!this.canRequest()) {
      return;
    }

    const value = this.form.getRawValue();

    if (!value.encounterId) {
      return;
    }

    this.requesting.set(true);

    this.consultationService
      .request({
        patientId: this.patientId,
        encounterId: value.encounterId,
        requestedSpecialty: this.specialtyItem() ? null : value.requestedSpecialty,
        clinicalQuestion: value.clinicalQuestion,
        priority: value.priority,
        referralId: null,
        requestedSpecialtyItemId: this.specialtyItem()?.id ?? null,
      })
      .subscribe({
        next: () => {
          this.toastService.success('Consultation requested.');
          this.specialtyItem.set(null);
          this.form.reset({ encounterId: null, requestedSpecialty: '', clinicalQuestion: '', priority: 'Routine' });
          this.requesting.set(false);
          this.load(true);
        },
        error: () => {
          this.toastService.error('Failed to request consultation.');
          this.requesting.set(false);
        },
      });
  }

  protected openAcceptForm(consultation: Consultation): void {
    this.acceptForm.reset({ consultantId: '' });
    this.acceptingConsultation.set(consultation);
    this.reasonTarget.set(null);
    this.completingConsultation.set(null);
  }

  protected submitAccept(id: string): void {
    if (this.acceptForm.invalid) {
      return;
    }

    this.accepting.set(true);

    this.consultationService.accept(id, this.acceptForm.getRawValue().consultantId).subscribe({
      next: () => {
        this.toastService.success('Consultation accepted.');
        this.accepting.set(false);
        this.acceptingConsultation.set(null);
        this.load(true);
      },
      error: () => {
        this.toastService.error('Failed to accept consultation.');
        this.accepting.set(false);
      },
    });
  }

  protected openReasonForm(consultation: Consultation, action: 'decline' | 'cancel'): void {
    this.reasonForm.reset({ reason: '' });
    this.reasonItem.set(null);
    this.reasonAction.set(action);
    this.reasonTarget.set(consultation);
    this.acceptingConsultation.set(null);
    this.completingConsultation.set(null);
  }

  protected submitReason(id: string): void {
    if (!this.canSubmitReason()) {
      return;
    }

    this.submittingReason.set(true);

    const item = this.reasonItem();
    const reason = item?.nameEn ?? this.reasonForm.getRawValue().reason;
    const action = this.reasonAction();
    const request = action === 'decline'
      ? this.consultationService.decline(id, reason, item?.id ?? null)
      : this.consultationService.cancel(id, reason, item?.id ?? null);

    request.subscribe({
      next: () => {
        this.toastService.success(action === 'decline' ? 'Consultation declined.' : 'Consultation cancelled.');
        this.submittingReason.set(false);
        this.reasonTarget.set(null);
        this.load(true);
      },
      error: () => {
        this.toastService.error(action === 'decline' ? 'Failed to decline consultation.' : 'Failed to cancel consultation.');
        this.submittingReason.set(false);
      },
    });
  }

  protected openCompleteForm(consultation: Consultation): void {
    this.completeForm.reset({ response: '', recommendations: '', followUpInstructions: '' });
    this.completingConsultation.set(consultation);
  }

  protected submitComplete(id: string): void {
    if (this.completeForm.invalid) {
      return;
    }

    const value = this.completeForm.getRawValue();
    this.completing.set(true);

    this.consultationService.complete(id, value.response, value.recommendations || null, value.followUpInstructions || null).subscribe({
      next: () => {
        this.toastService.success('Consultation completed.');
        this.completing.set(false);
        this.completingConsultation.set(null);
        this.load(true);
      },
      error: () => {
        this.toastService.error('Failed to complete consultation.');
        this.completing.set(false);
      },
    });
  }

  private load(reset: boolean): void {
    if (reset) {
      this.nextCursor = null;
      this.consultations.set([]);
    }

    this.loading.set(true);

    this.consultationService.listForPatient(this.patientId, this.nextCursor).subscribe({
      next: (page) => {
        this.consultations.update((current) => [...current, ...page.items]);
        this.nextCursor = page.nextCursor;
        this.hasMore.set(page.hasMore);
        this.loading.set(false);
      },
      error: () => {
        this.toastService.error('Failed to load consultations.');
        this.loading.set(false);
      },
    });
  }
}
