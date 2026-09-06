import { ChangeDetectionStrategy, Component, computed, inject, signal } from '@angular/core';
import { Router } from '@angular/router';
import { FormBuilder, FormsModule, ReactiveFormsModule, Validators } from '@angular/forms';
import { AppShellLayoutComponent, ButtonComponent, InputComponent, ToastService } from '@greenland/his-shared';
import { TranslatePipe, TranslateService } from '@ngx-translate/core';
import { CheckboxModule } from 'primeng/checkbox';
import { SelectModule } from 'primeng/select';
import { TableModule } from 'primeng/table';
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
    InputComponent,
    ReactiveFormsModule,
    FormsModule,
    CheckboxModule,
    SelectModule,
    TableModule,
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

            <form [formGroup]="startForm" (ngSubmit)="startProbation()" class="probation-page__form">
              <label class="probation-page__field" for="probation-employee">
                {{ 'probation.list.employee' | translate }} <span class="probation-page__required" aria-hidden="true">*</span>
                <p-select
                  inputId="probation-employee"
                  formControlName="employeeId"
                  [options]="employeeOptions()"
                  optionLabel="label"
                  optionValue="value"
                  [placeholder]="'probation.list.selectEmployeePlaceholder' | translate"
                  [filter]="true"
                  fluid
                />
              </label>

              <label class="probation-page__field" for="probation-contract">
                {{ 'probation.list.contractLabel' | translate }}
                <p-select
                  inputId="probation-contract"
                  formControlName="contractId"
                  [options]="contracts()"
                  optionLabel="contractNumber"
                  optionValue="id"
                  [placeholder]="'probation.list.nonePlaceholder' | translate"
                  [showClear]="true"
                  fluid
                />
              </label>

              <gl-input
                [label]="'probation.list.startDate' | translate"
                type="date"
                [placeholder]="'probation.dateFormatPlaceholder' | translate"
                formControlName="startDate"
                [required]="true"
              />
              <gl-input [label]="'probation.list.periodMonths' | translate" type="number" formControlName="periodMonths" [required]="true" />

              <div class="probation-page__form-actions">
                <gl-button [loading]="starting()" [disabled]="startForm.invalid" (pressed)="startProbation()">{{
                  'probation.list.startProbation' | translate
                }}</gl-button>
              </div>
            </form>
          </section>

          <section class="probation-page__card">
            <div class="probation-page__card-header">
              <h2 class="probation-page__card-title">{{ 'probation.list.recordsTitle' | translate }}</h2>
              <label class="probation-page__toggle" for="probation-open-only">
                <p-checkbox inputId="probation-open-only" [binary]="true" [ngModel]="openOnly()" (onChange)="toggleOpenOnly()" />
                {{ 'probation.list.openOnly' | translate }}
              </label>
            </div>

            <p-table [value]="records()" [rowHover]="true">
              <ng-template #header>
                <tr>
                  <th>{{ 'probation.list.employee' | translate }}</th>
                  <th>{{ 'probation.list.startColumn' | translate }}</th>
                  <th>{{ 'probation.list.currentEnd' | translate }}</th>
                  <th>{{ 'probation.list.extensions' | translate }}</th>
                  <th>{{ 'common.status' | translate }}</th>
                </tr>
              </ng-template>
              <ng-template #body let-record>
                <tr (click)="openRecord(record)" class="probation-page__row">
                  <td class="probation-page__code">{{ record.employeeName }} ({{ record.employeeNumber }})</td>
                  <td>{{ record.startDate }}</td>
                  <td>{{ record.currentEndDate }}</td>
                  <td>{{ record.extensionCount }}</td>
                  <td>
                    <span class="probation-page__status" [attr.data-status]="record.status">{{ ('probation.statuses.' + statusKey(record.status)) | translate }}</span>
                  </td>
                </tr>
              </ng-template>
              <ng-template #emptymessage>
                <tr><td colspan="5" class="probation-page__empty">{{ 'probation.list.noResults' | translate }}</td></tr>
              </ng-template>
            </p-table>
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
  private readonly formBuilder = inject(FormBuilder);
  private readonly translate = inject(TranslateService);

  protected readonly employees = signal<Employee[]>([]);
  protected readonly employeeOptions = computed(() =>
    this.employees().map((e) => ({ label: `${e.fullName} (${e.employeeNumber})`, value: e.id })),
  );
  protected readonly contracts = signal<Contract[]>([]);
  protected readonly records = signal<ProbationRecordSummary[]>([]);
  protected readonly starting = signal(false);
  protected readonly openOnly = signal(true);

  protected readonly startForm = this.formBuilder.nonNullable.group({
    employeeId: [null as string | null, Validators.required],
    contractId: [null as string | null],
    startDate: ['', Validators.required],
    periodMonths: [3, [Validators.required, Validators.min(1)]],
  });

  constructor() {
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

  private load(): void {
    this.probationService.list(null, null, this.openOnly(), 1, 200).subscribe((page) => this.records.set([...page.items]));
  }
}
