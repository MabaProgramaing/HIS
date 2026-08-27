import { ChangeDetectionStrategy, Component, Input, OnInit, inject, signal } from '@angular/core';
import { SlicePipe } from '@angular/common';
import { FormBuilder, ReactiveFormsModule } from '@angular/forms';
import { SelectModule } from 'primeng/select';
import { InputTextModule } from 'primeng/inputtext';
import { TableModule } from 'primeng/table';
import { ButtonComponent, InputComponent, ToastService } from '@greenland/his-shared';
import { PROCEDURE_OUTCOME_OPTIONS, ProcedureOutcome, ProcedureRecord, ProcedureService } from '../../procedures/procedure.service';
import { ClinicalLookupComponent } from '../../clinical-reference/clinical-lookup.component';
import { ClinicalLookupItem, ClinicalLookupSource } from '../../clinical-reference/clinical-reference.service';

@Component({
  selector: 'his-emr-procedures-tab',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [InputTextModule, ReactiveFormsModule, ButtonComponent, InputComponent, SlicePipe, SelectModule, TableModule, ClinicalLookupComponent],
  template: `
    <div class="procedures-tab">
      <section class="procedures-tab__form">
        <h2>Record Procedure</h2>
        <form [formGroup]="form" (ngSubmit)="record()">
          <his-emr-clinical-lookup [source]="procedureSource" label="Procedure" [required]="true"
            [item]="procedureItem()" (itemChange)="procedureItem.set($event)" />
          @if (!procedureItem()) {
            <gl-input label="Procedure Name (other — not in catalog)" formControlName="procedureName" />
          }

          <label class="procedures-tab__field">
            Performed At
            <input pInputText type="datetime-local" formControlName="performedAt" />
          </label>

          <his-emr-clinical-lookup [source]="diagnosisSource" label="Indication (diagnosis)"
            [item]="indicationItem()" (itemChange)="indicationItem.set($event)" />
          @if (!indicationItem()) {
            <gl-input label="Indication (other — free text)" formControlName="indication" />
          }

          <gl-input label="Location" formControlName="location" />
          <gl-input label="Assistants" formControlName="assistants" />
          <gl-input label="Findings" formControlName="findings" />
          <gl-input label="Complications" formControlName="complications" />

          <label class="procedures-tab__field" for="procedures-tab-outcome">
            Outcome
            <p-select inputId="procedures-tab-outcome" formControlName="outcome" [options]="outcomeOptions" [showClear]="true" placeholder="Select..." />
          </label>

          <gl-input label="Materials Used" formControlName="materialsUsed" />
          <gl-input label="Notes" formControlName="notes" />

          <gl-button [loading]="recording()" [disabled]="!canRecord()" (pressed)="record()">Record Procedure</gl-button>
        </form>
      </section>

      <section>
        <h2>Procedures</h2>
        @if (loading()) {
          <p>Loading...</p>
        } @else if (procedures().length === 0) {
          <p class="procedures-tab__empty">No procedures recorded.</p>
        } @else {
          <p-table [value]="procedures()">
            <ng-template #header>
              <tr><th>Date</th><th>Procedure</th><th>Indication</th><th>Outcome</th><th>Complications</th></tr>
            </ng-template>
            <ng-template #body let-procedure>
              <tr>
                <td>{{ procedure.performedAt | slice: 0 : 10 }}</td>
                <td>{{ procedure.procedureName }}</td>
                <td>{{ procedure.indication ?? '—' }}</td>
                <td>{{ procedure.outcome ?? '—' }}</td>
                <td>{{ procedure.complications ?? '—' }}</td>
              </tr>
            </ng-template>
          </p-table>
        }
      </section>
    </div>
  `,
})
export class ProceduresTabComponent implements OnInit {
  @Input({ required: true }) patientId!: string;

  private readonly procedureService = inject(ProcedureService);
  private readonly toastService = inject(ToastService);
  private readonly formBuilder = inject(FormBuilder);

  protected readonly procedures = signal<ProcedureRecord[]>([]);
  protected readonly loading = signal(false);
  protected readonly recording = signal(false);

  protected readonly outcomeOptions = PROCEDURE_OUTCOME_OPTIONS;
  protected readonly procedureSource: ClinicalLookupSource = { kind: 'procedures' };
  protected readonly diagnosisSource: ClinicalLookupSource = { kind: 'diagnoses' };
  protected readonly procedureItem = signal<ClinicalLookupItem | null>(null);
  protected readonly indicationItem = signal<ClinicalLookupItem | null>(null);

  protected readonly form = this.formBuilder.nonNullable.group({
    procedureName: [''],
    performedAt: [new Date().toISOString().slice(0, 16)],
    indication: [''],
    location: [''],
    assistants: [''],
    findings: [''],
    complications: [''],
    outcome: [null as ProcedureOutcome | null],
    materialsUsed: [''],
    notes: [''],
  });

  ngOnInit(): void {
    this.load();
  }

  protected canRecord(): boolean {
    return this.procedureItem() !== null || this.form.getRawValue().procedureName.trim().length > 0;
  }

  protected record(): void {
    if (!this.canRecord()) {
      return;
    }

    const value = this.form.getRawValue();
    this.recording.set(true);

    this.procedureService
      .record({
        patientId: this.patientId,
        procedureName: this.procedureItem() ? null : value.procedureName,
        performedAt: new Date(value.performedAt).toISOString(),
        procedureDefinitionId: this.procedureItem()?.id ?? null,
        indicationDiagnosisId: this.indicationItem()?.id ?? null,
        indication: this.indicationItem() ? null : (value.indication || null),
        location: value.location || null,
        assistants: value.assistants || null,
        findings: value.findings || null,
        complications: value.complications || null,
        outcome: value.outcome,
        materialsUsed: value.materialsUsed || null,
        notes: value.notes || null,
      })
      .subscribe({
        next: () => {
          this.toastService.success('Procedure recorded.');
          this.procedureItem.set(null);
          this.indicationItem.set(null);
          this.form.reset({
            procedureName: '', performedAt: new Date().toISOString().slice(0, 16), indication: '', location: '',
            assistants: '', findings: '', complications: '', outcome: null, materialsUsed: '', notes: '',
          });
          this.recording.set(false);
          this.load();
        },
        error: () => {
          this.toastService.error('Failed to record procedure.');
          this.recording.set(false);
        },
      });
  }

  private load(): void {
    this.loading.set(true);

    this.procedureService.listForPatient(this.patientId).subscribe({
      next: (procedures) => {
        this.procedures.set(procedures);
        this.loading.set(false);
      },
      error: () => {
        this.toastService.error('Failed to load procedures.');
        this.loading.set(false);
      },
    });
  }
}
