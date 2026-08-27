import { ChangeDetectionStrategy, Component, inject, signal } from '@angular/core';
import { FormBuilder, FormsModule, ReactiveFormsModule, Validators } from '@angular/forms';
import { AppShellLayoutComponent, ButtonComponent, InputComponent, ToastService } from '@greenland/his-shared';
import { SelectModule } from 'primeng/select';
import { HrNavComponent } from '../shared/hr-nav.component';
import { Employee } from '../employees/employee.models';
import { EmployeeService } from '../employees/employee.service';
import { Job } from '../jobs/job.models';
import { JobService } from '../jobs/job.service';
import { JobDescription, JobDescriptionAcknowledgement } from './job-description.models';
import { JobDescriptionService } from './job-description.service';

@Component({
  selector: 'his-hr-job-descriptions-page',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [AppShellLayoutComponent, ButtonComponent, InputComponent, ReactiveFormsModule, FormsModule, SelectModule, HrNavComponent],
  template: `
    <gl-app-shell-layout>
      <div gl-sidebar-nav>
        <his-hr-nav />
      </div>

      <div class="master-data-page">
        <h1>Job Descriptions</h1>

        <label class="master-data-page__field" for="job-description-job">
          Job
          <p-select
            inputId="job-description-job"
            [options]="jobs()"
            optionLabel="name"
            optionValue="id"
            [ngModel]="selectedJobId()"
            (ngModelChange)="onJobChange($event)"
            [ngModelOptions]="{ standalone: true }"
            placeholder="Select a job..."
            [showClear]="true"
            [filter]="true"
            fluid
          />
        </label>

        @if (selectedJobId()) {
          <div class="master-data-page__grid">
            <section class="master-data-page__card">
              <h2 class="master-data-page__card-title">New Version</h2>

              <div class="master-data-page__ai-draft">
                <gl-input
                  label="Additional context for AI (optional)"
                  placeholder="e.g. night-shift ICU role, reports to the Nursing Director"
                  [(ngModel)]="aiContextInput"
                  [ngModelOptions]="{ standalone: true }"
                />
                <gl-button variant="secondary" [loading]="generatingDraft()" (pressed)="generateDraft()">Generate with AI</gl-button>
              </div>

              <form [formGroup]="createForm" (ngSubmit)="create()" class="master-data-page__form">
                <gl-input label="Purpose" formControlName="purpose" [required]="true" />
                <gl-input label="Duties" formControlName="duties" />
                <gl-input label="Responsibilities" formControlName="responsibilities" />
                <gl-input label="Authorities" formControlName="authorities" />
                <gl-input label="Reporting Relationships" formControlName="reportingRelationships" />
                <gl-input label="Required Education" formControlName="requiredEducation" />
                <gl-input label="Required Experience" formControlName="requiredExperience" />
                <gl-input label="Required Skills" formControlName="requiredSkills" />
                <gl-input label="Required Certifications" formControlName="requiredCertifications" />
                <gl-input label="Required Licenses" formControlName="requiredLicenses" />
                <gl-input label="Required Competencies" formControlName="requiredCompetencies" />
                <gl-input label="KPIs" formControlName="kpis" />
                <gl-input label="Physical Requirements" formControlName="physicalRequirements" />
                <gl-input label="Working Conditions" formControlName="workingConditions" />
                <gl-input label="Risk Exposure" formControlName="riskExposure" />
                <div class="master-data-page__form-actions">
                  <gl-button [loading]="creating()" [disabled]="createForm.invalid" (pressed)="create()">Create Version</gl-button>
                </div>
              </form>
            </section>

            <section class="master-data-page__card">
              <h2 class="master-data-page__card-title">Versions</h2>

              @if (descriptions().length === 0) {
                <p class="master-data-page__empty">No job description versions yet.</p>
              } @else {
                <div class="eval-page__list">
                  @for (d of descriptions(); track d.id) {
                    <div class="eval-page__item">
                      <button type="button" class="eval-page__item-header" (click)="toggleExpanded(d.id)">
                        <span>v{{ d.version }}</span>
                        <span>{{ d.purpose }}</span>
                        <span></span>
                        <span class="eval-page__status-badge">{{ d.status }}</span>
                      </button>

                      @if (expandedId() === d.id) {
                        <div class="eval-page__item-body">
                          @if (d.duties) { <p>Duties: {{ d.duties }}</p> }
                          @if (d.responsibilities) { <p>Responsibilities: {{ d.responsibilities }}</p> }

                          @if (d.status === 'Draft') {
                            <div class="eval-page__actions">
                              <gl-button (pressed)="activate(d)">Activate</gl-button>
                            </div>
                          }

                          @if (d.status === 'Active') {
                            <div class="eval-page__row">
                              <label class="master-data-page__field" for="job-description-ack-employee">
                                Employee
                                <p-select
                                  inputId="job-description-ack-employee"
                                  [(ngModel)]="ackEmployeeIdInput"
                                  [ngModelOptions]="{ standalone: true }"
                                  [options]="employees()"
                                  optionLabel="fullName"
                                  optionValue="id"
                                  placeholder="Select employee..."
                                  [filter]="true"
                                  fluid
                                />
                              </label>
                              <gl-input label="Signed By" [(ngModel)]="ackSignedByInput" [ngModelOptions]="{ standalone: true }" />
                            </div>
                            <div class="eval-page__actions">
                              <gl-button [disabled]="!ackEmployeeIdInput || !ackSignedByInput" (pressed)="acknowledge(d)">Acknowledge</gl-button>
                            </div>
                          }

                          @if (acknowledgements().length > 0) {
                            <div class="master-data-page__card-title">Acknowledgements</div>
                            @for (a of acknowledgements(); track a.id) {
                              <p>{{ a.employeeName }} — {{ a.signedBy }} ({{ a.acknowledgedAt.substring(0, 10) }})</p>
                            }
                          }
                        </div>
                      }
                    </div>
                  }
                </div>
              }
            </section>
          </div>
        }
      </div>
    </gl-app-shell-layout>
  `,
  styleUrl: '../oppe/oppe.page.scss',
})
export class JobDescriptionsPage {
  private readonly jobDescriptionService = inject(JobDescriptionService);
  private readonly jobService = inject(JobService);
  private readonly employeeService = inject(EmployeeService);
  private readonly toastService = inject(ToastService);
  private readonly formBuilder = inject(FormBuilder);

  protected readonly jobs = signal<Job[]>([]);
  protected readonly employees = signal<Employee[]>([]);
  protected readonly descriptions = signal<JobDescription[]>([]);
  protected readonly acknowledgements = signal<JobDescriptionAcknowledgement[]>([]);
  protected readonly selectedJobId = signal<string | null>(null);
  protected readonly creating = signal(false);
  protected readonly expandedId = signal<string | null>(null);
  protected readonly generatingDraft = signal(false);

  protected ackEmployeeIdInput: string | null = null;
  protected ackSignedByInput = '';
  protected aiContextInput = '';

  protected readonly createForm = this.formBuilder.nonNullable.group({
    purpose: ['', Validators.required],
    duties: [null as string | null],
    responsibilities: [null as string | null],
    authorities: [null as string | null],
    reportingRelationships: [null as string | null],
    requiredEducation: [null as string | null],
    requiredExperience: [null as string | null],
    requiredSkills: [null as string | null],
    requiredCertifications: [null as string | null],
    requiredLicenses: [null as string | null],
    requiredCompetencies: [null as string | null],
    kpis: [null as string | null],
    physicalRequirements: [null as string | null],
    workingConditions: [null as string | null],
    riskExposure: [null as string | null],
  });

  constructor() {
    this.jobService.list(null, null, false, 1, 200).subscribe((page) => this.jobs.set([...page.items]));
    this.employeeService.list(null, null, null, false, 1, 200).subscribe((page) => this.employees.set([...page.items]));
  }

  protected onJobChange(jobId: string | null | undefined): void {
    jobId = jobId ?? null;
    this.selectedJobId.set(jobId);
    this.expandedId.set(null);
    this.acknowledgements.set([]);

    if (jobId) {
      this.load(jobId);
    } else {
      this.descriptions.set([]);
    }
  }

  protected toggleExpanded(id: string): void {
    this.expandedId.set(this.expandedId() === id ? null : id);
    this.ackEmployeeIdInput = null;
    this.ackSignedByInput = '';
    this.acknowledgements.set([]);

    if (this.expandedId()) {
      this.jobDescriptionService.listAcknowledgements(this.expandedId() as string).subscribe((acks) => this.acknowledgements.set([...acks]));
    }
  }

  protected generateDraft(): void {
    if (!this.selectedJobId()) {
      return;
    }

    this.generatingDraft.set(true);

    this.jobDescriptionService.generateDraft(this.selectedJobId() as string, this.aiContextInput || null).subscribe({
      next: (draft) => {
        this.createForm.patchValue(draft);
        this.generatingDraft.set(false);
        this.toastService.success('AI draft generated -- review and edit before creating the version.');
      },
      error: () => {
        this.toastService.error('Failed to generate AI draft.');
        this.generatingDraft.set(false);
      },
    });
  }

  protected create(): void {
    if (this.createForm.invalid || !this.selectedJobId()) {
      return;
    }

    const value = this.createForm.getRawValue();
    this.creating.set(true);

    this.jobDescriptionService.create({ jobId: this.selectedJobId() as string, ...value }, crypto.randomUUID()).subscribe({
      next: () => {
        this.toastService.success('Job description version created.');
        this.creating.set(false);
        this.createForm.reset();
        this.load(this.selectedJobId() as string);
      },
      error: () => {
        this.toastService.error('Failed to create job description version.');
        this.creating.set(false);
      },
    });
  }

  protected activate(description: JobDescription): void {
    this.jobDescriptionService.activate(description.id).subscribe({
      next: () => {
        this.toastService.success('Job description activated.');
        this.load(description.jobId);
      },
      error: () => this.toastService.error('Failed to activate job description.'),
    });
  }

  protected acknowledge(description: JobDescription): void {
    if (!this.ackEmployeeIdInput || !this.ackSignedByInput) {
      return;
    }

    this.jobDescriptionService.acknowledge(description.id, this.ackEmployeeIdInput, this.ackSignedByInput, crypto.randomUUID()).subscribe({
      next: () => {
        this.toastService.success('Acknowledgement recorded.');
        this.ackEmployeeIdInput = null;
        this.ackSignedByInput = '';
        this.jobDescriptionService.listAcknowledgements(description.id).subscribe((acks) => this.acknowledgements.set([...acks]));
      },
      error: () => this.toastService.error('Failed to record acknowledgement.'),
    });
  }

  private load(jobId: string): void {
    this.jobDescriptionService.listByJob(jobId).subscribe((descriptions) => this.descriptions.set([...descriptions]));
  }
}
