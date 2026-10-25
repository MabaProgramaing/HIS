import { ChangeDetectionStrategy, Component, computed, inject, signal } from '@angular/core';
import { Router } from '@angular/router';
import { FormBuilder, ReactiveFormsModule, Validators } from '@angular/forms';
import {
  AppShellLayoutComponent, ButtonComponent, DataTableComponent, InputComponent, ToastService, type DataTableColumn,
} from '@greenland/his-shared';
import { TranslatePipe, TranslateService } from '@ngx-translate/core';
import { SelectModule } from 'primeng/select';
import { HrNavComponent } from '../shared/hr-nav.component';
import { Employee } from '../employees/employee.models';
import { EmployeeService } from '../employees/employee.service';
import { DISCIPLINARY_CASE_STATUSES, DISCIPLINARY_SEVERITIES, DisciplinaryCase } from './disciplinary-cases.models';
import { DisciplinaryCaseService } from './disciplinary-cases.service';

@Component({
  selector: 'his-hr-disciplinary-cases-page',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [AppShellLayoutComponent, ButtonComponent, DataTableComponent, InputComponent, ReactiveFormsModule, SelectModule, HrNavComponent, TranslatePipe],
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

            <form [formGroup]="form" (ngSubmit)="create()" class="master-data-page__form">
              <label class="master-data-page__field" for="disciplinary-employee-id">
                {{ 'disciplinaryCases.list.employee' | translate }} <span aria-hidden="true">*</span>
                <p-select
                  inputId="disciplinary-employee-id"
                  formControlName="employeeId"
                  [options]="employeeOptions()"
                  optionLabel="label"
                  optionValue="value"
                  [placeholder]="'disciplinaryCases.list.selectEmployee' | translate"
                  [filter]="true"
                  fluid
                />
              </label>

              <gl-input [label]="'disciplinaryCases.list.reportedBy' | translate" formControlName="reportedBy" [required]="true" />
              <gl-input
                type="date"
                [label]="'disciplinaryCases.list.incidentDate' | translate"
                formControlName="incidentDate"
                [required]="true"
                [placeholder]="'disciplinaryCases.list.datePlaceholder' | translate"
              />
              <gl-input [label]="'disciplinaryCases.list.description' | translate" formControlName="description" [required]="true" />

              <label class="master-data-page__field" for="disciplinary-severity">
                {{ 'disciplinaryCases.list.severity' | translate }}
                <p-select
                  inputId="disciplinary-severity"
                  formControlName="severity"
                  [options]="severities()"
                  optionLabel="label"
                  optionValue="value"
                  fluid
                />
              </label>

              <div class="master-data-page__form-actions">
                <gl-button [loading]="creating()" [disabled]="form.invalid" (pressed)="create()">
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
  private readonly formBuilder = inject(FormBuilder);
  protected readonly translate = inject(TranslateService);

  protected readonly severities = computed(() => {
    this.translate.currentLang();
    return DISCIPLINARY_SEVERITIES.map((s) => ({ value: s.value, label: this.translate.instant(`disciplinaryCases.severities.${s.translationKey}`) }));
  });
  protected readonly employees = signal<Employee[]>([]);
  protected readonly employeeOptions = computed(() => this.employees().map((x) => ({ label: `${x.employeeNumber} — ${x.fullName}`, value: x.id })));
  protected readonly cases = signal<DisciplinaryCase[]>([]);
  protected readonly creating = signal(false);

  protected readonly columns = computed<DataTableColumn<DisciplinaryCase>[]>(() => {
    this.translate.currentLang();
    return [
      { key: 'employee', header: this.translate.instant('disciplinaryCases.list.employee'), alwaysVisible: true, cell: (row) => row.employeeName },
      { key: 'incidentDate', header: this.translate.instant('disciplinaryCases.list.incidentDate'), cell: (row) => row.incidentDate },
      { key: 'severity', header: this.translate.instant('disciplinaryCases.list.severity'), cell: (row) => this.translate.instant(this.severityKey(row.severity)) },
      { key: 'status', header: this.translate.instant('common.status'), cell: (row) => this.translate.instant(this.statusKey(row.status)) },
    ];
  });

  protected readonly form = this.formBuilder.nonNullable.group({
    employeeId: [null as string | null, Validators.required],
    reportedBy: ['', Validators.required],
    incidentDate: ['', Validators.required],
    description: ['', Validators.required],
    severity: [0],
  });

  constructor() {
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
          severity: value.severity,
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
