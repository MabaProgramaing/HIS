import { ChangeDetectionStrategy, Component, Input, OnInit, computed, inject, signal } from '@angular/core';
import { FormBuilder, ReactiveFormsModule, Validators } from '@angular/forms';
import { SelectModule } from 'primeng/select';
import { TableModule } from 'primeng/table';
import { ButtonComponent, InputComponent, ToastService } from '@greenland/his-shared';
import { CONSULTATION_PRIORITY_OPTIONS, Consultation, ConsultationPriority } from '../../consultations/consultation.models';
import { ConsultationService } from '../../consultations/consultation.service';
import { Encounter } from '../../encounters/encounter.models';
import { EncounterService } from '../../encounters/encounter.service';

@Component({
  selector: 'his-emr-consultations-tab',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [ReactiveFormsModule, ButtonComponent, InputComponent, SelectModule, TableModule],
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

            <gl-input label="Requested Specialty" formControlName="requestedSpecialty" />
            <gl-input label="Clinical Question" formControlName="clinicalQuestion" />

            <label class="consultations-tab__field" for="consultations-tab-priority">
              Priority
              <p-select inputId="consultations-tab-priority" formControlName="priority" [options]="priorityOptions" />
            </label>

            <gl-button [loading]="requesting()" [disabled]="form.invalid" (pressed)="request()">Request Consultation</gl-button>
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
                    <gl-button variant="secondary" (pressed)="accept(consultation)">Accept</gl-button>
                    <gl-button variant="danger" (pressed)="decline(consultation)">Decline</gl-button>
                  }
                  @if (consultation.status === 'Requested' || consultation.status === 'Accepted') {
                    <gl-button variant="secondary" (pressed)="openCompleteForm(consultation)">Complete</gl-button>
                    <gl-button variant="danger" (pressed)="cancel(consultation)">Cancel</gl-button>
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

  protected readonly encounterOptions = computed(() =>
    this.encounters().map((encounter) => ({ label: `${encounter.startedAt.slice(0, 10)} — ${encounter.reason}`, value: encounter.id })),
  );

  private nextCursor: string | null = null;

  protected readonly form = this.formBuilder.nonNullable.group({
    encounterId: [null as string | null, Validators.required],
    requestedSpecialty: ['', Validators.required],
    clinicalQuestion: ['', Validators.required],
    priority: ['Routine' as ConsultationPriority, Validators.required],
  });

  protected readonly completeForm = this.formBuilder.nonNullable.group({
    response: ['', Validators.required],
    recommendations: [''],
    followUpInstructions: [''],
  });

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
    if (this.form.invalid) {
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
        requestedSpecialty: value.requestedSpecialty,
        clinicalQuestion: value.clinicalQuestion,
        priority: value.priority,
        referralId: null,
      })
      .subscribe({
        next: () => {
          this.toastService.success('Consultation requested.');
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

  protected accept(consultation: Consultation): void {
    const consultantId = prompt('Consultant user ID:');

    if (!consultantId) {
      return;
    }

    this.consultationService.accept(consultation.id, consultantId).subscribe({
      next: () => {
        this.toastService.success('Consultation accepted.');
        this.load(true);
      },
      error: () => this.toastService.error('Failed to accept consultation.'),
    });
  }

  protected decline(consultation: Consultation): void {
    const reason = prompt('Decline reason:');

    if (!reason) {
      return;
    }

    this.consultationService.decline(consultation.id, reason).subscribe({
      next: () => {
        this.toastService.success('Consultation declined.');
        this.load(true);
      },
      error: () => this.toastService.error('Failed to decline consultation.'),
    });
  }

  protected cancel(consultation: Consultation): void {
    const reason = prompt('Cancellation reason:');

    if (!reason) {
      return;
    }

    this.consultationService.cancel(consultation.id, reason).subscribe({
      next: () => {
        this.toastService.success('Consultation cancelled.');
        this.load(true);
      },
      error: () => this.toastService.error('Failed to cancel consultation.'),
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
