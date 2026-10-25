import { ChangeDetectionStrategy, Component, computed, inject, signal } from '@angular/core';
import { Router } from '@angular/router';
import { FormBuilder, ReactiveFormsModule, Validators } from '@angular/forms';
import {
  AppShellLayoutComponent, ButtonComponent, DataTableCellDirective, DataTableComponent, InputComponent,
  statusBadgeTone, ToastService, type DataTableColumn,
} from '@greenland/his-shared';
import { TranslatePipe, TranslateService } from '@ngx-translate/core';
import { SelectModule } from 'primeng/select';
import { HrNavComponent } from '../shared/hr-nav.component';
import { Facility } from '../facilities/facility.models';
import { FacilityService } from '../facilities/facility.service';
import { PAYROLL_RUN_STATUSES, PAYROLL_RUN_TYPES, PayrollRun } from './payroll-runs.models';
import { PayrollRunService } from './payroll-runs.service';

@Component({
  selector: 'his-hr-payroll-runs-page',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [
    AppShellLayoutComponent, ButtonComponent, InputComponent, ReactiveFormsModule, SelectModule,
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

            <form [formGroup]="form" (ngSubmit)="create()" class="master-data-page__form">
              <gl-input
                [label]="'payrollRuns.list.runNumber' | translate"
                formControlName="payrollRunNumber"
                [required]="true"
                [placeholder]="'payrollRuns.list.runNumberPlaceholder' | translate"
              />

              <label class="master-data-page__field" for="run-facility">
                {{ 'payrollRuns.list.facilityLabel' | translate }}
                <p-select
                  inputId="run-facility"
                  formControlName="facilityId"
                  [options]="facilities()"
                  optionLabel="name"
                  optionValue="id"
                  [placeholder]="'payrollRuns.allFacilities' | translate"
                  [showClear]="true"
                  fluid
                />
              </label>

              <label class="master-data-page__field" for="run-type">
                {{ 'payrollRuns.list.runType' | translate }} <span aria-hidden="true">*</span>
                <p-select
                  inputId="run-type"
                  formControlName="runType"
                  [options]="runTypes()"
                  optionLabel="label"
                  optionValue="value"
                  fluid
                />
              </label>

              <div class="eval-page__row">
                <gl-input
                  [label]="'payrollRuns.list.payPeriodStart' | translate"
                  type="date"
                  [placeholder]="'payrollRuns.list.datePlaceholder' | translate"
                  formControlName="payPeriodStart"
                  [required]="true"
                />
                <gl-input
                  [label]="'payrollRuns.list.payPeriodEnd' | translate"
                  type="date"
                  [placeholder]="'payrollRuns.list.datePlaceholder' | translate"
                  formControlName="payPeriodEnd"
                  [required]="true"
                />
              </div>

              <label class="master-data-page__field" for="run-adjusts">
                {{ 'payrollRuns.list.adjustsRun' | translate }}
                <p-select
                  inputId="run-adjusts"
                  formControlName="adjustsPayrollRunId"
                  [options]="runs()"
                  optionLabel="payrollRunNumber"
                  optionValue="id"
                  [placeholder]="'payrollRuns.list.none' | translate"
                  [showClear]="true"
                  fluid
                />
              </label>

              <div class="master-data-page__form-actions">
                <gl-button [loading]="creating()" [disabled]="form.invalid" (pressed)="create()">{{ 'payrollRuns.list.createButton' | translate }}</gl-button>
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
  private readonly formBuilder = inject(FormBuilder);
  private readonly translate = inject(TranslateService);
  protected readonly badgeTone = statusBadgeTone;

  protected readonly runTypes = computed(() => {
    this.translate.currentLang();
    return PAYROLL_RUN_TYPES.map((t) => ({ value: t.value, label: this.translate.instant(`payrollRuns.types.${t.translationKey}`) }));
  });
  protected readonly facilities = signal<Facility[]>([]);
  protected readonly runs = signal<PayrollRun[]>([]);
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

  protected readonly form = this.formBuilder.nonNullable.group({
    payrollRunNumber: ['', Validators.required],
    facilityId: [null as string | null],
    runType: [1, Validators.required],
    payPeriodStart: ['', Validators.required],
    payPeriodEnd: ['', Validators.required],
    adjustsPayrollRunId: [null as string | null],
  });

  constructor() {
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

    this.runService.create(value, crypto.randomUUID()).subscribe({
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
