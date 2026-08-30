import { ChangeDetectionStrategy, Component, Input, OnInit, computed, inject, signal } from '@angular/core';
import { FormBuilder, ReactiveFormsModule, Validators } from '@angular/forms';
import { SelectModule } from 'primeng/select';
import { InputTextModule } from 'primeng/inputtext';
import { TableModule } from 'primeng/table';
import { ButtonComponent, InputComponent, PermissionService, ToastService } from '@greenland/his-shared';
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

/**
 * Screen 07 -- the problem list. Split into what is being treated now and what has been closed,
 * because a fifteen-line undifferentiated list is how resolved problems get treated twice
 * (spec §16, §79). The problem itself is always chosen from the diagnosis catalog; free text is
 * the documented fallback for problems the catalog does not carry.
 */
@Component({
  selector: 'his-emr-problems-tab',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [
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
      <his-emr-section heading="Active problems" [count]="loading() ? null : activeProblems().length">
        @if (canWrite()) {
          <gl-button section-actions variant="secondary" (pressed)="formOpen.set(!formOpen())">
            {{ formOpen() ? 'Cancel' : 'Add problem' }}
          </gl-button>
        }

        @if (formOpen()) {
          <form class="problems-tab__inline-form" [formGroup]="form" (ngSubmit)="addProblem()">
            <his-emr-clinical-lookup
              [source]="diagnosisSource"
              label="Problem (ICD diagnosis)"
              [required]="true"
              [item]="diagnosisItem()"
              (itemChange)="diagnosisItem.set($event)"
            />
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
        }

        @if (loading()) {
          <p class="problems-tab__meta">Loading problem list…</p>
        } @else if (activeProblems().length === 0) {
          <his-emr-empty
            message="No active problems recorded."
            hint="The problem list is what carries a patient's ongoing conditions between encounters."
            [actionLabel]="canWrite() && !formOpen() ? 'Add problem' : null"
            (action)="formOpen.set(true)"
          />
        } @else {
          <p-table [value]="activeProblems()" styleClass="gl-dense">
            <ng-template #header>
              <tr>
                <th>Problem</th>
                <th>Code</th>
                <th>Chronicity</th>
                <th>Certainty</th>
                <th>Status</th>
                <th>Onset</th>
                <th class="problems-tab__actions-col">Actions</th>
              </tr>
            </ng-template>
            <ng-template #body let-problem>
              <tr>
                <td class="problems-tab__description">{{ problem.description }}</td>
                <td class="problems-tab__code">{{ problem.code || '—' }}</td>
                <td>{{ problem.chronicity }}</td>
                <td>{{ problem.certainty }}</td>
                <td><his-emr-status-badge [value]="problem.status" /></td>
                <td>{{ problem.onsetDate || '—' }}</td>
                <td class="problems-tab__actions-col">
                  @if (canWrite()) {
                    <gl-button variant="secondary" (pressed)="changeStatus(problem, 'Resolved')">Resolve</gl-button>
                    <gl-button variant="secondary" (pressed)="changeStatus(problem, 'Remission')">Remission</gl-button>
                    <gl-button variant="secondary" (pressed)="changeStatus(problem, 'Inactive')">Inactivate</gl-button>
                  }
                </td>
              </tr>
            </ng-template>
          </p-table>
        }
      </his-emr-section>

      @if (closedProblems().length > 0) {
        <his-emr-section heading="Resolved / inactive problems" [count]="closedProblems().length">
          <gl-button section-actions variant="secondary" (pressed)="showClosed.set(!showClosed())">
            {{ showClosed() ? 'Hide' : 'Show' }}
          </gl-button>
          @if (showClosed()) {
            <p-table [value]="closedProblems()" styleClass="gl-dense">
              <ng-template #header>
                <tr>
                  <th>Problem</th>
                  <th>Code</th>
                  <th>Status</th>
                  <th>Onset</th>
                  <th>Resolved</th>
                  <th class="problems-tab__actions-col">Actions</th>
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
                      <gl-button variant="secondary" (pressed)="changeStatus(problem, 'Recurrence')">Recurrence</gl-button>
                      <gl-button variant="secondary" (pressed)="changeStatus(problem, 'Active')">Reactivate</gl-button>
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
    const resolvedDate = status === 'Resolved' ? new Date().toISOString().slice(0, 10) : null;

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
