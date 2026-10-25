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
import { Employee } from '../employees/employee.models';
import { EmployeeService } from '../employees/employee.service';
import { COMPENSATION_CHANGE_TYPES, COMPENSATION_REQUEST_STATUSES, CompensationChangeRequest } from './compensation-requests.models';
import { CompensationRequestService } from './compensation-requests.service';

@Component({
  selector: 'his-hr-compensation-requests-page',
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
        <div class="master-data-page__grid">
          <section class="master-data-page__card">
            <h2 class="master-data-page__card-title">{{ 'compensationRequests.list.newTitle' | translate }}</h2>

            <form [formGroup]="form" (ngSubmit)="create()" class="master-data-page__form">
              <label class="master-data-page__field" for="compensation-employee">
                {{ 'compensationRequests.list.employee' | translate }} <span aria-hidden="true">*</span>
                <p-select
                  inputId="compensation-employee"
                  formControlName="employeeId"
                  [options]="employeeOptions()"
                  optionLabel="label"
                  optionValue="value"
                  [placeholder]="'compensationRequests.list.selectEmployeePlaceholder' | translate"
                  [filter]="true"
                  fluid
                />
              </label>

              <label class="master-data-page__field" for="compensation-change-type">
                {{ 'compensationRequests.list.changeType' | translate }}
                <p-select
                  inputId="compensation-change-type"
                  formControlName="changeType"
                  [options]="changeTypeOptions()"
                  optionLabel="label"
                  optionValue="value"
                  fluid
                />
              </label>

              <gl-input [label]="'compensationRequests.list.proposedSalary' | translate" type="number" formControlName="proposedSalary" [required]="true" />
              <gl-input
                [label]="'compensationRequests.list.effectiveDate' | translate"
                type="date"
                placeholder="YYYY-MM-DD"
                formControlName="effectiveDate"
                [required]="true"
              />
              <gl-input
                [label]="'compensationRequests.list.justification' | translate"
                formControlName="justification"
                [placeholder]="'compensationRequests.list.optionalPlaceholder' | translate"
              />

              <div class="eval-page__row">
                <gl-input
                  [label]="'compensationRequests.list.performanceScore' | translate"
                  type="number"
                  formControlName="performanceScore"
                  [placeholder]="'compensationRequests.list.optionalPlaceholder' | translate"
                />
                <gl-input
                  [label]="'compensationRequests.list.departmentBudgetAmount' | translate"
                  type="number"
                  formControlName="departmentBudgetAmount"
                  [placeholder]="'compensationRequests.list.optionalPlaceholder' | translate"
                />
              </div>

              <div class="master-data-page__form-actions">
                <gl-button [loading]="creating()" [disabled]="form.invalid" (pressed)="create()">
                  {{ 'compensationRequests.list.createRequest' | translate }}
                </gl-button>
              </div>
            </form>
          </section>

          <section class="master-data-page__card">
            <gl-data-table
              [items]="requests()"
              [columns]="columns()"
              [lazy]="false"
              [clickableRows]="true"
              [rowKey]="'id'"
              [title]="'compensationRequests.list.requestsTitle' | translate"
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
export class CompensationRequestsPage {
  private readonly requestService = inject(CompensationRequestService);
  private readonly employeeService = inject(EmployeeService);
  private readonly toastService = inject(ToastService);
  private readonly router = inject(Router);
  private readonly formBuilder = inject(FormBuilder);
  private readonly translate = inject(TranslateService);

  protected readonly changeTypeOptions = computed(() => {
    this.translate.currentLang();
    return COMPENSATION_CHANGE_TYPES.map((t) => ({ value: t.value, label: this.translate.instant(`compensationRequests.changeTypes.${t.translationKey}`) }));
  });
  protected readonly badgeTone = statusBadgeTone;
  protected readonly employees = signal<Employee[]>([]);
  protected readonly employeeOptions = computed(() => this.employees().map((e) => ({ label: `${e.employeeNumber} — ${e.fullName}`, value: e.id })));
  protected readonly requests = signal<CompensationChangeRequest[]>([]);
  protected readonly creating = signal(false);

  protected readonly columns = computed<DataTableColumn<CompensationChangeRequest>[]>(() => {
    this.translate.currentLang();
    return [
      { key: 'employee', header: this.translate.instant('compensationRequests.list.employee'), alwaysVisible: true, cell: (r) => r.employeeName },
      { key: 'type', header: this.translate.instant('common.type'), cell: (r) => this.changeTypeLabel(r.changeType) },
      { key: 'current', header: this.translate.instant('compensationRequests.list.columnCurrent'), cell: (r) => String(r.currentSalary) },
      { key: 'proposed', header: this.translate.instant('compensationRequests.list.columnProposed'), cell: (r) => String(r.proposedSalary) },
      { key: 'effective', header: this.translate.instant('compensationRequests.list.columnEffective'), cell: (r) => r.effectiveDate },
      { key: 'status', header: this.translate.instant('common.status'), exportable: false },
    ];
  });

  protected readonly form = this.formBuilder.nonNullable.group({
    employeeId: [null as string | null, Validators.required],
    changeType: [0],
    proposedSalary: [0, Validators.required],
    effectiveDate: ['', Validators.required],
    justification: [''],
    performanceScore: [null as number | null],
    departmentBudgetAmount: [null as number | null],
  });

  constructor() {
    this.employeeService.list(null, null, null, false, 1, 200).subscribe((page) => this.employees.set([...page.items]));
    this.loadRequests();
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

    this.requestService
      .create(
        {
          employeeId: value.employeeId,
          changeType: value.changeType,
          proposedSalary: value.proposedSalary,
          effectiveDate: value.effectiveDate,
          justification: value.justification || null,
          performanceScore: value.performanceScore,
          departmentBudgetAmount: value.departmentBudgetAmount,
        },
        crypto.randomUUID(),
      )
      .subscribe({
        next: (id) => {
          this.toastService.success(this.translate.instant('compensationRequests.toast.created'));
          this.creating.set(false);
          this.router.navigate(['/compensation-requests', id]);
        },
        error: () => {
          this.toastService.error(this.translate.instant('compensationRequests.toast.createFailed'));
          this.creating.set(false);
        },
      });
  }

  protected open(request: CompensationChangeRequest): void {
    this.router.navigate(['/compensation-requests', request.id]);
  }

  protected changeTypeLabel(name: string): string {
    const type = COMPENSATION_CHANGE_TYPES.find((t) => t.name === name);
    return type ? this.translate.instant(`compensationRequests.changeTypes.${type.translationKey}`) : name;
  }

  protected statusLabel(name: string): string {
    const status = COMPENSATION_REQUEST_STATUSES.find((s) => s.name === name);
    return status ? this.translate.instant(`compensationRequests.statuses.${status.translationKey}`) : name;
  }

  private loadRequests(): void {
    this.requestService.list(null, null).subscribe((page) => this.requests.set([...page.items]));
  }
}
