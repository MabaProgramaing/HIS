import { ChangeDetectionStrategy, Component, Input, OnInit, inject, signal } from '@angular/core';
import { SlicePipe } from '@angular/common';
import { FormBuilder, ReactiveFormsModule, Validators } from '@angular/forms';
import { ButtonComponent, InputComponent, ToastService } from '@greenland/his-shared';
import { DIAGNOSIS_TYPE_OPTIONS, Diagnosis, DiagnosisType } from '../../diagnoses/diagnosis.models';
import { DiagnosisService } from '../../diagnoses/diagnosis.service';
import { Encounter } from '../../encounters/encounter.models';
import { EncounterService } from '../../encounters/encounter.service';

@Component({
  selector: 'his-emr-diagnoses-tab',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [ReactiveFormsModule, ButtonComponent, InputComponent, SlicePipe],
  template: `
    <div class="diagnoses-tab">
      <section class="diagnoses-tab__form">
        <h2>Add Diagnosis</h2>
        @if (encounters().length === 0) {
          <p class="diagnoses-tab__empty">Open an encounter first before recording a diagnosis.</p>
        } @else {
          <form [formGroup]="form" (ngSubmit)="addDiagnosis()">
            <label class="diagnoses-tab__field">
              Encounter
              <select formControlName="encounterId">
                <option [ngValue]="null">Select encounter...</option>
                @for (encounter of encounters(); track encounter.id) {
                  <option [ngValue]="encounter.id">
                    {{ encounter.startedAt | slice: 0 : 10 }} — {{ encounter.reason }}
                  </option>
                }
              </select>
            </label>

            <label class="diagnoses-tab__field">
              Diagnosis Type
              <select formControlName="diagnosisType">
                @for (option of diagnosisTypeOptions; track option) {
                  <option [ngValue]="option">{{ option }}</option>
                }
              </select>
            </label>

            <gl-input label="Code System (e.g. ICD-11)" formControlName="codeSystem" />
            <gl-input label="Code" formControlName="code" />
            <gl-input label="Code Display" formControlName="codeDisplay" />
            <gl-input label="Clinical Text" formControlName="clinicalText" />

            <gl-button [loading]="adding()" [disabled]="form.invalid" (pressed)="addDiagnosis()">
              Add Diagnosis
            </gl-button>
          </form>
        }
      </section>

      <section>
        <h2>Diagnoses</h2>
        @if (loading()) {
          <p>Loading...</p>
        } @else if (diagnoses().length === 0) {
          <p class="diagnoses-tab__empty">No diagnoses recorded.</p>
        } @else {
          <table class="diagnoses-tab__table">
            <thead>
              <tr><th>Date</th><th>Type</th><th>Code</th><th>Clinical Text</th><th>Status</th></tr>
            </thead>
            <tbody>
              @for (diagnosis of diagnoses(); track diagnosis.id) {
                <tr>
                  <td>{{ diagnosis.diagnosedAt | slice: 0 : 10 }}</td>
                  <td>{{ diagnosis.diagnosisType }}</td>
                  <td>{{ diagnosis.codeSystem }}:{{ diagnosis.code }}</td>
                  <td>{{ diagnosis.clinicalText }}</td>
                  <td>{{ diagnosis.status }}</td>
                </tr>
              }
            </tbody>
          </table>
          @if (hasMore()) {
            <gl-button variant="secondary" [loading]="loading()" (pressed)="loadMore()">Load more</gl-button>
          }
        }
      </section>
    </div>
  `,
})
export class DiagnosesTabComponent implements OnInit {
  @Input({ required: true }) patientId!: string;

  private readonly diagnosisService = inject(DiagnosisService);
  private readonly encounterService = inject(EncounterService);
  private readonly toastService = inject(ToastService);
  private readonly formBuilder = inject(FormBuilder);

  protected readonly diagnoses = signal<Diagnosis[]>([]);
  protected readonly encounters = signal<Encounter[]>([]);
  protected readonly loading = signal(false);
  protected readonly adding = signal(false);
  protected readonly hasMore = signal(false);

  protected readonly diagnosisTypeOptions = DIAGNOSIS_TYPE_OPTIONS;

  private nextCursor: string | null = null;

  protected readonly form = this.formBuilder.nonNullable.group({
    encounterId: [null as string | null, Validators.required],
    diagnosisType: ['Working' as DiagnosisType, Validators.required],
    codeSystem: ['', Validators.required],
    code: ['', Validators.required],
    codeDisplay: ['', Validators.required],
    clinicalText: ['', Validators.required],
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

  protected addDiagnosis(): void {
    if (this.form.invalid) {
      return;
    }

    const value = this.form.getRawValue();

    if (!value.encounterId) {
      return;
    }

    this.adding.set(true);

    this.diagnosisService
      .add({
        patientId: this.patientId,
        encounterId: value.encounterId,
        codeSystem: value.codeSystem,
        code: value.code,
        codeDisplay: value.codeDisplay,
        clinicalText: value.clinicalText,
        diagnosisType: value.diagnosisType,
        problemId: null,
        providerId: null,
      })
      .subscribe({
        next: () => {
          this.toastService.success('Diagnosis added.');
          this.form.reset({
            encounterId: null,
            diagnosisType: 'Working',
            codeSystem: '',
            code: '',
            codeDisplay: '',
            clinicalText: '',
          });
          this.adding.set(false);
          this.load(true);
        },
        error: () => {
          this.toastService.error('Failed to add diagnosis.');
          this.adding.set(false);
        },
      });
  }

  private load(reset: boolean): void {
    if (reset) {
      this.nextCursor = null;
      this.diagnoses.set([]);
    }

    this.loading.set(true);

    this.diagnosisService.listForPatient(this.patientId, this.nextCursor).subscribe({
      next: (page) => {
        this.diagnoses.update((current) => [...current, ...page.items]);
        this.nextCursor = page.nextCursor;
        this.hasMore.set(page.hasMore);
        this.loading.set(false);
      },
      error: () => {
        this.toastService.error('Failed to load diagnoses.');
        this.loading.set(false);
      },
    });
  }
}
