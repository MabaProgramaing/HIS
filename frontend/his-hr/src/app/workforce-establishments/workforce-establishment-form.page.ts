import { ChangeDetectionStrategy, Component, inject, signal } from '@angular/core';
import { ActivatedRoute, Router } from '@angular/router';
import { FormBuilder, ReactiveFormsModule, Validators } from '@angular/forms';
import { AppShellLayoutComponent, ButtonComponent, InputComponent, ToastService } from '@greenland/his-shared';
import { TranslatePipe, TranslateService } from '@ngx-translate/core';
import { SelectModule } from 'primeng/select';
import { HrNavComponent } from '../shared/hr-nav.component';
import { Facility } from '../facilities/facility.models';
import { FacilityService } from '../facilities/facility.service';
import { OrgUnit } from '../org-units/org-unit.models';
import { OrgUnitService } from '../org-units/org-unit.service';
import { Job } from '../jobs/job.models';
import { JobService } from '../jobs/job.service';
import { WorkforceEstablishmentService } from './workforce-establishment.service';

@Component({
  selector: 'his-hr-workforce-establishment-form-page',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [AppShellLayoutComponent, ButtonComponent, InputComponent, ReactiveFormsModule, SelectModule, HrNavComponent, TranslatePipe],
  template: `
    <gl-app-shell-layout>
      <div gl-sidebar-nav>
        <his-hr-nav />
      </div>

      <div class="we-form">
        <h1>{{ (isEditMode() ? 'workforceEstablishments.form.editTitle' : 'workforceEstablishments.form.newTitle') | translate }}</h1>

        <form [formGroup]="form" (ngSubmit)="save()" class="we-form__card">
          @if (!isEditMode()) {
            <div class="we-form__row">
              <label class="we-form__field" for="we-facilityId-1">
                {{ 'common.facility' | translate }} <span class="we-form__required" aria-hidden="true">*</span>
                <p-select
                inputId="we-facilityId-1"
                formControlName="facilityId"
                [options]="facilities()"
                optionLabel="name"
                optionValue="id"
                [placeholder]="'workforceEstablishments.form.selectFacility' | translate"
                fluid
              />
            </label>

              <label class="we-form__field" for="we-orgUnitId-2">
                {{ 'workforceEstablishments.form.orgUnit' | translate }} <span class="we-form__required" aria-hidden="true">*</span>
                <p-select
                inputId="we-orgUnitId-2"
                formControlName="orgUnitId"
                [options]="orgUnits()"
                optionLabel="name"
                optionValue="id"
                [placeholder]="'workforceEstablishments.form.selectOrgUnit' | translate"
                fluid
              />
            </label>
            </div>

            <div class="we-form__row">
              <label class="we-form__field" for="we-jobId-3">
                {{ 'workforceEstablishments.form.job' | translate }} <span class="we-form__required" aria-hidden="true">*</span>
                <p-select
                inputId="we-jobId-3"
                formControlName="jobId"
                [options]="jobs()"
                optionLabel="name"
                optionValue="id"
                [placeholder]="'workforceEstablishments.form.selectJob' | translate"
                fluid
              />
            </label>
            </div>
          }

          <div class="we-form__row">
            <gl-input [label]="'workforceEstablishments.form.approvedHeadcount' | translate" formControlName="approvedHeadcount" type="number" [required]="true" />
            <gl-input [label]="'workforceEstablishments.form.budgetedSalaryTotal' | translate" formControlName="budgetedSalaryTotal" type="number" />
          </div>

          <div class="we-form__row">
            <gl-input type="date" [label]="'workforceEstablishments.form.effectiveFrom' | translate" formControlName="effectiveFrom" [required]="true" placeholder="YYYY-MM-DD" />
            <gl-input type="date" [label]="'workforceEstablishments.form.effectiveTo' | translate" formControlName="effectiveTo" placeholder="YYYY-MM-DD (optional)" />
          </div>

          <div class="we-form__actions">
            <gl-button variant="secondary" (pressed)="cancel()">{{ 'common.cancel' | translate }}</gl-button>
            @if (isEditMode()) {
              <gl-button variant="danger" [loading]="togglingActive()" (pressed)="toggleActive()">
                {{ (isActive() ? 'common.deactivate' : 'common.activate') | translate }}
              </gl-button>
            }
            <gl-button [loading]="saving()" [disabled]="form.invalid" (pressed)="save()">{{ 'common.save' | translate }}</gl-button>
          </div>
        </form>
      </div>
    </gl-app-shell-layout>
  `,
  styleUrl: './workforce-establishment-form.page.scss',
})
export class WorkforceEstablishmentFormPage {
  private readonly weService = inject(WorkforceEstablishmentService);
  private readonly facilityService = inject(FacilityService);
  private readonly orgUnitService = inject(OrgUnitService);
  private readonly jobService = inject(JobService);
  private readonly toastService = inject(ToastService);
  private readonly router = inject(Router);
  private readonly route = inject(ActivatedRoute);
  private readonly formBuilder = inject(FormBuilder);
  private readonly translate = inject(TranslateService);

  protected readonly facilities = signal<Facility[]>([]);
  protected readonly orgUnits = signal<OrgUnit[]>([]);
  protected readonly jobs = signal<Job[]>([]);
  protected readonly saving = signal(false);
  protected readonly isEditMode = signal(false);
  protected readonly isActive = signal(true);
  protected readonly togglingActive = signal(false);

  private weId: string | null = null;

  protected readonly form = this.formBuilder.nonNullable.group({
    facilityId: [null as string | null, Validators.required],
    orgUnitId: [null as string | null, Validators.required],
    jobId: [null as string | null, Validators.required],
    approvedHeadcount: [1, [Validators.required, Validators.min(0)]],
    budgetedSalaryTotal: [null as number | null],
    effectiveFrom: ['', Validators.required],
    effectiveTo: [''],
  });

  constructor() {
    this.facilityService.list(null, null, false, 1, 200).subscribe((page) => this.facilities.set([...page.items]));
    this.jobService.list(null, null, false, 1, 200).subscribe((page) => this.jobs.set([...page.items]));

    this.form.controls.facilityId.valueChanges.subscribe((facilityId) => this.onFacilityChange(facilityId));

    const id = this.route.snapshot.paramMap.get('id');

    if (id) {
      this.weId = id;
      this.isEditMode.set(true);
      this.form.controls.facilityId.disable();
      this.form.controls.orgUnitId.disable();
      this.form.controls.jobId.disable();

      this.weService.getById(id).subscribe((we) => {
        this.form.patchValue({
          facilityId: we.facilityId,
          orgUnitId: we.orgUnitId,
          jobId: we.jobId,
          approvedHeadcount: we.approvedHeadcount,
          budgetedSalaryTotal: we.budgetedSalaryTotal,
          effectiveFrom: we.effectiveFrom,
          effectiveTo: we.effectiveTo ?? '',
        });
        this.isActive.set(we.isActive);
      });
    }
  }

  protected onFacilityChange(facilityId: string | null): void {
    this.form.controls.orgUnitId.setValue(null);
    this.orgUnits.set([]);

    if (facilityId) {
      this.orgUnitService.list(facilityId, null, false, 1, 200).subscribe((page) => this.orgUnits.set([...page.items]));
    }
  }

  protected cancel(): void {
    this.router.navigate(['/workforce-establishments']);
  }

  protected toggleActive(): void {
    if (!this.weId) {
      return;
    }

    const nextActive = !this.isActive();
    this.togglingActive.set(true);

    this.weService.setActive(this.weId, nextActive).subscribe({
      next: () => {
        this.isActive.set(nextActive);
        this.toastService.success(this.translate.instant(nextActive ? 'workforceEstablishments.toast.activated' : 'workforceEstablishments.toast.deactivated'));
        this.togglingActive.set(false);
      },
      error: () => {
        this.toastService.error(this.translate.instant('workforceEstablishments.toast.updateStatusFailed'));
        this.togglingActive.set(false);
      },
    });
  }

  protected save(): void {
    if (this.form.invalid) {
      return;
    }

    const value = this.form.getRawValue();
    this.saving.set(true);

    if (this.isEditMode()) {
      this.weService
        .update({
          id: this.weId as string,
          approvedHeadcount: value.approvedHeadcount,
          budgetedSalaryTotal: value.budgetedSalaryTotal,
          effectiveFrom: value.effectiveFrom,
          effectiveTo: value.effectiveTo || null,
        })
        .subscribe({
          next: () => {
            this.toastService.success(this.translate.instant('workforceEstablishments.toast.updated'));
            this.router.navigate(['/workforce-establishments']);
          },
          error: () => {
            this.toastService.error(this.translate.instant('workforceEstablishments.toast.saveFailed'));
            this.saving.set(false);
          },
        });
      return;
    }

    if (value.facilityId === null || value.orgUnitId === null || value.jobId === null) {
      return;
    }

    this.weService
      .create(
        {
          facilityId: value.facilityId,
          orgUnitId: value.orgUnitId,
          jobId: value.jobId,
          approvedHeadcount: value.approvedHeadcount,
          budgetedSalaryTotal: value.budgetedSalaryTotal,
          effectiveFrom: value.effectiveFrom,
          effectiveTo: value.effectiveTo || null,
        },
        crypto.randomUUID(),
      )
      .subscribe({
        next: () => {
          this.toastService.success(this.translate.instant('workforceEstablishments.toast.created'));
          this.router.navigate(['/workforce-establishments']);
        },
        error: () => {
          this.toastService.error(this.translate.instant('workforceEstablishments.toast.saveFailed'));
          this.saving.set(false);
        },
      });
  }
}
