import { TranslatePipe } from '@ngx-translate/core';
import { ChangeDetectionStrategy, Component, Input, OnInit, computed, inject, signal } from '@angular/core';
import { FormBuilder, ReactiveFormsModule, Validators } from '@angular/forms';
import { SelectModule } from 'primeng/select';
import { TableModule } from 'primeng/table';
import { ButtonComponent, InputComponent, PermissionService, ToastService } from '@greenland/his-shared';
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
import { SectionCardComponent } from '../../shared/section-card.component';
import { StatusBadgeComponent } from '../../shared/status-badge.component';
import { EmptyStateComponent } from '../../shared/empty-state.component';
import { EmrEnumPipe } from '../../shared/enum-label';
import { localDay } from '../../shared/local-time';

@Component({
  selector: 'his-emr-referrals-tab',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [EmrEnumPipe, TranslatePipe, ReactiveFormsModule, ButtonComponent, InputComponent, SelectModule, TableModule, ClinicalLookupComponent, SectionCardComponent, StatusBadgeComponent, EmptyStateComponent],
  template: `
    <div class="referrals-tab">
      <his-emr-section [heading]="'emr.s.openReferrals' | translate" [count]="loading() ? null : openReferrals().length">
        @if (canWrite()) {
          <gl-button section-actions variant="secondary" (pressed)="formOpen.set(!formOpen())">
            {{ formOpen() ? ('emr.s.cancel' | translate) : ('emr.s.createReferral2' | translate) }}
          </gl-button>
        }

        @if (formOpen()) {
        @if (encounters().length === 0) {
          <p class="referrals-tab__gap-notice">
            {{ 'emr.s.aReferralBelongsToAnEncounterOpenAnEncounter' | translate }}
          </p>
        } @else {
          <form class="referrals-tab__inline-form" [formGroup]="form" (ngSubmit)="create()">
            <label class="referrals-tab__field" for="referrals-tab-encounter">
              {{ 'emr.s.encounter' | translate }}
              <p-select
                inputId="referrals-tab-encounter"
                formControlName="encounterId"
                [options]="encounterOptions()"
                optionLabel="label"
                optionValue="value"
                [placeholder]="'emr.s.selectEncounter' | translate"
              />
            </label>

            <his-emr-clinical-lookup [source]="specialtySource" [label]="'emr.s.specialty' | translate" [required]="true"
              [item]="specialtyItem()" (itemChange)="specialtyItem.set($event)" />
            @if (!specialtyItem()) {
              <gl-input [label]="'emr.s.specialtyOtherFreeText' | translate" formControlName="specialty" />
            }
            <his-emr-clinical-lookup [source]="reasonSource" [label]="'emr.s.reason' | translate" [required]="true"
              [item]="reasonItem()" (itemChange)="reasonItem.set($event)" />
            @if (!reasonItem()) {
              <gl-input [label]="'emr.s.reasonOtherFreeText' | translate" formControlName="reason" />
            }

            <label class="referrals-tab__field" for="referrals-tab-urgency">
              {{ 'emr.s.urgency' | translate }}
              <p-select inputId="referrals-tab-urgency" formControlName="urgency" [options]="urgencyOptions">
                <ng-template #item let-option>{{ option | emrEnum }}</ng-template>
                <ng-template #selectedItem let-option>{{ option | emrEnum }}</ng-template>
              </p-select>
            </label>

            <label class="referrals-tab__field" for="referrals-tab-type">
              {{ 'emr.s.type' | translate }}
              <p-select inputId="referrals-tab-type" formControlName="referralType" [options]="typeOptions">
                <ng-template #item let-option>{{ option | emrEnum }}</ng-template>
                <ng-template #selectedItem let-option>{{ option | emrEnum }}</ng-template>
              </p-select>
            </label>

            <label class="referrals-tab__field" for="referrals-tab-direction">
              {{ 'emr.s.direction' | translate }}
              <p-select inputId="referrals-tab-direction" formControlName="direction" [options]="directionOptions">
                <ng-template #item let-option>{{ option | emrEnum }}</ng-template>
                <ng-template #selectedItem let-option>{{ option | emrEnum }}</ng-template>
              </p-select>
            </label>

            <gl-input [label]="'emr.s.supportingNotes' | translate" formControlName="supportingNotes" />

            <gl-button [loading]="creating()" [disabled]="!canCreate()" (pressed)="create()">{{ 'emr.s.createReferral' | translate }}</gl-button>
          </form>
        }
        }

        @if (loading() && referrals().length === 0) {
          <p class="referrals-tab__meta">{{ 'emr.s.loadingReferrals' | translate }}</p>
        } @else if (openReferrals().length === 0) {
          <his-emr-empty
            [message]="'emr.s.noOpenReferrals' | translate"
            [hint]="'emr.s.referralsHint' | translate"
            [actionLabel]="canWrite() && !formOpen() ? ('emr.s.createReferral2' | translate) : null"
            (action)="formOpen.set(true)"
          />
        } @else {
          <p-table [value]="openReferrals()" styleClass="gl-dense">
            <ng-template #header>
              <tr>
                <th>{{ 'emr.s.specialty' | translate }}</th>
                <th>{{ 'emr.s.reason' | translate }}</th>
                <th>{{ 'emr.s.type' | translate }}</th>
                <th>{{ 'emr.s.direction' | translate }}</th>
                <th>{{ 'emr.s.urgency' | translate }}</th>
                <th>{{ 'emr.s.status' | translate }}</th>
                <th class="referrals-tab__actions-col">{{ 'emr.s.actions' | translate }}</th>
              </tr>
            </ng-template>
            <ng-template #body let-referral>
              <tr [class.gl-row--critical]="referral.urgency === 'Stat'" [class.gl-row--warning]="referral.urgency === 'Urgent'">
                <td class="referrals-tab__name">{{ referral.specialty }}</td>
                <td>{{ referral.reason }}</td>
                <td>{{ referral.referralType | emrEnum }}</td>
                <td>{{ referral.direction | emrEnum }}</td>
                <td><his-emr-status-badge [value]="referral.urgency" kind="severity" /></td>
                <td><his-emr-status-badge [value]="referral.status" /></td>
                <td class="referrals-tab__actions-col">
                  @if (canWrite()) {
                    @if (referral.status === 'Pending') {
                      <gl-button variant="secondary" (pressed)="accept(referral)">{{ 'emr.s.accept' | translate }}</gl-button>
                      <gl-button variant="danger" (pressed)="openReasonForm(referral, 'decline')">{{ 'emr.s.decline' | translate }}</gl-button>
                    }
                    <gl-button variant="secondary" (pressed)="openCompleteForm(referral)">{{ 'emr.s.complete' | translate }}</gl-button>
                    <gl-button variant="danger" (pressed)="openReasonForm(referral, 'cancel')">{{ 'emr.s.cancel' | translate }}</gl-button>
                  }
                </td>
              </tr>
            </ng-template>
          </p-table>
        }
      </his-emr-section>

      @if (closedReferrals().length > 0) {
        <his-emr-section [heading]="'emr.s.referralHistory' | translate" [count]="closedReferrals().length">
          <p-table [value]="closedReferrals()" styleClass="gl-dense">
            <ng-template #header>
              <tr>
                <th>{{ 'emr.s.specialty' | translate }}</th>
                <th>{{ 'emr.s.reason' | translate }}</th>
                <th>{{ 'emr.s.status' | translate }}</th>
                <th>{{ 'emr.s.outcome' | translate }}</th>
              </tr>
            </ng-template>
            <ng-template #body let-referral>
              <tr class="gl-row--inactive">
                <td>{{ referral.specialty }}</td>
                <td>{{ referral.reason }}</td>
                <td><his-emr-status-badge [value]="referral.status" /></td>
                <td>{{ referral.outcome ?? '—' }}</td>
              </tr>
            </ng-template>
          </p-table>
          @if (hasMore()) {
            <gl-button variant="secondary" [loading]="loading()" (pressed)="loadMore()">{{ 'emr.s.loadOlderReferrals' | translate }}</gl-button>
          }
        </his-emr-section>
      }

      @if (reasonTarget(); as target) {
        <his-emr-section
          [heading]="(reasonAction() === 'decline' ? 'emr.s.declineReferralHeading' : 'emr.s.cancelReferralHeading') | translate: { specialty: target.specialty }"
        >
          <form class="referrals-tab__inline-form" [formGroup]="reasonForm" (ngSubmit)="submitReason(target.id)">
            <his-emr-clinical-lookup [source]="rejectionReasonSource" [label]="'emr.s.reason' | translate" [required]="true"
              [item]="rejectionReasonItem()" (itemChange)="rejectionReasonItem.set($event)" />
            @if (!rejectionReasonItem()) {
              <gl-input [label]="'emr.s.reasonOtherFreeText' | translate" formControlName="reason" />
            }
            <gl-button [loading]="submittingReason()" [disabled]="!canSubmitReason()" (pressed)="submitReason(target.id)">{{ 'emr.s.submit' | translate }}</gl-button>
            <gl-button variant="secondary" (pressed)="reasonTarget.set(null)">{{ 'emr.s.cancel' | translate }}</gl-button>
          </form>
        </his-emr-section>
      }

      @if (completingReferral(); as referral) {
        <his-emr-section [heading]="'emr.s.completeReferralHeading' | translate: { specialty: referral.specialty }">
          <form class="referrals-tab__inline-form" [formGroup]="completeForm" (ngSubmit)="submitComplete(referral.id)">
            <gl-input [label]="'emr.s.outcome' | translate" formControlName="outcome" />
            <gl-button [loading]="completing()" [disabled]="completeForm.invalid" (pressed)="submitComplete(referral.id)">{{ 'emr.s.submit' | translate }}</gl-button>
            <gl-button variant="secondary" (pressed)="completingReferral.set(null)">{{ 'emr.s.cancel' | translate }}</gl-button>
          </form>
        </his-emr-section>
      }
    </div>
  `,
})
export class ReferralsTabComponent implements OnInit {
  @Input({ required: true }) patientId!: string;

  private readonly referralService = inject(ReferralService);
  private readonly encounterService = inject(EncounterService);
  private readonly toastService = inject(ToastService);
  private readonly permissionService = inject(PermissionService);
  private readonly formBuilder = inject(FormBuilder);

  protected readonly referrals = signal<Referral[]>([]);
  protected readonly encounters = signal<Encounter[]>([]);
  protected readonly loading = signal(false);
  protected readonly formOpen = signal(false);
  protected readonly canWrite = computed(() => this.permissionService.hasPermission('emr:referrals:write'));

  protected readonly openReferrals = computed(() =>
    this.referrals().filter((referral) => referral.status === 'Pending' || referral.status === 'Accepted'),
  );

  protected readonly closedReferrals = computed(() =>
    this.referrals().filter((referral) => referral.status !== 'Pending' && referral.status !== 'Accepted'),
  );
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
    this.encounters().map((encounter) => ({ label: `${localDay(encounter.startedAt)} — ${encounter.reason}`, value: encounter.id })),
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
