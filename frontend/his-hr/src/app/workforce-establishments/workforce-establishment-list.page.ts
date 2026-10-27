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
import { WorkforceEstablishment } from './workforce-establishment.models';
import { WorkforceEstablishmentService } from './workforce-establishment.service';

const PAGE_SIZE = 20;

@Component({
  selector: 'his-hr-workforce-establishment-list-page',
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
          [items]="establishments()"
          [columns]="columns()"
          [loading]="loading()"
          [totalCount]="totalCount()"
          [pageSize]="pageSize"
          [pageIndex]="pageNumber() - 1"
          [clickableRows]="true"
          [rowKey]="'id'"
          [title]="'workforceEstablishments.list.title' | translate"
          [showFiltersButton]="true"
          [activeFilterSummary]="filterSummary()"
          (clearFilters)="clearFilters()"
          (pageChange)="onPageChange($event)"
          (rowClick)="openEdit($event)"
        >
          <gl-button toolbar-actions (pressed)="openCreate()">{{ 'workforceEstablishments.list.new' | translate }}</gl-button>
          <ng-template glFilters>
            <gl-select
              [label]="'common.facility' | translate"
              [ngModel]="facilityId()"
              (ngModelChange)="onFacilityChange($event)"
              [options]="facilities()"
              optionLabel="name"
              optionValue="id"
              [placeholder]="'workforceEstablishments.list.allFacilities' | translate"
              [showClear]="true"
            />

            @if (facilityId()) {
              <gl-select
                [label]="'workforceEstablishments.list.orgUnit' | translate"
                [ngModel]="orgUnitId()"
                (ngModelChange)="onOrgUnitChange($event)"
                [options]="orgUnits()"
                optionLabel="name"
                optionValue="id"
                [placeholder]="'workforceEstablishments.list.allOrgUnits' | translate"
                [showClear]="true"
              />
            }
          </ng-template>
          <ng-template glCell="filled" let-we>
            <span [class.we-list__filled--over]="we.filledHeadcount > we.approvedHeadcount">{{ we.filledHeadcount }}</span>
          </ng-template>
          <ng-template glCell="status" let-we>
            <p-tag [severity]="we.isActive ? 'success' : 'secondary'" [value]="(we.isActive ? 'common.active' : 'common.inactive') | translate" />
          </ng-template>
        </gl-data-table>
      </div>

      <gl-form-dialog
        [visible]="showDialog()"
        (visibleChange)="showDialog.set($event)"
        [header]="(isEditMode() ? 'workforceEstablishments.form.editTitle' : 'workforceEstablishments.form.newTitle') | translate"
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
  styleUrl: './workforce-establishment-list.page.scss',
})
export class WorkforceEstablishmentListPage {
  private readonly weService = inject(WorkforceEstablishmentService);
  private readonly facilityService = inject(FacilityService);
  private readonly orgUnitService = inject(OrgUnitService);
  private readonly jobService = inject(JobService);
  private readonly toastService = inject(ToastService);
  protected readonly translate = inject(TranslateService);

  protected readonly establishments = signal<WorkforceEstablishment[]>([]);
  protected readonly facilities = signal<Facility[]>([]);
  protected readonly orgUnits = signal<OrgUnit[]>([]);
  protected readonly facilityId = signal<string | null>(null);
  protected readonly orgUnitId = signal<string | null>(null);
  protected readonly loading = signal(false);
  protected readonly pageNumber = signal(1);
  protected readonly totalCount = signal(0);
  protected readonly totalPages = signal(1);
  protected readonly pageSize = PAGE_SIZE;

  protected readonly columns = computed<DataTableColumn<WorkforceEstablishment>[]>(() => {
    this.translate.currentLang();
    return [
      { key: 'job', header: this.translate.instant('workforceEstablishments.list.columnJob'), alwaysVisible: true, cell: (row) => row.jobName },
      { key: 'orgUnit', header: this.translate.instant('workforceEstablishments.list.orgUnit'), cell: (row) => row.orgUnitName },
      { key: 'facility', header: this.translate.instant('common.facility'), cell: (row) => row.facilityName },
      { key: 'approved', header: this.translate.instant('workforceEstablishments.list.columnApproved'), cell: (row) => String(row.approvedHeadcount) },
      { key: 'filled', header: this.translate.instant('workforceEstablishments.list.columnFilled'), exportable: false },
      { key: 'effectiveFrom', header: this.translate.instant('workforceEstablishments.list.columnEffectiveFrom'), cell: (row) => row.effectiveFrom },
      { key: 'status', header: this.translate.instant('common.status'), exportable: false },
    ];
  });

  protected readonly filterSummary = computed(() => {
    const summary: string[] = [];
    const facilityName = this.facilities().find((f) => f.id === this.facilityId())?.name;
    const orgUnitName = this.orgUnits().find((o) => o.id === this.orgUnitId())?.name;
    if (facilityName) summary.push(facilityName);
    if (orgUnitName) summary.push(orgUnitName);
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
  private static readonly ESTABLISHMENT_FIELDS: readonly FieldDefinition[] = [
    { key: 'approvedHeadcount', fieldType: 'number', required: true, validators: [Validators.min(0)] },
    { key: 'budgetedSalaryTotal', fieldType: 'number' },
    { key: 'effectiveFrom', fieldType: 'date', required: true },
    { key: 'effectiveTo', fieldType: 'date' },
  ];

  protected readonly form = buildFormGroup(
    { id: 'workforce-establishment', fields: [...WorkforceEstablishmentListPage.CONTEXT_FIELDS, ...WorkforceEstablishmentListPage.ESTABLISHMENT_FIELDS] },
    { approvedHeadcount: 1 },
  );
  protected readonly formState = trackFormInstanceState(this.form);

  protected readonly formDefinition = computed<FormDefinition>(() => {
    this.translate.currentLang();
    const fields: FieldDefinition[] = [];

    if (!this.isEditMode()) {
      fields.push(
        { ...WorkforceEstablishmentListPage.CONTEXT_FIELDS[0], label: this.translate.instant('common.facility'), props: { options: this.dialogFacilityFieldOptions(), placeholder: this.translate.instant('workforceEstablishments.form.selectFacility') } },
        { ...WorkforceEstablishmentListPage.CONTEXT_FIELDS[1], label: this.translate.instant('workforceEstablishments.form.orgUnit'), props: { options: this.dialogOrgUnitFieldOptions(), placeholder: this.translate.instant('workforceEstablishments.form.selectOrgUnit') } },
        { ...WorkforceEstablishmentListPage.CONTEXT_FIELDS[2], label: this.translate.instant('workforceEstablishments.form.job'), props: { options: this.jobFieldOptions(), placeholder: this.translate.instant('workforceEstablishments.form.selectJob') } },
      );
    }

    fields.push(
      { ...WorkforceEstablishmentListPage.ESTABLISHMENT_FIELDS[0], label: this.translate.instant('workforceEstablishments.form.approvedHeadcount') },
      { ...WorkforceEstablishmentListPage.ESTABLISHMENT_FIELDS[1], label: this.translate.instant('workforceEstablishments.form.budgetedSalaryTotal') },
      { ...WorkforceEstablishmentListPage.ESTABLISHMENT_FIELDS[2], label: this.translate.instant('workforceEstablishments.form.effectiveFrom'), props: { placeholder: 'YYYY-MM-DD' } },
      { ...WorkforceEstablishmentListPage.ESTABLISHMENT_FIELDS[3], label: this.translate.instant('workforceEstablishments.form.effectiveTo'), props: { placeholder: 'YYYY-MM-DD (optional)' } },
    );

    return { id: 'workforce-establishment', fields };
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
    this.pageNumber.set(1);
    this.load();
  }

  protected openCreate(): void {
    this.editingId = null;
    this.isEditMode.set(false);
    this.dialogOrgUnits.set([]);
    this.form.reset({ facilityId: null, orgUnitId: null, jobId: null, approvedHeadcount: 1, budgetedSalaryTotal: null, effectiveFrom: '', effectiveTo: '' });
    this.form.controls['facilityId'].enable();
    this.form.controls['orgUnitId'].enable();
    this.form.controls['jobId'].enable();
    this.showDialog.set(true);
  }

  protected openEdit(we: WorkforceEstablishment): void {
    this.editingId = we.id;
    this.isEditMode.set(true);
    this.isActive.set(we.isActive);
    this.form.reset({
      facilityId: we.facilityId,
      orgUnitId: we.orgUnitId,
      jobId: we.jobId,
      approvedHeadcount: we.approvedHeadcount,
      budgetedSalaryTotal: we.budgetedSalaryTotal,
      effectiveFrom: we.effectiveFrom,
      effectiveTo: we.effectiveTo ?? '',
    });
    this.form.controls['facilityId'].disable();
    this.form.controls['orgUnitId'].disable();
    this.form.controls['jobId'].disable();
    this.showDialog.set(true);
  }

  protected toggleActive(): void {
    if (!this.editingId) {
      return;
    }

    const nextActive = !this.isActive();
    this.togglingActive.set(true);

    this.weService.setActive(this.editingId, nextActive).subscribe({
      next: () => {
        this.isActive.set(nextActive);
        this.toastService.success(this.translate.instant(nextActive ? 'workforceEstablishments.toast.activated' : 'workforceEstablishments.toast.deactivated'));
        this.togglingActive.set(false);
        this.load();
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
          id: this.editingId as string,
          approvedHeadcount: value.approvedHeadcount,
          budgetedSalaryTotal: value.budgetedSalaryTotal,
          effectiveFrom: value.effectiveFrom,
          effectiveTo: value.effectiveTo || null,
        })
        .subscribe({
          next: () => {
            this.toastService.success(this.translate.instant('workforceEstablishments.toast.updated'));
            this.saving.set(false);
            this.showDialog.set(false);
            this.load();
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
          this.saving.set(false);
          this.showDialog.set(false);
          this.load();
        },
        error: () => {
          this.toastService.error(this.translate.instant('workforceEstablishments.toast.saveFailed'));
          this.saving.set(false);
        },
      });
  }

  private load(): void {
    this.loading.set(true);

    this.weService.list(this.facilityId(), this.orgUnitId(), false, this.pageNumber(), PAGE_SIZE).subscribe({
      next: (page) => {
        this.establishments.set([...page.items]);
        this.totalCount.set(page.totalCount);
        this.totalPages.set(Math.max(page.totalPages, 1));
        this.loading.set(false);
      },
      error: () => {
        this.toastService.error(this.translate.instant('workforceEstablishments.toast.loadFailed'));
        this.loading.set(false);
      },
    });
  }
}
