import { TranslatePipe, TranslateService } from '@ngx-translate/core';
import { ChangeDetectionStrategy, Component, Input, OnInit, computed, inject, signal } from '@angular/core';
import { ButtonComponent, PermissionService, ToastService } from '@greenland/his-shared';
import { TableModule } from 'primeng/table';
import type { FieldDefinition, FormDefinition } from '@greenland/forms';
import { DynamicFormComponent, FieldRegistryService, buildFormGroup, registerDefaultFields, trackFormInstanceState } from '@greenland/forms';
import { Assessment } from '../../assessments/assessment.models';
import { AssessmentService } from '../../assessments/assessment.service';

import { ClinicalLookupComponent } from '../../clinical-reference/clinical-lookup.component';
import { ClinicalLookupItem, ClinicalLookupSource } from '../../clinical-reference/clinical-reference.service';
import { SectionCardComponent } from '../../shared/section-card.component';
import { EmptyStateComponent } from '../../shared/empty-state.component';
import { EmrWhenPipe } from '../../shared/local-time';

@Component({
  selector: 'his-emr-assessments-tab',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [EmrWhenPipe, TranslatePipe, DynamicFormComponent, ButtonComponent, TableModule, ClinicalLookupComponent, SectionCardComponent, EmptyStateComponent],
  template: `
    <div class="assessments-tab">
      <his-emr-section [heading]="'emr.s.clinicalAssessments' | translate" [count]="loading() ? null : assessments().length">
        @if (canWrite()) {
          <gl-button section-actions variant="secondary" (pressed)="formOpen() ? closeForm() : formOpen.set(true)">
            {{ formOpen() ? ('emr.s.cancel' | translate) : ('emr.s.recordAssessment2' | translate) }}
          </gl-button>
        }

        @if (formOpen()) {
        @if (correcting(); as original) {
          <div class="assessments-tab__correcting">
            <p class="assessments-tab__correcting-title">
              {{ 'emr.s.correctingAssessment' | translate: { type: original.assessmentType, date: (original.assessedAt | emrWhen: 'date') } }}
            </p>
            <p class="assessments-tab__meta">{{ 'emr.s.correctionHint' | translate }}</p>
            <his-emr-clinical-lookup
              [source]="eieReasonSource"
                [placeholder]="'emr.s.typeToSearch' | translate"
              [label]="'emr.s.correctionReason' | translate"
              [required]="true"
              [item]="reason()"
              (itemChange)="reason.set($event)"
            />
          </div>
        }
        <form class="assessments-tab__inline-form" (ngSubmit)="submit()">
          @if (!correcting()) {
            <his-emr-clinical-lookup [source]="assessmentTypeSource" [label]="'emr.s.assessmentType' | translate" [required]="true"
              [item]="assessmentTypeItem()" (itemChange)="assessmentTypeItem.set($event)" />
          }

          <pf-dynamic-form [definition]="formDefinition()" [form]="form" />

          @if (correcting()) {
            <gl-button variant="secondary" (pressed)="closeForm()">{{ 'emr.s.cancel' | translate }}</gl-button>
            <gl-button [loading]="recording()" [disabled]="form.invalid || !reason()" (pressed)="submit()">{{ 'emr.s.saveCorrection' | translate }}</gl-button>
          } @else {
            <gl-button [loading]="recording()" [disabled]="!canRecord()" (pressed)="submit()">{{ 'emr.s.recordAssessment' | translate }}</gl-button>
          }
        </form>
        }

        @if (withdrawing(); as assessment) {
          <div class="assessments-tab__withdraw">
            <p class="assessments-tab__correcting-title">
              {{ 'emr.s.withdrawAssessment' | translate: { type: assessment.assessmentType, date: (assessment.assessedAt | emrWhen: 'date') } }}
            </p>
            <p class="assessments-tab__meta">{{ 'emr.s.withdrawHint' | translate }}</p>
            <his-emr-clinical-lookup
              [source]="eieReasonSource"
                [placeholder]="'emr.s.typeToSearch' | translate"
              [label]="'emr.s.correctionReason' | translate"
              [required]="true"
              [item]="reason()"
              (itemChange)="reason.set($event)"
            />
            <div class="assessments-tab__withdraw-actions">
              <gl-button variant="secondary" (pressed)="withdrawing.set(null)">{{ 'emr.s.cancel' | translate }}</gl-button>
              <gl-button variant="danger" [loading]="recording()" [disabled]="!reason()" (pressed)="confirmWithdraw(assessment)">
                {{ 'emr.s.enteredInErrorAction' | translate }}
              </gl-button>
            </div>
          </div>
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
                @if (canWrite()) {
                  <th><span class="vitals-tab__sr">{{ 'emr.s.actions' | translate }}</span></th>
                }
              </tr>
            </ng-template>
            <ng-template #body let-assessment>
              <tr [class.assessments-tab__row--withdrawn]="!!assessment.enteredInErrorAt">
                <td>
                  {{ assessment.assessedAt | emrWhen: 'date' }}
                  @if (assessment.enteredInErrorAt) {
                    <span class="assessments-tab__tag assessments-tab__tag--withdrawn">{{ 'emr.s.enteredInError' | translate }}</span>
                    <span class="vitals-tab__reason">{{ assessment.enteredInErrorReason }}</span>
                  } @else if (assessment.correctsAssessmentId) {
                    <span class="assessments-tab__tag">{{ 'emr.s.correctedReading' | translate }}</span>
                  }
                </td>
                <td class="assessments-tab__name">{{ assessment.assessmentType }}</td>
                <td class="gl-numeric"><span class="assessments-tab__result">{{ assessment.score ?? '—' }}</span></td>
                <td><span class="assessments-tab__result">{{ assessment.interpretation ?? '—' }}</span></td>
                <td><span class="assessments-tab__result">{{ assessment.findings }}</span></td>
                @if (canWrite()) {
                  <td>
                    @if (!assessment.enteredInErrorAt) {
                      <span class="assessments-tab__row-actions">
                        <gl-button variant="secondary" (pressed)="startCorrection(assessment)">{{ 'emr.s.correct' | translate }}</gl-button>
                        <gl-button variant="secondary" (pressed)="startWithdraw(assessment)">{{ 'emr.s.enteredInErrorAction' | translate }}</gl-button>
                      </span>
                    }
                  </td>
                }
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
  private readonly translate = inject(TranslateService);

  protected readonly assessments = signal<Assessment[]>([]);
  protected readonly loading = signal(false);
  protected readonly formOpen = signal(false);
  protected readonly canWrite = computed(() => this.permissionService.hasPermission('emr:assessments:write'));
  protected readonly recording = signal(false);
  protected readonly hasMore = signal(false);
  protected readonly assessmentTypeSource: ClinicalLookupSource = { kind: 'catalog', catalog: 'assessment-type' };
  protected readonly assessmentTypeItem = signal<ClinicalLookupItem | null>(null);

  protected readonly correcting = signal<Assessment | null>(null);
  protected readonly withdrawing = signal<Assessment | null>(null);
  protected readonly reason = signal<ClinicalLookupItem | null>(null);
  protected readonly eieReasonSource: ClinicalLookupSource = { kind: 'catalog', catalog: 'reason-entered-in-error' };

  private nextCursor: string | null = null;

  private static readonly FORM_FIELDS: readonly FieldDefinition[] = [
    { key: 'assessmentType', fieldType: 'text' },
    { key: 'score', fieldType: 'number' },
    { key: 'interpretation', fieldType: 'text' },
    { key: 'findings', fieldType: 'text', required: true },
    { key: 'notes', fieldType: 'text' },
  ];

  protected readonly form = buildFormGroup({ id: 'assessment', fields: AssessmentsTabComponent.FORM_FIELDS }, { assessmentType: '' });
  protected readonly formState = trackFormInstanceState(this.form);

  protected readonly formDefinition = computed<FormDefinition>(() => {
    this.translate.currentLang();

    const fieldsByKey: Record<string, FieldDefinition> = {
      assessmentType: { ...AssessmentsTabComponent.FORM_FIELDS[0], label: this.translate.instant('emr.s.assessmentTypeOtherFreeText') },
      score: { ...AssessmentsTabComponent.FORM_FIELDS[1], label: this.translate.instant('emr.s.score') },
      interpretation: { ...AssessmentsTabComponent.FORM_FIELDS[2], label: this.translate.instant('emr.s.interpretationEGHighRisk') },
      findings: { ...AssessmentsTabComponent.FORM_FIELDS[3], label: this.translate.instant('emr.s.findings') },
      notes: { ...AssessmentsTabComponent.FORM_FIELDS[4], label: this.translate.instant('emr.s.notes') },
    };

    const keys =
      !this.correcting() && !this.assessmentTypeItem()
        ? ['assessmentType', 'score', 'interpretation', 'findings', 'notes']
        : ['score', 'interpretation', 'findings', 'notes'];

    return { id: 'assessment', fields: keys.map((key) => fieldsByKey[key]) };
  });

  constructor() {
    registerDefaultFields(inject(FieldRegistryService));
  }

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

  protected startCorrection(assessment: Assessment): void {
    this.withdrawing.set(null);
    this.reason.set(null);
    this.form.reset({
      assessmentType: assessment.assessmentType,
      score: assessment.score,
      interpretation: assessment.interpretation ?? '',
      findings: assessment.findings,
      notes: assessment.notes ?? '',
    });
    this.correcting.set(assessment);
    this.formOpen.set(true);
  }

  protected closeForm(): void {
    this.formOpen.set(false);
    if (this.correcting()) {
      this.correcting.set(null);
      this.form.reset({ assessmentType: '', score: null, interpretation: '', findings: '', notes: '' });
    }
  }

  protected startWithdraw(assessment: Assessment): void {
    this.closeForm();
    this.reason.set(null);
    this.withdrawing.set(assessment);
  }

  protected confirmWithdraw(assessment: Assessment): void {
    const reason = this.reason();
    if (!reason) {
      return;
    }
    this.recording.set(true);
    this.assessmentService.markEnteredInError(assessment.id, reason.id).subscribe({
      next: () => {
        this.toastService.success(this.translate.instant('emr.s.assessmentWithdrawn'));
        this.recording.set(false);
        this.withdrawing.set(null);
        this.load(true);
      },
      error: (error: { message?: string }) => {
        this.toastService.error(error?.message || this.translate.instant('emr.s.actionFailed'));
        this.recording.set(false);
      },
    });
  }

  protected submit(): void {
    const original = this.correcting();
    if (!original) {
      this.record();
      return;
    }
    const reason = this.reason();
    if (!reason || this.form.invalid) {
      return;
    }
    const value = this.form.getRawValue();
    this.recording.set(true);
    this.assessmentService
      .correct(original.id, {
        reasonItemId: reason.id,
        score: value.score,
        interpretation: value.interpretation || null,
        findings: value.findings,
        notes: value.notes || null,
      })
      .subscribe({
        next: () => {
          this.toastService.success(this.translate.instant('emr.s.assessmentCorrected'));
          this.recording.set(false);
          this.closeForm();
          this.load(true);
        },
        error: (error: { message?: string }) => {
          this.toastService.error(error?.message || this.translate.instant('emr.s.actionFailed'));
          this.recording.set(false);
        },
      });
  }

  private record(): void {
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
