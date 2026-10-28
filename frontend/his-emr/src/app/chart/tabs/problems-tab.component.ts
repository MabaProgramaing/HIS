import { TranslatePipe, TranslateService } from '@ngx-translate/core';
import { ChangeDetectionStrategy, Component, Input, OnInit, computed, inject, signal } from '@angular/core';
import { ButtonComponent, PermissionService, ToastService, localDateKey } from '@greenland/his-shared';
import { TableModule } from 'primeng/table';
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
import { SectionCardComponent } from '../../shared/section-card.component';
import { StatusBadgeComponent } from '../../shared/status-badge.component';
import { EmptyStateComponent } from '../../shared/empty-state.component';
import { EmrEnumPipe, enumLabel } from '../../shared/enum-label';
import type { FieldDefinition, FormDefinition } from '@greenland/forms';
import { DynamicFormComponent, FieldRegistryService, buildFormGroup, registerDefaultFields, trackFormInstanceState } from '@greenland/forms';

/**
 * Screen 07 -- the problem list. Split into what is being treated now and what has been closed,
 * because a fifteen-line undifferentiated list is how resolved problems get treated twice
 * (spec §16, §79). The problem itself is always chosen from the diagnosis catalog; free text is
 * the documented fallback for problems the catalog does not carry.
 */
@Component({
  selector: 'his-emr-problems-tab',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [EmrEnumPipe, TranslatePipe,
    DynamicFormComponent,
    ButtonComponent,
    TableModule,
    ClinicalLookupComponent,
    SectionCardComponent,
    StatusBadgeComponent,
    EmptyStateComponent,
  ],
  template: `
    <div class="problems-tab">
      <his-emr-section [heading]="'emr.s.activeProblems2' | translate" [count]="loading() ? null : activeProblems().length">
        @if (canWrite()) {
          <gl-button section-actions variant="secondary" (pressed)="formOpen.set(!formOpen())">
            {{ formOpen() ? ('emr.s.cancel' | translate) : ('emr.s.addProblem2' | translate) }}
          </gl-button>
        }

        @if (formOpen()) {
          <form class="problems-tab__inline-form" (ngSubmit)="addProblem()">
            <his-emr-clinical-lookup
              [source]="diagnosisSource"
              [label]="'emr.s.problemIcdDiagnosis' | translate"
              [required]="true"
              [item]="diagnosisItem()"
              (itemChange)="diagnosisItem.set($event)"
            />

            <pf-dynamic-form [definition]="formDefinition()" [form]="form" />

            <gl-button [loading]="adding()" [disabled]="!canAdd()" (pressed)="addProblem()">{{ 'emr.s.addProblem' | translate }}</gl-button>
          </form>
        }

        @if (loading()) {
          <p class="problems-tab__meta">{{ 'emr.s.loadingProblemList' | translate }}</p>
        } @else if (activeProblems().length === 0) {
          <his-emr-empty
            [message]="'emr.s.noActiveProblemsRecorded' | translate"
            [hint]="'emr.s.theProblemListIsWhatCarriesAPatientSOngoingC' | translate"
            [actionLabel]="canWrite() && !formOpen() ? ('emr.s.addProblem2' | translate) : null"
            (action)="formOpen.set(true)"
          />
        } @else {
          <p-table [value]="activeProblems()" styleClass="gl-dense">
            <ng-template #header>
              <tr>
                <th>{{ 'emr.s.problem' | translate }}</th>
                <th>{{ 'emr.s.code' | translate }}</th>
                <th>{{ 'emr.s.chronicity' | translate }}</th>
                <th>{{ 'emr.s.certainty' | translate }}</th>
                <th>{{ 'emr.s.status' | translate }}</th>
                <th>{{ 'emr.s.onset' | translate }}</th>
                <th class="problems-tab__actions-col">{{ 'emr.s.actions' | translate }}</th>
              </tr>
            </ng-template>
            <ng-template #body let-problem>
              <tr>
                <td class="problems-tab__description">{{ problem.description }}</td>
                <td class="problems-tab__code">{{ problem.code || '—' }}</td>
                <td>{{ problem.chronicity | emrEnum }}</td>
                <td>{{ problem.certainty | emrEnum }}</td>
                <td><his-emr-status-badge [value]="problem.status" /></td>
                <td>{{ problem.onsetDate || '—' }}</td>
                <td class="problems-tab__actions-col">
                  @if (canWrite()) {
                    <gl-button variant="secondary" (pressed)="changeStatus(problem, 'Resolved')">{{ 'emr.s.resolve' | translate }}</gl-button>
                    <gl-button variant="secondary" (pressed)="changeStatus(problem, 'Remission')">{{ 'emr.s.remission' | translate }}</gl-button>
                    <gl-button variant="secondary" (pressed)="changeStatus(problem, 'Inactive')">{{ 'emr.s.inactivate' | translate }}</gl-button>
                  }
                </td>
              </tr>
            </ng-template>
          </p-table>
        }
      </his-emr-section>

      @if (closedProblems().length > 0) {
        <his-emr-section [heading]="'emr.s.resolvedInactiveProblems' | translate" [count]="closedProblems().length">
          <gl-button section-actions variant="secondary" (pressed)="showClosed.set(!showClosed())">
            {{ showClosed() ? ('emr.s.hide' | translate) : ('emr.s.show' | translate) }}
          </gl-button>
          @if (showClosed()) {
            <p-table [value]="closedProblems()" styleClass="gl-dense">
              <ng-template #header>
                <tr>
                  <th>{{ 'emr.s.problem' | translate }}</th>
                  <th>{{ 'emr.s.code' | translate }}</th>
                  <th>{{ 'emr.s.status' | translate }}</th>
                  <th>{{ 'emr.s.onset' | translate }}</th>
                  <th>{{ 'emr.s.resolved' | translate }}</th>
                  <th class="problems-tab__actions-col">{{ 'emr.s.actions' | translate }}</th>
                </tr>
              </ng-template>
              <ng-template #body let-problem>
                <tr class="gl-row--inactive">
                  <td>{{ problem.description }}</td>
                  <td class="problems-tab__code">{{ problem.code || '—' }}</td>
                  <td><his-emr-status-badge [value]="problem.status" /></td>
                  <td>{{ problem.onsetDate || '—' }}</td>
                  <td>{{ problem.resolvedDate || '—' }}</td>
                  <td class="problems-tab__actions-col">
                    @if (canWrite()) {
                      <gl-button variant="secondary" (pressed)="changeStatus(problem, 'Recurrence')">{{ 'emr.s.recurrence' | translate }}</gl-button>
                      <gl-button variant="secondary" (pressed)="changeStatus(problem, 'Active')">{{ 'emr.s.reactivate' | translate }}</gl-button>
                    }
                  </td>
                </tr>
              </ng-template>
            </p-table>
          }
        </his-emr-section>
      }
    </div>
  `,
})
export class ProblemsTabComponent implements OnInit {
  @Input({ required: true }) patientId!: string;

  private readonly problemService = inject(ProblemService);
  private readonly toastService = inject(ToastService);
  private readonly permissionService = inject(PermissionService);
  private readonly translate = inject(TranslateService);

  protected readonly problems = signal<Problem[]>([]);
  protected readonly loading = signal(false);
  protected readonly adding = signal(false);
  protected readonly formOpen = signal(false);
  protected readonly showClosed = signal(false);

  protected readonly canWrite = computed(() => this.permissionService.hasPermission('emr:problems:write'));

  protected readonly activeProblems = computed(() =>
    this.problems().filter((problem) => ACTIVE_PROBLEM_STATUSES.has(problem.status)),
  );

  protected readonly closedProblems = computed(() =>
    this.problems().filter((problem) => !ACTIVE_PROBLEM_STATUSES.has(problem.status)),
  );

  protected readonly chronicityOptions = PROBLEM_CHRONICITY_OPTIONS;
  protected readonly certaintyOptions = PROBLEM_CERTAINTY_OPTIONS;
  protected readonly chronicityFieldOptions = computed(() => {
    this.translate.currentLang();
    return this.chronicityOptions.map((value) => ({ id: value, label: enumLabel(this.translate, value) }));
  });
  protected readonly certaintyFieldOptions = computed(() => {
    this.translate.currentLang();
    return this.certaintyOptions.map((value) => ({ id: value, label: enumLabel(this.translate, value) }));
  });

  protected readonly diagnosisSource: ClinicalLookupSource = { kind: 'diagnoses' };
  protected readonly diagnosisItem = signal<ClinicalLookupItem | null>(null);

  private static readonly FORM_FIELDS: readonly FieldDefinition[] = [
    { key: 'description', fieldType: 'text' },
    { key: 'chronicity', fieldType: 'select', required: true },
    { key: 'certainty', fieldType: 'select', required: true },
    { key: 'onsetDate', fieldType: 'date' },
    { key: 'notes', fieldType: 'text' },
  ];

  protected readonly form = buildFormGroup(
    { id: 'problem-add', fields: ProblemsTabComponent.FORM_FIELDS },
    { description: '', chronicity: 'Acute' as ProblemChronicity, certainty: 'Confirmed' as ProblemCertainty },
  );
  protected readonly formState = trackFormInstanceState(this.form);

  protected readonly formDefinition = computed<FormDefinition>(() => {
    this.translate.currentLang();

    const fieldsByKey: Record<string, FieldDefinition> = {
      description: { ...ProblemsTabComponent.FORM_FIELDS[0], label: this.translate.instant('emr.s.descriptionOtherNotInCatalog') },
      chronicity: { ...ProblemsTabComponent.FORM_FIELDS[1], label: this.translate.instant('emr.s.chronicity'), props: { options: this.chronicityFieldOptions() } },
      certainty: { ...ProblemsTabComponent.FORM_FIELDS[2], label: this.translate.instant('emr.s.certainty'), props: { options: this.certaintyFieldOptions() } },
      onsetDate: { ...ProblemsTabComponent.FORM_FIELDS[3], label: this.translate.instant('emr.s.onsetDate') },
      notes: { ...ProblemsTabComponent.FORM_FIELDS[4], label: this.translate.instant('emr.s.notes') },
    };

    const keys = this.diagnosisItem() ? ['chronicity', 'certainty', 'onsetDate', 'notes'] : ['description', 'chronicity', 'certainty', 'onsetDate', 'notes'];

    return { id: 'problem-add', fields: keys.map((key) => fieldsByKey[key]) };
  });

  constructor() {
    registerDefaultFields(inject(FieldRegistryService));
  }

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
          this.formOpen.set(false);
          this.load();
        },
        error: () => {
          this.toastService.error('Failed to add the problem. Nothing was saved — check the details and try again.');
          this.adding.set(false);
        },
      });
  }

  protected changeStatus(problem: Problem, status: ProblemStatus): void {
    const resolvedDate = status === 'Resolved' ? localDateKey() : null;

    this.problemService.updateStatus(problem.id, status, resolvedDate).subscribe({
      next: () => {
        this.toastService.success(`Problem marked ${status.toLowerCase()}.`);
        this.load();
      },
      error: () => this.toastService.error('Failed to update the problem status. No change was saved.'),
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
        this.toastService.error('Failed to load the problem list.');
        this.loading.set(false);
      },
    });
  }
}

const ACTIVE_PROBLEM_STATUSES = new Set<ProblemStatus>(['Active', 'Recurrence', 'Unknown']);
