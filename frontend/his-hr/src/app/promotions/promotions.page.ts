import { ChangeDetectionStrategy, Component, computed, inject, signal } from '@angular/core';
import { RouterLink } from '@angular/router';
import { FormBuilder, FormsModule, ReactiveFormsModule, Validators } from '@angular/forms';
import {
  AppShellLayoutComponent, ButtonComponent, DataTableComponent, DataTableFiltersDirective, InputComponent,
  ToastService, type DataTableColumn,
} from '@greenland/his-shared';
import { TranslatePipe, TranslateService } from '@ngx-translate/core';
import { SelectModule } from 'primeng/select';
import { HrNavComponent } from '../shared/hr-nav.component';
import { Employee } from '../employees/employee.models';
import { EmployeeService } from '../employees/employee.service';
import { Position } from '../positions/position.models';
import { PositionService } from '../positions/position.service';
import { PromoteEmployeeResult, PromotionHistory } from './promotions.models';
import { PromotionService } from './promotions.service';

@Component({
  selector: 'his-hr-promotions-page',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [
    AppShellLayoutComponent,
    ButtonComponent,
    InputComponent,
    ReactiveFormsModule,
    FormsModule,
    RouterLink,
    SelectModule,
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

      <div class="master-data-page">
        <div class="master-data-page__grid">
          <section class="master-data-page__card">
            <h2 class="master-data-page__card-title">{{ 'promotions.form.cardTitle' | translate }}</h2>

            <form [formGroup]="form" (ngSubmit)="promote()" class="master-data-page__form">
              <label class="master-data-page__field" for="promotion-employee-id">
                {{ 'promotions.employee' | translate }} <span aria-hidden="true">*</span>
                <p-select
                  inputId="promotion-employee-id"
                  formControlName="employeeId"
                  [options]="employeeOptions()"
                  optionLabel="label"
                  optionValue="value"
                  [placeholder]="'promotions.selectEmployee' | translate"
                  [filter]="true"
                  fluid
                />
              </label>

              <label class="master-data-page__field" for="promotion-new-position-id">
                {{ 'promotions.form.newPosition' | translate }} <span aria-hidden="true">*</span>
                <p-select
                  inputId="promotion-new-position-id"
                  formControlName="newPositionId"
                  [options]="positionOptions()"
                  optionLabel="label"
                  optionValue="value"
                  [placeholder]="'promotions.form.selectPosition' | translate"
                  [filter]="true"
                  fluid
                />
              </label>

              <label class="master-data-page__field" for="promotion-new-manager-id">
                {{ 'promotions.form.newManager' | translate }}
                <p-select
                  inputId="promotion-new-manager-id"
                  formControlName="newManagerId"
                  [options]="employees()"
                  optionLabel="fullName"
                  optionValue="id"
                  [placeholder]="'promotions.form.noneOption' | translate"
                  [showClear]="true"
                  [filter]="true"
                  fluid
                />
              </label>

              <gl-input
                type="date"
                [label]="'promotions.form.effectiveDate' | translate"
                formControlName="effectiveDate"
                [required]="true"
                [placeholder]="'promotions.form.datePlaceholder' | translate"
              />
              <gl-input
                [label]="'promotions.form.reason' | translate"
                formControlName="reason"
                [placeholder]="'promotions.form.optionalPlaceholder' | translate"
              />
              <gl-input
                [label]="'promotions.form.proposedSalary' | translate"
                type="number"
                formControlName="proposedSalary"
                [placeholder]="'promotions.form.optionalPlaceholder' | translate"
              />

              @if (form.controls.proposedSalary.value) {
                <gl-input
                  [label]="'promotions.form.justification' | translate"
                  formControlName="justification"
                  [placeholder]="'promotions.form.optionalPlaceholder' | translate"
                />
                <gl-input
                  [label]="'promotions.form.departmentBudgetAmount' | translate"
                  type="number"
                  formControlName="departmentBudgetAmount"
                  [placeholder]="'promotions.form.optionalPlaceholder' | translate"
                />
              }

              <div class="master-data-page__form-actions">
                <gl-button [loading]="promoting()" [disabled]="form.invalid" (pressed)="promote()">
                  {{ 'promotions.form.submit' | translate }}
                </gl-button>
              </div>
            </form>

            @if (lastResult(); as result) {
              <p>{{ 'promotions.result.recorded' | translate }}</p>
              @if (result.compensationChangeRequestId) {
                <p>
                  {{ 'promotions.result.compensationRequestCreated' | translate }}
                  <a [routerLink]="['/compensation-requests', result.compensationChangeRequestId]">
                    {{ 'promotions.result.approveLink' | translate }}
                  </a>
                </p>
              }
            }
          </section>

          <section class="master-data-page__card">
            <gl-data-table
              [items]="history()"
              [columns]="columns()"
              [lazy]="false"
              [rowKey]="'assignmentId'"
              [title]="'promotions.history.cardTitle' | translate"
              [showFiltersButton]="true"
              [activeFilterSummary]="activeFilterSummary()"
              (clearFilters)="setHistoryEmployee(null)"
            >
              <ng-template glFilters>
                <label class="master-data-page__field" for="promotion-sel-4">
                  {{ 'promotions.employee' | translate }}
                  <p-select
                    inputId="promotion-sel-4"
                    [ngModel]="historyEmployeeId()"
                    [ngModelOptions]="{ standalone: true }"
                    (ngModelChange)="setHistoryEmployee($event)"
                    [options]="employees()"
                    optionLabel="fullName"
                    optionValue="id"
                    [placeholder]="'promotions.history.allEmployees' | translate"
                    [showClear]="true"
                    [filter]="true"
                    fluid
                  />
                </label>
              </ng-template>
            </gl-data-table>
          </section>
        </div>
      </div>
    </gl-app-shell-layout>
  `,
  styleUrl: '../privileges/privileges.page.scss',
})
export class PromotionsPage {
  private readonly promotionService = inject(PromotionService);
  private readonly employeeService = inject(EmployeeService);
  private readonly positionService = inject(PositionService);
  private readonly toastService = inject(ToastService);
  private readonly formBuilder = inject(FormBuilder);
  private readonly translate = inject(TranslateService);

  protected readonly employees = signal<Employee[]>([]);
  protected readonly employeeOptions = computed(() => this.employees().map((x) => ({ label: `${x.employeeNumber} — ${x.fullName}`, value: x.id })));
  protected readonly positions = signal<Position[]>([]);
  protected readonly positionOptions = computed(() => this.positions().map((x) => ({ label: `${x.code} — ${x.jobName}`, value: x.id })));
  protected readonly history = signal<PromotionHistory[]>([]);
  protected readonly promoting = signal(false);
  protected readonly lastResult = signal<PromoteEmployeeResult | null>(null);
  protected readonly historyEmployeeId = signal<string | null>(null);

  protected readonly activeFilterSummary = computed(() => {
    const id = this.historyEmployeeId();
    if (!id) return [];
    const match = this.employees().find((e) => e.id === id);
    return match ? [match.fullName] : [];
  });

  protected readonly columns = computed<DataTableColumn<PromotionHistory>[]>(() => {
    this.translate.currentLang();
    return [
      { key: 'employee', header: this.translate.instant('promotions.employee'), alwaysVisible: true, cell: (h) => h.employeeName },
      { key: 'position', header: this.translate.instant('promotions.history.columnPosition'), cell: (h) => h.positionCode },
      { key: 'effectiveFrom', header: this.translate.instant('promotions.history.columnEffectiveFrom'), cell: (h) => h.effectiveFrom },
      { key: 'effectiveTo', header: this.translate.instant('promotions.history.columnEffectiveTo'), cell: (h) => h.effectiveTo ?? '—' },
      { key: 'reason', header: this.translate.instant('promotions.form.reason'), cell: (h) => h.reason ?? '—' },
    ];
  });

  protected readonly form = this.formBuilder.nonNullable.group({
    employeeId: [null as string | null, Validators.required],
    newPositionId: [null as string | null, Validators.required],
    newManagerId: [null as string | null],
    effectiveDate: ['', Validators.required],
    reason: [''],
    proposedSalary: [null as number | null],
    justification: [''],
    departmentBudgetAmount: [null as number | null],
  });

  constructor() {
    this.employeeService.list(null, null, null, false, 1, 200).subscribe((page) => this.employees.set([...page.items]));
    this.positionService.list(null, null, null, null, false, 1, 200).subscribe((page) => this.positions.set([...page.items]));
    this.loadHistory();
  }

  protected promote(): void {
    if (this.form.invalid) {
      return;
    }

    const value = this.form.getRawValue();

    if (!value.employeeId || !value.newPositionId) {
      return;
    }

    this.promoting.set(true);

    this.promotionService
      .promote(
        {
          employeeId: value.employeeId,
          newPositionId: value.newPositionId,
          newManagerId: value.newManagerId,
          effectiveDate: value.effectiveDate,
          reason: value.reason || null,
          proposedSalary: value.proposedSalary,
          justification: value.proposedSalary ? value.justification || null : null,
          departmentBudgetAmount: value.proposedSalary ? value.departmentBudgetAmount : null,
        },
        crypto.randomUUID(),
      )
      .subscribe({
        next: (result) => {
          this.toastService.success(this.translate.instant('promotions.toast.recorded'));
          this.lastResult.set(result);
          this.promoting.set(false);
          this.form.reset();
          this.loadHistory();
        },
        error: () => {
          this.toastService.error(this.translate.instant('promotions.toast.recordFailed'));
          this.promoting.set(false);
        },
      });
  }

  protected setHistoryEmployee(employeeId: string | null): void {
    this.historyEmployeeId.set(employeeId);
    this.loadHistory();
  }

  private loadHistory(): void {
    this.promotionService.list(this.historyEmployeeId()).subscribe((page) => this.history.set([...page.items]));
  }
}
