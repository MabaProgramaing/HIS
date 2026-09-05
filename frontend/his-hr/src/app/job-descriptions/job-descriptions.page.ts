import { ChangeDetectionStrategy, Component, inject, signal } from '@angular/core';
import { FormBuilder, FormsModule, ReactiveFormsModule, Validators } from '@angular/forms';
import { AppShellLayoutComponent, ButtonComponent, InputComponent, statusBadgeTone, ToastService } from '@greenland/his-shared';
import { TranslatePipe, TranslateService } from '@ngx-translate/core';
import { SelectModule } from 'primeng/select';
import { HrNavComponent } from '../shared/hr-nav.component';
import { Employee } from '../employees/employee.models';
import { EmployeeService } from '../employees/employee.service';
import { Job } from '../jobs/job.models';
import { JobService } from '../jobs/job.service';
import { JOB_DESCRIPTION_STATUSES, JobDescription, JobDescriptionAcknowledgement } from './job-description.models';
import { JobDescriptionService } from './job-description.service';

@Component({
  selector: 'his-hr-job-descriptions-page',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [AppShellLayoutComponent, ButtonComponent, InputComponent, ReactiveFormsModule, FormsModule, SelectModule, HrNavComponent, TranslatePipe],
  template: `
    <gl-app-shell-layout [showThemeToggle]="true">
      <div gl-sidebar-nav>
        <his-hr-nav />
      </div>

      <div class="master-data-page">
        <h1>{{ 'jobDescriptions.title' | translate }}</h1>

        <label class="master-data-page__field" for="job-description-job">
          {{ 'jobDescriptions.jobLabel' | translate }}
          <p-select
            inputId="job-description-job"
            [options]="jobs()"
            optionLabel="name"
            optionValue="id"
            [ngModel]="selectedJobId()"
            (ngModelChange)="onJobChange($event)"
            [ngModelOptions]="{ standalone: true }"
            [placeholder]="'jobDescriptions.selectJobPlaceholder' | translate"
            [showClear]="true"
            [filter]="true"
            fluid
          />
        </label>

        @if (selectedJobId()) {
          <div class="master-data-page__grid">
            <section class="master-data-page__card">
              <h2 class="master-data-page__card-title">{{ 'jobDescriptions.form.newTitle' | translate }}</h2>

              <div class="master-data-page__ai-draft">
                <gl-input
                  [label]="'jobDescriptions.form.aiContextLabel' | translate"
                  placeholder="e.g. night-shift ICU role, reports to the Nursing Director"
                  [(ngModel)]="aiContextInput"
                  [ngModelOptions]="{ standalone: true }"
                />
                <gl-button variant="secondary" [loading]="generatingDraft()" (pressed)="generateDraft()">{{ 'jobDescriptions.form.generateAiButton' | translate }}</gl-button>
              </div>

              <form [formGroup]="createForm" (ngSubmit)="create()" class="master-data-page__form">
                <gl-input [label]="'jobDescriptions.form.purpose' | translate" formControlName="purpose" [required]="true" />
                <gl-input [label]="'jobDescriptions.form.duties' | translate" formControlName="duties" />
                <gl-input [label]="'jobDescriptions.form.responsibilities' | translate" formControlName="responsibilities" />
                <gl-input [label]="'jobDescriptions.form.authorities' | translate" formControlName="authorities" />
                <gl-input [label]="'jobDescriptions.form.reportingRelationships' | translate" formControlName="reportingRelationships" />
                <gl-input [label]="'jobDescriptions.form.requiredEducation' | translate" formControlName="requiredEducation" />
                <gl-input [label]="'jobDescriptions.form.requiredExperience' | translate" formControlName="requiredExperience" />
                <gl-input [label]="'jobDescriptions.form.requiredSkills' | translate" formControlName="requiredSkills" />
                <gl-input [label]="'jobDescriptions.form.requiredCertifications' | translate" formControlName="requiredCertifications" />
                <gl-input [label]="'jobDescriptions.form.requiredLicenses' | translate" formControlName="requiredLicenses" />
                <gl-input [label]="'jobDescriptions.form.requiredCompetencies' | translate" formControlName="requiredCompetencies" />
                <gl-input [label]="'jobDescriptions.form.kpis' | translate" formControlName="kpis" />
                <gl-input [label]="'jobDescriptions.form.physicalRequirements' | translate" formControlName="physicalRequirements" />
                <gl-input [label]="'jobDescriptions.form.workingConditions' | translate" formControlName="workingConditions" />
                <gl-input [label]="'jobDescriptions.form.riskExposure' | translate" formControlName="riskExposure" />
                <div class="master-data-page__form-actions">
                  <gl-button [loading]="creating()" [disabled]="createForm.invalid" (pressed)="create()">{{ 'jobDescriptions.form.createButton' | translate }}</gl-button>
                </div>
              </form>
            </section>

            <section class="master-data-page__card">
              <h2 class="master-data-page__card-title">{{ 'jobDescriptions.list.title' | translate }}</h2>

              @if (descriptions().length === 0) {
                <p class="master-data-page__empty">{{ 'jobDescriptions.list.empty' | translate }}</p>
              } @else {
                <div class="eval-page__list">
                  @for (d of descriptions(); track d.id) {
                    <div class="eval-page__item">
                      <button type="button" class="eval-page__item-header" (click)="toggleExpanded(d.id)">
                        <span>v{{ d.version }}</span>
                        <span>{{ d.purpose }}</span>
                        <span></span>
                        <span class="eval-page__status-badge" [class]="'eval-page__status-badge--' + badgeTone(d.status)">{{ jobDescriptionStatusLabel(d.status) }}</span>
                      </button>

                      @if (expandedId() === d.id) {
                        <div class="eval-page__item-body">
                          @if (d.duties) { <p>{{ translate.instant('jobDescriptions.detail.dutiesDisplay', { value: d.duties }) }}</p> }
                          @if (d.responsibilities) { <p>{{ translate.instant('jobDescriptions.detail.responsibilitiesDisplay', { value: d.responsibilities }) }}</p> }

                          @if (d.status === 'Draft') {
                            <div class="eval-page__actions">
                              <gl-button (pressed)="activate(d)">{{ 'common.activate' | translate }}</gl-button>
                            </div>
                          }

                          @if (d.status === 'Active') {
                            <div class="eval-page__row">
                              <label class="master-data-page__field" for="job-description-ack-employee">
                                {{ 'jobDescriptions.ack.employeeLabel' | translate }}
                                <p-select
                                  inputId="job-description-ack-employee"
                                  [(ngModel)]="ackEmployeeIdInput"
                                  [ngModelOptions]="{ standalone: true }"
                                  [options]="employees()"
                                  optionLabel="fullName"
                                  optionValue="id"
                                  [placeholder]="'jobDescriptions.ack.selectEmployeePlaceholder' | translate"
                                  [filter]="true"
                                  fluid
                                />
                              </label>
                              <gl-input [label]="'jobDescriptions.ack.signedByLabel' | translate" [(ngModel)]="ackSignedByInput" [ngModelOptions]="{ standalone: true }" />
                            </div>
                            <div class="eval-page__actions">
                              <gl-button [disabled]="!ackEmployeeIdInput || !ackSignedByInput" (pressed)="acknowledge(d)">{{ 'jobDescriptions.ack.acknowledgeButton' | translate }}</gl-button>
                            </div>
                          }

                          @if (acknowledgements().length > 0) {
                            <div class="master-data-page__card-title">{{ 'jobDescriptions.ack.title' | translate }}</div>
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
  protected readonly translate = inject(TranslateService);
  protected readonly badgeTone = statusBadgeTone;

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

  protected jobDescriptionStatusLabel(statusName: string): string {
    const status = JOB_DESCRIPTION_STATUSES.find((s) => s.name === statusName);
    return status ? this.translate.instant(`jobDescriptions.statuses.${status.translationKey}`) : statusName;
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
        this.toastService.success(this.translate.instant('jobDescriptions.toast.draftGenerated'));
      },
      error: () => {
        this.toastService.error(this.translate.instant('jobDescriptions.toast.draftFailed'));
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
        this.toastService.success(this.translate.instant('jobDescriptions.toast.created'));
        this.creating.set(false);
        this.createForm.reset();
        this.load(this.selectedJobId() as string);
      },
      error: () => {
        this.toastService.error(this.translate.instant('jobDescriptions.toast.createFailed'));
        this.creating.set(false);
      },
    });
  }

  protected activate(description: JobDescription): void {
    this.jobDescriptionService.activate(description.id).subscribe({
      next: () => {
        this.toastService.success(this.translate.instant('jobDescriptions.toast.activated'));
        this.load(description.jobId);
      },
      error: () => this.toastService.error(this.translate.instant('jobDescriptions.toast.activateFailed')),
    });
  }

  protected acknowledge(description: JobDescription): void {
    if (!this.ackEmployeeIdInput || !this.ackSignedByInput) {
      return;
    }

    this.jobDescriptionService.acknowledge(description.id, this.ackEmployeeIdInput, this.ackSignedByInput, crypto.randomUUID()).subscribe({
      next: () => {
        this.toastService.success(this.translate.instant('jobDescriptions.toast.acknowledged'));
        this.ackEmployeeIdInput = null;
        this.ackSignedByInput = '';
        this.jobDescriptionService.listAcknowledgements(description.id).subscribe((acks) => this.acknowledgements.set([...acks]));
      },
      error: () => this.toastService.error(this.translate.instant('jobDescriptions.toast.acknowledgeFailed')),
    });
  }

  private load(jobId: string): void {
    this.jobDescriptionService.listByJob(jobId).subscribe((descriptions) => this.descriptions.set([...descriptions]));
  }
}
