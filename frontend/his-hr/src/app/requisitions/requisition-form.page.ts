import { ChangeDetectionStrategy, Component, computed, inject, signal } from '@angular/core';
import { ActivatedRoute, Router } from '@angular/router';
import { FormBuilder, FormsModule, ReactiveFormsModule, Validators } from '@angular/forms';
import { AppShellLayoutComponent, ButtonComponent, InputComponent, ToastService } from '@greenland/his-shared';
import { SelectModule } from 'primeng/select';
import { HrNavComponent } from '../shared/hr-nav.component';
import { Employee } from '../employees/employee.models';
import { EmployeeService } from '../employees/employee.service';
import { Position } from '../positions/position.models';
import { PositionService } from '../positions/position.service';
import { RECRUITMENT_CHANNELS, REQUISITION_PRIORITIES, REQUISITION_TYPES, Requisition, RequisitionApproval } from './requisition.models';
import { RequisitionService } from './requisition.service';

@Component({
  selector: 'his-hr-requisition-form-page',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [AppShellLayoutComponent, ButtonComponent, InputComponent, ReactiveFormsModule, FormsModule, SelectModule, HrNavComponent],
  template: `
    <gl-app-shell-layout>
      <div gl-sidebar-nav>
        <his-hr-nav />
      </div>

      <div class="contract-form">
        <h1>{{ isEditMode() ? 'Requisition ' + requisitionNumber() : 'New Requisition' }}</h1>

        @if (isEditMode() && status()) {
          <div class="contract-form__status-bar">
            <span>
              Status: <strong>{{ status() }}</strong>
              @if (currentApprovalStage()) {
                &middot; Awaiting: {{ currentApprovalStage() }}
              }
            </span>
            <div class="contract-form__status-actions">
              @if (status() === 'Draft') {
                <gl-button [loading]="actionLoading()" (pressed)="submit()">Submit for Approval</gl-button>
                <gl-button variant="danger" [loading]="actionLoading()" (pressed)="cancelRequisition()">Cancel</gl-button>
              }
              @if (status() === 'Approved') {
                <gl-button [loading]="actionLoading()" (pressed)="publish()">Publish</gl-button>
              }
              @if (status() === 'Published') {
                <gl-button variant="secondary" [loading]="actionLoading()" (pressed)="hold()">Put On Hold</gl-button>
              }
              @if (status() === 'OnHold') {
                <gl-button [loading]="actionLoading()" (pressed)="resume()">Resume</gl-button>
              }
              @if (status() === 'Published' || status() === 'OnHold' || status() === 'Closed') {
                <gl-button variant="secondary" (pressed)="viewComparison()">Compare Candidates</gl-button>
              }
            </div>
          </div>
        }

        @if (isEditMode() && status() === 'PendingApproval') {
          <div class="contract-form__card contract-form__actions-card">
            <div class="contract-form__section-title">Approval Decision ({{ currentApprovalStage() }} stage)</div>
            <div class="contract-form__row">
              <label class="contract-form__field" for="requisition-approver">
                Approver <span class="contract-form__required" aria-hidden="true">*</span>
                <p-select
                  inputId="requisition-approver"
                  [(ngModel)]="approverIdInput"
                  [ngModelOptions]="{ standalone: true }"
                  [options]="employees()"
                  optionLabel="fullName"
                  optionValue="id"
                  placeholder="Select approver..."
                  [filter]="true"
                  fluid
                />
              </label>
              <gl-input label="Comments" [(ngModel)]="approvalCommentsInput" [ngModelOptions]="{ standalone: true }" />
            </div>
            <div class="contract-form__status-actions">
              <gl-button [disabled]="!approverIdInput" [loading]="actionLoading()" (pressed)="approve()">Approve Stage</gl-button>
              <gl-button variant="danger" [disabled]="!approverIdInput" [loading]="actionLoading()" (pressed)="reject()">Reject</gl-button>
            </div>
          </div>
        }

        @if (isEditMode() && approvals().length > 0) {
          <section class="contract-form__card">
            <div class="contract-form__section-title">Approval History</div>
            <div class="requisition-form__approvals">
              @for (approval of approvals(); track approval.id) {
                <div class="requisition-form__approval">
                  <span><strong>{{ approval.stage }}</strong> — {{ approval.decision }} by {{ approval.approverName }}</span>
                  <span>{{ approval.decidedAt.substring(0, 10) }}</span>
                </div>
              }
            </div>
          </section>
        }

        @if (!isEditMode() || status() === 'Draft') {
          <form [formGroup]="form" (ngSubmit)="save()" class="contract-form__card">
            <div class="contract-form__section-title">Position</div>

            <div class="contract-form__row">
              <label class="contract-form__field" for="requisition-position">
                Vacant Position <span class="contract-form__required" aria-hidden="true">*</span>
                <p-select
                  inputId="requisition-position"
                  formControlName="positionId"
                  [options]="positionOptions()"
                  optionLabel="label"
                  optionValue="value"
                  placeholder="Select position..."
                  [filter]="true"
                  fluid
                />
              </label>
              <gl-input label="Requisition Number" formControlName="requisitionNumber" [required]="true" />
            </div>

            <div class="contract-form__row">
              <label class="contract-form__field" for="requisition-type">
                Type <span class="contract-form__required" aria-hidden="true">*</span>
                <p-select
                  inputId="requisition-type"
                  formControlName="requisitionType"
                  [options]="requisitionTypes"
                  optionLabel="label"
                  optionValue="value"
                  fluid
                />
              </label>
              @if (form.controls.requisitionType.value === 2) {
                <label class="contract-form__field" for="requisition-replacement-employee">
                  Replacement Employee <span class="contract-form__required" aria-hidden="true">*</span>
                  <p-select
                    inputId="requisition-replacement-employee"
                    formControlName="replacementEmployeeId"
                    [options]="employees()"
                    optionLabel="fullName"
                    optionValue="id"
                    placeholder="Select employee..."
                    [filter]="true"
                    fluid
                  />
                </label>
              }
            </div>

            <div class="contract-form__section-title">Justification &amp; Ownership</div>

            <gl-input label="Justification" formControlName="justification" [required]="true" />

            <div class="contract-form__row">
              <label class="contract-form__field" for="requisition-hiring-manager">
                Hiring Manager <span class="contract-form__required" aria-hidden="true">*</span>
                <p-select
                  inputId="requisition-hiring-manager"
                  formControlName="hiringManagerId"
                  [options]="employees()"
                  optionLabel="fullName"
                  optionValue="id"
                  placeholder="Select hiring manager..."
                  [filter]="true"
                  fluid
                />
              </label>
              <label class="contract-form__field" for="requisition-recruiter">
                Recruiter
                <p-select
                  inputId="requisition-recruiter"
                  formControlName="recruiterId"
                  [options]="employees()"
                  optionLabel="fullName"
                  optionValue="id"
                  placeholder="— (unassigned)"
                  [showClear]="true"
                  [filter]="true"
                  fluid
                />
              </label>
            </div>

            <div class="contract-form__section-title">Planning</div>

            <div class="contract-form__row">
              <gl-input label="Vacancy Count" type="number" formControlName="vacancyCount" [required]="true" />
              <label class="contract-form__field" for="requisition-priority">
                Priority <span class="contract-form__required" aria-hidden="true">*</span>
                <p-select
                  inputId="requisition-priority"
                  formControlName="priority"
                  [options]="priorities"
                  optionLabel="label"
                  optionValue="value"
                  fluid
                />
              </label>
            </div>

            <div class="contract-form__row">
              <label class="contract-form__field" for="requisition-channel">
                Recruitment Channel <span class="contract-form__required" aria-hidden="true">*</span>
                <p-select
                  inputId="requisition-channel"
                  formControlName="recruitmentChannel"
                  [options]="channels"
                  optionLabel="label"
                  optionValue="value"
                  fluid
                />
              </label>
              <gl-input label="Required Hire Date" type="text" placeholder="YYYY-MM-DD (optional)" formControlName="requiredHireDate" />
            </div>

            <div class="contract-form__section-title">Budget</div>

            <div class="contract-form__row">
              <gl-input label="Budget" type="number" formControlName="budget" />
              <gl-input label="Expected Salary Min" type="number" formControlName="expectedSalaryMin" />
            </div>
            <gl-input label="Expected Salary Max" type="number" formControlName="expectedSalaryMax" />

            <div class="contract-form__actions">
              <gl-button variant="secondary" (pressed)="cancel()">Cancel</gl-button>
              <gl-button [loading]="saving()" [disabled]="form.invalid" (pressed)="save()">Save</gl-button>
            </div>
          </form>
        }
      </div>
    </gl-app-shell-layout>
  `,
  styleUrl: './requisition-form.page.scss',
})
export class RequisitionFormPage {
  private readonly requisitionService = inject(RequisitionService);
  private readonly employeeService = inject(EmployeeService);
  private readonly positionService = inject(PositionService);
  private readonly toastService = inject(ToastService);
  private readonly router = inject(Router);
  private readonly route = inject(ActivatedRoute);
  private readonly formBuilder = inject(FormBuilder);

  protected readonly requisitionTypes = [...REQUISITION_TYPES];
  protected readonly priorities = [...REQUISITION_PRIORITIES];
  protected readonly channels = [...RECRUITMENT_CHANNELS];
  protected readonly employees = signal<Employee[]>([]);
  protected readonly positions = signal<Position[]>([]);
  protected readonly positionOptions = computed(() => this.positions().map((p) => ({ label: `${p.code} (${p.jobName})`, value: p.id })));
  protected readonly approvals = signal<RequisitionApproval[]>([]);
  protected readonly saving = signal(false);
  protected readonly actionLoading = signal(false);
  protected readonly isEditMode = signal(false);
  protected readonly status = signal<string | null>(null);
  protected readonly currentApprovalStage = signal<string | null>(null);
  protected readonly requisitionNumber = signal('');

  protected approverIdInput: string | null = null;
  protected approvalCommentsInput = '';

  private requisitionId: string | null = null;

  protected readonly form = this.formBuilder.nonNullable.group({
    positionId: [null as string | null, Validators.required],
    requisitionNumber: ['', Validators.required],
    requisitionType: [1, Validators.required],
    replacementEmployeeId: [null as string | null],
    justification: ['', Validators.required],
    hiringManagerId: [null as string | null, Validators.required],
    recruiterId: [null as string | null],
    vacancyCount: [1, Validators.required],
    priority: [2, Validators.required],
    recruitmentChannel: [2, Validators.required],
    requiredHireDate: [null as string | null],
    budget: [null as number | null],
    expectedSalaryMin: [null as number | null],
    expectedSalaryMax: [null as number | null],
  });

  constructor() {
    this.employeeService.list(null, null, null, false, 1, 200).subscribe((page) => this.employees.set([...page.items]));

    const id = this.route.snapshot.paramMap.get('id');

    if (id) {
      this.requisitionId = id;
      this.isEditMode.set(true);
      this.form.controls.positionId.disable();
      this.form.controls.requisitionNumber.disable();
      this.load();
    } else {
      this.positionService.list(null, null, 'Vacant', null, false, 1, 200).subscribe((page) => this.positions.set([...page.items]));
    }
  }

  private load(): void {
    if (!this.requisitionId) {
      return;
    }

    this.requisitionService.getById(this.requisitionId).subscribe((req) => this.applyRequisition(req));
    this.requisitionService.approvals(this.requisitionId).subscribe((approvals) => this.approvals.set([...approvals]));
  }

  private applyRequisition(req: Requisition): void {
    this.status.set(req.status);
    this.currentApprovalStage.set(req.currentApprovalStage);
    this.requisitionNumber.set(req.requisitionNumber);

    this.positions.set([{ id: req.positionId, code: req.positionCode, jobName: req.jobName } as Position]);

    this.form.patchValue({
      positionId: req.positionId,
      requisitionNumber: req.requisitionNumber,
      requisitionType: this.requisitionTypes.find((t) => t.name === req.requisitionType)?.value ?? 1,
      replacementEmployeeId: req.replacementEmployeeId,
      justification: req.justification,
      hiringManagerId: req.hiringManagerId,
      recruiterId: req.recruiterId,
      vacancyCount: req.vacancyCount,
      priority: this.priorities.find((p) => p.name === req.priority)?.value ?? 2,
      recruitmentChannel: this.channels.find((c) => c.name === req.recruitmentChannel)?.value ?? 2,
      requiredHireDate: req.requiredHireDate,
      budget: req.budget,
      expectedSalaryMin: req.expectedSalaryMin,
      expectedSalaryMax: req.expectedSalaryMax,
    });
  }

  protected cancel(): void {
    this.router.navigate(['/requisitions']);
  }

  protected viewComparison(): void {
    this.router.navigate(['/applications/comparison'], { queryParams: { requisitionId: this.requisitionId } });
  }

  protected save(): void {
    if (this.form.invalid) {
      return;
    }

    const value = this.form.getRawValue();

    if (this.isEditMode() && this.requisitionId) {
      this.saving.set(true);

      this.requisitionService
        .update({
          id: this.requisitionId,
          requisitionType: value.requisitionType,
          replacementEmployeeId: value.replacementEmployeeId,
          vacancyCount: value.vacancyCount,
          justification: value.justification,
          budget: value.budget,
          expectedSalaryMin: value.expectedSalaryMin,
          expectedSalaryMax: value.expectedSalaryMax,
          hiringManagerId: value.hiringManagerId as string,
          recruiterId: value.recruiterId,
          priority: value.priority,
          requiredHireDate: value.requiredHireDate,
          recruitmentChannel: value.recruitmentChannel,
        })
        .subscribe({
          next: () => {
            this.toastService.success('Requisition updated.');
            this.load();
            this.saving.set(false);
          },
          error: () => {
            this.toastService.error('Failed to save requisition.');
            this.saving.set(false);
          },
        });
      return;
    }

    if (value.positionId === null || value.hiringManagerId === null) {
      return;
    }

    this.saving.set(true);

    this.requisitionService
      .create(
        {
          requisitionNumber: value.requisitionNumber,
          positionId: value.positionId,
          requisitionType: value.requisitionType,
          replacementEmployeeId: value.replacementEmployeeId,
          vacancyCount: value.vacancyCount,
          justification: value.justification,
          budget: value.budget,
          expectedSalaryMin: value.expectedSalaryMin,
          expectedSalaryMax: value.expectedSalaryMax,
          hiringManagerId: value.hiringManagerId,
          recruiterId: value.recruiterId,
          priority: value.priority,
          requiredHireDate: value.requiredHireDate,
          recruitmentChannel: value.recruitmentChannel,
        },
        crypto.randomUUID(),
      )
      .subscribe({
        next: (result) => {
          this.toastService.success('Requisition created.');
          this.router.navigate(['/requisitions', result.id]);
        },
        error: () => {
          this.toastService.error('Failed to save requisition.');
          this.saving.set(false);
        },
      });
  }

  protected submit(): void {
    this.runAction(this.requisitionService.submit(this.requisitionId as string), 'Requisition submitted for approval.');
  }

  protected approve(): void {
    if (!this.approverIdInput) {
      return;
    }

    this.runAction(
      this.requisitionService.approve(this.requisitionId as string, this.approverIdInput, this.approvalCommentsInput || null),
      'Approval recorded.',
    );
  }

  protected reject(): void {
    if (!this.approverIdInput) {
      return;
    }

    this.runAction(
      this.requisitionService.reject(this.requisitionId as string, this.approverIdInput, this.approvalCommentsInput || null),
      'Requisition rejected.',
    );
  }

  protected publish(): void {
    this.runAction(this.requisitionService.publish(this.requisitionId as string), 'Requisition published.');
  }

  protected hold(): void {
    this.runAction(this.requisitionService.hold(this.requisitionId as string), 'Requisition put on hold.');
  }

  protected resume(): void {
    this.runAction(this.requisitionService.resume(this.requisitionId as string), 'Requisition resumed.');
  }

  protected cancelRequisition(): void {
    this.runAction(this.requisitionService.cancel(this.requisitionId as string), 'Requisition cancelled.');
  }

  private runAction(request$: import('rxjs').Observable<void>, successMessage: string): void {
    if (!this.requisitionId) {
      return;
    }

    this.actionLoading.set(true);

    request$.subscribe({
      next: () => {
        this.toastService.success(successMessage);
        this.actionLoading.set(false);
        this.approverIdInput = null;
        this.approvalCommentsInput = '';
        this.load();
      },
      error: () => {
        this.toastService.error('That action is not valid for this requisition right now.');
        this.actionLoading.set(false);
      },
    });
  }
}
