import { ChangeDetectionStrategy, Component, Input, OnInit, inject, signal } from '@angular/core';
import { FormBuilder, ReactiveFormsModule, Validators } from '@angular/forms';
import { SelectModule } from 'primeng/select';
import { InputTextModule } from 'primeng/inputtext';
import { TableModule } from 'primeng/table';
import { ButtonComponent, InputComponent, ToastService } from '@greenland/his-shared';
import {
  PROBLEM_CERTAINTY_OPTIONS,
  PROBLEM_CHRONICITY_OPTIONS,
  Problem,
  ProblemCertainty,
  ProblemChronicity,
  ProblemStatus,
} from '../../problems/problem.models';
import { ProblemService } from '../../problems/problem.service';
import { ClinicalLookupComponent } from '../../clinical-reference/clinical-lookup.component';
import { ClinicalLookupItem, ClinicalLookupSource } from '../../clinical-reference/clinical-reference.service';

@Component({
  selector: 'his-emr-problems-tab',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [InputTextModule, ReactiveFormsModule, ButtonComponent, InputComponent, SelectModule, TableModule, ClinicalLookupComponent],
  template: `
    <div class="problems-tab">
      <section class="problems-tab__form">
        <h2>Add Problem</h2>
        <form [formGroup]="form" (ngSubmit)="addProblem()">
          <his-emr-clinical-lookup [source]="diagnosisSource" label="Problem (ICD diagnosis)" [required]="true"
            [item]="diagnosisItem()" (itemChange)="diagnosisItem.set($event)" />
          @if (!diagnosisItem()) {
            <gl-input label="Description (other — not in catalog)" formControlName="description" />
          }

          <label class="problems-tab__field" for="problems-tab-chronicity">
            Chronicity
            <p-select inputId="problems-tab-chronicity" formControlName="chronicity" [options]="chronicityOptions" />
          </label>

          <label class="problems-tab__field" for="problems-tab-certainty">
            Certainty
            <p-select inputId="problems-tab-certainty" formControlName="certainty" [options]="certaintyOptions" />
          </label>

          <label class="problems-tab__field">
            Onset Date
            <input pInputText type="date" formControlName="onsetDate" />
          </label>

          <gl-input label="Notes" formControlName="notes" />
          <gl-button [loading]="adding()" [disabled]="!canAdd()" (pressed)="addProblem()">Add Problem</gl-button>
        </form>
      </section>

      <section>
        <h2>Problem List</h2>
        @if (loading()) {
          <p>Loading...</p>
        } @else if (problems().length === 0) {
          <p class="problems-tab__empty">No problems recorded.</p>
        } @else {
          <p-table [value]="problems()">
            <ng-template #header>
              <tr><th>Description</th><th>Chronicity</th><th>Status</th><th>Onset</th><th>Actions</th></tr>
            </ng-template>
            <ng-template #body let-problem>
              <tr>
                <td>{{ problem.description }}</td>
                <td>{{ problem.chronicity }}</td>
                <td>{{ problem.status }}</td>
                <td>{{ problem.onsetDate || '—' }}</td>
                <td>
                  @if (problem.status === 'Active') {
                    <gl-button variant="secondary" (pressed)="resolve(problem)">Resolve</gl-button>
                  }
                </td>
              </tr>
            </ng-template>
          </p-table>
        }
      </section>
    </div>
  `,
})
export class ProblemsTabComponent implements OnInit {
  @Input({ required: true }) patientId!: string;

  private readonly problemService = inject(ProblemService);
  private readonly toastService = inject(ToastService);
  private readonly formBuilder = inject(FormBuilder);

  protected readonly problems = signal<Problem[]>([]);
  protected readonly loading = signal(false);
  protected readonly adding = signal(false);

  protected readonly chronicityOptions = PROBLEM_CHRONICITY_OPTIONS;
  protected readonly certaintyOptions = PROBLEM_CERTAINTY_OPTIONS;

  protected readonly diagnosisSource: ClinicalLookupSource = { kind: 'diagnoses' };
  protected readonly diagnosisItem = signal<ClinicalLookupItem | null>(null);

  protected readonly form = this.formBuilder.nonNullable.group({
    description: [''],
    chronicity: ['Acute' as ProblemChronicity, Validators.required],
    certainty: ['Confirmed' as ProblemCertainty, Validators.required],
    onsetDate: [''],
    notes: [''],
  });

  ngOnInit(): void {
    this.load();
  }

  protected canAdd(): boolean {
    const hasProblem = this.diagnosisItem() !== null || this.form.getRawValue().description.trim().length > 0;
    return this.form.valid && hasProblem;
  }

  protected addProblem(): void {
    if (!this.canAdd()) {
      return;
    }

    const value = this.form.getRawValue();
    this.adding.set(true);

    this.problemService
      .add({
        patientId: this.patientId,
        description: this.diagnosisItem() ? null : value.description,
        diagnosisDefinitionId: this.diagnosisItem()?.id ?? null,
        chronicity: value.chronicity,
        certainty: value.certainty,
        encounterId: null,
        codeSystem: null,
        code: null,
        codeDisplay: null,
        onsetDate: value.onsetDate || null,
        notes: value.notes || null,
      })
      .subscribe({
        next: () => {
          this.toastService.success('Problem added.');
          this.diagnosisItem.set(null);
          this.form.reset({ description: '', chronicity: 'Acute', certainty: 'Confirmed', onsetDate: '', notes: '' });
          this.adding.set(false);
          this.load();
        },
        error: () => {
          this.toastService.error('Failed to add problem.');
          this.adding.set(false);
        },
      });
  }

  protected resolve(problem: Problem): void {
    const resolvedDate = new Date().toISOString().slice(0, 10);
    const status: ProblemStatus = 'Resolved';

    this.problemService.updateStatus(problem.id, status, resolvedDate).subscribe({
      next: () => {
        this.toastService.success('Problem marked resolved.');
        this.load();
      },
      error: () => this.toastService.error('Failed to update problem status.'),
    });
  }

  private load(): void {
    this.loading.set(true);

    this.problemService.listForPatient(this.patientId).subscribe({
      next: (problems) => {
        this.problems.set(problems);
        this.loading.set(false);
      },
      error: () => {
        this.toastService.error('Failed to load problems.');
        this.loading.set(false);
      },
    });
  }
}
