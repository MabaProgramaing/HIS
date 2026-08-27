import { ChangeDetectionStrategy, Component, Input, OnInit, inject, signal } from '@angular/core';
import { SlicePipe } from '@angular/common';
import { FormBuilder, ReactiveFormsModule, Validators } from '@angular/forms';
import { InputNumberModule } from 'primeng/inputnumber';
import { AutoCompleteModule } from 'primeng/autocomplete';
import { ButtonComponent, InputComponent, ToastService } from '@greenland/his-shared';
import { TableModule } from 'primeng/table';
import { Assessment, COMMON_ASSESSMENT_TYPES } from '../../assessments/assessment.models';
import { AssessmentService } from '../../assessments/assessment.service';

@Component({
  selector: 'his-emr-assessments-tab',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [ReactiveFormsModule, ButtonComponent, InputComponent, SlicePipe, InputNumberModule, AutoCompleteModule, TableModule],
  template: `
    <div class="assessments-tab">
      <section class="assessments-tab__form">
        <h2>Record Assessment</h2>
        <form [formGroup]="form" (ngSubmit)="record()">
          <label class="assessments-tab__field" for="assessments-tab-type">
            Assessment Type
            <p-autocomplete inputId="assessments-tab-type" formControlName="assessmentType" [suggestions]="typeSuggestions()" (completeMethod)="onSearchType($event)" [dropdown]="true" />
          </label>

          <label class="assessments-tab__field" for="assessments-tab-score">
            Score
            <p-inputnumber inputId="assessments-tab-score" formControlName="score" [minFractionDigits]="0" [maxFractionDigits]="2" />
          </label>

          <gl-input label="Interpretation (e.g. High Risk)" formControlName="interpretation" />
          <gl-input label="Findings" formControlName="findings" />
          <gl-input label="Notes" formControlName="notes" />

          <gl-button [loading]="recording()" [disabled]="form.invalid" (pressed)="record()">Record Assessment</gl-button>
        </form>
      </section>

      <section>
        <h2>Assessments</h2>
        @if (loading()) {
          <p>Loading...</p>
        } @else if (assessments().length === 0) {
          <p class="assessments-tab__empty">No assessments recorded.</p>
        } @else {
          <p-table [value]="assessments()">
            <ng-template #header>
              <tr><th>Date</th><th>Type</th><th>Score</th><th>Interpretation</th><th>Findings</th></tr>
            </ng-template>
            <ng-template #body let-assessment>
              <tr>
                <td>{{ assessment.assessedAt | slice: 0 : 10 }}</td>
                <td>{{ assessment.assessmentType }}</td>
                <td>{{ assessment.score ?? '—' }}</td>
                <td>{{ assessment.interpretation ?? '—' }}</td>
                <td>{{ assessment.findings }}</td>
              </tr>
            </ng-template>
          </p-table>
          @if (hasMore()) {
            <gl-button variant="secondary" [loading]="loading()" (pressed)="loadMore()">Load more</gl-button>
          }
        }
      </section>
    </div>
  `,
})
export class AssessmentsTabComponent implements OnInit {
  @Input({ required: true }) patientId!: string;

  private readonly assessmentService = inject(AssessmentService);
  private readonly toastService = inject(ToastService);
  private readonly formBuilder = inject(FormBuilder);

  protected readonly assessments = signal<Assessment[]>([]);
  protected readonly loading = signal(false);
  protected readonly recording = signal(false);
  protected readonly hasMore = signal(false);
  protected readonly typeSuggestions = signal<string[]>([]);

  private nextCursor: string | null = null;

  protected readonly form = this.formBuilder.nonNullable.group({
    assessmentType: ['', Validators.required],
    score: [null as number | null],
    interpretation: [''],
    findings: ['', Validators.required],
    notes: [''],
  });

  ngOnInit(): void {
    this.load(true);
  }

  protected onSearchType(event: { query: string }): void {
    const query = event.query.toLowerCase();
    this.typeSuggestions.set(COMMON_ASSESSMENT_TYPES.filter((type) => type.toLowerCase().includes(query)));
  }

  protected loadMore(): void {
    this.load(false);
  }

  protected record(): void {
    if (this.form.invalid) {
      return;
    }

    const value = this.form.getRawValue();
    this.recording.set(true);

    this.assessmentService
      .record({
        patientId: this.patientId,
        assessmentType: value.assessmentType,
        findings: value.findings,
        encounterId: null,
        score: value.score,
        interpretation: value.interpretation || null,
        notes: value.notes || null,
      })
      .subscribe({
        next: () => {
          this.toastService.success('Assessment recorded.');
          this.form.reset({ assessmentType: '', score: null, interpretation: '', findings: '', notes: '' });
          this.recording.set(false);
          this.load(true);
        },
        error: () => {
          this.toastService.error('Failed to record assessment.');
          this.recording.set(false);
        },
      });
  }

  private load(reset: boolean): void {
    if (reset) {
      this.nextCursor = null;
      this.assessments.set([]);
    }

    this.loading.set(true);

    this.assessmentService.listForPatient(this.patientId, this.nextCursor).subscribe({
      next: (page) => {
        this.assessments.update((current) => [...current, ...page.items]);
        this.nextCursor = page.nextCursor;
        this.hasMore.set(page.hasMore);
        this.loading.set(false);
      },
      error: () => {
        this.toastService.error('Failed to load assessments.');
        this.loading.set(false);
      },
    });
  }
}
