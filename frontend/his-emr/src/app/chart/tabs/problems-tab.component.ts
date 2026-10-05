import { TranslatePipe } from '@ngx-translate/core';
import { ChangeDetectionStrategy, Component, Input, OnInit, computed, inject, signal } from '@angular/core';
import { FormBuilder, ReactiveFormsModule, Validators } from '@angular/forms';
import { SelectModule } from 'primeng/select';
import { InputTextModule } from 'primeng/inputtext';
import { TableModule } from 'primeng/table';
import { ButtonComponent, InputComponent, PermissionService, ToastService, localDateKey } from '@greenland/his-shared';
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
import { EmrEnumPipe } from '../../shared/enum-label';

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
    InputTextModule,
    ReactiveFormsModule,
    ButtonComponent,
    InputComponent,
    SelectModule,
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
          <form class="problems-tab__inline-form" [formGroup]="form" (ngSubmit)="addProblem()">
            <his-emr-clinical-lookup
              [source]="diagnosisSource"
              [label]="'emr.s.problemIcdDiagnosis' | translate"
              [required]="true"
              [item]="diagnosisItem()"
              (itemChange)="diagnosisItem.set($event)"
            />
            @if (!diagnosisItem()) {
              <gl-input [label]="'emr.s.descriptionOtherNotInCatalog' | translate" formControlName="description" />
            }

            <label class="problems-tab__field" for="problems-tab-chronicity">
              {{ 'emr.s.chronicity' | translate }}
              <p-select inputId="problems-tab-chronicity" formControlName="chronicity" [options]="chronicityOptions">
                <ng-template #item let-option>{{ option | emrEnum }}</ng-template>
                <ng-template #selectedItem let-option>{{ option | emrEnum }}</ng-template>
              </p-select>
            </label>

            <label class="problems-tab__field" for="problems-tab-certainty">
              {{ 'emr.s.certainty' | translate }}
              <p-select inputId="problems-tab-certainty" formControlName="certainty" [options]="certaintyOptions">
                <ng-template #item let-option>{{ option | emrEnum }}</ng-template>
                <ng-template #selectedItem let-option>{{ option | emrEnum }}</ng-template>
              </p-select>
            </label>

            <label class="problems-tab__field">
              {{ 'emr.s.onsetDate' | translate }}
              <input pInputText type="date" formControlName="onsetDate" />
            </label>

            <gl-input [label]="'emr.s.notes' | translate" formControlName="notes" />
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
  private readonly formBuilder = inject(FormBuilder);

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
