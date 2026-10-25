import { ChangeDetectionStrategy, Component, computed, inject, signal } from '@angular/core';
import { Router } from '@angular/router';
import { FormBuilder, ReactiveFormsModule, Validators } from '@angular/forms';
import {
  AppShellLayoutComponent, ButtonComponent, DataTableCellDirective, DataTableComponent, InputComponent, ToastService, type DataTableColumn,
} from '@greenland/his-shared';
import { TranslatePipe, TranslateService } from '@ngx-translate/core';
import { SelectModule } from 'primeng/select';
import { TagModule } from 'primeng/tag';
import { HrNavComponent } from '../shared/hr-nav.component';
import { Employee } from '../employees/employee.models';
import { EmployeeService } from '../employees/employee.service';
import { Position } from '../positions/position.models';
import { PositionService } from '../positions/position.service';
import { RISK_LEVELS, SuccessionPlan } from './succession-plans.models';
import { SuccessionPlanService } from './succession-plans.service';

@Component({
  selector: 'his-hr-succession-plans-page',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [AppShellLayoutComponent, ButtonComponent, InputComponent, ReactiveFormsModule, SelectModule, DataTableCellDirective, DataTableComponent, TagModule, HrNavComponent, TranslatePipe],
  template: `
    <gl-app-shell-layout [showThemeToggle]="true">
      <div gl-sidebar-nav>
        <his-hr-nav />
      </div>

      <div class="master-data-page">
        <h1>{{ 'successionPlans.list.title' | translate }}</h1>

        <div class="master-data-page__grid">
          <section class="master-data-page__card">
            <h2 class="master-data-page__card-title">{{ 'successionPlans.list.newPlanTitle' | translate }}</h2>

            <form [formGroup]="form" (ngSubmit)="create()" class="master-data-page__form">
              <label class="master-data-page__field" for="succession-position-id">
                {{ 'successionPlans.fields.position' | translate }} <span aria-hidden="true">*</span>
                <p-select
                  inputId="succession-position-id"
                  formControlName="positionId"
                  [options]="positionOptions()"
                  optionLabel="label"
                  optionValue="value"
                  [placeholder]="'successionPlans.list.selectPositionPlaceholder' | translate"
                  [filter]="true"
                  fluid
                />
              </label>

              <label class="master-data-page__field" for="succession-current-holder-employee-id">
                {{ 'successionPlans.list.currentHolderOptionalLabel' | translate }}
                <p-select
                  inputId="succession-current-holder-employee-id"
                  formControlName="currentHolderEmployeeId"
                  [options]="employees()"
                  optionLabel="fullName"
                  optionValue="id"
                  [placeholder]="'successionPlans.fields.vacantPlaceholder' | translate"
                  [showClear]="true"
                  [filter]="true"
                  fluid
                />
              </label>

              <label class="master-data-page__field" for="succession-risk-of-vacancy">
                {{ 'successionPlans.fields.riskOfVacancy' | translate }}
                <p-select
                  inputId="succession-risk-of-vacancy"
                  formControlName="riskOfVacancy"
                  [options]="riskLevels()"
                  optionLabel="label"
                  optionValue="value"
                  fluid
                />
              </label>

              <gl-input [label]="'successionPlans.fields.notes' | translate" formControlName="notes" [placeholder]="'successionPlans.fields.optionalPlaceholder' | translate" />

              <div class="master-data-page__form-actions">
                <gl-button [loading]="creating()" [disabled]="form.invalid" (pressed)="create()">{{ 'successionPlans.list.createButton' | translate }}</gl-button>
              </div>
            </form>
          </section>

          <section class="master-data-page__card">
            <gl-data-table
              [items]="plans()"
              [columns]="columns()"
              [lazy]="false"
              [clickableRows]="true"
              [rowKey]="'id'"
              [title]="'successionPlans.list.plansTitle' | translate"
              (rowClick)="open($event)"
            >
              <ng-template glCell="status" let-p>
                <p-tag [severity]="p.isActive ? 'success' : 'secondary'" [value]="(p.isActive ? 'common.active' : 'common.inactive') | translate" />
              </ng-template>
            </gl-data-table>
          </section>
        </div>
      </div>
    </gl-app-shell-layout>
  `,
  styleUrl: '../privileges/privileges.page.scss',
})
export class SuccessionPlansPage {
  private readonly planService = inject(SuccessionPlanService);
  private readonly employeeService = inject(EmployeeService);
  private readonly positionService = inject(PositionService);
  private readonly toastService = inject(ToastService);
  private readonly router = inject(Router);
  private readonly formBuilder = inject(FormBuilder);
  protected readonly translate = inject(TranslateService);

  protected readonly riskLevels = computed(() => {
    this.translate.currentLang();
    return RISK_LEVELS.map((r) => ({ value: r.value, label: this.translate.instant(`successionPlans.riskLevels.${r.translationKey}`) }));
  });
  protected readonly employees = signal<Employee[]>([]);
  protected readonly positions = signal<Position[]>([]);
  protected readonly positionOptions = computed(() => this.positions().map((x) => ({ label: `${x.code} — ${x.jobName}`, value: x.id })));
  protected readonly plans = signal<SuccessionPlan[]>([]);
  protected readonly creating = signal(false);

  protected readonly form = this.formBuilder.nonNullable.group({
    positionId: [null as string | null, Validators.required],
    currentHolderEmployeeId: [null as string | null],
    riskOfVacancy: [1],
    notes: [''],
  });

  protected readonly columns = computed<DataTableColumn<SuccessionPlan>[]>(() => {
    this.translate.currentLang();
    return [
      { key: 'position', header: this.translate.instant('successionPlans.fields.position'), alwaysVisible: true, cell: (row) => row.positionCode },
      { key: 'currentHolder', header: this.translate.instant('successionPlans.fields.currentHolder'), cell: (row) => row.currentHolderName ?? this.translate.instant('successionPlans.list.vacant') },
      { key: 'risk', header: this.translate.instant('successionPlans.fields.risk'), cell: (row) => this.riskLevelLabel(row.riskOfVacancy) },
      { key: 'status', header: this.translate.instant('common.status'), exportable: false },
    ];
  });

  constructor() {
    this.employeeService.list(null, null, null, false, 1, 200).subscribe((page) => this.employees.set([...page.items]));
    this.positionService.list(null, null, null, null, false, 1, 200).subscribe((page) => this.positions.set([...page.items]));
    this.loadPlans();
  }

  protected riskLevelLabel(name: string): string {
    const level = RISK_LEVELS.find((r) => r.name === name);
    return level ? this.translate.instant(`successionPlans.riskLevels.${level.translationKey}`) : name;
  }

  protected create(): void {
    if (this.form.invalid) {
      return;
    }

    const value = this.form.getRawValue();

    if (!value.positionId) {
      return;
    }

    this.creating.set(true);

    this.planService
      .create(
        { positionId: value.positionId, currentHolderEmployeeId: value.currentHolderEmployeeId, riskOfVacancy: value.riskOfVacancy, notes: value.notes || null },
        crypto.randomUUID(),
      )
      .subscribe({
        next: (id) => {
          this.toastService.success(this.translate.instant('successionPlans.toast.created'));
          this.creating.set(false);
          this.router.navigate(['/succession-plans', id]);
        },
        error: () => {
          this.toastService.error(this.translate.instant('successionPlans.toast.createFailed'));
          this.creating.set(false);
        },
      });
  }

  protected open(plan: SuccessionPlan): void {
    this.router.navigate(['/succession-plans', plan.id]);
  }

  private loadPlans(): void {
    this.planService.list(null, null, null).subscribe((page) => this.plans.set([...page.items]));
  }
}
