import { TranslatePipe } from '@ngx-translate/core';
import { ChangeDetectionStrategy, Component, Input, OnInit, computed, inject, signal } from '@angular/core';
import { SlicePipe } from '@angular/common';
import { FormBuilder, ReactiveFormsModule, Validators } from '@angular/forms';
import { InputNumberModule } from 'primeng/inputnumber';
import { ButtonComponent, InputComponent, PermissionService, ToastService } from '@greenland/his-shared';
import { TableModule } from 'primeng/table';
import { Assessment } from '../../assessments/assessment.models';
import { AssessmentService } from '../../assessments/assessment.service';

import { ClinicalLookupComponent } from '../../clinical-reference/clinical-lookup.component';
import { ClinicalLookupItem, ClinicalLookupSource } from '../../clinical-reference/clinical-reference.service';
import { SectionCardComponent } from '../../shared/section-card.component';
import { EmptyStateComponent } from '../../shared/empty-state.component';

@Component({
  selector: 'his-emr-assessments-tab',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [TranslatePipe, ReactiveFormsModule, ButtonComponent, InputComponent, SlicePipe, InputNumberModule, TableModule, ClinicalLookupComponent, SectionCardComponent, EmptyStateComponent],
  template: `
    <div class="assessments-tab">
      <his-emr-section [heading]="'emr.s.clinicalAssessments' | translate" [count]="loading() ? null : assessments().length">
        @if (canWrite()) {
          <gl-button section-actions variant="secondary" (pressed)="formOpen.set(!formOpen())">
            {{ formOpen() ? ('emr.s.cancel' | translate) : ('emr.s.recordAssessment2' | translate) }}
          </gl-button>
        }

        @if (formOpen()) {
        <form class="assessments-tab__inline-form" [formGroup]="form" (ngSubmit)="record()">
          <his-emr-clinical-lookup [source]="assessmentTypeSource" [label]="'emr.s.assessmentType' | translate" [required]="true"
            [item]="assessmentTypeItem()" (itemChange)="assessmentTypeItem.set($event)" />
          @if (!assessmentTypeItem()) {
            <gl-input [label]="'emr.s.assessmentTypeOtherFreeText' | translate" formControlName="assessmentType" />
          }

          <label class="assessments-tab__field" for="assessments-tab-score">
            {{ 'emr.s.score' | translate }}
            <p-inputnumber inputId="assessments-tab-score" formControlName="score" [minFractionDigits]="0" [maxFractionDigits]="2" />
          </label>

          <gl-input [label]="'emr.s.interpretationEGHighRisk' | translate" formControlName="interpretation" />
          <gl-input [label]="'emr.s.findings' | translate" formControlName="findings" />
          <gl-input [label]="'emr.s.notes' | translate" formControlName="notes" />

          <gl-button [loading]="recording()" [disabled]="!canRecord()" (pressed)="record()">{{ 'emr.s.recordAssessment' | translate }}</gl-button>
        </form>
        }

        @if (loading() && assessments().length === 0) {
          <p class="assessments-tab__meta">{{ 'emr.s.loadingAssessments' | translate }}</p>
        } @else if (assessments().length === 0) {
          <his-emr-empty
            [message]="'emr.s.noAssessmentsRecorded' | translate"
            [hint]="'emr.s.riskScoresSuchAsFallsPressureInjuryAndEarlyW' | translate"
            [actionLabel]="canWrite() && !formOpen() ? ('emr.s.recordAssessment2' | translate) : null"
            (action)="formOpen.set(true)"
          />
        } @else {
          <p-table [value]="assessments()" styleClass="gl-dense">
            <ng-template #header>
              <tr>
                <th>{{ 'emr.s.date' | translate }}</th>
                <th>{{ 'emr.s.assessment' | translate }}</th>
                <th>{{ 'emr.s.score' | translate }}</th>
                <th>{{ 'emr.s.interpretation' | translate }}</th>
                <th>{{ 'emr.s.findings' | translate }}</th>
              </tr>
            </ng-template>
            <ng-template #body let-assessment>
              <tr>
                <td>{{ assessment.assessedAt | slice: 0 : 10 }}</td>
                <td class="assessments-tab__name">{{ assessment.assessmentType }}</td>
                <td class="gl-numeric">{{ assessment.score ?? '—' }}</td>
                <td>{{ assessment.interpretation ?? '—' }}</td>
                <td>{{ assessment.findings }}</td>
              </tr>
            </ng-template>
          </p-table>
          @if (hasMore()) {
            <gl-button variant="secondary" [loading]="loading()" (pressed)="loadMore()">{{ 'emr.s.loadOlderAssessments' | translate }}</gl-button>
          }
        }
      </his-emr-section>
    </div>
  `,
})
export class AssessmentsTabComponent implements OnInit {
  @Input({ required: true }) patientId!: string;

  private readonly assessmentService = inject(AssessmentService);
  private readonly toastService = inject(ToastService);
  private readonly permissionService = inject(PermissionService);
  private readonly formBuilder = inject(FormBuilder);

  protected readonly assessments = signal<Assessment[]>([]);
  protected readonly loading = signal(false);
  protected readonly formOpen = signal(false);
  protected readonly canWrite = computed(() => this.permissionService.hasPermission('emr:assessments:write'));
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
