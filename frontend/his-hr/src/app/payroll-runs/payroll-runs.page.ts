import { ChangeDetectionStrategy, Component, computed, inject, signal } from '@angular/core';
import { Router } from '@angular/router';
import {
  AppShellLayoutComponent, ButtonComponent, DataTableCellDirective, DataTableComponent,
  statusBadgeTone, ToastService, type DataTableColumn,
} from '@greenland/his-shared';
import type { FieldDefinition, FieldOption, FormDefinition } from '@greenland/forms';
import { DynamicFormComponent, FieldRegistryService, buildFormGroup, registerDefaultFields, trackFormInstanceState } from '@greenland/forms';
import { TranslatePipe, TranslateService } from '@ngx-translate/core';
import { HrNavComponent } from '../shared/hr-nav.component';
import { Facility } from '../facilities/facility.models';
import { FacilityService } from '../facilities/facility.service';
import { PAYROLL_RUN_STATUSES, PAYROLL_RUN_TYPES, PayrollRun } from './payroll-runs.models';
import { PayrollRunService } from './payroll-runs.service';

@Component({
  selector: 'his-hr-payroll-runs-page',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [
    AppShellLayoutComponent, ButtonComponent, DynamicFormComponent,
    DataTableCellDirective, DataTableComponent, HrNavComponent, TranslatePipe,
  ],
  template: `
    <gl-app-shell-layout [showThemeToggle]="true">
      <div gl-sidebar-nav>
        <his-hr-nav />
      </div>

      <div class="master-data-page">
        <h1>{{ 'payrollRuns.list.title' | translate }}</h1>

        <div class="master-data-page__grid">
          <section class="master-data-page__card">
            <h2 class="master-data-page__card-title">{{ 'payrollRuns.list.newSectionTitle' | translate }}</h2>

            <form (ngSubmit)="create()" class="master-data-page__form">
              <pf-dynamic-form [definition]="formDefinition()" [form]="form" />
              <div class="master-data-page__form-actions">
                <gl-button [loading]="creating()" [disabled]="!formState.valid()" (pressed)="create()">{{ 'payrollRuns.list.createButton' | translate }}</gl-button>
              </div>
            </form>
          </section>

          <section class="master-data-page__card">
            <gl-data-table
              [items]="runs()"
              [columns]="columns()"
              [lazy]="false"
              [clickableRows]="true"
              [rowKey]="'id'"
              [title]="'payrollRuns.list.runsSectionTitle' | translate"
              (rowClick)="open($event)"
            >
              <ng-template glCell="status" let-r>
                <span class="master-data-page__badge" [class]="'master-data-page__badge--' + badgeTone(r.status)">{{ statusLabel(r.status) }}</span>
              </ng-template>
            </gl-data-table>
          </section>
        </div>
      </div>
    </gl-app-shell-layout>
  `,
  styleUrl: '../privileges/privileges.page.scss',
})
export class PayrollRunsPage {
  private readonly runService = inject(PayrollRunService);
  private readonly facilityService = inject(FacilityService);
  private readonly toastService = inject(ToastService);
  private readonly router = inject(Router);
  private readonly translate = inject(TranslateService);
  protected readonly badgeTone = statusBadgeTone;

  protected readonly runTypes = computed(() => {
    this.translate.currentLang();
    return PAYROLL_RUN_TYPES.map((t) => ({ value: t.value, label: this.translate.instant(`payrollRuns.types.${t.translationKey}`) }));
  });
  protected readonly runTypeFieldOptions = computed<readonly FieldOption[]>(() => this.runTypes().map((t) => ({ id: String(t.value), label: t.label })));
  protected readonly facilities = signal<Facility[]>([]);
  protected readonly facilityFieldOptions = computed<readonly FieldOption[]>(() => this.facilities().map((f) => ({ id: f.id, label: f.name })));
  protected readonly runs = signal<PayrollRun[]>([]);
  protected readonly runFieldOptions = computed<readonly FieldOption[]>(() => this.runs().map((r) => ({ id: r.id, label: r.payrollRunNumber })));
  protected readonly creating = signal(false);

  protected readonly columns = computed<DataTableColumn<PayrollRun>[]>(() => {
    this.translate.currentLang();
    return [
      { key: 'payrollRunNumber', header: this.translate.instant('payrollRuns.list.columnRunNumber'), alwaysVisible: true, cell: (row) => row.payrollRunNumber },
      { key: 'facility', header: this.translate.instant('common.facility'), cell: (row) => row.facilityName ?? this.translate.instant('payrollRuns.allFacilities') },
      { key: 'type', header: this.translate.instant('common.type'), cell: (row) => this.runTypeLabel(row.runType) },
      { key: 'period', header: this.translate.instant('payrollRuns.list.columnPeriod'), cell: (row) => `${row.payPeriodStart} – ${row.payPeriodEnd}` },
      { key: 'status', header: this.translate.instant('common.status'), exportable: false },
    ];
  });

  private static readonly FIELDS: readonly FieldDefinition[] = [
    { key: 'payrollRunNumber', fieldType: 'text', required: true },
    { key: 'facilityId', fieldType: 'select' },
    { key: 'runType', fieldType: 'select', required: true },
    { key: 'payPeriodStart', fieldType: 'date', required: true },
    { key: 'payPeriodEnd', fieldType: 'date', required: true },
    { key: 'adjustsPayrollRunId', fieldType: 'select' },
  ];

  protected readonly form = buildFormGroup({ id: 'payroll-run', fields: PayrollRunsPage.FIELDS }, { runType: '1' });
  protected readonly formState = trackFormInstanceState(this.form);

  protected readonly formDefinition = computed<FormDefinition>(() => {
    this.translate.currentLang();
    return {
      id: 'payroll-run',
      fields: [
        { ...PayrollRunsPage.FIELDS[0], label: this.translate.instant('payrollRuns.list.runNumber'), props: { placeholder: this.translate.instant('payrollRuns.list.runNumberPlaceholder') } },
        { ...PayrollRunsPage.FIELDS[1], label: this.translate.instant('payrollRuns.list.facilityLabel'), props: { options: this.facilityFieldOptions(), showClear: true, placeholder: this.translate.instant('payrollRuns.allFacilities') } },
        { ...PayrollRunsPage.FIELDS[2], label: this.translate.instant('payrollRuns.list.runType'), props: { options: this.runTypeFieldOptions() } },
        { ...PayrollRunsPage.FIELDS[3], label: this.translate.instant('payrollRuns.list.payPeriodStart'), props: { placeholder: this.translate.instant('payrollRuns.list.datePlaceholder') } },
        { ...PayrollRunsPage.FIELDS[4], label: this.translate.instant('payrollRuns.list.payPeriodEnd'), props: { placeholder: this.translate.instant('payrollRuns.list.datePlaceholder') } },
        { ...PayrollRunsPage.FIELDS[5], label: this.translate.instant('payrollRuns.list.adjustsRun'), props: { options: this.runFieldOptions(), showClear: true, placeholder: this.translate.instant('payrollRuns.list.none') } },
      ],
    };
  });

  constructor() {
    registerDefaultFields(inject(FieldRegistryService));
    this.facilityService.list(null, null, false, 1, 200).subscribe((page) => this.facilities.set([...page.items]));
    this.loadRuns();
  }

  protected runTypeLabel(name: string): string {
    const type = PAYROLL_RUN_TYPES.find((t) => t.name === name);
    return type ? this.translate.instant(`payrollRuns.types.${type.translationKey}`) : name;
  }

  protected statusLabel(status: string): string {
    const s = PAYROLL_RUN_STATUSES.find((x) => x.name === status);
    return s ? this.translate.instant(`payrollRuns.statuses.${s.translationKey}`) : status;
  }

  protected create(): void {
    if (this.form.invalid) {
      return;
    }

    const value = this.form.getRawValue();
    this.creating.set(true);

    this.runService.create({ ...value, runType: Number(value.runType) }, crypto.randomUUID()).subscribe({
      next: (result) => {
        this.toastService.success(this.translate.instant('payrollRuns.toast.created'));
        this.creating.set(false);
        this.router.navigate(['/payroll-runs', result.id]);
      },
      error: () => {
        this.toastService.error(this.translate.instant('payrollRuns.toast.createFailed'));
        this.creating.set(false);
      },
    });
  }

  protected open(run: PayrollRun): void {
    this.router.navigate(['/payroll-runs', run.id]);
  }

  private loadRuns(): void {
    this.runService.list(null, null).subscribe((runs) => this.runs.set([...runs]));
  }
}
