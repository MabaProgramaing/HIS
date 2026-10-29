import { ChangeDetectionStrategy, Component, computed, inject, signal } from '@angular/core';
import { ActivatedRoute, Router } from '@angular/router';
import { FormBuilder, ReactiveFormsModule, Validators } from '@angular/forms';
import { AppShellLayoutComponent, ButtonComponent, InputComponent, ToastService } from '@greenland/his-shared';
import { TranslatePipe, TranslateService } from '@ngx-translate/core';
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
  imports: [
    AppShellLayoutComponent,
    ButtonComponent,
    InputComponent,
    ReactiveFormsModule,
    SelectModule,
    CheckboxModule,
    HrNavComponent,
    TranslatePipe,
  ],
  template: `
    <gl-app-shell-layout [showThemeToggle]="true">
      <div gl-sidebar-nav>
        <his-hr-nav />
      </div>

      <div class="template-form">
        <h1>{{ (isEditMode() ? 'onboarding.templateForm.editTitle' : 'onboarding.templateForm.newTitle') | translate }}</h1>

        <form [formGroup]="form" (ngSubmit)="save()" class="template-form__card">
          <div class="template-form__section-title">{{ 'onboarding.templateForm.sectionIdentification' | translate }}</div>

          <div class="template-form__row">
            <gl-input
              [label]="'common.name' | translate"
              formControlName="name"
              [required]="true"
              [placeholder]="'onboarding.templateForm.namePlaceholder' | translate"
            />
            <gl-input [multiline]="true" [label]="'onboarding.templateForm.description' | translate" formControlName="description" />
          </div>

          <div class="template-form__section-title">{{ 'onboarding.templateForm.sectionScope' | translate }}</div>

          <div class="template-form__row">
            <label class="template-form__field" for="onboarding-jobId-1">
              {{ 'onboarding.templateForm.job' | translate }}
              <p-select
                inputId="onboarding-jobId-1"
                formControlName="jobId"
                [options]="jobs()"
                optionLabel="name"
                optionValue="id"
                [placeholder]="'onboarding.templateForm.anyJob' | translate"
                [showClear]="true"
                fluid
              />
            </label>
            <label class="template-form__field" for="onboarding-employeeType-2">
              {{ 'onboarding.templateForm.employeeType' | translate }}
              <p-select
                inputId="onboarding-employeeType-2"
                formControlName="employeeType"
                [options]="employeeTypes()"
                optionLabel="label"
                optionValue="value"
                [placeholder]="'onboarding.templateForm.anyType' | translate"
                [showClear]="true"
                fluid
              />
            </label>
          </div>

          <div class="template-form__row">
            <label class="template-form__field" for="onboarding-facilityId-3">
              {{ 'common.facility' | translate }}
              <p-select
                inputId="onboarding-facilityId-3"
                formControlName="facilityId"
                [options]="facilities()"
                optionLabel="name"
                optionValue="id"
                [placeholder]="'onboarding.templateForm.anyFacility' | translate"
                [showClear]="true"
                fluid
              />
            </label>
            <label class="template-form__field" for="onboarding-orgUnitId-4">
              {{ 'onboarding.templateForm.orgUnit' | translate }}
              <p-select
                inputId="onboarding-orgUnitId-4"
                formControlName="orgUnitId"
                [options]="orgUnits()"
                optionLabel="name"
                optionValue="id"
                [placeholder]="'onboarding.templateForm.anyOrgUnit' | translate"
                [showClear]="true"
                fluid
              />
            </label>
          </div>

          <div class="template-form__section-title">{{ 'onboarding.templateForm.sectionTasks' | translate }}</div>

          <div class="template-form__tasks">
            @for (task of tasks.controls; track task; let i = $index) {
              <div [formGroup]="task" class="template-form__task">
                <div class="template-form__row">
                  <gl-input [label]="'onboarding.templateForm.taskName' | translate" formControlName="taskName" [required]="true" />
                  <gl-input
                    [label]="'onboarding.templateForm.ownerRole' | translate"
                    formControlName="ownerRole"
                    [required]="true"
                    [placeholder]="'onboarding.templateForm.ownerRolePlaceholder' | translate"
                  />
                </div>
                <div class="template-form__row">
                  <gl-input
                    [label]="'onboarding.templateForm.dueDaysFromStart' | translate"
                    type="number"
                    formControlName="dueDaysFromStart"
                    [required]="true"
                  />
                  <gl-input [multiline]="true" [label]="'onboarding.templateForm.requiredEvidence' | translate" formControlName="requiredEvidence" />
                </div>
                <div class="template-form__row">
                  <gl-input [multiline]="true" [label]="'onboarding.templateForm.description' | translate" formControlName="description" />
                  <label class="template-form__checkbox" [attr.for]="'onboarding-mandatory-' + i">
                    <p-checkbox [inputId]="'onboarding-mandatory-' + i" [binary]="true" formControlName="isMandatory" />
                    {{ 'onboarding.templateForm.mandatory' | translate }}
                  </label>
                </div>
                <div class="template-form__task-actions">
                  <gl-button type="button" variant="ghost" (pressed)="removeTask(i)">{{ 'onboarding.templateForm.removeTask' | translate }}</gl-button>
                </div>
              </div>
            }
          </div>

          <div class="template-form__form-actions">
            <gl-button type="button" variant="secondary" (pressed)="addTask()">{{ 'onboarding.templateForm.addTask' | translate }}</gl-button>
          </div>

          @if (isEditMode()) {
            <div class="template-form__section-title">{{ 'common.status' | translate }}</div>
            <gl-button type="button" variant="secondary" [loading]="togglingActive()" (pressed)="toggleActive()">
              {{ (isActive() ? 'common.deactivate' : 'common.activate') | translate }}
            </gl-button>
          }

          <div class="template-form__actions">
            <gl-button variant="secondary" type="button" (pressed)="cancel()">{{ 'common.cancel' | translate }}</gl-button>
            <gl-button [loading]="saving()" [disabled]="form.invalid" (pressed)="save()">{{ 'common.save' | translate }}</gl-button>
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
  private readonly translate = inject(TranslateService);

  protected readonly employeeTypes = computed(() => {
    this.translate.currentLang();
    return EMPLOYEE_TYPES.map((t) => ({
      value: t.value,
      label: this.translate.instant(`onboarding.templateForm.employeeTypes.${this.translationKey(t.name)}`),
    }));
  });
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
          employeeType: EMPLOYEE_TYPES.find((t) => t.name === template.employeeType)?.value ?? null,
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

  private translationKey(name: string): string {
    return name.charAt(0).toLowerCase() + name.slice(1);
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
        this.toastService.success(this.translate.instant(nextActive ? 'onboarding.toast.templateActivated' : 'onboarding.toast.templateDeactivated'));
        this.togglingActive.set(false);
      },
      error: () => {
        this.toastService.error(this.translate.instant('onboarding.toast.updateTemplateStatusFailed'));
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
          this.toastService.success(this.translate.instant('onboarding.toast.templateUpdated'));
          this.router.navigate(['/onboarding']);
        },
        error: () => {
          this.toastService.error(this.translate.instant('onboarding.toast.saveTemplateFailed'));
          this.saving.set(false);
        },
      });
      return;
    }

    this.onboardingService.createTemplate(request, crypto.randomUUID()).subscribe({
      next: () => {
        this.toastService.success(this.translate.instant('onboarding.toast.templateCreated'));
        this.router.navigate(['/onboarding']);
      },
      error: () => {
        this.toastService.error(this.translate.instant('onboarding.toast.saveTemplateFailed'));
        this.saving.set(false);
      },
    });
  }
}
