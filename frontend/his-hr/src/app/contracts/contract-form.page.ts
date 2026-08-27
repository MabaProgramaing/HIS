import { ChangeDetectionStrategy, Component, computed, inject, signal } from '@angular/core';
import { ActivatedRoute, Router } from '@angular/router';
import { FormBuilder, FormsModule, ReactiveFormsModule, Validators } from '@angular/forms';
import { AppShellLayoutComponent, ButtonComponent, InputComponent, ToastService } from '@greenland/his-shared';
import { SelectModule } from 'primeng/select';
import { TextareaModule } from 'primeng/textarea';
import { HrNavComponent } from '../shared/hr-nav.component';
import { Employee } from '../employees/employee.models';
import { EmployeeService } from '../employees/employee.service';
import { CONTRACT_REVISION_TYPES, CONTRACT_TYPES, Contract } from './contract.models';
import { ContractService } from './contract.service';

@Component({
  selector: 'his-hr-contract-form-page',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [AppShellLayoutComponent, ButtonComponent, InputComponent, ReactiveFormsModule, FormsModule, SelectModule, TextareaModule, HrNavComponent],
  template: `
    <gl-app-shell-layout>
      <div gl-sidebar-nav>
        <his-hr-nav />
      </div>

      <div class="contract-form">
        <h1>{{ isEditMode() ? 'Contract ' + contractNumber() : 'New Contract' }}</h1>

        @if (isEditMode() && status()) {
          <div class="contract-form__status-bar">
            <span>Status: <strong>{{ status() }}</strong> (v{{ version() }})</span>
            <div class="contract-form__status-actions">
              @if (status() === 'Draft') {
                <gl-button [loading]="actionLoading()" (pressed)="activate()">Activate</gl-button>
              }
              @if (status() === 'Active') {
                <gl-button variant="secondary" [loading]="actionLoading()" (pressed)="suspend()">Suspend</gl-button>
              }
              @if (status() === 'Suspended') {
                <gl-button [loading]="actionLoading()" (pressed)="reactivate()">Reactivate</gl-button>
              }
            </div>
          </div>
        }

        @if (isEditMode() && (status() === 'Active' || status() === 'Suspended')) {
          <div class="contract-form__card contract-form__actions-card">
            <div class="contract-form__section-title">Signatures</div>
            <div class="contract-form__row">
              <gl-input label="Employee signed by" [(ngModel)]="employeeSignedByInput" [ngModelOptions]="{ standalone: true }" />
              <gl-button
                variant="secondary"
                [disabled]="!!employeeSignedAt() || !employeeSignedByInput"
                [loading]="actionLoading()"
                (pressed)="signAsEmployee()"
              >
                {{ employeeSignedAt() ? 'Signed (' + employeeSignedAt() + ')' : 'Sign as Employee' }}
              </gl-button>
            </div>
            <div class="contract-form__row">
              <gl-input label="HR signed by" [(ngModel)]="hrSignedByInput" [ngModelOptions]="{ standalone: true }" />
              <gl-button
                variant="secondary"
                [disabled]="!!hrSignedAt() || !hrSignedByInput"
                [loading]="actionLoading()"
                (pressed)="signAsHr()"
              >
                {{ hrSignedAt() ? 'Signed (' + hrSignedAt() + ')' : 'Sign as HR' }}
              </gl-button>
            </div>

            @if (status() === 'Active') {
              <div class="contract-form__section-title">Extend</div>
              <div class="contract-form__row">
                <gl-input label="New end date" type="date" placeholder="YYYY-MM-DD" [(ngModel)]="extendDateInput" [ngModelOptions]="{ standalone: true }" />
                <gl-button variant="secondary" [disabled]="!extendDateInput" [loading]="actionLoading()" (pressed)="extend()">Extend</gl-button>
              </div>

              <div class="contract-form__section-title">Terminate</div>
              <div class="contract-form__row">
                <gl-input label="Termination date" type="date" placeholder="YYYY-MM-DD" [(ngModel)]="terminateDateInput" [ngModelOptions]="{ standalone: true }" />
                <gl-input label="Reason" [(ngModel)]="terminateReasonInput" [ngModelOptions]="{ standalone: true }" />
              </div>
              <gl-button variant="danger" [disabled]="!terminateDateInput" [loading]="actionLoading()" (pressed)="terminate()">
                Terminate Contract
              </gl-button>

              <div class="contract-form__section-title">Revise (Renewal / Amendment / Replacement)</div>
              <gl-button variant="secondary" (pressed)="revising.set(!revising())">
                {{ revising() ? 'Cancel revision' : 'Start a revision' }}
              </gl-button>

              @if (revising()) {
                <form [formGroup]="reviseForm" (ngSubmit)="submitRevision()" class="contract-form__revise">
                  <div class="contract-form__row">
                    <gl-input label="New Contract Number" formControlName="newContractNumber" [required]="true" />
                    <label class="contract-form__field" for="contract-revisionType-1">
                      Revision Type <span class="contract-form__required" aria-hidden="true">*</span>
                      <p-select
                inputId="contract-revisionType-1"
                formControlName="revisionType"
                [options]="revisionTypes"
                optionLabel="label"
                optionValue="value"
                fluid
              />
            </label>
                  </div>
                  <div class="contract-form__row">
                    <label class="contract-form__field" for="contract-contractType-2">
                      Contract Type <span class="contract-form__required" aria-hidden="true">*</span>
                      <p-select
                        inputId="contract-contractType-2"
                        formControlName="contractType"
                        [options]="contractTypes"
                        optionLabel="label"
                        optionValue="value"
                        fluid
                      />
                    </label>
                    <gl-input label="Start Date" type="date" placeholder="YYYY-MM-DD" formControlName="startDate" [required]="true" />
                  </div>
                  <div class="contract-form__row">
                    <gl-input label="End Date" type="date" placeholder="YYYY-MM-DD (optional)" formControlName="endDate" />
                    <gl-input label="Base Salary" type="number" formControlName="baseSalary" />
                  </div>
                  <gl-button [loading]="actionLoading()" [disabled]="reviseForm.invalid" (pressed)="submitRevision()">Create Revision</gl-button>
                </form>
              }
            }
          </div>
        }

        @if (!isEditMode() || status() === 'Draft') {
          <form [formGroup]="form" (ngSubmit)="save()" class="contract-form__card">
            <div class="contract-form__section-title">Parties</div>

            <div class="contract-form__row">
              <label class="contract-form__field" for="contract-employee">
                Employee <span class="contract-form__required" aria-hidden="true">*</span>
                <p-select
                  inputId="contract-employee"
                  formControlName="employeeId"
                  [options]="employeeOptions()"
                  optionLabel="label"
                  optionValue="value"
                  placeholder="Select employee..."
                  [filter]="true"
                  fluid
                />
              </label>
              <gl-input label="Contract Number" formControlName="contractNumber" [required]="true" />
            </div>

            <div class="contract-form__section-title">Terms</div>

            <div class="contract-form__row">
              <label class="contract-form__field" for="contract-contractType-3">
                Contract Type <span class="contract-form__required" aria-hidden="true">*</span>
                <p-select
                  inputId="contract-contractType-3"
                  formControlName="contractType"
                  [options]="contractTypes"
                  optionLabel="label"
                  optionValue="value"
                  fluid
                />
              </label>
              <gl-input label="Start Date" type="date" placeholder="YYYY-MM-DD" formControlName="startDate" [required]="true" />
            </div>

            <div class="contract-form__row">
              <gl-input label="End Date" type="date" placeholder="YYYY-MM-DD (optional)" formControlName="endDate" />
              <gl-input label="Probation (months)" type="number" formControlName="probationMonths" />
            </div>

            <div class="contract-form__row">
              <gl-input label="Notice Period (days)" type="number" formControlName="noticePeriodDays" />
              <gl-input label="Work Hours / Week" type="number" formControlName="workHoursPerWeek" />
            </div>

            <div class="contract-form__section-title">Compensation</div>

            <div class="contract-form__row">
              <gl-input label="Base Salary" type="number" formControlName="baseSalary" />
              <gl-input label="Allowances Total" type="number" formControlName="allowancesTotal" />
            </div>

            <div class="contract-form__section-title">Clauses</div>
            <textarea pTextarea class="contract-form__textarea" formControlName="clauses" rows="4" placeholder="Standard clauses / notes..." id="contract-clauses"></textarea>

            <div class="contract-form__actions">
              <gl-button variant="secondary" (pressed)="cancel()">Cancel</gl-button>
              <gl-button [loading]="saving()" [disabled]="form.invalid" (pressed)="save()">Save</gl-button>
            </div>
          </form>
        }
      </div>
    </gl-app-shell-layout>
  `,
  styleUrl: './contract-form.page.scss',
})
export class ContractFormPage {
  private readonly contractService = inject(ContractService);
  private readonly employeeService = inject(EmployeeService);
  private readonly toastService = inject(ToastService);
  private readonly router = inject(Router);
  private readonly route = inject(ActivatedRoute);
  private readonly formBuilder = inject(FormBuilder);

  protected readonly contractTypes = [...CONTRACT_TYPES];
  protected readonly revisionTypes = [...CONTRACT_REVISION_TYPES];
  protected readonly employees = signal<Employee[]>([]);
  protected readonly employeeOptions = computed(() =>
    this.employees().map((e) => ({ label: `${e.fullName} (${e.employeeNumber})`, value: e.id })),
  );
  protected readonly saving = signal(false);
  protected readonly actionLoading = signal(false);
  protected readonly isEditMode = signal(false);
  protected readonly status = signal<string | null>(null);
  protected readonly version = signal(1);
  protected readonly contractNumber = signal('');
  protected readonly employeeSignedAt = signal<string | null>(null);
  protected readonly hrSignedAt = signal<string | null>(null);
  protected readonly revising = signal(false);

  protected employeeSignedByInput = '';
  protected hrSignedByInput = '';
  protected extendDateInput = '';
  protected terminateDateInput = '';
  protected terminateReasonInput = '';

  private contractId: string | null = null;

  protected readonly form = this.formBuilder.nonNullable.group({
    employeeId: [null as string | null, Validators.required],
    contractNumber: ['', Validators.required],
    contractType: [0, Validators.required],
    startDate: ['', Validators.required],
    endDate: [null as string | null],
    probationMonths: [null as number | null],
    noticePeriodDays: [null as number | null],
    baseSalary: [null as number | null],
    allowancesTotal: [null as number | null],
    workHoursPerWeek: [null as number | null],
    clauses: [null as string | null],
  });

  protected readonly reviseForm = this.formBuilder.nonNullable.group({
    newContractNumber: ['', Validators.required],
    revisionType: [0, Validators.required],
    contractType: [0, Validators.required],
    startDate: ['', Validators.required],
    endDate: [null as string | null],
    baseSalary: [null as number | null],
  });

  constructor() {
    this.route.paramMap.subscribe((params) => {
      const id = params.get('id');

      if (id) {
        this.contractId = id;
        this.isEditMode.set(true);
        this.form.controls.employeeId.disable();
        this.form.controls.contractNumber.disable();
        this.load();
      } else {
        this.employeeService.list(null, null, null, false, 1, 200).subscribe((page) => this.employees.set([...page.items]));
      }
    });
  }

  private load(): void {
    if (!this.contractId) {
      return;
    }

    this.revising.set(false);
    this.contractService.getById(this.contractId).subscribe((contract) => this.applyContract(contract));
  }

  private applyContract(contract: Contract): void {
    this.status.set(contract.status);
    this.version.set(contract.version);
    this.contractNumber.set(contract.contractNumber);
    this.employeeSignedAt.set(contract.employeeSignedAt);
    this.hrSignedAt.set(contract.hrSignedAt);

    this.form.patchValue({
      employeeId: contract.employeeId,
      contractNumber: contract.contractNumber,
      contractType: this.contractTypes.find((t) => t.name === contract.contractType)?.value ?? 0,
      startDate: contract.startDate,
      endDate: contract.endDate,
      probationMonths: contract.probationMonths,
      noticePeriodDays: contract.noticePeriodDays,
      baseSalary: contract.baseSalary,
      allowancesTotal: contract.allowancesTotal,
      workHoursPerWeek: contract.workHoursPerWeek,
      clauses: contract.clauses,
    });

    this.employees.set([
      {
        id: contract.employeeId,
        fullName: contract.employeeName,
        employeeNumber: contract.employeeNumber,
      } as Employee,
    ]);
  }

  protected cancel(): void {
    this.router.navigate(['/contracts']);
  }

  protected save(): void {
    if (this.form.invalid) {
      return;
    }

    const value = this.form.getRawValue();

    if (value.employeeId === null) {
      return;
    }

    this.saving.set(true);

    if (this.isEditMode() && this.contractId) {
      this.contractService
        .update({
          id: this.contractId,
          contractType: value.contractType,
          startDate: value.startDate,
          endDate: value.endDate,
          probationMonths: value.probationMonths,
          noticePeriodDays: value.noticePeriodDays,
          baseSalary: value.baseSalary,
          allowancesTotal: value.allowancesTotal,
          workHoursPerWeek: value.workHoursPerWeek,
          clauses: value.clauses,
        })
        .subscribe({
          next: () => {
            this.toastService.success('Contract updated.');
            this.load();
            this.saving.set(false);
          },
          error: () => {
            this.toastService.error('Failed to save contract.');
            this.saving.set(false);
          },
        });
      return;
    }

    this.contractService
      .create(
        {
          contractNumber: value.contractNumber,
          employeeId: value.employeeId,
          positionId: (this.employees().find((e) => e.id === value.employeeId)?.currentPositionId as string) ?? '',
          contractType: value.contractType,
          startDate: value.startDate,
          endDate: value.endDate,
          probationMonths: value.probationMonths,
          noticePeriodDays: value.noticePeriodDays,
          baseSalary: value.baseSalary,
          allowancesTotal: value.allowancesTotal,
          workHoursPerWeek: value.workHoursPerWeek,
          clauses: value.clauses,
        },
        crypto.randomUUID(),
      )
      .subscribe({
        next: () => {
          this.toastService.success('Contract created.');
          this.router.navigate(['/contracts']);
        },
        error: () => {
          this.toastService.error('Failed to save contract.');
          this.saving.set(false);
        },
      });
  }

  protected activate(): void {
    this.runAction(this.contractService.activate(this.contractId as string), 'Contract activated.');
  }

  protected suspend(): void {
    this.runAction(this.contractService.suspend(this.contractId as string), 'Contract suspended.');
  }

  protected reactivate(): void {
    this.runAction(this.contractService.reactivate(this.contractId as string), 'Contract reactivated.');
  }

  protected signAsEmployee(): void {
    this.runAction(this.contractService.signAsEmployee(this.contractId as string, this.employeeSignedByInput), 'Signed as employee.');
  }

  protected signAsHr(): void {
    this.runAction(this.contractService.signAsHr(this.contractId as string, this.hrSignedByInput), 'Signed as HR.');
  }

  protected extend(): void {
    this.runAction(this.contractService.extend(this.contractId as string, this.extendDateInput), 'Contract extended.');
  }

  protected terminate(): void {
    this.runAction(
      this.contractService.terminate(this.contractId as string, this.terminateDateInput, this.terminateReasonInput || null),
      'Contract terminated.',
    );
  }

  protected submitRevision(): void {
    if (this.reviseForm.invalid || !this.contractId) {
      return;
    }

    const value = this.reviseForm.getRawValue();
    this.actionLoading.set(true);

    this.contractService
      .revise(
        {
          contractId: this.contractId,
          ...value,
          probationMonths: null,
          noticePeriodDays: null,
          allowancesTotal: null,
          workHoursPerWeek: null,
          clauses: null,
        },
        crypto.randomUUID(),
      )
      .subscribe({
      next: (result) => {
        this.toastService.success('Revision drafted. Activate it to supersede the current contract.');
        this.actionLoading.set(false);
        this.router.navigate(['/contracts', result.id]);
      },
      error: () => {
        this.toastService.error('Failed to create revision.');
        this.actionLoading.set(false);
      },
    });
  }

  private runAction(request$: import('rxjs').Observable<void>, successMessage: string): void {
    if (!this.contractId) {
      return;
    }

    this.actionLoading.set(true);

    request$.subscribe({
      next: () => {
        this.toastService.success(successMessage);
        this.actionLoading.set(false);
        this.load();
      },
      error: () => {
        this.toastService.error('That action is not valid for this contract right now.');
        this.actionLoading.set(false);
      },
    });
  }
}
