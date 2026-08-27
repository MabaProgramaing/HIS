import { ChangeDetectionStrategy, Component, Input, OnInit, computed, inject, signal } from '@angular/core';
import { SlicePipe } from '@angular/common';
import { FormBuilder, ReactiveFormsModule, Validators } from '@angular/forms';
import { SelectModule } from 'primeng/select';
import { InputNumberModule } from 'primeng/inputnumber';
import { CheckboxModule } from 'primeng/checkbox';
import { TableModule } from 'primeng/table';
import { ButtonComponent, InputComponent, ToastService } from '@greenland/his-shared';
import { TriageAssessment, TriageService } from '../../triage/triage.service';
import { Encounter } from '../../encounters/encounter.models';
import { EncounterService } from '../../encounters/encounter.service';
import { ClinicalLookupComponent } from '../../clinical-reference/clinical-lookup.component';
import { ClinicalLookupItem, ClinicalLookupSource } from '../../clinical-reference/clinical-reference.service';

@Component({
  selector: 'his-emr-triage-tab',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [ReactiveFormsModule, ButtonComponent, InputComponent, SlicePipe, SelectModule, InputNumberModule, CheckboxModule, TableModule, ClinicalLookupComponent],
  template: `
    <div class="triage-tab">
      <section class="triage-tab__form">
        <h2>Record Triage</h2>
        @if (encounters().length === 0) {
          <p class="triage-tab__empty">Open an encounter first before recording triage.</p>
        } @else {
          <form [formGroup]="form" (ngSubmit)="record()">
            <label class="triage-tab__field" for="triage-tab-encounter">
              Encounter
              <p-select
                inputId="triage-tab-encounter"
                formControlName="encounterId"
                [options]="encounterOptions()"
                optionLabel="label"
                optionValue="value"
                placeholder="Select encounter..."
              />
            </label>

            <label class="triage-tab__field" for="triage-tab-acuity">
              Acuity Level (1 = resuscitation, 5 = non-urgent)
              <p-select inputId="triage-tab-acuity" formControlName="acuityLevel" [options]="acuityOptions" />
            </label>

            <his-emr-clinical-lookup [source]="symptomSource" label="Presenting Complaint" [required]="true"
              [item]="complaintItem()" (itemChange)="complaintItem.set($event)" />
            @if (!complaintItem()) {
              <gl-input label="Presenting Complaint (other — free text)" formControlName="presentingComplaint" />
            }

            <label class="triage-tab__field" for="triage-tab-pain">
              Pain Score (0-10)
              <p-inputnumber inputId="triage-tab-pain" formControlName="painScore" [min]="0" [max]="10" />
            </label>

            <his-emr-clinical-lookup [source]="consciousnessSource" label="Consciousness Level"
              [item]="consciousnessItem()" (itemChange)="consciousnessItem.set($event)" />

            <gl-input label="Immediate Risks" formControlName="immediateRisks" />

            <label class="triage-tab__field triage-tab__field--inline" for="triage-tab-isolation">
              <p-checkbox inputId="triage-tab-isolation" formControlName="isolationRequired" [binary]="true" />
              Isolation required
            </label>

            @if (form.value.isolationRequired) {
              <gl-input label="Isolation Reason" formControlName="isolationReason" />
            }

            <gl-button [loading]="recording()" [disabled]="!canRecord()" (pressed)="record()">Record Triage</gl-button>
          </form>
        }
      </section>

      <section>
        <h2>Triage History</h2>
        @if (loading()) {
          <p>Loading...</p>
        } @else if (assessments().length === 0) {
          <p class="triage-tab__empty">No triage assessments recorded.</p>
        } @else {
          <p-table [value]="assessments()">
            <ng-template #header>
              <tr><th>Time</th><th>Acuity</th><th>Complaint</th><th>Pain</th><th>Consciousness</th><th>Isolation</th></tr>
            </ng-template>
            <ng-template #body let-triage>
              <tr [class.triage-tab__row--critical]="triage.acuityLevel <= 2">
                <td>{{ triage.triagedAt | slice: 0 : 16 }}</td>
                <td>{{ triage.acuityLevel }}</td>
                <td>{{ triage.presentingComplaint }}</td>
                <td>{{ triage.painScore ?? '—' }}</td>
                <td>{{ triage.consciousnessLevel ?? '—' }}</td>
                <td>{{ triage.isolationRequired ? (triage.isolationReason ?? 'Yes') : 'No' }}</td>
              </tr>
            </ng-template>
          </p-table>
        }
      </section>
    </div>
  `,
})
export class TriageTabComponent implements OnInit {
  @Input({ required: true }) patientId!: string;

  private readonly triageService = inject(TriageService);
  private readonly encounterService = inject(EncounterService);
  private readonly toastService = inject(ToastService);
  private readonly formBuilder = inject(FormBuilder);

  protected readonly assessments = signal<TriageAssessment[]>([]);
  protected readonly encounters = signal<Encounter[]>([]);
  protected readonly loading = signal(false);
  protected readonly recording = signal(false);

  protected readonly acuityOptions = [1, 2, 3, 4, 5];
  protected readonly symptomSource: ClinicalLookupSource = { kind: 'catalog', catalog: 'symptom' };
  protected readonly consciousnessSource: ClinicalLookupSource = { kind: 'catalog', catalog: 'consciousness-level' };
  protected readonly complaintItem = signal<ClinicalLookupItem | null>(null);
  protected readonly consciousnessItem = signal<ClinicalLookupItem | null>(null);

  protected readonly encounterOptions = computed(() =>
    this.encounters().map((encounter) => ({ label: `${encounter.startedAt.slice(0, 10)} — ${encounter.reason}`, value: encounter.id })),
  );

  protected readonly form = this.formBuilder.nonNullable.group({
    encounterId: [null as string | null, Validators.required],
    acuityLevel: [3, Validators.required],
    presentingComplaint: [''],
    painScore: [null as number | null],
    immediateRisks: [''],
    isolationRequired: [false],
    isolationReason: [''],
  });

  ngOnInit(): void {
    this.load();
    this.encounterService.listForPatient(this.patientId, null, 50).subscribe((page) => {
      this.encounters.set([...page.items]);
    });
  }

  protected canRecord(): boolean {
    const value = this.form.getRawValue();
    const hasComplaint = this.complaintItem() !== null || value.presentingComplaint.trim().length > 0;
    const isolationOk = !value.isolationRequired || value.isolationReason.trim().length > 0;
    return this.form.valid && hasComplaint && isolationOk;
  }

  protected record(): void {
    if (!this.canRecord()) {
      return;
    }

    const value = this.form.getRawValue();

    if (!value.encounterId) {
      return;
    }

    this.recording.set(true);

    this.triageService
      .record({
        patientId: this.patientId,
        encounterId: value.encounterId,
        acuityLevel: value.acuityLevel,
        presentingComplaint: this.complaintItem() ? null : value.presentingComplaint,
        presentingComplaintItemId: this.complaintItem()?.id ?? null,
        painScore: value.painScore,
        consciousnessLevelItemId: this.consciousnessItem()?.id ?? null,
        immediateRisks: value.immediateRisks || null,
        isolationRequired: value.isolationRequired,
        isolationReason: value.isolationRequired ? value.isolationReason : null,
      })
      .subscribe({
        next: () => {
          this.toastService.success('Triage recorded.');
          this.complaintItem.set(null);
          this.consciousnessItem.set(null);
          this.form.reset({
            encounterId: null, acuityLevel: 3, presentingComplaint: '', painScore: null,
            immediateRisks: '', isolationRequired: false, isolationReason: '',
          });
          this.recording.set(false);
          this.load();
        },
        error: () => {
          this.toastService.error('Failed to record triage.');
          this.recording.set(false);
        },
      });
  }

  private load(): void {
    this.loading.set(true);

    this.triageService.listForPatient(this.patientId).subscribe({
      next: (assessments) => {
        this.assessments.set(assessments);
        this.loading.set(false);
      },
      error: () => {
        this.toastService.error('Failed to load triage assessments.');
        this.loading.set(false);
      },
    });
  }
}
