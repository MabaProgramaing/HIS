import { ChangeDetectionStrategy, Component, computed, inject, signal } from '@angular/core';
import { Router } from '@angular/router';
import { FormBuilder, ReactiveFormsModule, Validators } from '@angular/forms';
import {
  AppShellLayoutComponent, ButtonComponent, DataTableComponent, InputComponent, ToastService, type DataTableColumn,
} from '@greenland/his-shared';
import { TranslatePipe, TranslateService } from '@ngx-translate/core';
import { SelectModule } from 'primeng/select';
import { CheckboxModule } from 'primeng/checkbox';
import { HrNavComponent } from '../shared/hr-nav.component';
import { Employee } from '../employees/employee.models';
import { EmployeeService } from '../employees/employee.service';
import { CONFIDENTIALITY_LEVELS, GRIEVANCE_CATEGORIES, GRIEVANCE_STATUSES, Grievance } from './grievances.models';
import { GrievanceService } from './grievances.service';

@Component({
  selector: 'his-hr-grievances-page',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [
    AppShellLayoutComponent,
    ButtonComponent,
    DataTableComponent,
    InputComponent,
    ReactiveFormsModule,
    SelectModule,
    CheckboxModule,
    HrNavComponent,
    TranslatePipe,
  ],
  template: `
    <gl-app-shell-layout [showThemeToggle]="true">
      <div gl-sidebar-nav>
        <his-hr-nav />
      </div>

      <div class="master-data-page">
        <h1>{{ 'grievances.list.title' | translate }}</h1>

        <div class="master-data-page__grid">
          <section class="master-data-page__card">
            <h2 class="master-data-page__card-title">{{ 'grievances.list.fileGrievance' | translate }}</h2>

            <form [formGroup]="form" (ngSubmit)="create()" class="master-data-page__form">
              <label class="master-data-page__toggle" for="grievance-is-anonymous">
                <p-checkbox inputId="grievance-is-anonymous" [binary]="true" formControlName="isAnonymous" />
                {{ 'grievances.list.anonymous' | translate }}
              </label>

              @if (!form.controls.isAnonymous.value) {
                <label class="master-data-page__field" for="grievance-employee-id">
                  {{ 'grievances.list.employee' | translate }} <span aria-hidden="true">*</span>
                  <p-select
                    inputId="grievance-employee-id"
                    formControlName="employeeId"
                    [options]="employeeOptions()"
                    optionLabel="label"
                    optionValue="value"
                    [placeholder]="'grievances.list.selectEmployee' | translate"
                    [filter]="true"
                    fluid
                  />
                </label>
              }

              <label class="master-data-page__field" for="grievance-against-employee-id">
                {{ 'grievances.list.againstEmployeeOptional' | translate }}
                <p-select
                  inputId="grievance-against-employee-id"
                  formControlName="againstEmployeeId"
                  [options]="employees()"
                  optionLabel="fullName"
                  optionValue="id"
                  [placeholder]="'grievances.list.noneOptionPlaceholder' | translate"
                  [showClear]="true"
                  [filter]="true"
                  fluid
                />
              </label>

              <label class="master-data-page__field" for="grievance-category">
                {{ 'grievances.list.category' | translate }}
                <p-select
                  inputId="grievance-category"
                  formControlName="category"
                  [options]="categoryOptions()"
                  optionLabel="label"
                  optionValue="value"
                  fluid
                />
              </label>

              <gl-input [label]="'grievances.list.description' | translate" formControlName="description" [required]="true" />
              <gl-input
                type="date"
                [label]="'grievances.list.filedDate' | translate"
                formControlName="filedDate"
                [required]="true"
                [placeholder]="'grievances.list.datePlaceholder' | translate"
              />

              <label class="master-data-page__field" for="grievance-confidentiality-level">
                {{ 'grievances.list.confidentialityLevel' | translate }}
                <p-select
                  inputId="grievance-confidentiality-level"
                  formControlName="confidentialityLevel"
                  [options]="confidentialityLevelOptions()"
                  optionLabel="label"
                  optionValue="value"
                  fluid
                />
              </label>

              <div class="master-data-page__form-actions">
                <gl-button [loading]="creating()" [disabled]="form.invalid" (pressed)="create()">
                  {{ 'grievances.list.fileGrievance' | translate }}
                </gl-button>
              </div>
            </form>
          </section>

          <gl-data-table
            [items]="grievances()"
            [columns]="columns()"
            [lazy]="false"
            [clickableRows]="true"
            [rowKey]="'id'"
            [title]="'grievances.list.title' | translate"
            (rowClick)="open($event)"
          />
        </div>
      </div>
    </gl-app-shell-layout>
  `,
  styleUrl: '../privileges/privileges.page.scss',
})
export class GrievancesPage {
  private readonly grievanceService = inject(GrievanceService);
  private readonly employeeService = inject(EmployeeService);
  private readonly toastService = inject(ToastService);
  private readonly router = inject(Router);
  private readonly formBuilder = inject(FormBuilder);
  private readonly translate = inject(TranslateService);

  protected readonly categoryOptions = computed(() => {
    this.translate.currentLang();
    return GRIEVANCE_CATEGORIES.map((c) => ({ value: c.value, label: this.translate.instant(`grievances.categories.${c.translationKey}`) }));
  });
  protected readonly confidentialityLevelOptions = computed(() => {
    this.translate.currentLang();
    return CONFIDENTIALITY_LEVELS.map((c) => ({ value: c.value, label: this.translate.instant(`grievances.confidentialityLevels.${c.translationKey}`) }));
  });
  protected readonly employees = signal<Employee[]>([]);
  protected readonly employeeOptions = computed(() => this.employees().map((x) => ({ label: `${x.employeeNumber} — ${x.fullName}`, value: x.id })));
  protected readonly grievances = signal<Grievance[]>([]);
  protected readonly creating = signal(false);

  protected readonly columns = computed<DataTableColumn<Grievance>[]>(() => {
    this.translate.currentLang();
    return [
      {
        key: 'employee',
        header: this.translate.instant('grievances.list.employee'),
        alwaysVisible: true,
        cell: (row) => (row.isAnonymous ? this.translate.instant('grievances.list.anonymous') : (row.employeeName ?? '—')),
      },
      { key: 'category', header: this.translate.instant('grievances.list.category'), cell: (row) => this.translate.instant(this.categoryKey(row.category)) },
      { key: 'filedDate', header: this.translate.instant('grievances.list.filedDate'), cell: (row) => row.filedDate },
      { key: 'status', header: this.translate.instant('common.status'), cell: (row) => this.translate.instant(this.statusKey(row.status)) },
    ];
  });

  protected readonly form = this.formBuilder.nonNullable.group({
    isAnonymous: [false],
    employeeId: [null as string | null],
    againstEmployeeId: [null as string | null],
    category: [0],
    description: ['', Validators.required],
    filedDate: ['', Validators.required],
    confidentialityLevel: [1],
  });

  constructor() {
    this.employeeService.list(null, null, null, false, 1, 200).subscribe((page) => this.employees.set([...page.items]));
    this.loadGrievances();
  }

  protected categoryKey(category: string): string {
    const match = GRIEVANCE_CATEGORIES.find((c) => c.name === category);
    return match ? `grievances.categories.${match.translationKey}` : category;
  }

  protected statusKey(status: string): string {
    const match = GRIEVANCE_STATUSES.find((s) => s.name === status);
    return match ? `grievances.statuses.${match.translationKey}` : status;
  }

  protected create(): void {
    if (this.form.invalid) {
      return;
    }

    const value = this.form.getRawValue();

    if (!value.isAnonymous && !value.employeeId) {
      return;
    }

    this.creating.set(true);

    this.grievanceService
      .create(
        {
          employeeId: value.isAnonymous ? null : value.employeeId,
          isAnonymous: value.isAnonymous,
          againstEmployeeId: value.againstEmployeeId,
          category: value.category,
          description: value.description,
          filedDate: value.filedDate,
          confidentialityLevel: value.confidentialityLevel,
        },
        crypto.randomUUID(),
      )
      .subscribe({
        next: (id) => {
          this.toastService.success(this.translate.instant('grievances.toast.filed'));
          this.creating.set(false);
          this.router.navigate(['/grievances', id]);
        },
        error: () => {
          this.toastService.error(this.translate.instant('grievances.toast.fileFailed'));
          this.creating.set(false);
        },
      });
  }

  protected open(grievance: Grievance): void {
    this.router.navigate(['/grievances', grievance.id]);
  }

  private loadGrievances(): void {
    this.grievanceService.list(null, null, null).subscribe((page) => this.grievances.set([...page.items]));
  }
}
