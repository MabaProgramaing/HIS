import { ChangeDetectionStrategy, Component, computed, inject, signal } from '@angular/core';
import { FormBuilder, FormsModule, ReactiveFormsModule, Validators } from '@angular/forms';
import { AppShellLayoutComponent, ButtonComponent, InputComponent, statusBadgeTone, ToastService } from '@greenland/his-shared';
import { TranslatePipe, TranslateService } from '@ngx-translate/core';
import { SelectModule } from 'primeng/select';
import { HrNavComponent } from '../shared/hr-nav.component';
import { Employee } from '../employees/employee.models';
import { EmployeeService } from '../employees/employee.service';
import { FPPE_FINAL_DECISIONS, FPPE_REASONS, FPPE_STATUSES, FppeEvaluation } from './fppe.models';
import { FppeService } from './fppe.service';

@Component({
  selector: 'his-hr-fppe-page',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [AppShellLayoutComponent, ButtonComponent, InputComponent, ReactiveFormsModule, FormsModule, SelectModule, HrNavComponent, TranslatePipe],
  template: `
    <gl-app-shell-layout [showThemeToggle]="true">
      <div gl-sidebar-nav>
        <his-hr-nav />
      </div>

      <div class="master-data-page">
        <h1>{{ 'fppe.title' | translate }}</h1>

        <div class="master-data-page__grid">
          <section class="master-data-page__card">
            <h2 class="master-data-page__card-title">{{ 'fppe.form.newTitle' | translate }}</h2>

            <form [formGroup]="createForm" (ngSubmit)="create()" class="master-data-page__form">
              <label class="master-data-page__field" for="fppe-employee">
                {{ 'fppe.form.employeeLabel' | translate }} <span aria-hidden="true">*</span>
                <p-select
                  inputId="fppe-employee"
                  formControlName="employeeId"
                  [options]="employees()"
                  optionLabel="fullName"
                  optionValue="id"
                  [placeholder]="'fppe.form.selectEmployeePlaceholder' | translate"
                  [filter]="true"
                  fluid
                />
              </label>
              <label class="master-data-page__field" for="fppe-reason">
                {{ 'fppe.form.reasonLabel' | translate }} <span aria-hidden="true">*</span>
                <p-select
                  inputId="fppe-reason"
                  formControlName="reason"
                  [options]="reasons()"
                  optionLabel="label"
                  optionValue="value"
                  fluid
                />
              </label>
              <label class="master-data-page__field" for="fppe-reviewer">
                {{ 'fppe.form.reviewerLabel' | translate }} <span aria-hidden="true">*</span>
                <p-select
                  inputId="fppe-reviewer"
                  formControlName="reviewerId"
                  [options]="employees()"
                  optionLabel="fullName"
                  optionValue="id"
                  [placeholder]="'fppe.form.selectReviewerPlaceholder' | translate"
                  [filter]="true"
                  fluid
                />
              </label>
              <gl-input [label]="'fppe.form.periodStart' | translate" type="date" placeholder="YYYY-MM-DD" formControlName="periodStart" [required]="true" />
              <gl-input [label]="'fppe.form.periodEnd' | translate" type="date" placeholder="YYYY-MM-DD" formControlName="periodEnd" [required]="true" />
              <gl-input [label]="'fppe.form.requiredCases' | translate" type="number" formControlName="requiredCases" />
              <div class="master-data-page__form-actions">
                <gl-button [loading]="creating()" [disabled]="createForm.invalid" (pressed)="create()">{{ 'fppe.form.createButton' | translate }}</gl-button>
              </div>
            </form>
          </section>

          <section class="master-data-page__card">
            <h2 class="master-data-page__card-title">{{ 'fppe.list.title' | translate }}</h2>

            @if (evaluations().length === 0) {
              <p class="master-data-page__empty">{{ 'fppe.list.empty' | translate }}</p>
            } @else {
              <div class="eval-page__list">
                @for (evaluation of evaluations(); track evaluation.id) {
                  <div class="eval-page__item">
                    <button type="button" class="eval-page__item-header" (click)="toggleExpanded(evaluation.id)">
                      <span>{{ evaluation.employeeName }}</span>
                      <span>{{ fppeReasonLabel(evaluation.reason) }}</span>
                      <span>{{ translate.instant('fppe.list.casesProgress', { reviewed: evaluation.casesReviewed, required: evaluation.requiredCases ?? '?' }) }}</span>
                      <span
                        class="eval-page__status-badge"
                        [class]="'eval-page__status-badge--' + badgeTone(evaluation.status === 'Completed' ? evaluation.finalDecision : evaluation.status)"
                      >
                        {{ evaluation.status === 'Completed' ? fppeFinalDecisionLabel(evaluation.finalDecision) : fppeStatusLabel(evaluation.status) }}
                      </span>
                    </button>

                    @if (expandedId() === evaluation.id) {
                      <div class="eval-page__item-body">
                        @if (evaluation.status === 'InProgress') {
                          <div class="eval-page__row">
                            <gl-input [label]="'fppe.detail.casesReviewedLabel' | translate" type="number" [(ngModel)]="casesReviewedInput" [ngModelOptions]="{ standalone: true }" />
                            <gl-input [label]="'fppe.detail.resultsLabel' | translate" [(ngModel)]="resultsInput" [ngModelOptions]="{ standalone: true }" />
                          </div>
                          <gl-input [label]="'fppe.detail.conditionsLabel' | translate" [(ngModel)]="conditionsInput" [ngModelOptions]="{ standalone: true }" />
                          <div class="eval-page__actions">
                            <gl-button variant="secondary" (pressed)="recordProgress(evaluation)">{{ 'fppe.detail.recordProgressButton' | translate }}</gl-button>
                          </div>

                          <label class="master-data-page__field" for="fppe-final-decision">
                            {{ 'fppe.detail.finalDecisionLabel' | translate }}
                            <p-select
                              inputId="fppe-final-decision"
                              [(ngModel)]="finalDecisionInput"
                              [ngModelOptions]="{ standalone: true }"
                              [options]="finalDecisions()"
                              optionLabel="label"
                              optionValue="value"
                              fluid
                            />
                          </label>
                          <div class="eval-page__actions">
                            <gl-button (pressed)="complete(evaluation)">{{ 'fppe.detail.completeButton' | translate }}</gl-button>
                          </div>
                        } @else {
                          @if (evaluation.results) {
                            <p>{{ translate.instant('fppe.detail.resultsDisplay', { value: evaluation.results }) }}</p>
                          }
                          @if (evaluation.conditions) {
                            <p>{{ translate.instant('fppe.detail.conditionsDisplay', { value: evaluation.conditions }) }}</p>
                          }
                        }
                      </div>
                    }
                  </div>
                }
              </div>
            }
          </section>
        </div>
      </div>
    </gl-app-shell-layout>
  `,
  styleUrl: '../oppe/oppe.page.scss',
})
export class FppePage {
  private readonly fppeService = inject(FppeService);
  private readonly employeeService = inject(EmployeeService);
  private readonly toastService = inject(ToastService);
  private readonly formBuilder = inject(FormBuilder);
  protected readonly translate = inject(TranslateService);
  protected readonly badgeTone = statusBadgeTone;

  protected readonly reasons = computed(() => {
    this.translate.currentLang();
    return FPPE_REASONS.map((r) => ({ value: r.value, label: this.translate.instant(`fppe.reasons.${r.translationKey}`) }));
  });
  protected readonly finalDecisions = computed(() => {
    this.translate.currentLang();
    return FPPE_FINAL_DECISIONS.map((d) => ({ value: d.value, label: this.translate.instant(`fppe.finalDecisions.${d.translationKey}`) }));
  });
  protected readonly employees = signal<Employee[]>([]);
  protected readonly evaluations = signal<FppeEvaluation[]>([]);
  protected readonly creating = signal(false);
  protected readonly expandedId = signal<string | null>(null);

  protected casesReviewedInput = 0;
  protected resultsInput = '';
  protected conditionsInput = '';
  protected finalDecisionInput = 2;

  protected readonly createForm = this.formBuilder.nonNullable.group({
    employeeId: [null as string | null, Validators.required],
    reason: [1, Validators.required],
    reviewerId: [null as string | null, Validators.required],
    periodStart: ['', Validators.required],
    periodEnd: ['', Validators.required],
    requiredCases: [null as number | null],
  });

  constructor() {
    this.employeeService.list(null, null, null, false, 1, 200).subscribe((page) => this.employees.set([...page.items]));
    this.load();
  }

  protected fppeReasonLabel(reasonName: string): string {
    const reason = FPPE_REASONS.find((r) => r.name === reasonName);
    return reason ? this.translate.instant(`fppe.reasons.${reason.translationKey}`) : reasonName;
  }

  protected fppeStatusLabel(statusName: string): string {
    const status = FPPE_STATUSES.find((s) => s.name === statusName);
    return status ? this.translate.instant(`fppe.statuses.${status.translationKey}`) : statusName;
  }

  protected fppeFinalDecisionLabel(decisionName: string): string {
    const decision = FPPE_FINAL_DECISIONS.find((d) => d.name === decisionName);
    return decision ? this.translate.instant(`fppe.finalDecisions.${decision.translationKey}`) : decisionName;
  }

  protected toggleExpanded(id: string): void {
    this.expandedId.set(this.expandedId() === id ? null : id);
    this.casesReviewedInput = 0;
    this.resultsInput = '';
    this.conditionsInput = '';
    this.finalDecisionInput = 2;
  }

  protected create(): void {
    if (this.createForm.invalid) {
      return;
    }

    const value = this.createForm.getRawValue();

    if (!value.employeeId || !value.reviewerId) {
      return;
    }

    this.creating.set(true);

    this.fppeService
      .create(
        {
          employeeId: value.employeeId,
          reason: value.reason,
          relatedPrivilegeRequestId: null,
          periodStart: value.periodStart,
          periodEnd: value.periodEnd,
          reviewerId: value.reviewerId,
          requiredCases: value.requiredCases,
        },
        crypto.randomUUID(),
      )
      .subscribe({
        next: () => {
          this.toastService.success(this.translate.instant('fppe.toast.created'));
          this.creating.set(false);
          this.createForm.reset();
          this.load();
        },
        error: () => {
          this.toastService.error(this.translate.instant('fppe.toast.createFailed'));
          this.creating.set(false);
        },
      });
  }

  protected recordProgress(evaluation: FppeEvaluation): void {
    this.fppeService.recordProgress(evaluation.id, this.casesReviewedInput, this.resultsInput || null, this.conditionsInput || null).subscribe({
      next: () => {
        this.toastService.success(this.translate.instant('fppe.toast.progressRecorded'));
        this.load();
      },
      error: () => this.toastService.error(this.translate.instant('fppe.toast.recordProgressFailed')),
    });
  }

  protected complete(evaluation: FppeEvaluation): void {
    this.fppeService.complete(evaluation.id, this.finalDecisionInput, null).subscribe({
      next: () => {
        this.toastService.success(this.translate.instant('fppe.toast.completed'));
        this.expandedId.set(null);
        this.load();
      },
      error: () => this.toastService.error(this.translate.instant('fppe.toast.completeFailed')),
    });
  }

  private load(): void {
    this.fppeService.list(null, 1, 50).subscribe((page) => this.evaluations.set([...page.items]));
  }
}
