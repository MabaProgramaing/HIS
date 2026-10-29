import { ChangeDetectionStrategy, Component, computed, inject, signal } from '@angular/core';
import { Router } from '@angular/router';
import { AppShellLayoutComponent, ButtonComponent, DataTableComponent, ToastService, type DataTableColumn, statusBadgeTone } from '@greenland/his-shared';
import type { FieldDefinition, FieldOption, FormDefinition } from '@greenland/forms';
import { DynamicFormComponent, FieldRegistryService, buildFormGroup, registerDefaultFields, trackFormInstanceState } from '@greenland/forms';
import { TranslatePipe, TranslateService } from '@ngx-translate/core';
import { HrNavComponent } from '../shared/hr-nav.component';
import { Employee } from '../employees/employee.models';
import { EmployeeService } from '../employees/employee.service';
import { CONFIDENTIALITY_LEVELS, GRIEVANCE_CATEGORIES, GRIEVANCE_STATUSES, Grievance } from './grievances.models';
import { GrievanceService } from './grievances.service';

@Component({
  selector: 'his-hr-grievances-page',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [AppShellLayoutComponent, ButtonComponent, DataTableComponent, DynamicFormComponent, HrNavComponent, TranslatePipe],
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

            <form (ngSubmit)="create()" class="master-data-page__form">
              <pf-dynamic-form [definition]="formDefinition()" [form]="form" />

              <div class="master-data-page__form-actions">
                <gl-button [loading]="creating()" [disabled]="!formState.valid()" (pressed)="create()">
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
  private readonly translate = inject(TranslateService);

  protected readonly categoryOptions = computed(() => {
    this.translate.currentLang();
    return GRIEVANCE_CATEGORIES.map((c) => ({ value: c.value, label: this.translate.instant(`grievances.categories.${c.translationKey}`) }));
  });
  protected readonly categoryFieldOptions = computed<readonly FieldOption[]>(() => this.categoryOptions().map((c) => ({ id: String(c.value), label: c.label })));
  protected readonly confidentialityLevelOptions = computed(() => {
    this.translate.currentLang();
    return CONFIDENTIALITY_LEVELS.map((c) => ({ value: c.value, label: this.translate.instant(`grievances.confidentialityLevels.${c.translationKey}`) }));
  });
  protected readonly confidentialityLevelFieldOptions = computed<readonly FieldOption[]>(() => this.confidentialityLevelOptions().map((c) => ({ id: String(c.value), label: c.label })));
  protected readonly employees = signal<Employee[]>([]);
  protected readonly employeeFieldOptions = computed<readonly FieldOption[]>(() => this.employees().map((x) => ({ id: x.id, label: `${x.employeeNumber} — ${x.fullName}` })));
  protected readonly grievances = signal<Grievance[]>([]);
  protected readonly creating = signal(false);
  protected readonly isAnonymous = signal(false);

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
      { key: 'status', header: this.translate.instant('common.status'), cell: (row) => this.translate.instant(this.statusKey(row.status)), tone: (row) => statusBadgeTone(row.status) },
    ];
  });

  private static readonly FIELDS: readonly FieldDefinition[] = [
    { key: 'isAnonymous', fieldType: 'checkbox' },
    { key: 'employeeId', fieldType: 'select' },
    { key: 'againstEmployeeId', fieldType: 'select' },
    { key: 'category', fieldType: 'select' },
    { key: 'description', fieldType: 'textarea', required: true },
    { key: 'filedDate', fieldType: 'date', required: true },
    { key: 'confidentialityLevel', fieldType: 'select' },
  ];

  protected readonly form = buildFormGroup({ id: 'grievance', fields: GrievancesPage.FIELDS }, { isAnonymous: false, category: '0', confidentialityLevel: '1' });
  protected readonly formState = trackFormInstanceState(this.form);

  protected readonly formDefinition = computed<FormDefinition>(() => {
    this.translate.currentLang();
    const fields: FieldDefinition[] = [{ ...GrievancesPage.FIELDS[0], label: this.translate.instant('grievances.list.anonymous') }];

    if (!this.isAnonymous()) {
      fields.push({ ...GrievancesPage.FIELDS[1], label: this.translate.instant('grievances.list.employee'), props: { options: this.employeeFieldOptions(), filter: true, placeholder: this.translate.instant('grievances.list.selectEmployee') } });
    }

    fields.push(
      { ...GrievancesPage.FIELDS[2], label: this.translate.instant('grievances.list.againstEmployeeOptional'), props: { options: this.employeeFieldOptions(), filter: true, showClear: true, placeholder: this.translate.instant('grievances.list.noneOptionPlaceholder') } },
      { ...GrievancesPage.FIELDS[3], label: this.translate.instant('grievances.list.category'), props: { options: this.categoryFieldOptions() } },
      { ...GrievancesPage.FIELDS[4], label: this.translate.instant('grievances.list.description') },
      { ...GrievancesPage.FIELDS[5], label: this.translate.instant('grievances.list.filedDate') },
      { ...GrievancesPage.FIELDS[6], label: this.translate.instant('grievances.list.confidentialityLevel'), props: { options: this.confidentialityLevelFieldOptions() } },
    );

    return { id: 'grievance', fields };
  });

  constructor() {
    registerDefaultFields(inject(FieldRegistryService));
    this.employeeService.list(null, null, null, false, 1, 200).subscribe((page) => this.employees.set([...page.items]));
    this.form.controls['isAnonymous'].valueChanges.subscribe((value) => this.isAnonymous.set(!!value));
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
          category: Number(value.category),
          description: value.description,
          filedDate: value.filedDate,
          confidentialityLevel: Number(value.confidentialityLevel),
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
