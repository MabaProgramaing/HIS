import { ChangeDetectionStrategy, Component, computed, inject, signal } from '@angular/core';
import { FormsModule } from '@angular/forms';
import { AppShellLayoutComponent, ButtonComponent, InputComponent, statusBadgeTone, ToastService } from '@greenland/his-shared';
import type { FieldDefinition, FieldOption, FormDefinition } from '@greenland/forms';
import { DynamicFormComponent, FieldRegistryService, buildFormGroup, registerDefaultFields, trackFormInstanceState } from '@greenland/forms';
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
  imports: [AppShellLayoutComponent, ButtonComponent, InputComponent, DynamicFormComponent, FormsModule, SelectModule, HrNavComponent, TranslatePipe],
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

            <form (ngSubmit)="create()" class="master-data-page__form">
              <pf-dynamic-form [definition]="createDefinition()" [form]="createForm" />
              <div class="master-data-page__form-actions">
                <gl-button [loading]="creating()" [disabled]="!createFormState.valid()" (pressed)="create()">{{ 'fppe.form.createButton' | translate }}</gl-button>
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
                            <gl-input [multiline]="true" [label]="'fppe.detail.resultsLabel' | translate" [(ngModel)]="resultsInput" [ngModelOptions]="{ standalone: true }" />
                          </div>
                          <gl-input [multiline]="true" [label]="'fppe.detail.conditionsLabel' | translate" [(ngModel)]="conditionsInput" [ngModelOptions]="{ standalone: true }" />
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
  protected readonly reasonFieldOptions = computed<readonly FieldOption[]>(() => this.reasons().map((r) => ({ id: String(r.value), label: r.label })));
  protected readonly employees = signal<Employee[]>([]);
  protected readonly employeeFieldOptions = computed<readonly FieldOption[]>(() => this.employees().map((e) => ({ id: e.id, label: e.fullName })));
  protected readonly evaluations = signal<FppeEvaluation[]>([]);
  protected readonly creating = signal(false);
  protected readonly expandedId = signal<string | null>(null);

  protected casesReviewedInput = 0;
  protected resultsInput = '';
  protected conditionsInput = '';
  protected finalDecisionInput = 2;

  private static readonly CREATE_FIELDS: readonly FieldDefinition[] = [
    { key: 'employeeId', fieldType: 'select', required: true },
    { key: 'reason', fieldType: 'select', required: true },
    { key: 'reviewerId', fieldType: 'select', required: true },
    { key: 'periodStart', fieldType: 'date', required: true },
    { key: 'periodEnd', fieldType: 'date', required: true },
    { key: 'requiredCases', fieldType: 'number' },
  ];

  protected readonly createForm = buildFormGroup({ id: 'fppe-create', fields: FppePage.CREATE_FIELDS }, { reason: '1' });
  protected readonly createFormState = trackFormInstanceState(this.createForm);

  protected readonly createDefinition = computed<FormDefinition>(() => {
    this.translate.currentLang();
    return {
      id: 'fppe-create',
      fields: [
        { ...FppePage.CREATE_FIELDS[0], label: this.translate.instant('fppe.form.employeeLabel'), props: { options: this.employeeFieldOptions(), filter: true, placeholder: this.translate.instant('fppe.form.selectEmployeePlaceholder') } },
        { ...FppePage.CREATE_FIELDS[1], label: this.translate.instant('fppe.form.reasonLabel'), props: { options: this.reasonFieldOptions() } },
        { ...FppePage.CREATE_FIELDS[2], label: this.translate.instant('fppe.form.reviewerLabel'), props: { options: this.employeeFieldOptions(), filter: true, placeholder: this.translate.instant('fppe.form.selectReviewerPlaceholder') } },
        { ...FppePage.CREATE_FIELDS[3], label: this.translate.instant('fppe.form.periodStart') },
        { ...FppePage.CREATE_FIELDS[4], label: this.translate.instant('fppe.form.periodEnd') },
        { ...FppePage.CREATE_FIELDS[5], label: this.translate.instant('fppe.form.requiredCases') },
      ],
    };
  });

  constructor() {
    registerDefaultFields(inject(FieldRegistryService));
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
          reason: Number(value.reason),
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
