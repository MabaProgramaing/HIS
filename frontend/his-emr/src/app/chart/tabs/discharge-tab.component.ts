import { ChangeDetectionStrategy, Component, Input, OnInit, computed, inject, signal } from '@angular/core';
import { SlicePipe } from '@angular/common';
import { FormBuilder, ReactiveFormsModule, Validators } from '@angular/forms';
import { SelectModule } from 'primeng/select';
import { TableModule } from 'primeng/table';
import { ButtonComponent, ConfirmDialogService, InputComponent, PermissionService, ToastService } from '@greenland/his-shared';
import { DischargeSummary, DischargeSummaryService } from '../../discharge-summaries/discharge-summary.service';
import { Encounter } from '../../encounters/encounter.models';
import { EncounterService } from '../../encounters/encounter.service';
import { ClinicalLookupComponent } from '../../clinical-reference/clinical-lookup.component';
import { ClinicalLookupItem, ClinicalLookupSource } from '../../clinical-reference/clinical-reference.service';
import { SectionCardComponent } from '../../shared/section-card.component';
import { StatusBadgeComponent } from '../../shared/status-badge.component';
import { EmptyStateComponent } from '../../shared/empty-state.component';

@Component({
  selector: 'his-emr-discharge-tab',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [ReactiveFormsModule, ButtonComponent, InputComponent, SlicePipe, SelectModule, TableModule, ClinicalLookupComponent, SectionCardComponent, StatusBadgeComponent, EmptyStateComponent],
  template: `
    <div class="discharge-tab">
      <his-emr-section heading="Discharge summaries" [count]="loading() ? null : summaries().length">
        @if (canWrite() && !editing()) {
          <gl-button section-actions variant="secondary" (pressed)="formOpen.set(!formOpen())">
            {{ formOpen() ? 'Cancel' : 'Start summary' }}
          </gl-button>
        }

        @if (formOpen() && !editing()) {
          @if (encounters().length === 0) {
            <p class="discharge-tab__gap-notice">
              A discharge summary belongs to an encounter. Open the admission encounter first.
            </p>
          } @else {
            <form class="discharge-tab__inline-form" [formGroup]="createForm" (ngSubmit)="create()">
              <label class="discharge-tab__field" for="discharge-tab-encounter">
                Encounter
                <p-select
                  inputId="discharge-tab-encounter"
                  formControlName="encounterId"
                  [options]="encounterOptions()"
                  optionLabel="label"
                  optionValue="value"
                  placeholder="Select encounter..."
                />
              </label>
              <gl-button [loading]="acting()" [disabled]="createForm.invalid" (pressed)="create()">Start summary</gl-button>
            </form>
          }
        }

        @if (loading()) {
          <p class="discharge-tab__meta">Loading discharge summaries…</p>
        } @else if (summaries().length === 0) {
          <his-emr-empty
            message="No discharge summary on this chart."
            hint="A patient going home without a finalised summary leaves their next clinician nothing to read."
            [actionLabel]="canWrite() && !formOpen() ? 'Start summary' : null"
            (action)="formOpen.set(true)"
          />
        } @else {
          <p-table [value]="summaries()" styleClass="gl-dense">
            <ng-template #header>
              <tr>
                <th>Prepared</th>
                <th>Final diagnosis</th>
                <th>Status</th>
                <th class="discharge-tab__actions-col">Actions</th>
              </tr>
            </ng-template>
            <ng-template #body let-summary>
              <tr [class.gl-row--warning]="summary.status === 'Draft' || summary.status === 'InReview'">
                <td>{{ summary.preparedAt | slice: 0 : 10 }}</td>
                <td>{{ summary.finalDiagnosisText ?? 'Not recorded' }}</td>
                <td><his-emr-status-badge [value]="summary.status" /></td>
                <td class="discharge-tab__actions-col">
                  @if (summary.status === 'Draft' && canWrite()) {
                    <gl-button variant="secondary" (pressed)="openEditor(summary)">Edit</gl-button>
                    <gl-button variant="secondary" (pressed)="submitForReview(summary)">Send for review</gl-button>
                    <gl-button (pressed)="finalize(summary)">Finalize</gl-button>
                  } @else if (summary.status === 'InReview' && canWrite()) {
                    <gl-button variant="secondary" (pressed)="openEditor(summary)">Review</gl-button>
                    <gl-button variant="danger" (pressed)="openReturnForm(summary)">Return</gl-button>
                    <gl-button (pressed)="finalize(summary)">Approve and finalize</gl-button>
                  } @else {
                    <gl-button variant="secondary" (pressed)="openEditor(summary)">View</gl-button>
                    @if (canWrite()) {
                      <gl-button variant="secondary" (pressed)="openAmendForm(summary)">Amend</gl-button>
                    }
                  }
                </td>
              </tr>
            </ng-template>
          </p-table>
        }
      </his-emr-section>

      @if (editing(); as summary) {
        <his-emr-section
          [heading]="summary.status === 'Draft' ? 'Edit discharge summary' : 'Discharge summary'"
          [subtitle]="summary.status === 'Draft' ? 'draft — not yet part of the record' : 'finalised'"
        >
          <div section-actions class="discharge-tab__editor-actions">
            <his-emr-status-badge [value]="summary.status" />
            <gl-button variant="secondary" (pressed)="closeEditor()">Close</gl-button>
          </div>

          @if (summary.status === 'Draft' && missingSections().length > 0) {
            <p class="discharge-tab__gap-notice">
              Not yet complete: {{ missingSections().join(', ') }}.
            </p>
          }

          @if (summary.returnedForChangesReason) {
            <p class="discharge-tab__gap-notice">
              Returned by the reviewer: {{ summary.returnedForChangesReason }}
            </p>
          }

          @if (summary.status === 'InReview') {
            <p class="discharge-tab__gap-notice">
              Under review — the text is frozen while a second clinician reads it.
            </p>
          }

          <form class="discharge-tab__editor-form" [formGroup]="editForm" (ngSubmit)="save(summary.id)">
            <fieldset class="discharge-tab__fieldset">
              <legend>Admission</legend>
              <gl-input label="Reason for admission" formControlName="admissionReason" />
              <gl-input label="Admission diagnosis" formControlName="admissionDiagnosisText" />
              <gl-input label="Relevant history" formControlName="relevantHistory" />
            </fieldset>

            <fieldset class="discharge-tab__fieldset">
              <legend>Diagnoses</legend>
              <his-emr-clinical-lookup
                [source]="diagnosisSource"
                label="Final diagnosis (ICD)"
                [item]="finalDiagnosisItem()"
                (itemChange)="finalDiagnosisItem.set($event)"
              />
              @if (!finalDiagnosisItem()) {
                <gl-input label="Final diagnosis (other — free text)" formControlName="finalDiagnosisText" />
              }
            </fieldset>

            <fieldset class="discharge-tab__fieldset">
              <legend>Hospital course</legend>
              <gl-input label="Hospital course" formControlName="hospitalCourse" />
              <gl-input label="Procedures" formControlName="proceduresSummary" />
              <gl-input label="Surgery" formControlName="surgerySummary" />
            </fieldset>

            <fieldset class="discharge-tab__fieldset">
              <legend>Significant findings</legend>
              <gl-input label="Key findings" formControlName="keyFindings" />
              <gl-input label="Laboratory summary" formControlName="laboratorySummary" />
              <gl-input label="Radiology summary" formControlName="radiologySummary" />
            </fieldset>

            <fieldset class="discharge-tab__fieldset">
              <legend>Condition and medication at discharge</legend>
              <gl-input label="Condition at discharge" formControlName="conditionAtDischarge" />
              <gl-input label="Discharge medications" formControlName="dischargeMedications" />
            </fieldset>

            <fieldset class="discharge-tab__fieldset">
              <legend>Instructions to the patient</legend>
              <gl-input label="Follow-up instructions" formControlName="followUpInstructions" />
              <gl-input label="Diet" formControlName="diet" />
              <gl-input label="Activity" formControlName="activity" />
              <gl-input label="Warning signs" formControlName="warningSigns" />
            </fieldset>

            @if (summary.status === 'Draft') {
              <div class="discharge-tab__actions">
                <gl-button variant="secondary" [loading]="acting()" (pressed)="save(summary.id)">Save draft</gl-button>
                <gl-button variant="secondary" [loading]="acting()" (pressed)="submitForReview(summary)">
                  Send for review
                </gl-button>
                <gl-button [loading]="acting()" (pressed)="finalize(summary)">Finalize</gl-button>
              </div>
            }

            @if (summary.status === 'InReview' && canWrite()) {
              <div class="discharge-tab__actions">
                <gl-button variant="danger" [loading]="acting()" (pressed)="openReturnForm(summary)">
                  Return for changes
                </gl-button>
                <gl-button [loading]="acting()" (pressed)="finalize(summary)">Approve and finalize</gl-button>
              </div>
            }
          </form>

          @if (summary.amendments) {
            <h4 class="discharge-tab__heading">Amendments</h4>
            <p class="discharge-tab__amendments">{{ summary.amendments }}</p>
          }
        </his-emr-section>
      }

      @if (returning(); as summary) {
        <his-emr-section heading="Return for changes">
          <form class="discharge-tab__inline-form" [formGroup]="returnForm" (ngSubmit)="submitReturn(summary.id)">
            <gl-input label="What needs changing" formControlName="reason" />
            <gl-button variant="danger" [loading]="acting()" [disabled]="returnForm.invalid" (pressed)="submitReturn(summary.id)">
              Return to the author
            </gl-button>
            <gl-button variant="secondary" (pressed)="returning.set(null)">Cancel</gl-button>
          </form>
        </his-emr-section>
      }

      @if (amending(); as summary) {
        <his-emr-section heading="Amend the discharge summary" subtitle="the signed text stays exactly as it is">
          <form class="discharge-tab__inline-form" [formGroup]="amendForm" (ngSubmit)="submitAmendment(summary.id)">
            <gl-input label="Amendment" formControlName="amendment" />
            <his-emr-clinical-lookup
              [source]="amendmentReasonSource"
              label="Reason"
              [item]="amendmentReasonItem()"
              (itemChange)="amendmentReasonItem.set($event)"
            />
            @if (!amendmentReasonItem()) {
              <gl-input label="Reason (other — free text)" formControlName="reason" />
            }
            <gl-button [loading]="acting()" [disabled]="!canAmend()" (pressed)="submitAmendment(summary.id)">
              Add amendment
            </gl-button>
            <gl-button variant="secondary" (pressed)="amending.set(null)">Cancel</gl-button>
          </form>
        </his-emr-section>
      }
    </div>
  `,
})
export class DischargeTabComponent implements OnInit {
  @Input({ required: true }) patientId!: string;

  private readonly summaryService = inject(DischargeSummaryService);
  private readonly encounterService = inject(EncounterService);
  private readonly toastService = inject(ToastService);
  private readonly confirmDialogService = inject(ConfirmDialogService);
  private readonly permissionService = inject(PermissionService);
  private readonly formBuilder = inject(FormBuilder);

  protected readonly summaries = signal<DischargeSummary[]>([]);
  protected readonly encounters = signal<Encounter[]>([]);
  protected readonly loading = signal(false);
  protected readonly formOpen = signal(false);

  protected readonly canWrite = computed(() => this.permissionService.hasPermission('emr:discharge:write'));

  /** The sections a discharge summary is not usable without (spec §48). */
  protected readonly missingSections = computed(() => {
    const value = this.editForm.getRawValue();
    const missing: string[] = [];

    if (!this.finalDiagnosisItem() && value.finalDiagnosisText.trim().length === 0) {
      missing.push('final diagnosis');
    }

    if (value.hospitalCourse.trim().length === 0) {
      missing.push('hospital course');
    }

    if (value.conditionAtDischarge.trim().length === 0) {
      missing.push('condition at discharge');
    }

    if (value.dischargeMedications.trim().length === 0) {
      missing.push('discharge medications');
    }

    if (value.followUpInstructions.trim().length === 0) {
      missing.push('follow-up instructions');
    }

    return missing;
  });
  protected readonly acting = signal(false);
  protected readonly editing = signal<DischargeSummary | null>(null);
  protected readonly returning = signal<DischargeSummary | null>(null);
  protected readonly amending = signal<DischargeSummary | null>(null);

  protected readonly diagnosisSource: ClinicalLookupSource = { kind: 'diagnoses' };
  protected readonly amendmentReasonSource: ClinicalLookupSource = { kind: 'catalog', catalog: 'reason-amendment' };
  protected readonly finalDiagnosisItem = signal<ClinicalLookupItem | null>(null);
  protected readonly amendmentReasonItem = signal<ClinicalLookupItem | null>(null);

  protected readonly encounterOptions = computed(() =>
    this.encounters().map((encounter) => ({ label: `${encounter.startedAt.slice(0, 10)} — ${encounter.reason}`, value: encounter.id })),
  );

  protected readonly createForm = this.formBuilder.nonNullable.group({
    encounterId: [null as string | null, Validators.required],
  });

  protected readonly returnForm = this.formBuilder.nonNullable.group({
    reason: ['', Validators.required],
  });

  protected readonly amendForm = this.formBuilder.nonNullable.group({
    amendment: ['', Validators.required],
    reason: [''],
  });

  protected readonly editForm = this.formBuilder.nonNullable.group({
    admissionReason: [''],
    admissionDiagnosisText: [''],
    finalDiagnosisText: [''],
    relevantHistory: [''],
    keyFindings: [''],
    proceduresSummary: [''],
    surgerySummary: [''],
    laboratorySummary: [''],
    radiologySummary: [''],
    hospitalCourse: [''],
    conditionAtDischarge: [''],
    dischargeMedications: [''],
    followUpInstructions: [''],
    diet: [''],
    activity: [''],
    warningSigns: [''],
  });

  ngOnInit(): void {
    this.load();
    this.encounterService.listForPatient(this.patientId, null, 50).subscribe((page) => {
      this.encounters.set([...page.items]);
    });
  }

  protected create(): void {
    const value = this.createForm.getRawValue();

    if (this.createForm.invalid || !value.encounterId) {
      return;
    }

    this.acting.set(true);

    this.summaryService.create(this.patientId, value.encounterId, null).subscribe({
      next: () => {
        this.toastService.success('Discharge summary started.');
        this.createForm.reset({ encounterId: null });
        this.acting.set(false);
        this.formOpen.set(false);
        this.load();
      },
      error: () => {
        this.toastService.error('Failed to start discharge summary.');
        this.acting.set(false);
      },
    });
  }

  protected openEditor(summary: DischargeSummary): void {
    this.finalDiagnosisItem.set(null);
    this.editForm.reset({
      admissionReason: summary.admissionReason ?? '',
      admissionDiagnosisText: summary.admissionDiagnosisText ?? '',
      finalDiagnosisText: summary.finalDiagnosisText ?? '',
      relevantHistory: summary.relevantHistory ?? '',
      keyFindings: summary.keyFindings ?? '',
      proceduresSummary: summary.proceduresSummary ?? '',
      surgerySummary: summary.surgerySummary ?? '',
      laboratorySummary: summary.laboratorySummary ?? '',
      radiologySummary: summary.radiologySummary ?? '',
      hospitalCourse: summary.hospitalCourse ?? '',
      conditionAtDischarge: summary.conditionAtDischarge ?? '',
      dischargeMedications: summary.dischargeMedications ?? '',
      followUpInstructions: summary.followUpInstructions ?? '',
      diet: summary.diet ?? '',
      activity: summary.activity ?? '',
      warningSigns: summary.warningSigns ?? '',
    });

    // The text is frozen from the moment it goes for review; after that it is only ever amended.
    if (summary.status === 'Draft') {
      this.editForm.enable();
    } else {
      this.editForm.disable();
    }

    this.editing.set(summary);
  }

  protected closeEditor(): void {
    this.editing.set(null);
    this.editForm.enable();
  }

  protected save(id: string): void {
    const value = this.editForm.getRawValue();
    this.acting.set(true);

    this.summaryService
      .update(id, {
        admissionReason: value.admissionReason || null,
        admissionDiagnosisText: value.admissionDiagnosisText || null,
        finalDiagnosisId: this.finalDiagnosisItem()?.id ?? null,
        finalDiagnosisText: this.finalDiagnosisItem() ? null : (value.finalDiagnosisText || null),
        relevantHistory: value.relevantHistory || null,
        keyFindings: value.keyFindings || null,
        proceduresSummary: value.proceduresSummary || null,
        surgerySummary: value.surgerySummary || null,
        laboratorySummary: value.laboratorySummary || null,
        radiologySummary: value.radiologySummary || null,
        hospitalCourse: value.hospitalCourse || null,
        conditionAtDischarge: value.conditionAtDischarge || null,
        dischargeMedications: value.dischargeMedications || null,
        followUpInstructions: value.followUpInstructions || null,
        diet: value.diet || null,
        activity: value.activity || null,
        warningSigns: value.warningSigns || null,
      })
      .subscribe({
        next: () => {
          this.toastService.success('Discharge summary saved.');
          this.acting.set(false);
          this.editing.set(null);
          this.load();
        },
        error: () => {
          this.toastService.error('Failed to save discharge summary.');
          this.acting.set(false);
        },
      });
  }

  protected finalize(summary: DischargeSummary): void {
    const missing = this.editing()?.id === summary.id ? this.missingSections() : [];
    const message =
      missing.length === 0
        ? 'The summary becomes part of the permanent record and can no longer be edited.'
        : `Still empty: ${missing.join(', ')}. The summary becomes part of the permanent record and can no longer be edited.`;

    this.confirmDialogService
      .confirm({ title: 'Finalize this discharge summary?', message, confirmLabel: 'Finalize' })
      .then((confirmed) => {
        if (!confirmed) {
          return;
        }

        this.summaryService.finalize(summary.id).subscribe({
          next: () => {
            this.toastService.success('Discharge summary finalized.');
            this.closeEditor();
            this.load();
          },
          error: () => this.toastService.error('Failed to finalize the discharge summary. No change was saved.'),
        });
      });
  }

  protected submitForReview(summary: DischargeSummary): void {
    this.confirmDialogService
      .confirm({
        title: 'Send this summary for review?',
        message: 'The text is frozen while a second clinician reads it. They can approve it or return it to you.',
        confirmLabel: 'Send for review',
      })
      .then((confirmed) => {
        if (!confirmed) {
          return;
        }

        this.summaryService.submitForReview(summary.id).subscribe({
          next: () => {
            this.toastService.success('Sent for review.');
            this.closeEditor();
            this.load();
          },
          error: () => this.toastService.error('Failed to send the summary for review. No change was saved.'),
        });
      });
  }

  protected openReturnForm(summary: DischargeSummary): void {
    this.returnForm.reset({ reason: '' });
    this.returning.set(summary);
    this.amending.set(null);
  }

  protected submitReturn(id: string): void {
    if (this.returnForm.invalid) {
      return;
    }

    this.acting.set(true);

    this.summaryService.returnForChanges(id, this.returnForm.getRawValue().reason).subscribe({
      next: () => {
        this.toastService.success('Returned to the author.');
        this.acting.set(false);
        this.returning.set(null);
        this.closeEditor();
        this.load();
      },
      error: () => {
        this.toastService.error('Failed to return the summary. No change was saved.');
        this.acting.set(false);
      },
    });
  }

  protected openAmendForm(summary: DischargeSummary): void {
    this.amendForm.reset({ amendment: '', reason: '' });
    this.amendmentReasonItem.set(null);
    this.amending.set(summary);
    this.returning.set(null);
  }

  protected canAmend(): boolean {
    const value = this.amendForm.getRawValue();
    return value.amendment.trim().length > 0 && (this.amendmentReasonItem() !== null || value.reason.trim().length > 0);
  }

  protected submitAmendment(id: string): void {
    if (!this.canAmend()) {
      return;
    }

    const value = this.amendForm.getRawValue();
    const reason = this.amendmentReasonItem()?.nameEn ?? value.reason;
    this.acting.set(true);

    this.summaryService.amend(id, value.amendment, reason).subscribe({
      next: () => {
        this.toastService.success('Amendment added.');
        this.acting.set(false);
        this.amending.set(null);
        this.closeEditor();
        this.load();
      },
      error: () => {
        this.toastService.error('Failed to add the amendment. Nothing was saved.');
        this.acting.set(false);
      },
    });
  }

  private load(): void {
    this.loading.set(true);

    this.summaryService.listForPatient(this.patientId).subscribe({
      next: (summaries) => {
        this.summaries.set(summaries);
        this.loading.set(false);
      },
      error: () => {
        this.toastService.error('Failed to load discharge summaries.');
        this.loading.set(false);
      },
    });
  }
}
