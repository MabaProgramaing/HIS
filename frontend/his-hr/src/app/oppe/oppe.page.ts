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
import { OPPE_RESULTS, OPPE_STATUSES, OppeEvaluation } from './oppe.models';
import { OppeService } from './oppe.service';

@Component({
  selector: 'his-hr-oppe-page',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [AppShellLayoutComponent, ButtonComponent, InputComponent, DynamicFormComponent, FormsModule, SelectModule, HrNavComponent, TranslatePipe],
  template: `
    <gl-app-shell-layout [showThemeToggle]="true">
      <div gl-sidebar-nav>
        <his-hr-nav />
      </div>

      <div class="master-data-page">
        <h1>{{ 'oppe.title' | translate }}</h1>

        <div class="master-data-page__grid">
          <section class="master-data-page__card">
            <h2 class="master-data-page__card-title">{{ 'oppe.form.newTitle' | translate }}</h2>

            <form (ngSubmit)="create()" class="master-data-page__form">
              <pf-dynamic-form [definition]="createDefinition()" [form]="createForm" />
              <div class="master-data-page__form-actions">
                <gl-button [loading]="creating()" [disabled]="!createFormState.valid()" (pressed)="create()">{{ 'oppe.form.createButton' | translate }}</gl-button>
              </div>
            </form>
          </section>

          <section class="master-data-page__card">
            <h2 class="master-data-page__card-title">{{ 'oppe.list.title' | translate }}</h2>

            @if (evaluations().length === 0) {
              <p class="master-data-page__empty">{{ 'oppe.list.empty' | translate }}</p>
            } @else {
              <div class="eval-page__list">
                @for (evaluation of evaluations(); track evaluation.id) {
                  <div class="eval-page__item">
                    <button type="button" class="eval-page__item-header" (click)="toggleExpanded(evaluation.id)">
                      <span>{{ evaluation.employeeName }}</span>
                      <span>{{ evaluation.periodStart }} – {{ evaluation.periodEnd }}</span>
                      <span>{{ evaluation.overallResult ? oppeResultLabel(evaluation.overallResult) : '—' }}</span>
                      <span class="eval-page__status-badge" [class]="'eval-page__status-badge--' + badgeTone(evaluation.status)">{{ oppeStatusLabel(evaluation.status) }}</span>
                    </button>

                    @if (expandedId() === evaluation.id) {
                      <div class="eval-page__item-body">
                        @if (evaluation.metricsSummary) {
                          <p>{{ evaluation.metricsSummary }}</p>
                        }

                        @if (evaluation.status === 'InProgress') {
                          <div class="eval-page__row">
                            <gl-input [multiline]="true" [label]="'oppe.detail.updateMetricsLabel' | translate" [(ngModel)]="metricsInput" [ngModelOptions]="{ standalone: true }" />
                            <gl-input [multiline]="true" [label]="'oppe.form.notes' | translate" [(ngModel)]="notesInput" [ngModelOptions]="{ standalone: true }" />
                          </div>
                          <div class="eval-page__actions">
                            <gl-button variant="secondary" (pressed)="updateMetrics(evaluation)">{{ 'oppe.detail.updateMetricsButton' | translate }}</gl-button>
                          </div>

                          <div class="eval-page__row">
                            <label class="master-data-page__field" for="oppe-reviewer">
                              {{ 'oppe.detail.reviewerLabel' | translate }}
                              <p-select
                                inputId="oppe-reviewer"
                                [(ngModel)]="reviewerIdInput"
                                [ngModelOptions]="{ standalone: true }"
                                [options]="employees()"
                                optionLabel="fullName"
                                optionValue="id"
                                [placeholder]="'oppe.detail.selectReviewerPlaceholder' | translate"
                                [filter]="true"
                                fluid
                              />
                            </label>
                            <label class="master-data-page__field" for="oppe-overall-result">
                              {{ 'oppe.detail.overallResultLabel' | translate }}
                              <p-select
                                inputId="oppe-overall-result"
                                [(ngModel)]="overallResultInput"
                                [ngModelOptions]="{ standalone: true }"
                                [options]="results()"
                                optionLabel="label"
                                optionValue="value"
                                fluid
                              />
                            </label>
                          </div>
                          <div class="eval-page__actions">
                            <gl-button [disabled]="!reviewerIdInput" (pressed)="complete(evaluation)">{{ 'oppe.detail.completeButton' | translate }}</gl-button>
                          </div>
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
  styleUrl: './oppe.page.scss',
})
export class OppePage {
  private readonly oppeService = inject(OppeService);
  private readonly employeeService = inject(EmployeeService);
  private readonly toastService = inject(ToastService);
  protected readonly translate = inject(TranslateService);
  protected readonly badgeTone = statusBadgeTone;

  protected readonly results = computed(() => {
    this.translate.currentLang();
    return OPPE_RESULTS.map((r) => ({ value: r.value, label: this.translate.instant(`oppe.results.${r.translationKey}`) }));
  });
  protected readonly employees = signal<Employee[]>([]);
  protected readonly employeeFieldOptions = computed<readonly FieldOption[]>(() => this.employees().map((e) => ({ id: e.id, label: e.fullName })));
  protected readonly evaluations = signal<OppeEvaluation[]>([]);
  protected readonly creating = signal(false);
  protected readonly expandedId = signal<string | null>(null);

  protected metricsInput = '';
  protected notesInput = '';
  protected reviewerIdInput: string | null = null;
  protected overallResultInput = 1;

  private static readonly CREATE_FIELDS: readonly FieldDefinition[] = [
    { key: 'employeeId', fieldType: 'select', required: true },
    { key: 'periodStart', fieldType: 'date', required: true },
    { key: 'periodEnd', fieldType: 'date', required: true },
    { key: 'metricsSummary', fieldType: 'textarea' },
    { key: 'notes', fieldType: 'textarea' },
  ];

  protected readonly createForm = buildFormGroup({ id: 'oppe-create', fields: OppePage.CREATE_FIELDS });
  protected readonly createFormState = trackFormInstanceState(this.createForm);

  protected readonly createDefinition = computed<FormDefinition>(() => {
    this.translate.currentLang();
    return {
      id: 'oppe-create',
      fields: [
        { ...OppePage.CREATE_FIELDS[0], label: this.translate.instant('oppe.form.employeeLabel'), props: { options: this.employeeFieldOptions(), filter: true, placeholder: this.translate.instant('oppe.form.selectEmployeePlaceholder') } },
        { ...OppePage.CREATE_FIELDS[1], label: this.translate.instant('oppe.form.periodStart') },
        { ...OppePage.CREATE_FIELDS[2], label: this.translate.instant('oppe.form.periodEnd') },
        { ...OppePage.CREATE_FIELDS[3], label: this.translate.instant('oppe.form.metricsSummary') },
        { ...OppePage.CREATE_FIELDS[4], label: this.translate.instant('oppe.form.notes') },
      ],
    };
  });

  constructor() {
    registerDefaultFields(inject(FieldRegistryService));
    this.employeeService.list(null, null, null, false, 1, 200).subscribe((page) => this.employees.set([...page.items]));
    this.load();
  }

  protected oppeResultLabel(resultName: string): string {
    const result = OPPE_RESULTS.find((r) => r.name === resultName);
    return result ? this.translate.instant(`oppe.results.${result.translationKey}`) : resultName;
  }

  protected oppeStatusLabel(statusName: string): string {
    const status = OPPE_STATUSES.find((s) => s.name === statusName);
    return status ? this.translate.instant(`oppe.statuses.${status.translationKey}`) : statusName;
  }

  protected toggleExpanded(id: string): void {
    this.expandedId.set(this.expandedId() === id ? null : id);
    this.metricsInput = '';
    this.notesInput = '';
    this.reviewerIdInput = null;
    this.overallResultInput = 1;
  }

  protected create(): void {
    if (this.createForm.invalid) {
      return;
    }

    const value = this.createForm.getRawValue();

    if (!value.employeeId) {
      return;
    }

    this.creating.set(true);

    this.oppeService.create(value.employeeId, value.periodStart, value.periodEnd, value.metricsSummary, value.notes, crypto.randomUUID()).subscribe({
      next: () => {
        this.toastService.success(this.translate.instant('oppe.toast.created'));
        this.creating.set(false);
        this.createForm.reset();
        this.load();
      },
      error: () => {
        this.toastService.error(this.translate.instant('oppe.toast.createFailed'));
        this.creating.set(false);
      },
    });
  }

  protected updateMetrics(evaluation: OppeEvaluation): void {
    this.oppeService.updateMetrics(evaluation.id, this.metricsInput || null, this.notesInput || null).subscribe({
      next: () => {
        this.toastService.success(this.translate.instant('oppe.toast.metricsUpdated'));
        this.load();
      },
      error: () => this.toastService.error(this.translate.instant('oppe.toast.updateMetricsFailed')),
    });
  }

  protected complete(evaluation: OppeEvaluation): void {
    if (!this.reviewerIdInput) {
      return;
    }

    this.oppeService.complete(evaluation.id, this.reviewerIdInput, this.overallResultInput).subscribe({
      next: () => {
        this.toastService.success(this.translate.instant('oppe.toast.completed'));
        this.expandedId.set(null);
        this.load();
      },
      error: () => this.toastService.error(this.translate.instant('oppe.toast.completeFailed')),
    });
  }

  private load(): void {
    this.oppeService.list(null, 1, 50).subscribe((page) => this.evaluations.set([...page.items]));
  }
}
