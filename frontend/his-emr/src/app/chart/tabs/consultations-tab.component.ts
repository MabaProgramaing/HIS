import { TranslatePipe, TranslateService } from '@ngx-translate/core';
import { ChangeDetectionStrategy, Component, Input, OnInit, computed, inject, signal } from '@angular/core';
import { TableModule } from 'primeng/table';
import { ButtonComponent, PermissionService, ToastService } from '@greenland/his-shared';
import { CONSULTATION_PRIORITY_OPTIONS, Consultation, ConsultationPriority } from '../../consultations/consultation.models';
import { ConsultationService } from '../../consultations/consultation.service';
import { ClinicalLookupComponent } from '../../clinical-reference/clinical-lookup.component';
import { ClinicalLookupItem, ClinicalLookupSource } from '../../clinical-reference/clinical-reference.service';
import { Encounter } from '../../encounters/encounter.models';
import { EncounterService } from '../../encounters/encounter.service';
import { SectionCardComponent } from '../../shared/section-card.component';
import { StatusBadgeComponent } from '../../shared/status-badge.component';
import { EmptyStateComponent } from '../../shared/empty-state.component';
import { enumLabel } from '../../shared/enum-label';
import { EmrWhenPipe, localDay } from '../../shared/local-time';
import type { FieldDefinition, FieldOption, FormDefinition } from '@greenland/forms';
import { DynamicFormComponent, FieldRegistryService, buildFormGroup, registerDefaultFields, trackFormInstanceState } from '@greenland/forms';

@Component({
  selector: 'his-emr-consultations-tab',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [EmrWhenPipe, TranslatePipe, DynamicFormComponent, ButtonComponent, TableModule, ClinicalLookupComponent, SectionCardComponent, StatusBadgeComponent, EmptyStateComponent],
  template: `
    <div class="consultations-tab">
      <his-emr-section [heading]="'emr.s.awaitingAnAnswer' | translate" [count]="loading() ? null : openConsultations().length">
        @if (canWrite()) {
          <gl-button section-actions variant="secondary" (pressed)="formOpen.set(!formOpen())">
            {{ formOpen() ? ('emr.s.cancel' | translate) : ('emr.s.requestConsultation2' | translate) }}
          </gl-button>
        }

        @if (formOpen()) {
        @if (encounters().length === 0) {
          <p class="consultations-tab__gap-notice">
            {{ 'emr.s.aConsultationBelongsToAnEncounterOpenAnEncou' | translate }}
          </p>
        } @else {
          <form class="consultations-tab__inline-form" (ngSubmit)="request()">
            <pf-dynamic-form [definition]="encounterFieldDefinition()" [form]="form" />

            <his-emr-clinical-lookup [source]="specialtySource" [label]="'emr.s.requestedSpecialty' | translate" [required]="true"
              [item]="specialtyItem()" (itemChange)="specialtyItem.set($event)" />

            <pf-dynamic-form [definition]="requestDetailDefinition()" [form]="form" />

            <gl-button [loading]="requesting()" [disabled]="!canRequest()" (pressed)="request()">{{ 'emr.s.requestConsultation' | translate }}</gl-button>
          </form>
        }
        }

        @if (loading() && consultations().length === 0) {
          <p class="consultations-tab__meta">{{ 'emr.s.loadingConsultations' | translate }}</p>
        } @else if (openConsultations().length === 0) {
          <his-emr-empty
            [message]="'emr.s.noConsultationIsWaitingForAnAnswer' | translate"
            [hint]="'emr.s.aConsultationAsksAnotherSpecialtyASpecificCl' | translate"
            [actionLabel]="canWrite() && !formOpen() ? ('emr.s.requestConsultation2' | translate) : null"
            (action)="formOpen.set(true)"
          />
        } @else {
          <p-table [value]="openConsultations()" styleClass="gl-dense">
            <ng-template #header>
              <tr>
                <th>{{ 'emr.s.specialty' | translate }}</th>
                <th>{{ 'emr.s.clinicalQuestion2' | translate }}</th>
                <th>{{ 'emr.s.urgency' | translate }}</th>
                <th>{{ 'emr.s.requested' | translate }}</th>
                <th>{{ 'emr.s.status' | translate }}</th>
                <th class="consultations-tab__actions-col">{{ 'emr.s.actions' | translate }}</th>
              </tr>
            </ng-template>
            <ng-template #body let-consultation>
              <tr
                [class.gl-row--critical]="consultation.priority === 'Stat'"
                [class.gl-row--warning]="consultation.priority === 'Urgent'"
              >
                <td class="consultations-tab__name">{{ consultation.requestedSpecialty }}</td>
                <td>{{ consultation.clinicalQuestion }}</td>
                <td><his-emr-status-badge [value]="consultation.priority" kind="severity" /></td>
                <td>{{ consultation.requestedAt | emrWhen }}</td>
                <td><his-emr-status-badge [value]="consultation.status" /></td>
                <td class="consultations-tab__actions-col">
                  @if (canWrite()) {
                    @if (consultation.status === 'Requested') {
                      <gl-button variant="secondary" (pressed)="openAcceptForm(consultation)">{{ 'emr.s.accept' | translate }}</gl-button>
                      <gl-button variant="danger" (pressed)="openReasonForm(consultation, 'decline')">{{ 'emr.s.decline' | translate }}</gl-button>
                    }
                    <gl-button variant="secondary" (pressed)="openCompleteForm(consultation)">{{ 'emr.s.answer' | translate }}</gl-button>
                    <gl-button variant="danger" (pressed)="openReasonForm(consultation, 'cancel')">{{ 'emr.s.cancel' | translate }}</gl-button>
                  }
                </td>
              </tr>
            </ng-template>
          </p-table>
        }
      </his-emr-section>

      @if (answeredConsultations().length > 0) {
        <his-emr-section [heading]="'emr.s.answeredConsultations' | translate" [count]="answeredConsultations().length">
          @for (consultation of answeredConsultations(); track consultation.id) {
            <article class="consultations-tab__answer">
              <header class="consultations-tab__answer-head">
                <span class="consultations-tab__name">{{ consultation.requestedSpecialty }}</span>
                <his-emr-status-badge [value]="consultation.status" />
                <span class="consultations-tab__meta">{{ consultation.requestedAt | emrWhen: 'date' }}</span>
              </header>
              <p class="consultations-tab__question">{{ consultation.clinicalQuestion }}</p>
              @if (consultation.response) {
                <dl class="consultations-tab__answer-detail">
                  <div><dt>{{ 'emr.s.assessment' | translate }}</dt><dd>{{ consultation.response }}</dd></div>
                  @if (consultation.recommendations) {
                    <div><dt>{{ 'emr.s.recommendation' | translate }}</dt><dd>{{ consultation.recommendations }}</dd></div>
                  }
                  @if (consultation.followUpInstructions) {
                    <div><dt>{{ 'emr.s.followUp' | translate }}</dt><dd>{{ consultation.followUpInstructions }}</dd></div>
                  }
                </dl>
              } @else {
                <p class="consultations-tab__meta">{{ 'emr.s.noWrittenAnswerWasRecorded' | translate }}</p>
              }
            </article>
          }
          @if (hasMore()) {
            <gl-button variant="secondary" [loading]="loading()" (pressed)="loadMore()">{{ 'emr.s.loadOlderConsultations' | translate }}</gl-button>
          }
        </his-emr-section>
      }

      @if (acceptingConsultation(); as consultation) {
        <his-emr-section [heading]="'emr.s.acceptConsultationHeading' | translate: { specialty: consultation.requestedSpecialty }">
          <form class="consultations-tab__inline-form" (ngSubmit)="submitAccept(consultation.id)">
            <his-emr-clinical-lookup
              [source]="userSource"
              [label]="'emr.s.consultant' | translate"
              [required]="true"
              [item]="consultantItem()"
              (itemChange)="consultantItem.set($event)"
            />
            <gl-button [loading]="accepting()" [disabled]="!consultantItem()" (pressed)="submitAccept(consultation.id)">{{ 'emr.s.submit' | translate }}</gl-button>
            <gl-button variant="secondary" (pressed)="acceptingConsultation.set(null)">{{ 'emr.s.cancel' | translate }}</gl-button>
          </form>
        </his-emr-section>
      }

      @if (reasonTarget(); as target) {
        <his-emr-section
          [heading]="(reasonAction() === 'decline' ? 'emr.s.declineConsultationHeading' : 'emr.s.cancelConsultationHeading') | translate: { specialty: target.requestedSpecialty }"
        >
          <form class="consultations-tab__inline-form" (ngSubmit)="submitReason(target.id)">
            <his-emr-clinical-lookup [source]="reasonSource" [label]="'emr.s.reason' | translate" [required]="true"
              [item]="reasonItem()" (itemChange)="reasonItem.set($event)" />
            <pf-dynamic-form [definition]="reasonFieldDefinition()" [form]="reasonForm" />
            <gl-button [loading]="submittingReason()" [disabled]="!canSubmitReason()" (pressed)="submitReason(target.id)">{{ 'emr.s.submit' | translate }}</gl-button>
            <gl-button variant="secondary" (pressed)="reasonTarget.set(null)">{{ 'emr.s.cancel' | translate }}</gl-button>
          </form>
        </his-emr-section>
      }

      @if (completingConsultation(); as consultation) {
        <his-emr-section [heading]="'emr.s.answerConsultationHeading' | translate: { specialty: consultation.requestedSpecialty }">
          <form class="consultations-tab__inline-form" (ngSubmit)="submitComplete(consultation.id)">
            <pf-dynamic-form [definition]="completeFormDefinition()" [form]="completeForm" />
            <gl-button [loading]="completing()" [disabled]="!completeFormState.valid()" (pressed)="submitComplete(consultation.id)">{{ 'emr.s.submit' | translate }}</gl-button>
            <gl-button variant="secondary" (pressed)="completingConsultation.set(null)">{{ 'emr.s.cancel' | translate }}</gl-button>
          </form>
        </his-emr-section>
      }
    </div>
  `,
})
export class ConsultationsTabComponent implements OnInit {
  @Input({ required: true }) patientId!: string;

  private readonly consultationService = inject(ConsultationService);
  private readonly encounterService = inject(EncounterService);
  private readonly toastService = inject(ToastService);
  private readonly translate = inject(TranslateService);
  private readonly permissionService = inject(PermissionService);

  protected readonly consultations = signal<Consultation[]>([]);
  protected readonly encounters = signal<Encounter[]>([]);
  protected readonly loading = signal(false);
  protected readonly formOpen = signal(false);
  protected readonly canWrite = computed(() => this.permissionService.hasPermission('emr:consultations:write'));

  protected readonly openConsultations = computed(() =>
    this.consultations().filter((c) => c.status === 'Requested' || c.status === 'Accepted'),
  );

  protected readonly answeredConsultations = computed(() =>
    this.consultations().filter((c) => c.status !== 'Requested' && c.status !== 'Accepted'),
  );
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
    this.encounters().map((encounter) => ({ label: `${localDay(encounter.startedAt)} — ${encounter.reason}`, value: encounter.id })),
  );
  protected readonly encounterFieldOptions = computed<readonly FieldOption[]>(() =>
    this.encounterOptions().map((option) => ({ id: option.value, label: option.label })),
  );
  protected readonly priorityFieldOptions = computed<readonly FieldOption[]>(() => {
    this.translate.currentLang();
    return this.priorityOptions.map((value) => ({ id: value, label: enumLabel(this.translate, value) }));
  });

  private nextCursor: string | null = null;

  private static readonly REQUEST_FORM_FIELDS: readonly FieldDefinition[] = [
    { key: 'encounterId', fieldType: 'select', required: true },
    { key: 'requestedSpecialty', fieldType: 'text' },
    { key: 'clinicalQuestion', fieldType: 'text', required: true },
    { key: 'priority', fieldType: 'select', required: true },
  ];

  protected readonly form = buildFormGroup(
    { id: 'consultation-request', fields: ConsultationsTabComponent.REQUEST_FORM_FIELDS },
    { encounterId: null as string | null, requestedSpecialty: '', priority: 'Routine' as ConsultationPriority },
  );

  private readonly requestFieldsByKey = computed<Record<string, FieldDefinition>>(() => {
    this.translate.currentLang();

    return {
      encounterId: { ...ConsultationsTabComponent.REQUEST_FORM_FIELDS[0], label: this.translate.instant('emr.s.encounter'), props: { options: this.encounterFieldOptions(), placeholder: this.translate.instant('emr.s.selectEncounter') } },
      requestedSpecialty: { ...ConsultationsTabComponent.REQUEST_FORM_FIELDS[1], label: this.translate.instant('emr.s.specialtyOtherFreeText') },
      clinicalQuestion: { ...ConsultationsTabComponent.REQUEST_FORM_FIELDS[2], label: this.translate.instant('emr.s.clinicalQuestion') },
      priority: { ...ConsultationsTabComponent.REQUEST_FORM_FIELDS[3], label: this.translate.instant('emr.s.priority'), props: { options: this.priorityFieldOptions() } },
    };
  });

  protected readonly encounterFieldDefinition = computed<FormDefinition>(() => ({
    id: 'consultation-request-encounter',
    fields: [this.requestFieldsByKey()['encounterId']],
  }));

  protected readonly requestDetailDefinition = computed<FormDefinition>(() => {
    const keys = this.specialtyItem() ? ['clinicalQuestion', 'priority'] : ['requestedSpecialty', 'clinicalQuestion', 'priority'];
    return { id: 'consultation-request-detail', fields: keys.map((key) => this.requestFieldsByKey()[key]) };
  });

  private static readonly COMPLETE_FORM_FIELDS: readonly FieldDefinition[] = [
    { key: 'response', fieldType: 'text', required: true },
    { key: 'recommendations', fieldType: 'text' },
    { key: 'followUpInstructions', fieldType: 'text' },
  ];

  protected readonly completeForm = buildFormGroup({ id: 'consultation-complete', fields: ConsultationsTabComponent.COMPLETE_FORM_FIELDS }, {});
  protected readonly completeFormState = trackFormInstanceState(this.completeForm);

  protected readonly completeFormDefinition = computed<FormDefinition>(() => {
    this.translate.currentLang();

    return {
      id: 'consultation-complete',
      fields: [
        { ...ConsultationsTabComponent.COMPLETE_FORM_FIELDS[0], label: this.translate.instant('emr.s.response') },
        { ...ConsultationsTabComponent.COMPLETE_FORM_FIELDS[1], label: this.translate.instant('emr.s.recommendations') },
        { ...ConsultationsTabComponent.COMPLETE_FORM_FIELDS[2], label: this.translate.instant('emr.s.followUpInstructions') },
      ],
    };
  });

  private static readonly REASON_FORM_FIELDS: readonly FieldDefinition[] = [{ key: 'reason', fieldType: 'text' }];

  protected readonly reasonForm = buildFormGroup({ id: 'consultation-reason', fields: ConsultationsTabComponent.REASON_FORM_FIELDS }, {});

  protected readonly reasonFieldDefinition = computed<FormDefinition>(() => {
    this.translate.currentLang();
    const field: FieldDefinition = { ...ConsultationsTabComponent.REASON_FORM_FIELDS[0], label: this.translate.instant('emr.s.reasonOtherFreeText') };
    return { id: 'consultation-reason', fields: this.reasonItem() ? [] : [field] };
  });

  protected readonly consultantItem = signal<ClinicalLookupItem | null>(null);
  protected readonly userSource: ClinicalLookupSource = { kind: 'users' };

  constructor() {
    registerDefaultFields(inject(FieldRegistryService));
  }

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
          this.toastService.success(this.translate.instant('emr.s.consultationRequested'));
          this.specialtyItem.set(null);
          this.form.reset({ encounterId: null, requestedSpecialty: '', clinicalQuestion: '', priority: 'Routine' });
          this.requesting.set(false);
          this.load(true);
        },
        error: () => {
          this.toastService.error(this.translate.instant('emr.s.failedToRequestConsultation'));
          this.requesting.set(false);
        },
      });
  }

  protected openAcceptForm(consultation: Consultation): void {
    this.consultantItem.set(null);
    this.acceptingConsultation.set(consultation);
    this.reasonTarget.set(null);
    this.completingConsultation.set(null);
  }

  protected submitAccept(id: string): void {
    const consultant = this.consultantItem();

    if (consultant === null) {
      return;
    }

    this.accepting.set(true);

    this.consultationService.accept(id, consultant.id).subscribe({
      next: () => {
        this.toastService.success(this.translate.instant('emr.s.consultationAccepted'));
        this.accepting.set(false);
        this.acceptingConsultation.set(null);
        this.load(true);
      },
      error: () => {
        this.toastService.error(this.translate.instant('emr.s.failedToAcceptConsultation'));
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
        this.toastService.success(this.translate.instant(action === 'decline' ? 'emr.s.consultationDeclined' : 'emr.s.consultationCancelled'));
        this.submittingReason.set(false);
        this.reasonTarget.set(null);
        this.load(true);
      },
      error: () => {
        this.toastService.error(this.translate.instant(action === 'decline' ? 'emr.s.failedToDeclineConsultation' : 'emr.s.failedToCancelConsultation'));
        this.submittingReason.set(false);
      },
    });
  }

  protected openCompleteForm(consultation: Consultation): void {
    this.completeForm.reset({ response: '', recommendations: '', followUpInstructions: '' });
    this.completingConsultation.set(consultation);
  }

  protected submitComplete(id: string): void {
    if (!this.completeFormState.valid()) {
      return;
    }

    const value = this.completeForm.getRawValue();
    this.completing.set(true);

    this.consultationService.complete(id, value.response, value.recommendations || null, value.followUpInstructions || null).subscribe({
      next: () => {
        this.toastService.success(this.translate.instant('emr.s.consultationCompleted'));
        this.completing.set(false);
        this.completingConsultation.set(null);
        this.load(true);
      },
      error: () => {
        this.toastService.error(this.translate.instant('emr.s.failedToCompleteConsultation'));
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
        this.toastService.error(this.translate.instant('emr.s.failedToLoadConsultations'));
        this.loading.set(false);
      },
    });
  }
}
