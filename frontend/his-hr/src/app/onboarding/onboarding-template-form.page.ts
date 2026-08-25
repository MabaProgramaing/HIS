import { ChangeDetectionStrategy, Component, inject, signal } from '@angular/core';
import { ActivatedRoute, Router } from '@angular/router';
import { FormBuilder, ReactiveFormsModule, Validators } from '@angular/forms';
import { AppShellLayoutComponent, ButtonComponent, InputComponent, ToastService } from '@greenland/his-shared';
import { SelectModule } from 'primeng/select';
import { CheckboxModule } from 'primeng/checkbox';
import { HrNavComponent } from '../shared/hr-nav.component';
import { EMPLOYEE_TYPES } from '../employees/employee.models';
import { Job } from '../jobs/job.models';
import { JobService } from '../jobs/job.service';
import { OrgUnit } from '../org-units/org-unit.models';
import { OrgUnitService } from '../org-units/org-unit.service';
import { Facility } from '../facilities/facility.models';
import { FacilityService } from '../facilities/facility.service';
import { OnboardingService } from './onboarding.service';

@Component({
  selector: 'his-hr-onboarding-template-form-page',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [AppShellLayoutComponent, ButtonComponent, InputComponent, ReactiveFormsModule, SelectModule, CheckboxModule, HrNavComponent],
  template: `
    <gl-app-shell-layout>
      <div gl-sidebar-nav>
        <his-hr-nav />
      </div>

      <div class="template-form">
        <h1>{{ isEditMode() ? 'Edit Onboarding Template' : 'New Onboarding Template' }}</h1>

        <form [formGroup]="form" (ngSubmit)="save()" class="template-form__card">
          <div class="template-form__section-title">Identification</div>

          <div class="template-form__row">
            <gl-input label="Name" formControlName="name" [required]="true" placeholder="e.g. Nursing Onboarding" />
            <gl-input label="Description" formControlName="description" />
          </div>

          <div class="template-form__section-title">Scope (leave blank for "applies to everyone")</div>

          <div class="template-form__row">
            <label class="template-form__field" for="onboarding-jobId-1">
              Job
              <p-select
                inputId="onboarding-jobId-1"
                formControlName="jobId"
                [options]="jobs()"
                optionLabel="name"
                optionValue="id"
                placeholder="— (any job)"
                [showClear]="true"
                fluid
              />
            </label>
            <label class="template-form__field" for="onboarding-employeeType-2">
              Employee Type
              <p-select
                inputId="onboarding-employeeType-2"
                formControlName="employeeType"
                [options]="employeeTypes"
                optionLabel="label"
                optionValue="value"
                placeholder="— (any type)"
                [showClear]="true"
                fluid
              />
            </label>
          </div>

          <div class="template-form__row">
            <label class="template-form__field" for="onboarding-facilityId-3">
              Facility
              <p-select
                inputId="onboarding-facilityId-3"
                formControlName="facilityId"
                [options]="facilities()"
                optionLabel="name"
                optionValue="id"
                placeholder="— (any facility)"
                [showClear]="true"
                fluid
              />
            </label>
            <label class="template-form__field" for="onboarding-orgUnitId-4">
              Org Unit
              <p-select
                inputId="onboarding-orgUnitId-4"
                formControlName="orgUnitId"
                [options]="orgUnits()"
                optionLabel="name"
                optionValue="id"
                placeholder="— (any org unit)"
                [showClear]="true"
                fluid
              />
            </label>
          </div>

          <div class="template-form__section-title">Checklist Tasks</div>

          <div class="template-form__tasks">
            @for (task of tasks.controls; track task; let i = $index) {
              <div [formGroup]="task" class="template-form__task">
                <div class="template-form__row">
                  <gl-input label="Task Name" formControlName="taskName" [required]="true" />
                  <gl-input label="Owner Role" formControlName="ownerRole" [required]="true" placeholder="e.g. HR, Security, Supervisor" />
                </div>
                <div class="template-form__row">
                  <gl-input label="Due (days from start)" type="number" formControlName="dueDaysFromStart" [required]="true" />
                  <gl-input label="Required Evidence" formControlName="requiredEvidence" />
                </div>
                <div class="template-form__row">
                  <gl-input label="Description" formControlName="description" />
                  <label class="template-form__checkbox" [attr.for]="'onboarding-mandatory-' + i">
                    <p-checkbox [inputId]="'onboarding-mandatory-' + i" [binary]="true" formControlName="isMandatory" />
                    Mandatory
                  </label>
                </div>
                <div class="template-form__task-actions">
                  <gl-button type="button" variant="ghost" (pressed)="removeTask(i)">Remove Task</gl-button>
                </div>
              </div>
            }
          </div>

          <div class="template-form__form-actions">
            <gl-button type="button" variant="secondary" (pressed)="addTask()">+ Add Task</gl-button>
          </div>

          @if (isEditMode()) {
            <div class="template-form__section-title">Status</div>
            <gl-button type="button" variant="secondary" [loading]="togglingActive()" (pressed)="toggleActive()">
              {{ isActive() ? 'Deactivate' : 'Activate' }}
            </gl-button>
          }

          <div class="template-form__actions">
            <gl-button variant="secondary" type="button" (pressed)="cancel()">Cancel</gl-button>
            <gl-button [loading]="saving()" [disabled]="form.invalid" (pressed)="save()">Save</gl-button>
          </div>
        </form>
      </div>
    </gl-app-shell-layout>
  `,
  styleUrl: './onboarding-template-form.page.scss',
})
export class OnboardingTemplateFormPage {
  private readonly onboardingService = inject(OnboardingService);
  private readonly jobService = inject(JobService);
  private readonly orgUnitService = inject(OrgUnitService);
  private readonly facilityService = inject(FacilityService);
  private readonly toastService = inject(ToastService);
  private readonly router = inject(Router);
  private readonly route = inject(ActivatedRoute);
  private readonly formBuilder = inject(FormBuilder);

  protected readonly employeeTypes = [...EMPLOYEE_TYPES];
  protected readonly jobs = signal<Job[]>([]);
  protected readonly orgUnits = signal<OrgUnit[]>([]);
  protected readonly facilities = signal<Facility[]>([]);
  protected readonly saving = signal(false);
  protected readonly isEditMode = signal(false);
  protected readonly isActive = signal(true);
  protected readonly togglingActive = signal(false);

  private templateId: string | null = null;

  protected readonly form = this.formBuilder.nonNullable.group({
    name: ['', Validators.required],
    description: [null as string | null],
    jobId: [null as string | null],
    employeeType: [null as number | null],
    orgUnitId: [null as string | null],
    facilityId: [null as string | null],
    tasks: this.formBuilder.array<ReturnType<typeof this.buildTaskGroup>>([]),
  });

  protected get tasks() {
    return this.form.controls.tasks;
  }

  constructor() {
    this.jobService.list(null, null, false, 1, 200).subscribe((page) => this.jobs.set([...page.items]));
    this.facilityService.list(null, null, false, 1, 200).subscribe((page) => this.facilities.set([...page.items]));

    const id = this.route.snapshot.paramMap.get('id');

    if (id) {
      this.templateId = id;
      this.isEditMode.set(true);

      this.onboardingService.getTemplateById(id).subscribe((template) => {
        this.isActive.set(template.isActive);

        if (template.facilityId) {
          this.orgUnitService.list(template.facilityId, null, false, 1, 500).subscribe((page) => this.orgUnits.set([...page.items]));
        }

        this.form.patchValue({
          name: template.name,
          description: template.description,
          jobId: template.jobId,
          employeeType: this.employeeTypes.find((t) => t.name === template.employeeType)?.value ?? null,
          orgUnitId: template.orgUnitId,
          facilityId: template.facilityId,
        });

        for (const task of template.tasks) {
          this.tasks.push(this.buildTaskGroup(task));
        }

        this.wireFacilityChangeListener();
      });
    } else {
      this.addTask();
      this.wireFacilityChangeListener();
    }
  }

  private wireFacilityChangeListener(): void {
    this.form.controls.facilityId.valueChanges.subscribe((facilityId) => this.onFacilityChange(facilityId));
  }

  protected onFacilityChange(facilityId: string | null): void {
    this.form.controls.orgUnitId.setValue(null);
    this.orgUnits.set([]);

    if (facilityId) {
      this.orgUnitService.list(facilityId, null, false, 1, 500).subscribe((page) => this.orgUnits.set([...page.items]));
    }
  }

  private buildTaskGroup(initial?: {
    taskName: string;
    description: string | null;
    ownerRole: string;
    dueDaysFromStart: number;
    isMandatory: boolean;
    requiredEvidence: string | null;
  }) {
    return this.formBuilder.nonNullable.group({
      taskName: [initial?.taskName ?? '', Validators.required],
      description: [initial?.description ?? (null as string | null)],
      ownerRole: [initial?.ownerRole ?? '', Validators.required],
      dueDaysFromStart: [initial?.dueDaysFromStart ?? 0, Validators.required],
      isMandatory: [initial?.isMandatory ?? true],
      requiredEvidence: [initial?.requiredEvidence ?? (null as string | null)],
    });
  }

  protected addTask(): void {
    this.tasks.push(this.buildTaskGroup());
  }

  protected removeTask(index: number): void {
    this.tasks.removeAt(index);
  }

  protected cancel(): void {
    this.router.navigate(['/onboarding']);
  }

  protected toggleActive(): void {
    if (!this.templateId) {
      return;
    }

    const nextActive = !this.isActive();
    this.togglingActive.set(true);

    this.onboardingService.setTemplateActive(this.templateId, nextActive).subscribe({
      next: () => {
        this.isActive.set(nextActive);
        this.toastService.success(nextActive ? 'Template activated.' : 'Template deactivated.');
        this.togglingActive.set(false);
      },
      error: () => {
        this.toastService.error('Failed to update template status.');
        this.togglingActive.set(false);
      },
    });
  }

  protected save(): void {
    if (this.form.invalid) {
      return;
    }

    const value = this.form.getRawValue();
    const request = {
      name: value.name,
      description: value.description,
      jobId: value.jobId,
      employeeType: value.employeeType,
      orgUnitId: value.orgUnitId,
      facilityId: value.facilityId,
      tasks: value.tasks.map((task, index) => ({
        taskName: task.taskName,
        description: task.description,
        ownerRole: task.ownerRole,
        dueDaysFromStart: task.dueDaysFromStart,
        isMandatory: task.isMandatory,
        requiredEvidence: task.requiredEvidence,
        sequence: index + 1,
      })),
    };

    this.saving.set(true);

    if (this.isEditMode()) {
      this.onboardingService.updateTemplate(this.templateId as string, request).subscribe({
        next: () => {
          this.toastService.success('Template updated.');
          this.router.navigate(['/onboarding']);
        },
        error: () => {
          this.toastService.error('Failed to save template.');
          this.saving.set(false);
        },
      });
      return;
    }

    this.onboardingService.createTemplate(request, crypto.randomUUID()).subscribe({
      next: () => {
        this.toastService.success('Template created.');
        this.router.navigate(['/onboarding']);
      },
      error: () => {
        this.toastService.error('Failed to save template.');
        this.saving.set(false);
      },
    });
  }
}
