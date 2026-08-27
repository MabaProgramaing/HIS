import { ChangeDetectionStrategy, Component, Input, OnInit, computed, inject, signal } from '@angular/core';
import { SlicePipe } from '@angular/common';
import { FormBuilder, ReactiveFormsModule, Validators } from '@angular/forms';
import { SelectModule } from 'primeng/select';
import { TableModule } from 'primeng/table';
import { ButtonComponent, InputComponent, ToastService } from '@greenland/his-shared';
import { DischargeSummary, DischargeSummaryService } from '../../discharge-summaries/discharge-summary.service';
import { Encounter } from '../../encounters/encounter.models';
import { EncounterService } from '../../encounters/encounter.service';
import { ClinicalLookupComponent } from '../../clinical-reference/clinical-lookup.component';
import { ClinicalLookupItem, ClinicalLookupSource } from '../../clinical-reference/clinical-reference.service';

@Component({
  selector: 'his-emr-discharge-tab',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [ReactiveFormsModule, ButtonComponent, InputComponent, SlicePipe, SelectModule, TableModule, ClinicalLookupComponent],
  template: `
    <div class="discharge-tab">
      <section class="discharge-tab__form">
        <h2>Discharge Summaries</h2>
        @if (encounters().length > 0 && !editing()) {
          <form [formGroup]="createForm" (ngSubmit)="create()">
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
            <gl-button [loading]="acting()" [disabled]="createForm.invalid" (pressed)="create()">Start Summary</gl-button>
          </form>
        }

        @if (loading()) {
          <p>Loading...</p>
        } @else if (summaries().length === 0) {
          <p class="discharge-tab__empty">No discharge summaries.</p>
        } @else {
          <p-table [value]="summaries()">
            <ng-template #header>
              <tr><th>Prepared</th><th>Final Diagnosis</th><th>Status</th><th>Actions</th></tr>
            </ng-template>
            <ng-template #body let-summary>
              <tr>
                <td>{{ summary.preparedAt | slice: 0 : 10 }}</td>
                <td>{{ summary.finalDiagnosisText ?? '—' }}</td>
                <td>{{ summary.status }}</td>
                <td>
                  @if (summary.status === 'Draft') {
                    <gl-button variant="secondary" (pressed)="openEditor(summary)">Edit</gl-button>
                    <gl-button variant="secondary" (pressed)="finalize(summary)">Finalize</gl-button>
                  } @else {
                    <gl-button variant="ghost" (pressed)="openEditor(summary)">View</gl-button>
                  }
                </td>
              </tr>
            </ng-template>
          </p-table>
        }
      </section>

      @if (editing(); as summary) {
        <section class="discharge-tab__editor">
          <h3>{{ summary.status === 'Draft' ? 'Edit' : 'View' }} Discharge Summary</h3>
          <form [formGroup]="editForm" (ngSubmit)="save(summary.id)">
            <gl-input label="Admission Reason" formControlName="admissionReason" />
            <gl-input label="Admission Diagnosis" formControlName="admissionDiagnosisText" />

            <his-emr-clinical-lookup [source]="diagnosisSource" label="Final Diagnosis (ICD)"
              [item]="finalDiagnosisItem()" (itemChange)="finalDiagnosisItem.set($event)" />
            @if (!finalDiagnosisItem()) {
              <gl-input label="Final Diagnosis (other — free text)" formControlName="finalDiagnosisText" />
            }

            <gl-input label="Relevant History" formControlName="relevantHistory" />
            <gl-input label="Key Findings" formControlName="keyFindings" />
            <gl-input label="Procedures" formControlName="proceduresSummary" />
            <gl-input label="Surgery" formControlName="surgerySummary" />
            <gl-input label="Laboratory Summary" formControlName="laboratorySummary" />
            <gl-input label="Radiology Summary" formControlName="radiologySummary" />
            <gl-input label="Hospital Course" formControlName="hospitalCourse" />
            <gl-input label="Condition at Discharge" formControlName="conditionAtDischarge" />
            <gl-input label="Discharge Medications" formControlName="dischargeMedications" />
            <gl-input label="Follow-Up Instructions" formControlName="followUpInstructions" />
            <gl-input label="Diet" formControlName="diet" />
            <gl-input label="Activity" formControlName="activity" />
            <gl-input label="Warning Signs" formControlName="warningSigns" />

            @if (summary.status === 'Draft') {
              <gl-button [loading]="acting()" (pressed)="save(summary.id)">Save Draft</gl-button>
            }
            <gl-button variant="secondary" (pressed)="closeEditor()">Close</gl-button>
          </form>
        </section>
      }
    </div>
  `,
})
export class DischargeTabComponent implements OnInit {
  @Input({ required: true }) patientId!: string;

  private readonly summaryService = inject(DischargeSummaryService);
  private readonly encounterService = inject(EncounterService);
  private readonly toastService = inject(ToastService);
  private readonly formBuilder = inject(FormBuilder);

  protected readonly summaries = signal<DischargeSummary[]>([]);
  protected readonly encounters = signal<Encounter[]>([]);
  protected readonly loading = signal(false);
  protected readonly acting = signal(false);
  protected readonly editing = signal<DischargeSummary | null>(null);

  protected readonly diagnosisSource: ClinicalLookupSource = { kind: 'diagnoses' };
  protected readonly finalDiagnosisItem = signal<ClinicalLookupItem | null>(null);

  protected readonly encounterOptions = computed(() =>
    this.encounters().map((encounter) => ({ label: `${encounter.startedAt.slice(0, 10)} — ${encounter.reason}`, value: encounter.id })),
  );

  protected readonly createForm = this.formBuilder.nonNullable.group({
    encounterId: [null as string | null, Validators.required],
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
    this.summaryService.finalize(summary.id).subscribe({
      next: () => {
        this.toastService.success('Discharge summary finalized.');
        this.load();
      },
      error: () => this.toastService.error('Failed to finalize discharge summary.'),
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
