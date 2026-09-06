import { ChangeDetectionStrategy, Component, computed, inject, signal } from '@angular/core';
import { FormBuilder, FormsModule, ReactiveFormsModule, Validators } from '@angular/forms';
import { AppShellLayoutComponent, ButtonComponent, FormDialogComponent, InputComponent, ToastService } from '@greenland/his-shared';
import { TranslatePipe, TranslateService } from '@ngx-translate/core';
import { SelectModule } from 'primeng/select';
import { TableModule } from 'primeng/table';
import { TagModule } from 'primeng/tag';
import { HrNavComponent } from '../shared/hr-nav.component';
import { Facility } from '../facilities/facility.models';
import { FacilityService } from '../facilities/facility.service';
import { OrgUnit } from '../org-units/org-unit.models';
import { OrgUnitService } from '../org-units/org-unit.service';
import { Job } from '../jobs/job.models';
import { JobService } from '../jobs/job.service';
import { StaffingStandard, WORKLOAD_METRIC_TYPES } from './staffing-standard.models';
import { StaffingStandardService } from './staffing-standard.service';

const PAGE_SIZE = 20;

@Component({
  selector: 'his-hr-staffing-standard-list-page',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [
    AppShellLayoutComponent,
    ButtonComponent,
    InputComponent,
    FormDialogComponent,
    FormsModule,
    ReactiveFormsModule,
    SelectModule,
    TableModule,
    TagModule,
    HrNavComponent,
    TranslatePipe,
  ],
  template: `
    <gl-app-shell-layout [showThemeToggle]="true">
      <div gl-sidebar-nav>
        <his-hr-nav />
      </div>

      <div class="we-list">
        <header class="we-list__header">
          <h1>{{ 'staffingStandards.list.title' | translate }}</h1>
          <gl-button (pressed)="openCreate()">{{ 'staffingStandards.list.new' | translate }}</gl-button>
        </header>

        <div class="we-list__filters">
          <label class="we-list__field" for="ss-filter-facility">
            {{ 'common.facility' | translate }}
            <p-select
              inputId="ss-filter-facility"
              [ngModel]="facilityId()"
              (ngModelChange)="onFacilityChange($event)"
              [options]="facilities()"
              optionLabel="name"
              optionValue="id"
              [placeholder]="'staffingStandards.list.allFacilities' | translate"
              [showClear]="true"
              fluid
            />
          </label>

          @if (facilityId()) {
            <label class="we-list__field" for="ss-filter-org-unit">
              {{ 'staffingStandards.list.orgUnit' | translate }}
              <p-select
                inputId="ss-filter-org-unit"
                [ngModel]="orgUnitId()"
                (ngModelChange)="onOrgUnitChange($event)"
                [options]="orgUnits()"
                optionLabel="name"
                optionValue="id"
                [placeholder]="'staffingStandards.list.allOrgUnits' | translate"
                [showClear]="true"
                fluid
              />
            </label>
          }

          <label class="we-list__field" for="ss-filter-metric">
            {{ 'staffingStandards.list.metricType' | translate }}
            <p-select
              inputId="ss-filter-metric"
              [ngModel]="metricType()"
              (ngModelChange)="onMetricTypeChange($event)"
              [options]="metricTypes()"
              optionLabel="label"
              optionValue="value"
              [placeholder]="'staffingStandards.list.allMetricTypes' | translate"
              [showClear]="true"
              fluid
            />
          </label>
        </div>

        <p-table [value]="standards()" [loading]="loading()" [rowHover]="true">
          <ng-template #header>
            <tr>
              <th>{{ 'staffingStandards.list.columnJob' | translate }}</th>
              <th>{{ 'staffingStandards.list.orgUnit' | translate }}</th>
              <th>{{ 'staffingStandards.list.metricType' | translate }}</th>
              <th>{{ 'staffingStandards.list.columnUnitsPerStaff' | translate }}</th>
              <th>{{ 'staffingStandards.list.columnEffectiveFrom' | translate }}</th>
              <th>{{ 'staffingStandards.list.columnEffectiveTo' | translate }}</th>
              <th>{{ 'common.status' | translate }}</th>
            </tr>
          </ng-template>
          <ng-template #body let-s>
            <tr (click)="openEdit(s)" class="we-list__row">
              <td>{{ s.jobName }}</td>
              <td>{{ s.orgUnitName }}</td>
              <td>{{ metricTypeLabel(s.metricType) }}</td>
              <td>{{ s.workloadUnitsPerStaff }}</td>
              <td>{{ s.effectiveFrom }}</td>
              <td>{{ s.effectiveTo ?? '—' }}</td>
              <td><p-tag [severity]="s.isActive ? 'success' : 'secondary'" [value]="(s.isActive ? 'common.active' : 'common.inactive') | translate" /></td>
            </tr>
          </ng-template>
          <ng-template #emptymessage>
            <tr><td colspan="7" class="we-list__loading">{{ 'staffingStandards.list.noResults' | translate }}</td></tr>
          </ng-template>
        </p-table>

        @if (totalCount() > 0) {
          <div class="we-list__pager">
            <gl-button variant="secondary" [disabled]="pageNumber() === 1" (pressed)="previousPage()">{{ 'common.previous' | translate }}</gl-button>
            <span class="we-list__pager-label">{{ translate.instant('common.pageOf', { page: pageNumber(), total: totalPages() }) }}</span>
            <gl-button variant="secondary" [disabled]="pageNumber() >= totalPages()" (pressed)="nextPage()">{{ 'common.next' | translate }}</gl-button>
          </div>
        }
      </div>

      <gl-form-dialog
        [visible]="showDialog()"
        (visibleChange)="showDialog.set($event)"
        [header]="(isEditMode() ? 'staffingStandards.form.editTitle' : 'staffingStandards.form.newTitle') | translate"
        [saving]="saving()"
        [saveDisabled]="form.invalid"
        [saveLabel]="'common.save' | translate"
        [cancelLabel]="'common.cancel' | translate"
        (save)="save()"
        (cancelled)="showDialog.set(false)"
      >
        <form [formGroup]="form" class="we-list__dialog-form">
          @if (isEditMode()) {
            <div class="we-list__dialog-status">
              <p-tag [severity]="isActive() ? 'success' : 'secondary'" [value]="(isActive() ? 'common.active' : 'common.inactive') | translate" />
              <gl-button variant="ghost" [loading]="togglingActive()" (pressed)="toggleActive()">
                {{ (isActive() ? 'common.deactivate' : 'common.activate') | translate }}
              </gl-button>
            </div>
          }

          @if (!isEditMode()) {
            <div class="we-list__dialog-row">
              <label class="we-list__field" for="ss-dlg-facility">
                {{ 'common.facility' | translate }} <span class="we-list__required" aria-hidden="true">*</span>
                <p-select
                  inputId="ss-dlg-facility"
                  formControlName="facilityId"
                  [options]="dialogFacilities()"
                  optionLabel="name"
                  optionValue="id"
                  [placeholder]="'staffingStandards.form.selectFacility' | translate"
                  fluid
                />
              </label>

              <label class="we-list__field" for="ss-dlg-org-unit">
                {{ 'staffingStandards.form.orgUnit' | translate }} <span class="we-list__required" aria-hidden="true">*</span>
                <p-select
                  inputId="ss-dlg-org-unit"
                  formControlName="orgUnitId"
                  [options]="dialogOrgUnits()"
                  optionLabel="name"
                  optionValue="id"
                  [placeholder]="'staffingStandards.form.selectOrgUnit' | translate"
                  fluid
                />
              </label>
            </div>

            <label class="we-list__field" for="ss-dlg-job">
              {{ 'staffingStandards.form.job' | translate }} <span class="we-list__required" aria-hidden="true">*</span>
              <p-select
                inputId="ss-dlg-job"
                formControlName="jobId"
                [options]="jobs()"
                optionLabel="name"
                optionValue="id"
                [placeholder]="'staffingStandards.form.selectJob' | translate"
                fluid
              />
            </label>
          }

          <div class="we-list__dialog-row">
            <label class="we-list__field" for="ss-dlg-metric">
              {{ 'staffingStandards.form.metricType' | translate }} <span class="we-list__required" aria-hidden="true">*</span>
              <p-select
                inputId="ss-dlg-metric"
                formControlName="metricType"
                [options]="metricTypes()"
                optionLabel="label"
                optionValue="value"
                fluid
              />
            </label>

            <gl-input [label]="'staffingStandards.form.workloadUnitsPerStaff' | translate" formControlName="workloadUnitsPerStaff" type="number" [required]="true" />
          </div>

          <div class="we-list__dialog-row">
            <gl-input type="date" [label]="'staffingStandards.form.effectiveFrom' | translate" formControlName="effectiveFrom" [required]="true" placeholder="YYYY-MM-DD" />
            <gl-input type="date" [label]="'staffingStandards.form.effectiveTo' | translate" formControlName="effectiveTo" placeholder="YYYY-MM-DD (optional)" />
          </div>
        </form>
      </gl-form-dialog>
    </gl-app-shell-layout>
  `,
  styleUrl: '../workforce-establishments/workforce-establishment-list.page.scss',
})
export class StaffingStandardListPage {
  private readonly standardService = inject(StaffingStandardService);
  private readonly facilityService = inject(FacilityService);
  private readonly orgUnitService = inject(OrgUnitService);
  private readonly jobService = inject(JobService);
  private readonly toastService = inject(ToastService);
  private readonly formBuilder = inject(FormBuilder);
  protected readonly translate = inject(TranslateService);

  protected readonly metricTypes = computed(() => {
    this.translate.currentLang();
    return WORKLOAD_METRIC_TYPES.map((m) => ({ value: m.value, label: this.translate.instant(`staffingStandards.metricTypes.${m.translationKey}`) }));
  });

  protected readonly standards = signal<StaffingStandard[]>([]);
  protected readonly facilities = signal<Facility[]>([]);
  protected readonly orgUnits = signal<OrgUnit[]>([]);
  protected readonly facilityId = signal<string | null>(null);
  protected readonly orgUnitId = signal<string | null>(null);
  protected readonly metricType = signal<number | null>(null);
  protected readonly loading = signal(false);
  protected readonly pageNumber = signal(1);
  protected readonly totalCount = signal(0);
  protected readonly totalPages = signal(1);

  protected readonly showDialog = signal(false);
  protected readonly isEditMode = signal(false);
  protected readonly isActive = signal(true);
  protected readonly togglingActive = signal(false);
  protected readonly saving = signal(false);

  protected readonly dialogFacilities = signal<Facility[]>([]);
  protected readonly dialogOrgUnits = signal<OrgUnit[]>([]);
  protected readonly jobs = signal<Job[]>([]);

  private editingId: string | null = null;

  protected readonly form = this.formBuilder.nonNullable.group({
    facilityId: [null as string | null, Validators.required],
    orgUnitId: [null as string | null, Validators.required],
    jobId: [null as string | null, Validators.required],
    metricType: [1, Validators.required],
    workloadUnitsPerStaff: [1, [Validators.required, Validators.min(0.01)]],
    effectiveFrom: ['', Validators.required],
    effectiveTo: [''],
  });

  constructor() {
    this.facilityService.list(null, null, false, 1, 200).subscribe((page) => {
      this.facilities.set([...page.items]);
      this.dialogFacilities.set([...page.items]);
    });
    this.jobService.list(null, null, false, 1, 200).subscribe((page) => this.jobs.set([...page.items]));

    this.form.controls.facilityId.valueChanges.subscribe((facilityId) => this.onDialogFacilityChange(facilityId));

    this.load();
  }

  protected onFacilityChange(value: string | null): void {
    this.facilityId.set(value);
    this.orgUnitId.set(null);
    this.orgUnits.set([]);
    this.pageNumber.set(1);

    if (value) {
      this.orgUnitService.list(value, null, false, 1, 200).subscribe((page) => this.orgUnits.set([...page.items]));
    }

    this.load();
  }

  protected onOrgUnitChange(value: string | null): void {
    this.orgUnitId.set(value);
    this.pageNumber.set(1);
    this.load();
  }

  protected onMetricTypeChange(value: number | null): void {
    this.metricType.set(value);
    this.pageNumber.set(1);
    this.load();
  }

  private onDialogFacilityChange(facilityId: string | null): void {
    this.form.controls.orgUnitId.setValue(null);
    this.dialogOrgUnits.set([]);

    if (facilityId) {
      this.orgUnitService.list(facilityId, null, false, 1, 200).subscribe((page) => this.dialogOrgUnits.set([...page.items]));
    }
  }

  protected previousPage(): void {
    if (this.pageNumber() > 1) {
      this.pageNumber.update((page) => page - 1);
      this.load();
    }
  }

  protected nextPage(): void {
    if (this.pageNumber() < this.totalPages()) {
      this.pageNumber.update((page) => page + 1);
      this.load();
    }
  }

  protected openCreate(): void {
    this.editingId = null;
    this.isEditMode.set(false);
    this.dialogOrgUnits.set([]);
    this.form.reset({ facilityId: null, orgUnitId: null, jobId: null, metricType: 1, workloadUnitsPerStaff: 1, effectiveFrom: '', effectiveTo: '' });
    this.form.controls.facilityId.enable();
    this.form.controls.orgUnitId.enable();
    this.form.controls.jobId.enable();
    this.showDialog.set(true);
  }

  protected openEdit(standard: StaffingStandard): void {
    this.editingId = standard.id;
    this.isEditMode.set(true);
    this.isActive.set(standard.isActive);
    this.form.reset({
      facilityId: null,
      orgUnitId: standard.orgUnitId,
      jobId: standard.jobId,
      metricType: WORKLOAD_METRIC_TYPES.find((m) => m.name === standard.metricType)?.value ?? 1,
      workloadUnitsPerStaff: standard.workloadUnitsPerStaff,
      effectiveFrom: standard.effectiveFrom,
      effectiveTo: standard.effectiveTo ?? '',
    });
    this.form.controls.facilityId.disable();
    this.form.controls.orgUnitId.disable();
    this.form.controls.jobId.disable();
    this.showDialog.set(true);
  }

  protected metricTypeLabel(name: string): string {
    const metric = WORKLOAD_METRIC_TYPES.find((m) => m.name === name);
    return metric ? this.translate.instant(`staffingStandards.metricTypes.${metric.translationKey}`) : name;
  }

  protected toggleActive(): void {
    if (!this.editingId) {
      return;
    }

    const nextActive = !this.isActive();
    this.togglingActive.set(true);

    this.standardService.setActive(this.editingId, nextActive).subscribe({
      next: () => {
        this.isActive.set(nextActive);
        this.toastService.success(this.translate.instant(nextActive ? 'staffingStandards.toast.activated' : 'staffingStandards.toast.deactivated'));
        this.togglingActive.set(false);
        this.load();
      },
      error: () => {
        this.toastService.error(this.translate.instant('staffingStandards.toast.updateStatusFailed'));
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
      this.standardService
        .update({
          id: this.editingId as string,
          metricType: value.metricType,
          workloadUnitsPerStaff: value.workloadUnitsPerStaff,
          effectiveFrom: value.effectiveFrom,
          effectiveTo: value.effectiveTo || null,
        })
        .subscribe({
          next: () => {
            this.toastService.success(this.translate.instant('staffingStandards.toast.updated'));
            this.saving.set(false);
            this.showDialog.set(false);
            this.load();
          },
          error: () => {
            this.toastService.error(this.translate.instant('staffingStandards.toast.saveFailed'));
            this.saving.set(false);
          },
        });
      return;
    }

    if (value.facilityId === null || value.orgUnitId === null || value.jobId === null) {
      return;
    }

    this.standardService
      .create(
        {
          orgUnitId: value.orgUnitId,
          jobId: value.jobId,
          metricType: value.metricType,
          workloadUnitsPerStaff: value.workloadUnitsPerStaff,
          effectiveFrom: value.effectiveFrom,
          effectiveTo: value.effectiveTo || null,
        },
        crypto.randomUUID(),
      )
      .subscribe({
        next: () => {
          this.toastService.success(this.translate.instant('staffingStandards.toast.created'));
          this.saving.set(false);
          this.showDialog.set(false);
          this.load();
        },
        error: () => {
          this.toastService.error(this.translate.instant('staffingStandards.toast.saveFailed'));
          this.saving.set(false);
        },
      });
  }

  private load(): void {
    this.loading.set(true);

    this.standardService.list(this.orgUnitId(), null, this.metricType(), false, this.pageNumber(), PAGE_SIZE).subscribe({
      next: (page) => {
        this.standards.set([...page.items]);
        this.totalCount.set(page.totalCount);
        this.totalPages.set(Math.max(page.totalPages, 1));
        this.loading.set(false);
      },
      error: () => {
        this.toastService.error(this.translate.instant('staffingStandards.toast.loadFailed'));
        this.loading.set(false);
      },
    });
  }
}
