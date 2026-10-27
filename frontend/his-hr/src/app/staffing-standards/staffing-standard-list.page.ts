import { ChangeDetectionStrategy, Component, computed, inject, signal } from '@angular/core';
import { FormsModule, Validators } from '@angular/forms';
import {
  AppShellLayoutComponent, ButtonComponent, DataTableCellDirective, DataTableComponent, DataTableFiltersDirective,
  FormDialogComponent, SelectComponent, ToastService, type DataTableColumn,
} from '@greenland/his-shared';
import type { FieldDefinition, FieldOption, FormDefinition } from '@greenland/forms';
import { DynamicFormComponent, FieldRegistryService, buildFormGroup, registerDefaultFields, trackFormInstanceState } from '@greenland/forms';
import { TranslatePipe, TranslateService } from '@ngx-translate/core';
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
    SelectComponent,
    FormDialogComponent,
    DynamicFormComponent,
    FormsModule,
    DataTableCellDirective,
    DataTableComponent,
    DataTableFiltersDirective,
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
        <gl-data-table
          [items]="standards()"
          [columns]="columns()"
          [loading]="loading()"
          [totalCount]="totalCount()"
          [pageSize]="pageSize"
          [pageIndex]="pageNumber() - 1"
          [clickableRows]="true"
          [rowKey]="'id'"
          [title]="'staffingStandards.list.title' | translate"
          [showFiltersButton]="true"
          [activeFilterSummary]="filterSummary()"
          (clearFilters)="clearFilters()"
          (pageChange)="onPageChange($event)"
          (rowClick)="openEdit($event)"
        >
          <gl-button toolbar-actions (pressed)="openCreate()">{{ 'staffingStandards.list.new' | translate }}</gl-button>
          <ng-template glFilters>
            <gl-select
              [label]="'common.facility' | translate"
              [ngModel]="facilityId()"
              (ngModelChange)="onFacilityChange($event)"
              [options]="facilities()"
              optionLabel="name"
              optionValue="id"
              [placeholder]="'staffingStandards.list.allFacilities' | translate"
              [showClear]="true"
            />

            @if (facilityId()) {
              <gl-select
                [label]="'staffingStandards.list.orgUnit' | translate"
                [ngModel]="orgUnitId()"
                (ngModelChange)="onOrgUnitChange($event)"
                [options]="orgUnits()"
                optionLabel="name"
                optionValue="id"
                [placeholder]="'staffingStandards.list.allOrgUnits' | translate"
                [showClear]="true"
              />
            }

            <gl-select
              [label]="'staffingStandards.list.metricType' | translate"
              [ngModel]="metricType()"
              (ngModelChange)="onMetricTypeChange($event)"
              [options]="metricTypes()"
              optionLabel="label"
              optionValue="value"
              [placeholder]="'staffingStandards.list.allMetricTypes' | translate"
              [showClear]="true"
            />
          </ng-template>
          <ng-template glCell="status" let-s>
            <p-tag [severity]="s.isActive ? 'success' : 'secondary'" [value]="(s.isActive ? 'common.active' : 'common.inactive') | translate" />
          </ng-template>
        </gl-data-table>
      </div>

      <gl-form-dialog
        [visible]="showDialog()"
        (visibleChange)="showDialog.set($event)"
        [header]="(isEditMode() ? 'staffingStandards.form.editTitle' : 'staffingStandards.form.newTitle') | translate"
        [saving]="saving()"
        [saveDisabled]="!formState.valid()"
        [saveLabel]="'common.save' | translate"
        [cancelLabel]="'common.cancel' | translate"
        (save)="save()"
        (cancelled)="showDialog.set(false)"
      >
        <div class="we-list__dialog-form">
          @if (isEditMode()) {
            <div class="we-list__dialog-status">
              <p-tag [severity]="isActive() ? 'success' : 'secondary'" [value]="(isActive() ? 'common.active' : 'common.inactive') | translate" />
              <gl-button variant="ghost" [loading]="togglingActive()" (pressed)="toggleActive()">
                {{ (isActive() ? 'common.deactivate' : 'common.activate') | translate }}
              </gl-button>
            </div>
          }

          <pf-dynamic-form [definition]="formDefinition()" [form]="form" />
        </div>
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
  protected readonly translate = inject(TranslateService);

  protected readonly metricTypes = computed(() => {
    this.translate.currentLang();
    return WORKLOAD_METRIC_TYPES.map((m) => ({ value: m.value, label: this.translate.instant(`staffingStandards.metricTypes.${m.translationKey}`) }));
  });
  protected readonly metricTypeFieldOptions = computed<readonly FieldOption[]>(() => this.metricTypes().map((m) => ({ id: String(m.value), label: m.label })));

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
  protected readonly pageSize = PAGE_SIZE;

  protected readonly columns = computed<DataTableColumn<StaffingStandard>[]>(() => {
    this.translate.currentLang();
    return [
      { key: 'job', header: this.translate.instant('staffingStandards.list.columnJob'), alwaysVisible: true, cell: (row) => row.jobName },
      { key: 'orgUnit', header: this.translate.instant('staffingStandards.list.orgUnit'), cell: (row) => row.orgUnitName },
      { key: 'metricType', header: this.translate.instant('staffingStandards.list.metricType'), cell: (row) => this.metricTypeLabel(row.metricType) },
      { key: 'unitsPerStaff', header: this.translate.instant('staffingStandards.list.columnUnitsPerStaff'), cell: (row) => String(row.workloadUnitsPerStaff) },
      { key: 'effectiveFrom', header: this.translate.instant('staffingStandards.list.columnEffectiveFrom'), cell: (row) => row.effectiveFrom },
      { key: 'effectiveTo', header: this.translate.instant('staffingStandards.list.columnEffectiveTo'), cell: (row) => row.effectiveTo ?? '—' },
      { key: 'status', header: this.translate.instant('common.status'), exportable: false },
    ];
  });

  protected readonly filterSummary = computed(() => {
    this.translate.currentLang();
    const summary: string[] = [];
    const facilityName = this.facilities().find((f) => f.id === this.facilityId())?.name;
    const orgUnitName = this.orgUnits().find((o) => o.id === this.orgUnitId())?.name;
    const metricType = this.metricType();
    if (facilityName) summary.push(facilityName);
    if (orgUnitName) summary.push(orgUnitName);
    if (metricType !== null) summary.push(this.metricTypeLabel(WORKLOAD_METRIC_TYPES.find((m) => m.value === metricType)?.name ?? ''));
    return summary;
  });

  protected readonly showDialog = signal(false);
  protected readonly isEditMode = signal(false);
  protected readonly isActive = signal(true);
  protected readonly togglingActive = signal(false);
  protected readonly saving = signal(false);

  protected readonly dialogFacilities = signal<Facility[]>([]);
  protected readonly dialogFacilityFieldOptions = computed<readonly FieldOption[]>(() => this.dialogFacilities().map((f) => ({ id: f.id, label: f.name })));
  protected readonly dialogOrgUnits = signal<OrgUnit[]>([]);
  protected readonly dialogOrgUnitFieldOptions = computed<readonly FieldOption[]>(() => this.dialogOrgUnits().map((u) => ({ id: u.id, label: u.name })));
  protected readonly jobs = signal<Job[]>([]);
  protected readonly jobFieldOptions = computed<readonly FieldOption[]>(() => this.jobs().map((j) => ({ id: j.id, label: j.name })));

  private editingId: string | null = null;

  private static readonly CONTEXT_FIELDS: readonly FieldDefinition[] = [
    { key: 'facilityId', fieldType: 'select', required: true },
    { key: 'orgUnitId', fieldType: 'select', required: true },
    { key: 'jobId', fieldType: 'select', required: true },
  ];
  private static readonly STANDARD_FIELDS: readonly FieldDefinition[] = [
    { key: 'metricType', fieldType: 'select', required: true },
    { key: 'workloadUnitsPerStaff', fieldType: 'number', required: true, validators: [Validators.min(0.01)] },
    { key: 'effectiveFrom', fieldType: 'date', required: true },
    { key: 'effectiveTo', fieldType: 'date' },
  ];

  protected readonly form = buildFormGroup(
    { id: 'staffing-standard', fields: [...StaffingStandardListPage.CONTEXT_FIELDS, ...StaffingStandardListPage.STANDARD_FIELDS] },
    { metricType: '1', workloadUnitsPerStaff: 1 },
  );
  protected readonly formState = trackFormInstanceState(this.form);

  protected readonly formDefinition = computed<FormDefinition>(() => {
    this.translate.currentLang();
    const fields: FieldDefinition[] = [];

    if (!this.isEditMode()) {
      fields.push(
        { ...StaffingStandardListPage.CONTEXT_FIELDS[0], label: this.translate.instant('common.facility'), props: { options: this.dialogFacilityFieldOptions(), placeholder: this.translate.instant('staffingStandards.form.selectFacility') } },
        { ...StaffingStandardListPage.CONTEXT_FIELDS[1], label: this.translate.instant('staffingStandards.form.orgUnit'), props: { options: this.dialogOrgUnitFieldOptions(), placeholder: this.translate.instant('staffingStandards.form.selectOrgUnit') } },
        { ...StaffingStandardListPage.CONTEXT_FIELDS[2], label: this.translate.instant('staffingStandards.form.job'), props: { options: this.jobFieldOptions(), placeholder: this.translate.instant('staffingStandards.form.selectJob') } },
      );
    }

    fields.push(
      { ...StaffingStandardListPage.STANDARD_FIELDS[0], label: this.translate.instant('staffingStandards.form.metricType'), props: { options: this.metricTypeFieldOptions() } },
      { ...StaffingStandardListPage.STANDARD_FIELDS[1], label: this.translate.instant('staffingStandards.form.workloadUnitsPerStaff') },
      { ...StaffingStandardListPage.STANDARD_FIELDS[2], label: this.translate.instant('staffingStandards.form.effectiveFrom'), props: { placeholder: 'YYYY-MM-DD' } },
      { ...StaffingStandardListPage.STANDARD_FIELDS[3], label: this.translate.instant('staffingStandards.form.effectiveTo'), props: { placeholder: 'YYYY-MM-DD (optional)' } },
    );

    return { id: 'staffing-standard', fields };
  });

  constructor() {
    registerDefaultFields(inject(FieldRegistryService));
    this.facilityService.list(null, null, false, 1, 200).subscribe((page) => {
      this.facilities.set([...page.items]);
      this.dialogFacilities.set([...page.items]);
    });
    this.jobService.list(null, null, false, 1, 200).subscribe((page) => this.jobs.set([...page.items]));

    this.form.controls['facilityId'].valueChanges.subscribe((facilityId) => this.onDialogFacilityChange(facilityId as string | null));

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
    this.form.controls['orgUnitId'].setValue(null);
    this.dialogOrgUnits.set([]);

    if (facilityId) {
      this.orgUnitService.list(facilityId, null, false, 1, 200).subscribe((page) => this.dialogOrgUnits.set([...page.items]));
    }
  }

  protected onPageChange(pageIndex: number): void {
    this.pageNumber.set(pageIndex + 1);
    this.load();
  }

  protected clearFilters(): void {
    this.facilityId.set(null);
    this.orgUnitId.set(null);
    this.orgUnits.set([]);
    this.metricType.set(null);
    this.pageNumber.set(1);
    this.load();
  }

  protected openCreate(): void {
    this.editingId = null;
    this.isEditMode.set(false);
    this.dialogOrgUnits.set([]);
    this.form.reset({ facilityId: null, orgUnitId: null, jobId: null, metricType: '1', workloadUnitsPerStaff: 1, effectiveFrom: '', effectiveTo: '' });
    this.form.controls['facilityId'].enable();
    this.form.controls['orgUnitId'].enable();
    this.form.controls['jobId'].enable();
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
      metricType: String(WORKLOAD_METRIC_TYPES.find((m) => m.name === standard.metricType)?.value ?? 1),
      workloadUnitsPerStaff: standard.workloadUnitsPerStaff,
      effectiveFrom: standard.effectiveFrom,
      effectiveTo: standard.effectiveTo ?? '',
    });
    this.form.controls['facilityId'].disable();
    this.form.controls['orgUnitId'].disable();
    this.form.controls['jobId'].disable();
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
          metricType: Number(value.metricType),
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
          metricType: Number(value.metricType),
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
