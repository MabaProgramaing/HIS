import { ChangeDetectionStrategy, Component, computed, inject, signal } from '@angular/core';
import { Router } from '@angular/router';
import { FormsModule, Validators } from '@angular/forms';
import {
  AppShellLayoutComponent, ButtonComponent, DataTableComponent, DataTableFiltersDirective,
  ToastService, type DataTableColumn,
  statusBadgeTone,
} from '@greenland/his-shared';
import type { FieldDefinition, FieldOption, FormDefinition } from '@greenland/forms';
import { DynamicFormComponent, FieldRegistryService, buildFormGroup, registerDefaultFields, trackFormInstanceState } from '@greenland/forms';
import { TranslatePipe, TranslateService } from '@ngx-translate/core';
import { CheckboxModule } from 'primeng/checkbox';
import { HrNavComponent } from '../shared/hr-nav.component';
import { Employee } from '../employees/employee.models';
import { EmployeeService } from '../employees/employee.service';
import { Contract } from '../contracts/contract.models';
import { ContractService } from '../contracts/contract.service';
import { ProbationRecordSummary } from './probation.models';
import { ProbationService } from './probation.service';

@Component({
  selector: 'his-hr-probation-list-page',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [
    AppShellLayoutComponent,
    ButtonComponent,
    DynamicFormComponent,
    FormsModule,
    CheckboxModule,
    DataTableComponent,
    DataTableFiltersDirective,
    HrNavComponent,
    TranslatePipe,
  ],
  template: `
    <gl-app-shell-layout [showThemeToggle]="true">
      <div gl-sidebar-nav>
        <his-hr-nav />
      </div>

      <div class="probation-page">
        <h1>{{ 'probation.list.title' | translate }}</h1>

        <div class="probation-page__grid">
          <section class="probation-page__card">
            <h2 class="probation-page__card-title">{{ 'probation.list.startProbation' | translate }}</h2>

            <form (ngSubmit)="startProbation()" class="probation-page__form">
              <pf-dynamic-form [definition]="formDefinition()" [form]="startForm" />
              <div class="probation-page__form-actions">
                <gl-button [loading]="starting()" [disabled]="!formState.valid()" (pressed)="startProbation()">{{
                  'probation.list.startProbation' | translate
                }}</gl-button>
              </div>
            </form>
          </section>

          <section class="probation-page__card">
            <gl-data-table
              [items]="records()"
              [columns]="columns()"
              [lazy]="false"
              [clickableRows]="true"
              [rowKey]="'id'"
              [title]="'probation.list.recordsTitle' | translate"
              [showFiltersButton]="true"
              [activeFilterSummary]="activeFilterSummary()"
              (clearFilters)="openOnly.set(false); load()"
              (rowClick)="openRecord($event)"
            >
              <ng-template glFilters>
                <label class="probation-page__toggle" for="probation-open-only">
                  <p-checkbox inputId="probation-open-only" [binary]="true" [ngModel]="openOnly()" (onChange)="toggleOpenOnly()" />
                  {{ 'probation.list.openOnly' | translate }}
                </label>
              </ng-template>
            </gl-data-table>
          </section>
        </div>
      </div>
    </gl-app-shell-layout>
  `,
  styleUrl: './probation-list.page.scss',
})
export class ProbationListPage {
  private readonly probationService = inject(ProbationService);
  private readonly employeeService = inject(EmployeeService);
  private readonly contractService = inject(ContractService);
  private readonly toastService = inject(ToastService);
  private readonly router = inject(Router);
  private readonly translate = inject(TranslateService);

  protected readonly employees = signal<Employee[]>([]);
  protected readonly employeeOptions = computed(() =>
    this.employees().map((e) => ({ label: `${e.fullName} (${e.employeeNumber})`, value: e.id })),
  );
  protected readonly contracts = signal<Contract[]>([]);
  protected readonly contractFieldOptions = computed<readonly FieldOption[]>(() => this.contracts().map((c) => ({ id: c.id, label: c.contractNumber })));
  protected readonly employeeFieldOptions = computed<readonly FieldOption[]>(() => this.employees().map((e) => ({ id: e.id, label: `${e.fullName} (${e.employeeNumber})` })));
  protected readonly records = signal<ProbationRecordSummary[]>([]);
  protected readonly starting = signal(false);
  protected readonly openOnly = signal(true);

  protected readonly activeFilterSummary = computed(() => (this.openOnly() ? [this.translate.instant('probation.list.openOnly')] : []));

  protected readonly columns = computed<DataTableColumn<ProbationRecordSummary>[]>(() => {
    this.translate.currentLang();
    return [
      {
        key: 'employee',
        header: this.translate.instant('probation.list.employee'),
        alwaysVisible: true,
        cell: (row) => `${row.employeeName} (${row.employeeNumber})`,
      },
      { key: 'start', header: this.translate.instant('probation.list.startColumn'), cell: (row) => row.startDate },
      { key: 'currentEnd', header: this.translate.instant('probation.list.currentEnd'), cell: (row) => row.currentEndDate },
      { key: 'extensions', header: this.translate.instant('probation.list.extensions'), cell: (row) => String(row.extensionCount) },
      { key: 'status', header: this.translate.instant('common.status'), cell: (row) => this.translate.instant('probation.statuses.' + this.statusKey(row.status)), tone: (row) => statusBadgeTone(row.status) },
    ];
  });

  private static readonly FIELDS: readonly FieldDefinition[] = [
    { key: 'employeeId', fieldType: 'select', required: true },
    { key: 'contractId', fieldType: 'select' },
    { key: 'startDate', fieldType: 'date', required: true },
    { key: 'periodMonths', fieldType: 'number', required: true, validators: [Validators.min(1)] },
  ];

  protected readonly startForm = buildFormGroup({ id: 'probation-start', fields: ProbationListPage.FIELDS }, { periodMonths: 3 });
  protected readonly formState = trackFormInstanceState(this.startForm);

  protected readonly formDefinition = computed<FormDefinition>(() => {
    this.translate.currentLang();
    return {
      id: 'probation-start',
      fields: [
        { ...ProbationListPage.FIELDS[0], label: this.translate.instant('probation.list.employee'), props: { options: this.employeeFieldOptions(), filter: true, placeholder: this.translate.instant('probation.list.selectEmployeePlaceholder') } },
        { ...ProbationListPage.FIELDS[1], label: this.translate.instant('probation.list.contractLabel'), props: { options: this.contractFieldOptions(), showClear: true, placeholder: this.translate.instant('probation.list.nonePlaceholder') } },
        { ...ProbationListPage.FIELDS[2], label: this.translate.instant('probation.list.startDate'), props: { placeholder: this.translate.instant('probation.dateFormatPlaceholder') } },
        { ...ProbationListPage.FIELDS[3], label: this.translate.instant('probation.list.periodMonths') },
      ],
    };
  });

  constructor() {
    registerDefaultFields(inject(FieldRegistryService));
    this.employeeService.list(null, null, null, false, 1, 200).subscribe((page) => this.employees.set([...page.items]));
    this.contractService.list(null, null, null, 1, 200).subscribe((page) => this.contracts.set([...page.items]));
    this.load();
  }

  protected statusKey(status: string): string {
    return status.charAt(0).toLowerCase() + status.slice(1);
  }

  protected toggleOpenOnly(): void {
    this.openOnly.update((value) => !value);
    this.load();
  }

  protected openRecord(record: ProbationRecordSummary): void {
    this.router.navigate(['/probation', record.id]);
  }

  protected startProbation(): void {
    if (this.startForm.invalid) {
      return;
    }

    const value = this.startForm.getRawValue();

    if (!value.employeeId) {
      return;
    }

    this.starting.set(true);

    this.probationService.start(value.employeeId, value.contractId, value.startDate, value.periodMonths, crypto.randomUUID()).subscribe({
      next: (result) => {
        this.toastService.success(this.translate.instant('probation.toast.started'));
        this.starting.set(false);
        this.startForm.reset({ periodMonths: 3 });
        this.router.navigate(['/probation', result.id]);
      },
      error: () => {
        this.toastService.error(this.translate.instant('probation.toast.startFailed'));
        this.starting.set(false);
      },
    });
  }

  protected load(): void {
    this.probationService.list(null, null, this.openOnly(), 1, 200).subscribe((page) => this.records.set([...page.items]));
  }
}
