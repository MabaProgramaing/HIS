import { ChangeDetectionStrategy, Component, Input, OnInit, inject, signal } from '@angular/core';
import { SlicePipe } from '@angular/common';
import { FormBuilder, ReactiveFormsModule, Validators } from '@angular/forms';
import { InputNumberModule } from 'primeng/inputnumber';
import { ButtonComponent, InputComponent, ToastService } from '@greenland/his-shared';
import { TableModule } from 'primeng/table';
import { Assessment } from '../../assessments/assessment.models';
import { AssessmentService } from '../../assessments/assessment.service';

import { ClinicalLookupComponent } from '../../clinical-reference/clinical-lookup.component';
import { ClinicalLookupItem, ClinicalLookupSource } from '../../clinical-reference/clinical-reference.service';

@Component({
  selector: 'his-emr-assessments-tab',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [ReactiveFormsModule, ButtonComponent, InputComponent, SlicePipe, InputNumberModule, TableModule, ClinicalLookupComponent],
  template: `
    <div class="assessments-tab">
      <section class="assessments-tab__form">
        <h2>Record Assessment</h2>
        <form [formGroup]="form" (ngSubmit)="record()">
          <his-emr-clinical-lookup [source]="assessmentTypeSource" label="Assessment Type" [required]="true"
            [item]="assessmentTypeItem()" (itemChange)="assessmentTypeItem.set($event)" />
          @if (!assessmentTypeItem()) {
            <gl-input label="Assessment Type (other — free text)" formControlName="assessmentType" />
          }

          <label class="assessments-tab__field" for="assessments-tab-score">
            Score
            <p-inputnumber inputId="assessments-tab-score" formControlName="score" [minFractionDigits]="0" [maxFractionDigits]="2" />
          </label>

          <gl-input label="Interpretation (e.g. High Risk)" formControlName="interpretation" />
          <gl-input label="Findings" formControlName="findings" />
          <gl-input label="Notes" formControlName="notes" />

          <gl-button [loading]="recording()" [disabled]="!canRecord()" (pressed)="record()">Record Assessment</gl-button>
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
  protected readonly assessmentTypeSource: ClinicalLookupSource = { kind: 'catalog', catalog: 'assessment-type' };
  protected readonly assessmentTypeItem = signal<ClinicalLookupItem | null>(null);

  private nextCursor: string | null = null;

  protected readonly form = this.formBuilder.nonNullable.group({
    assessmentType: [''],
    score: [null as number | null],
    interpretation: [''],
    findings: ['', Validators.required],
    notes: [''],
  });

  ngOnInit(): void {
    this.load(true);
  }

  protected loadMore(): void {
    this.load(false);
  }

  protected canRecord(): boolean {
    const hasType = this.assessmentTypeItem() !== null || this.form.getRawValue().assessmentType.trim().length > 0;
    return this.form.valid && hasType;
  }

  protected record(): void {
    if (!this.canRecord()) {
      return;
    }

    const value = this.form.getRawValue();
    this.recording.set(true);

    this.assessmentService
      .record({
        patientId: this.patientId,
        assessmentType: this.assessmentTypeItem() ? null : value.assessmentType,
        assessmentTypeItemId: this.assessmentTypeItem()?.id ?? null,
        findings: value.findings,
        encounterId: null,
        score: value.score,
        interpretation: value.interpretation || null,
        notes: value.notes || null,
      })
      .subscribe({
        next: () => {
          this.toastService.success('Assessment recorded.');
          this.assessmentTypeItem.set(null);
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
