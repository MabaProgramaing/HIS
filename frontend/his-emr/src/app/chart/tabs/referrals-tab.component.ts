import { ChangeDetectionStrategy, Component, Input, OnInit, computed, inject, signal } from '@angular/core';
import { FormBuilder, ReactiveFormsModule, Validators } from '@angular/forms';
import { SelectModule } from 'primeng/select';
import { TableModule } from 'primeng/table';
import { ButtonComponent, InputComponent, ToastService } from '@greenland/his-shared';
import {
  REFERRAL_DIRECTION_OPTIONS,
  REFERRAL_TYPE_OPTIONS,
  REFERRAL_URGENCY_OPTIONS,
  Referral,
  ReferralDirection,
  ReferralType,
  ReferralUrgency,
} from '../../referrals/referral.models';
import { ReferralService } from '../../referrals/referral.service';
import { ClinicalLookupComponent } from '../../clinical-reference/clinical-lookup.component';
import { ClinicalLookupItem, ClinicalLookupSource } from '../../clinical-reference/clinical-reference.service';
import { Encounter } from '../../encounters/encounter.models';
import { EncounterService } from '../../encounters/encounter.service';

@Component({
  selector: 'his-emr-referrals-tab',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [ReactiveFormsModule, ButtonComponent, InputComponent, SelectModule, TableModule, ClinicalLookupComponent],
  template: `
    <div class="referrals-tab">
      <section class="referrals-tab__form">
        <h2>Create Referral</h2>
        @if (encounters().length === 0) {
          <p class="referrals-tab__empty">Open an encounter first before creating a referral.</p>
        } @else {
          <form [formGroup]="form" (ngSubmit)="create()">
            <label class="referrals-tab__field" for="referrals-tab-encounter">
              Encounter
              <p-select
                inputId="referrals-tab-encounter"
                formControlName="encounterId"
                [options]="encounterOptions()"
                optionLabel="label"
                optionValue="value"
                placeholder="Select encounter..."
              />
            </label>

            <his-emr-clinical-lookup [source]="specialtySource" label="Specialty" [required]="true"
              [item]="specialtyItem()" (itemChange)="specialtyItem.set($event)" />
            @if (!specialtyItem()) {
              <gl-input label="Specialty (other — free text)" formControlName="specialty" />
            }
            <his-emr-clinical-lookup [source]="reasonSource" label="Reason" [required]="true"
              [item]="reasonItem()" (itemChange)="reasonItem.set($event)" />
            @if (!reasonItem()) {
              <gl-input label="Reason (other — free text)" formControlName="reason" />
            }

            <label class="referrals-tab__field" for="referrals-tab-urgency">
              Urgency
              <p-select inputId="referrals-tab-urgency" formControlName="urgency" [options]="urgencyOptions" />
            </label>

            <label class="referrals-tab__field" for="referrals-tab-type">
              Type
              <p-select inputId="referrals-tab-type" formControlName="referralType" [options]="typeOptions" />
            </label>

            <label class="referrals-tab__field" for="referrals-tab-direction">
              Direction
              <p-select inputId="referrals-tab-direction" formControlName="direction" [options]="directionOptions" />
            </label>

            <gl-input label="Supporting Notes" formControlName="supportingNotes" />

            <gl-button [loading]="creating()" [disabled]="!canCreate()" (pressed)="create()">Create Referral</gl-button>
          </form>
        }
      </section>

      <section>
        <h2>Referrals</h2>
        @if (loading()) {
          <p>Loading...</p>
        } @else if (referrals().length === 0) {
          <p class="referrals-tab__empty">No referrals recorded.</p>
        } @else {
          <p-table [value]="referrals()">
            <ng-template #header>
              <tr><th>Specialty</th><th>Reason</th><th>Urgency</th><th>Status</th><th>Actions</th></tr>
            </ng-template>
            <ng-template #body let-referral>
              <tr>
                <td>{{ referral.specialty }}</td>
                <td>{{ referral.reason }}</td>
                <td>{{ referral.urgency }}</td>
                <td>{{ referral.status }}{{ referral.outcome ? ' — ' + referral.outcome : '' }}</td>
                <td>
                  @if (referral.status === 'Pending') {
                    <gl-button variant="secondary" (pressed)="accept(referral)">Accept</gl-button>
                    <gl-button variant="danger" (pressed)="openReasonForm(referral, 'decline')">Decline</gl-button>
                  }
                  @if (referral.status === 'Pending' || referral.status === 'Accepted') {
                    <gl-button variant="secondary" (pressed)="openCompleteForm(referral)">Complete</gl-button>
                    <gl-button variant="danger" (pressed)="openReasonForm(referral, 'cancel')">Cancel</gl-button>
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

      @if (reasonTarget(); as target) {
        <section class="referrals-tab__inline-form">
          <h3>{{ reasonAction() === 'decline' ? 'Decline' : 'Cancel' }} Referral — {{ target.specialty }}</h3>
          <form [formGroup]="reasonForm" (ngSubmit)="submitReason(target.id)">
            <his-emr-clinical-lookup [source]="rejectionReasonSource" label="Reason" [required]="true"
              [item]="rejectionReasonItem()" (itemChange)="rejectionReasonItem.set($event)" />
            @if (!rejectionReasonItem()) {
              <gl-input label="Reason (other — free text)" formControlName="reason" />
            }
            <gl-button [loading]="submittingReason()" [disabled]="!canSubmitReason()" (pressed)="submitReason(target.id)">Submit</gl-button>
            <gl-button variant="secondary" (pressed)="reasonTarget.set(null)">Close</gl-button>
          </form>
        </section>
      }

      @if (completingReferral(); as referral) {
        <section class="referrals-tab__inline-form">
          <h3>Complete Referral — {{ referral.specialty }}</h3>
          <form [formGroup]="completeForm" (ngSubmit)="submitComplete(referral.id)">
            <gl-input label="Outcome" formControlName="outcome" />
            <gl-button [loading]="completing()" [disabled]="completeForm.invalid" (pressed)="submitComplete(referral.id)">
              Submit
            </gl-button>
            <gl-button variant="secondary" (pressed)="completingReferral.set(null)">Cancel</gl-button>
          </form>
        </section>
      }
    </div>
  `,
})
export class ReferralsTabComponent implements OnInit {
  @Input({ required: true }) patientId!: string;

  private readonly referralService = inject(ReferralService);
  private readonly encounterService = inject(EncounterService);
  private readonly toastService = inject(ToastService);
  private readonly formBuilder = inject(FormBuilder);

  protected readonly referrals = signal<Referral[]>([]);
  protected readonly encounters = signal<Encounter[]>([]);
  protected readonly loading = signal(false);
  protected readonly creating = signal(false);
  protected readonly hasMore = signal(false);
  protected readonly completingReferral = signal<Referral | null>(null);
  protected readonly completing = signal(false);

  protected readonly urgencyOptions = REFERRAL_URGENCY_OPTIONS;

  protected readonly specialtySource: ClinicalLookupSource = { kind: 'catalog', catalog: 'specialty' };
  protected readonly reasonSource: ClinicalLookupSource = { kind: 'catalog', catalog: 'reason-referral' };
  protected readonly rejectionReasonSource: ClinicalLookupSource = { kind: 'catalog', catalog: 'reason-referral-rejection' };
  protected readonly specialtyItem = signal<ClinicalLookupItem | null>(null);
  protected readonly reasonItem = signal<ClinicalLookupItem | null>(null);
  protected readonly rejectionReasonItem = signal<ClinicalLookupItem | null>(null);
  protected readonly reasonTarget = signal<Referral | null>(null);
  protected readonly reasonAction = signal<'decline' | 'cancel'>('decline');
  protected readonly submittingReason = signal(false);
  protected readonly typeOptions = REFERRAL_TYPE_OPTIONS;
  protected readonly directionOptions = REFERRAL_DIRECTION_OPTIONS;

  protected readonly encounterOptions = computed(() =>
    this.encounters().map((encounter) => ({ label: `${encounter.startedAt.slice(0, 10)} — ${encounter.reason}`, value: encounter.id })),
  );

  private nextCursor: string | null = null;

  protected readonly form = this.formBuilder.nonNullable.group({
    encounterId: [null as string | null, Validators.required],
    specialty: [''],
    reason: [''],
    urgency: ['Routine' as ReferralUrgency, Validators.required],
    referralType: ['External' as ReferralType, Validators.required],
    direction: ['Outgoing' as ReferralDirection, Validators.required],
    supportingNotes: [''],
  });

  protected readonly completeForm = this.formBuilder.nonNullable.group({
    outcome: ['', Validators.required],
  });

  protected readonly reasonForm = this.formBuilder.nonNullable.group({
    reason: [''],
  });

  protected canCreate(): boolean {
    const value = this.form.getRawValue();
    const hasSpecialty = this.specialtyItem() !== null || value.specialty.trim().length > 0;
    const hasReason = this.reasonItem() !== null || value.reason.trim().length > 0;
    return this.form.valid && hasSpecialty && hasReason;
  }

  protected canSubmitReason(): boolean {
    return this.rejectionReasonItem() !== null || this.reasonForm.getRawValue().reason.trim().length > 0;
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

  protected create(): void {
    if (!this.canCreate()) {
      return;
    }

    const value = this.form.getRawValue();

    if (!value.encounterId) {
      return;
    }

    this.creating.set(true);

    this.referralService
      .create({
        patientId: this.patientId,
        encounterId: value.encounterId,
        specialty: this.specialtyItem() ? null : value.specialty,
        reason: this.reasonItem() ? null : value.reason,
        specialtyItemId: this.specialtyItem()?.id ?? null,
        reasonItemId: this.reasonItem()?.id ?? null,
        urgency: value.urgency,
        referralType: value.referralType,
        direction: value.direction,
        receivingProviderId: null,
        diagnosisId: null,
        supportingNotes: value.supportingNotes || null,
      })
      .subscribe({
        next: () => {
          this.toastService.success('Referral created.');
          this.specialtyItem.set(null);
          this.reasonItem.set(null);
          this.form.reset({
            encounterId: null,
            specialty: '',
            reason: '',
            urgency: 'Routine',
            referralType: 'External',
            direction: 'Outgoing',
            supportingNotes: '',
          });
          this.creating.set(false);
          this.load(true);
        },
        error: () => {
          this.toastService.error('Failed to create referral.');
          this.creating.set(false);
        },
      });
  }

  protected accept(referral: Referral): void {
    this.referralService.accept(referral.id, null).subscribe({
      next: () => {
        this.toastService.success('Referral accepted.');
        this.load(true);
      },
      error: () => this.toastService.error('Failed to accept referral.'),
    });
  }

  protected openReasonForm(referral: Referral, action: 'decline' | 'cancel'): void {
    this.reasonForm.reset({ reason: '' });
    this.rejectionReasonItem.set(null);
    this.reasonAction.set(action);
    this.reasonTarget.set(referral);
    this.completingReferral.set(null);
  }

  protected submitReason(id: string): void {
    if (!this.canSubmitReason()) {
      return;
    }

    this.submittingReason.set(true);

    const item = this.rejectionReasonItem();
    const reason = item?.nameEn ?? this.reasonForm.getRawValue().reason;
    const action = this.reasonAction();
    const request = action === 'decline'
      ? this.referralService.decline(id, reason, item?.id ?? null)
      : this.referralService.cancel(id, reason, item?.id ?? null);

    request.subscribe({
      next: () => {
        this.toastService.success(action === 'decline' ? 'Referral declined.' : 'Referral cancelled.');
        this.submittingReason.set(false);
        this.reasonTarget.set(null);
        this.load(true);
      },
      error: () => {
        this.toastService.error(action === 'decline' ? 'Failed to decline referral.' : 'Failed to cancel referral.');
        this.submittingReason.set(false);
      },
    });
  }

  protected openCompleteForm(referral: Referral): void {
    this.completeForm.reset({ outcome: '' });
    this.completingReferral.set(referral);
  }

  protected submitComplete(id: string): void {
    if (this.completeForm.invalid) {
      return;
    }

    this.completing.set(true);

    this.referralService.complete(id, this.completeForm.getRawValue().outcome).subscribe({
      next: () => {
        this.toastService.success('Referral completed.');
        this.completing.set(false);
        this.completingReferral.set(null);
        this.load(true);
      },
      error: () => {
        this.toastService.error('Failed to complete referral.');
        this.completing.set(false);
      },
    });
  }

  private load(reset: boolean): void {
    if (reset) {
      this.nextCursor = null;
      this.referrals.set([]);
    }

    this.loading.set(true);

    this.referralService.listForPatient(this.patientId, this.nextCursor).subscribe({
      next: (page) => {
        this.referrals.update((current) => [...current, ...page.items]);
        this.nextCursor = page.nextCursor;
        this.hasMore.set(page.hasMore);
        this.loading.set(false);
      },
      error: () => {
        this.toastService.error('Failed to load referrals.');
        this.loading.set(false);
      },
    });
  }
}
