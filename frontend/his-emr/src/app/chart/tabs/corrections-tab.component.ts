import { TranslatePipe, TranslateService } from '@ngx-translate/core';
import { ChangeDetectionStrategy, Component, Input, OnInit, computed, inject, signal } from '@angular/core';
import { DatePipe } from '@angular/common';
import { ButtonComponent, ConfirmDialogService, PermissionService, ToastService } from '@greenland/his-shared';
import { TableModule } from 'primeng/table';
import { ClinicalLookupComponent } from '../../clinical-reference/clinical-lookup.component';
import { ClinicalLookupItem, ClinicalLookupSource } from '../../clinical-reference/clinical-reference.service';
import { RecordCorrectionRequest, RecordCorrectionService } from '../../record-corrections/record-correction.service';
import { SectionCardComponent } from '../../shared/section-card.component';
import { StatusBadgeComponent } from '../../shared/status-badge.component';
import { EmptyStateComponent } from '../../shared/empty-state.component';
import { enumLabel } from '../../shared/enum-label';
import type { FieldDefinition, FieldOption, FormDefinition } from '@greenland/forms';
import { DynamicFormComponent, FieldRegistryService, buildFormGroup, registerDefaultFields, trackFormInstanceState } from '@greenland/forms';

/** The kinds of record a correction can be raised against — the ones that get signed. */
const TARGET_TYPES = [
  'ClinicalNote',
  'DischargeSummary',
  'LaboratoryResult',
  'ImagingStudy',
  'PathologyReport',
  'MedicationAdministration',
  'ProcedureRecord',
  'SurgeryCase',
  'Diagnosis',
  'Other',
];

/**
 * Requesting a correction to something already signed (spec §87).
 *
 * A signed record is never quietly edited, so a clinician who spots an error needs a route that is
 * itself part of the record: what is wrong, what it should say, and why. Approval authorises the
 * correction; the change is then made through the owning record's own amendment path.
 */
@Component({
  selector: 'his-emr-corrections-tab',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [TranslatePipe,
    DynamicFormComponent,
    DatePipe,
    ButtonComponent,
    TableModule,
    ClinicalLookupComponent,
    SectionCardComponent,
    StatusBadgeComponent,
    EmptyStateComponent,
  ],
  template: `
    <div class="corrections-tab">
      <his-emr-section [heading]="'emr.s.correctionRequests' | translate" [count]="loading() ? null : requests().length">
        @if (canWrite()) {
          <gl-button section-actions variant="secondary" (pressed)="formOpen.set(!formOpen())">
            {{ formOpen() ? ('emr.s.cancel' | translate) : ('emr.s.requestACorrection' | translate) }}
          </gl-button>
        }

        @if (formOpen()) {
          <form class="corrections-tab__inline-form" (ngSubmit)="submit()">
            <pf-dynamic-form [definition]="formDefinition()" [form]="form" />

            <his-emr-clinical-lookup
              [source]="reasonSource"
              [label]="'emr.s.reason' | translate"
              [item]="reasonItem()"
              (itemChange)="reasonItem.set($event)"
            />

            <gl-button [loading]="acting()" [disabled]="!formState.valid()" (pressed)="submit()">{{ 'emr.s.raiseRequest' | translate }}</gl-button>
          </form>
        }

        @if (loading()) {
          <p class="corrections-tab__meta">{{ 'emr.s.loadingCorrectionRequests' | translate }}</p>
        } @else if (requests().length === 0) {
          <his-emr-empty
            [message]="'emr.s.noCorrectionHasBeenRequestedOnThisChart' | translate"
            [hint]="'emr.s.correctionsHint' | translate"
            [actionLabel]="canWrite() && !formOpen() ? ('emr.s.requestACorrection' | translate) : null"
            (action)="formOpen.set(true)"
          />
        } @else {
          <p-table [value]="requests()" styleClass="gl-dense">
            <ng-template #header>
              <tr>
                <th>{{ 'emr.s.record' | translate }}</th>
                <th>{{ 'emr.s.whatIsWrong' | translate }}</th>
                <th>{{ 'emr.s.proposed' | translate }}</th>
                <th>{{ 'emr.s.raised' | translate }}</th>
                <th>{{ 'emr.s.status' | translate }}</th>
                <th>{{ 'emr.s.decision' | translate }}</th>
                <th class="corrections-tab__actions-col">{{ 'emr.s.actions' | translate }}</th>
              </tr>
            </ng-template>
            <ng-template #body let-request>
              <tr [class.gl-row--warning]="request.status === 'Requested'" [class.gl-row--inactive]="request.status === 'Withdrawn'">
                <td class="corrections-tab__name">{{ request.targetEntityType }} — {{ request.targetDescription }}</td>
                <td>{{ request.whatIsWrong }}</td>
                <td>{{ request.proposedCorrection }}</td>
                <td>{{ request.requestedByName ?? '—' }}<br /><small>{{ request.requestedAt | date: 'short' }}</small></td>
                <td><his-emr-status-badge [value]="request.status" /></td>
                <td>
                  @if (request.reviewedAt) {
                    {{ request.reviewedByName ?? ('emr.s.reviewerFallback' | translate) }}<br /><small>{{ request.reviewDecisionNotes ?? ('emr.s.noNotesFallback' | translate) }}</small>
                  } @else {
                    —
                  }
                </td>
                <td class="corrections-tab__actions-col">
                  @if (request.status === 'Requested' && canWrite()) {
                    <gl-button variant="secondary" (pressed)="withdraw(request)">{{ 'emr.s.withdraw' | translate }}</gl-button>
                  }
                </td>
              </tr>
            </ng-template>
          </p-table>
        }
      </his-emr-section>
    </div>
  `,
})
export class CorrectionsTabComponent implements OnInit {
  @Input({ required: true }) patientId!: string;

  private readonly correctionService = inject(RecordCorrectionService);
  private readonly toastService = inject(ToastService);
  private readonly confirmDialogService = inject(ConfirmDialogService);
  private readonly permissionService = inject(PermissionService);
  private readonly translate = inject(TranslateService);

  protected readonly requests = signal<RecordCorrectionRequest[]>([]);
  protected readonly loading = signal(false);
  protected readonly acting = signal(false);
  protected readonly formOpen = signal(false);

  protected readonly canWrite = computed(() => this.permissionService.hasPermission('emr:record-corrections:write'));

  protected readonly targetTypes = TARGET_TYPES;
  protected readonly targetTypeFieldOptions = computed<readonly FieldOption[]>(() => {
    this.translate.currentLang();
    return this.targetTypes.map((type) => ({ id: type, label: enumLabel(this.translate, type) }));
  });
  protected readonly reasonSource: ClinicalLookupSource = { kind: 'catalog', catalog: 'reason-amendment' };
  protected readonly reasonItem = signal<ClinicalLookupItem | null>(null);

  private static readonly FORM_FIELDS: readonly FieldDefinition[] = [
    { key: 'targetEntityType', fieldType: 'select', required: true },
    { key: 'targetEntityId', fieldType: 'text', required: true },
    { key: 'targetDescription', fieldType: 'text' },
    { key: 'whatIsWrong', fieldType: 'text', required: true },
    { key: 'proposedCorrection', fieldType: 'text', required: true },
  ];

  protected readonly form = buildFormGroup({ id: 'correction-request', fields: CorrectionsTabComponent.FORM_FIELDS }, { targetEntityType: 'ClinicalNote' });
  protected readonly formState = trackFormInstanceState(this.form);

  protected readonly formDefinition = computed<FormDefinition>(() => {
    this.translate.currentLang();
    return {
      id: 'correction-request',
      fields: [
        { ...CorrectionsTabComponent.FORM_FIELDS[0], label: this.translate.instant('emr.s.kindOfRecord'), props: { options: this.targetTypeFieldOptions() } },
        { ...CorrectionsTabComponent.FORM_FIELDS[1], label: this.translate.instant('emr.s.whichRecordId') },
        { ...CorrectionsTabComponent.FORM_FIELDS[2], label: this.translate.instant('emr.s.howItReadsToday') },
        { ...CorrectionsTabComponent.FORM_FIELDS[3], label: this.translate.instant('emr.s.whatIsWrong') },
        { ...CorrectionsTabComponent.FORM_FIELDS[4], label: this.translate.instant('emr.s.whatItShouldSay') },
      ],
    };
  });

  constructor() {
    registerDefaultFields(inject(FieldRegistryService));
  }

  ngOnInit(): void {
    this.load();
  }

  protected submit(): void {
    if (this.form.invalid) {
      return;
    }

    const value = this.form.getRawValue();
    this.acting.set(true);

    this.correctionService
      .raise({
        patientId: this.patientId,
        targetEntityType: value.targetEntityType,
        targetEntityId: value.targetEntityId,
        targetDescription: value.targetDescription || value.targetEntityType,
        whatIsWrong: value.whatIsWrong,
        proposedCorrection: value.proposedCorrection,
        reasonItemId: this.reasonItem()?.id ?? null,
        reason: this.reasonItem()?.nameEn ?? null,
      })
      .subscribe({
        next: () => {
          this.toastService.success('Correction requested. It now needs a second clinician to review it.');
          this.acting.set(false);
          this.formOpen.set(false);
          this.reasonItem.set(null);
          this.form.reset({
            targetEntityType: 'ClinicalNote',
            targetEntityId: '',
            targetDescription: '',
            whatIsWrong: '',
            proposedCorrection: '',
          });
          this.load();
        },
        error: () => {
          this.toastService.error('Failed to raise the correction request. Nothing was saved.');
          this.acting.set(false);
        },
      });
  }

  protected withdraw(request: RecordCorrectionRequest): void {
    this.confirmDialogService
      .confirm({
        title: 'Withdraw this request?',
        message: 'The request stays on the record as withdrawn. Only you can withdraw a request you raised.',
        confirmLabel: 'Withdraw',
      })
      .then((confirmed) => {
        if (!confirmed) {
          return;
        }

        this.correctionService.withdraw(request.id).subscribe({
          next: () => {
            this.toastService.success('Request withdrawn.');
            this.load();
          },
          error: () => this.toastService.error('Failed to withdraw the request. No change was saved.'),
        });
      });
  }

  private load(): void {
    this.loading.set(true);

    this.correctionService.listForPatient(this.patientId).subscribe({
      next: (requests) => {
        this.requests.set(requests);
        this.loading.set(false);
      },
      error: () => {
        this.toastService.error('Failed to load correction requests.');
        this.loading.set(false);
      },
    });
  }
}
