import { ChangeDetectionStrategy, Component, computed, inject, signal } from '@angular/core';
import { Router } from '@angular/router';
import { AppShellLayoutComponent, ButtonComponent, DataTableComponent, ToastService, type DataTableColumn, statusBadgeTone } from '@greenland/his-shared';
import type { FieldDefinition, FieldOption, FormDefinition } from '@greenland/forms';
import { DynamicFormComponent, FieldRegistryService, buildFormGroup, registerDefaultFields, trackFormInstanceState } from '@greenland/forms';
import { TranslatePipe, TranslateService } from '@ngx-translate/core';
import { HrNavComponent } from '../shared/hr-nav.component';
import { Employee } from '../employees/employee.models';
import { EmployeeService } from '../employees/employee.service';
import { DISCIPLINARY_CASE_STATUSES, DISCIPLINARY_SEVERITIES, DisciplinaryCase } from './disciplinary-cases.models';
import { DisciplinaryCaseService } from './disciplinary-cases.service';

@Component({
  selector: 'his-hr-disciplinary-cases-page',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [AppShellLayoutComponent, ButtonComponent, DataTableComponent, DynamicFormComponent, HrNavComponent, TranslatePipe],
  template: `
    <gl-app-shell-layout [showThemeToggle]="true">
      <div gl-sidebar-nav>
        <his-hr-nav />
      </div>

      <div class="master-data-page">
        <h1>{{ 'disciplinaryCases.list.title' | translate }}</h1>

        <div class="master-data-page__grid">
          <section class="master-data-page__card">
            <h2 class="master-data-page__card-title">{{ 'disciplinaryCases.list.reportCase' | translate }}</h2>

            <form (ngSubmit)="create()" class="master-data-page__form">
              <pf-dynamic-form [definition]="formDefinition()" [form]="form" />
              <div class="master-data-page__form-actions">
                <gl-button [loading]="creating()" [disabled]="!formState.valid()" (pressed)="create()">
                  {{ 'disciplinaryCases.list.reportCase' | translate }}
                </gl-button>
              </div>
            </form>
          </section>

          <gl-data-table
            [items]="cases()"
            [columns]="columns()"
            [lazy]="false"
            [clickableRows]="true"
            [rowKey]="'id'"
            [title]="'disciplinaryCases.list.casesSectionTitle' | translate"
            (rowClick)="open($event)"
          />
        </div>
      </div>
    </gl-app-shell-layout>
  `,
  styleUrl: '../privileges/privileges.page.scss',
})
export class DisciplinaryCasesPage {
  private readonly caseService = inject(DisciplinaryCaseService);
  private readonly employeeService = inject(EmployeeService);
  private readonly toastService = inject(ToastService);
  private readonly router = inject(Router);
  protected readonly translate = inject(TranslateService);

  protected readonly severities = computed(() => {
    this.translate.currentLang();
    return DISCIPLINARY_SEVERITIES.map((s) => ({ value: s.value, label: this.translate.instant(`disciplinaryCases.severities.${s.translationKey}`) }));
  });
  protected readonly severityFieldOptions = computed<readonly FieldOption[]>(() => this.severities().map((s) => ({ id: String(s.value), label: s.label })));
  protected readonly employees = signal<Employee[]>([]);
  protected readonly employeeFieldOptions = computed<readonly FieldOption[]>(() => this.employees().map((x) => ({ id: x.id, label: `${x.employeeNumber} — ${x.fullName}` })));
  protected readonly cases = signal<DisciplinaryCase[]>([]);
  protected readonly creating = signal(false);

  protected readonly columns = computed<DataTableColumn<DisciplinaryCase>[]>(() => {
    this.translate.currentLang();
    return [
      { key: 'employee', header: this.translate.instant('disciplinaryCases.list.employee'), alwaysVisible: true, cell: (row) => row.employeeName },
      { key: 'incidentDate', header: this.translate.instant('disciplinaryCases.list.incidentDate'), cell: (row) => row.incidentDate },
      { key: 'severity', header: this.translate.instant('disciplinaryCases.list.severity'), cell: (row) => this.translate.instant(this.severityKey(row.severity)) },
      { key: 'status', header: this.translate.instant('common.status'), cell: (row) => this.translate.instant(this.statusKey(row.status)), tone: (row) => statusBadgeTone(row.status) },
    ];
  });

  private static readonly FIELDS: readonly FieldDefinition[] = [
    { key: 'employeeId', fieldType: 'select', required: true },
    { key: 'reportedBy', fieldType: 'text', required: true },
    { key: 'incidentDate', fieldType: 'date', required: true },
    { key: 'description', fieldType: 'textarea', required: true },
    { key: 'severity', fieldType: 'select' },
  ];

  protected readonly form = buildFormGroup({ id: 'disciplinary-case', fields: DisciplinaryCasesPage.FIELDS }, { severity: '0' });
  protected readonly formState = trackFormInstanceState(this.form);

  protected readonly formDefinition = computed<FormDefinition>(() => {
    this.translate.currentLang();
    return {
      id: 'disciplinary-case',
      fields: [
        { ...DisciplinaryCasesPage.FIELDS[0], label: this.translate.instant('disciplinaryCases.list.employee'), props: { options: this.employeeFieldOptions(), filter: true, placeholder: this.translate.instant('disciplinaryCases.list.selectEmployee') } },
        { ...DisciplinaryCasesPage.FIELDS[1], label: this.translate.instant('disciplinaryCases.list.reportedBy') },
        { ...DisciplinaryCasesPage.FIELDS[2], label: this.translate.instant('disciplinaryCases.list.incidentDate'), props: { placeholder: this.translate.instant('disciplinaryCases.list.datePlaceholder') } },
        { ...DisciplinaryCasesPage.FIELDS[3], label: this.translate.instant('disciplinaryCases.list.description') },
        { ...DisciplinaryCasesPage.FIELDS[4], label: this.translate.instant('disciplinaryCases.list.severity'), props: { options: this.severityFieldOptions() } },
      ],
    };
  });

  constructor() {
    registerDefaultFields(inject(FieldRegistryService));
    this.employeeService.list(null, null, null, false, 1, 200).subscribe((page) => this.employees.set([...page.items]));
    this.loadCases();
  }

  protected severityKey(severity: string): string {
    const match = DISCIPLINARY_SEVERITIES.find((s) => s.name === severity);
    return match ? `disciplinaryCases.severities.${match.translationKey}` : severity;
  }

  protected statusKey(status: string): string {
    const match = DISCIPLINARY_CASE_STATUSES.find((s) => s.name === status);
    return match ? `disciplinaryCases.statuses.${match.translationKey}` : status;
  }

  protected create(): void {
    if (this.form.invalid) {
      return;
    }

    const value = this.form.getRawValue();

    if (!value.employeeId) {
      return;
    }

    this.creating.set(true);

    this.caseService
      .create(
        {
          employeeId: value.employeeId,
          reportedBy: value.reportedBy,
          incidentDate: value.incidentDate,
          description: value.description,
          severity: Number(value.severity),
        },
        crypto.randomUUID(),
      )
      .subscribe({
        next: (id) => {
          this.toastService.success(this.translate.instant('disciplinaryCases.toast.reported'));
          this.creating.set(false);
          this.router.navigate(['/disciplinary-cases', id]);
        },
        error: () => {
          this.toastService.error(this.translate.instant('disciplinaryCases.toast.reportFailed'));
          this.creating.set(false);
        },
      });
  }

  protected open(disciplinaryCase: DisciplinaryCase): void {
    this.router.navigate(['/disciplinary-cases', disciplinaryCase.id]);
  }

  private loadCases(): void {
    this.caseService.list(null, null).subscribe((page) => this.cases.set([...page.items]));
  }
}
