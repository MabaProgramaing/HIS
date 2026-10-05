import { TranslatePipe } from '@ngx-translate/core';
import { ChangeDetectionStrategy, Component, Input, OnInit, computed, inject, signal } from '@angular/core';
import { DatePipe } from '@angular/common';
import { FormBuilder, ReactiveFormsModule, Validators } from '@angular/forms';
import { SelectModule } from 'primeng/select';
import { TableModule } from 'primeng/table';
import { ButtonComponent, ConfirmDialogService, InputComponent, PermissionService, ToastService } from '@greenland/his-shared';
import { ClinicalLookupComponent } from '../../clinical-reference/clinical-lookup.component';
import { ClinicalLookupItem, ClinicalLookupSource } from '../../clinical-reference/clinical-reference.service';
import { RecordCorrectionRequest, RecordCorrectionService } from '../../record-corrections/record-correction.service';
import { SectionCardComponent } from '../../shared/section-card.component';
import { StatusBadgeComponent } from '../../shared/status-badge.component';
import { EmptyStateComponent } from '../../shared/empty-state.component';
import { EmrEnumPipe } from '../../shared/enum-label';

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
  imports: [EmrEnumPipe, TranslatePipe, 
    ReactiveFormsModule,
    DatePipe,
    ButtonComponent,
    InputComponent,
    SelectModule,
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
          <form class="corrections-tab__inline-form" [formGroup]="form" (ngSubmit)="submit()">
            <label class="corrections-tab__field" for="corrections-tab-type">
              {{ 'emr.s.kindOfRecord' | translate }}
              <p-select inputId="corrections-tab-type" formControlName="targetEntityType" [options]="targetTypes">
                <ng-template #item let-option>{{ option | emrEnum }}</ng-template>
                <ng-template #selectedItem let-option>{{ option | emrEnum }}</ng-template>
              </p-select>
            </label>

            <gl-input [label]="'emr.s.whichRecordId' | translate" formControlName="targetEntityId" />
            <gl-input [label]="'emr.s.howItReadsToday' | translate" formControlName="targetDescription" />
            <gl-input [label]="'emr.s.whatIsWrong' | translate" formControlName="whatIsWrong" />
            <gl-input [label]="'emr.s.whatItShouldSay' | translate" formControlName="proposedCorrection" />

            <his-emr-clinical-lookup
              [source]="reasonSource"
              [label]="'emr.s.reason' | translate"
              [item]="reasonItem()"
              (itemChange)="reasonItem.set($event)"
            />

            <gl-button [loading]="acting()" [disabled]="form.invalid" (pressed)="submit()">{{ 'emr.s.raiseRequest' | translate }}</gl-button>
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
  private readonly formBuilder = inject(FormBuilder);

  protected readonly requests = signal<RecordCorrectionRequest[]>([]);
  protected readonly loading = signal(false);
  protected readonly acting = signal(false);
  protected readonly formOpen = signal(false);

  protected readonly canWrite = computed(() => this.permissionService.hasPermission('emr:record-corrections:write'));

  protected readonly targetTypes = TARGET_TYPES;
  protected readonly reasonSource: ClinicalLookupSource = { kind: 'catalog', catalog: 'reason-amendment' };
  protected readonly reasonItem = signal<ClinicalLookupItem | null>(null);

  protected readonly form = this.formBuilder.nonNullable.group({
    targetEntityType: ['ClinicalNote', Validators.required],
    targetEntityId: ['', Validators.required],
    targetDescription: [''],
    whatIsWrong: ['', Validators.required],
    proposedCorrection: ['', Validators.required],
  });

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
