import { ChangeDetectionStrategy, Component, computed, inject, signal } from '@angular/core';
import { FormsModule } from '@angular/forms';
import {
  AppShellLayoutComponent, ButtonComponent, DataTableCellDirective, DataTableComponent, DataTableFiltersDirective,
  FormDialogComponent, SelectComponent, ToastService, type DataTableColumn,
} from '@greenland/his-shared';
import type { FieldDefinition, FieldOption, FormDefinition } from '@greenland/forms';
import { DynamicFormComponent, FieldRegistryService, buildFormGroup, registerDefaultFields, trackFormInstanceState } from '@greenland/forms';
import { TagModule } from 'primeng/tag';
import { TranslatePipe, TranslateService } from '@ngx-translate/core';
import { Observable } from 'rxjs';
import { HrNavComponent } from '../shared/hr-nav.component';
import { Facility } from '../facilities/facility.models';
import { FacilityService } from '../facilities/facility.service';
import { CostCenter } from './cost-center.models';
import { CostCenterService } from './cost-center.service';

const PAGE_SIZE = 20;

@Component({
  selector: 'his-hr-cost-center-list-page',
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

      <div class="cost-center-list">
        <gl-data-table
          [items]="costCenters()"
          [columns]="columns()"
          [loading]="loading()"
          [totalCount]="totalCount()"
          [pageSize]="pageSize"
          [pageIndex]="pageNumber() - 1"
          [clickableRows]="true"
          [rowKey]="'id'"
          [title]="'costCenters.list.title' | translate"
          [searchable]="true"
          [search]="search()"
          (searchChange)="onSearchChange($event)"
          [showFiltersButton]="true"
          [activeFilterSummary]="activeFilterSummary()"
          (clearFilters)="onFacilityChange(null)"
          (pageChange)="onPageChange($event)"
          (rowClick)="openEdit($event)"
        >
          <gl-button toolbar-actions (pressed)="openCreate()">{{ 'costCenters.list.new' | translate }}</gl-button>
          <ng-template glFilters>
            <gl-select
              [label]="'common.facility' | translate"
              [options]="facilityOptions()"
              optionLabel="label"
              optionValue="value"
              [ngModel]="facilityId()"
              (ngModelChange)="onFacilityChange($event)"
              [placeholder]="'costCenters.list.allFacilities' | translate"
              [showClear]="true"
            />
          </ng-template>
          <ng-template glCell="status" let-cc>
            <p-tag
              [severity]="cc.isActive ? 'success' : 'secondary'"
              [value]="(cc.isActive ? 'common.active' : 'common.inactive') | translate"
            />
          </ng-template>
        </gl-data-table>
      </div>

      <gl-form-dialog
        [visible]="showDialog()"
        (visibleChange)="showDialog.set($event)"
        [header]="(isEditMode() ? 'costCenters.form.editTitle' : 'costCenters.form.newTitle') | translate"
        [saving]="saving()"
        [saveDisabled]="!formState.valid()"
        [saveLabel]="'common.save' | translate"
        [cancelLabel]="'common.cancel' | translate"
        (save)="save()"
        (cancelled)="showDialog.set(false)"
      >
        <form class="cost-center-list__dialog-form">
          @if (isEditMode()) {
            <div class="cost-center-list__dialog-status">
              <p-tag [severity]="isActive() ? 'success' : 'secondary'" [value]="(isActive() ? 'common.active' : 'common.inactive') | translate" />
              <gl-button variant="ghost" [loading]="togglingActive()" (pressed)="toggleActive()">
                {{ (isActive() ? 'common.deactivate' : 'common.activate') | translate }}
              </gl-button>
            </div>
          }

          <pf-dynamic-form [definition]="formDefinition()" [form]="form" />
        </form>
      </gl-form-dialog>
    </gl-app-shell-layout>
  `,
  styleUrl: './cost-center-list.page.scss',
})
export class CostCenterListPage {
  private readonly costCenterService = inject(CostCenterService);
  private readonly facilityService = inject(FacilityService);
  private readonly toastService = inject(ToastService);
  protected readonly translate = inject(TranslateService);

  protected readonly costCenters = signal<CostCenter[]>([]);
  protected readonly facilities = signal<Facility[]>([]);
  protected readonly facilityOptions = computed(() => this.facilities().map((f) => ({ label: f.name, value: f.id })));
  protected readonly search = signal('');
  protected readonly facilityId = signal<string | null>(null);
  protected readonly loading = signal(false);
  protected readonly pageNumber = signal(1);
  protected readonly totalCount = signal(0);
  protected readonly pageSize = PAGE_SIZE;

  protected readonly activeFilterSummary = computed(() => {
    const facilityId = this.facilityId();
    if (!facilityId) return [];
    const facility = this.facilities().find((f) => f.id === facilityId);
    return facility ? [facility.name] : [];
  });

  protected readonly columns = computed<DataTableColumn<CostCenter>[]>(() => {
    this.translate.currentLang();
    return [
      { key: 'code', header: this.translate.instant('common.code'), alwaysVisible: true, cell: (row) => row.code },
      { key: 'name', header: this.translate.instant('common.name'), cell: (row) => row.name },
      { key: 'facility', header: this.translate.instant('common.facility'), cell: (row) => row.facilityName },
      { key: 'status', header: this.translate.instant('common.status'), exportable: false },
    ];
  });

  protected readonly showDialog = signal(false);
  protected readonly isEditMode = signal(false);
  protected readonly isActive = signal(true);
  protected readonly togglingActive = signal(false);
  protected readonly saving = signal(false);

  private editingId: string | null = null;
  private searchDebounce: ReturnType<typeof setTimeout> | undefined;

  private static readonly FACILITY_FIELD: FieldDefinition = { key: 'facilityId', fieldType: 'select', required: true };
  private static readonly CODE_FIELD: FieldDefinition = { key: 'code', fieldType: 'text', required: true };
  private static readonly NAME_FIELDS: readonly FieldDefinition[] = [
    { key: 'name', fieldType: 'text', required: true },
    { key: 'arabicName', fieldType: 'text', props: { dir: 'rtl' } },
  ];

  protected readonly facilityOptionsField = computed<readonly FieldOption[]>(() => this.facilities().map((f) => ({ id: f.id, label: f.name })));

  protected readonly form = buildFormGroup({ id: 'cost-center', fields: [CostCenterListPage.FACILITY_FIELD, CostCenterListPage.CODE_FIELD, ...CostCenterListPage.NAME_FIELDS] });
  protected readonly formState = trackFormInstanceState(this.form);

  protected readonly formDefinition = computed<FormDefinition>(() => {
    this.translate.currentLang();
    const fields: FieldDefinition[] = [];

    if (!this.isEditMode()) {
      fields.push(
        { ...CostCenterListPage.FACILITY_FIELD, label: this.translate.instant('common.facility'), props: { options: this.facilityOptionsField(), placeholder: this.translate.instant('costCenters.form.selectFacility') } },
        { ...CostCenterListPage.CODE_FIELD, label: this.translate.instant('common.code'), props: { placeholder: 'e.g. CC-ICU' } },
      );
    }

    fields.push(
      { ...CostCenterListPage.NAME_FIELDS[0], label: this.translate.instant('common.nameEnglish'), props: { placeholder: 'ICU Cost Center' } },
      { ...CostCenterListPage.NAME_FIELDS[1], label: this.translate.instant('common.nameArabic'), props: { dir: 'rtl', placeholder: 'مركز تكلفة العناية المركزة' } },
    );

    return { id: 'cost-center', fields };
  });

  constructor() {
    registerDefaultFields(inject(FieldRegistryService));
    this.facilityService.list(null, null, false, 1, 200).subscribe((page) => this.facilities.set([...page.items]));
    this.load();
  }

  protected onSearchChange(value: string): void {
    this.search.set(value);
    clearTimeout(this.searchDebounce);
    this.searchDebounce = setTimeout(() => {
      this.pageNumber.set(1);
      this.load();
    }, 300);
  }

  protected onFacilityChange(value: string | null | undefined): void {
    this.facilityId.set(value ?? null);
    this.pageNumber.set(1);
    this.load();
  }

  protected onPageChange(pageIndex: number): void {
    this.pageNumber.set(pageIndex + 1);
    this.load();
  }

  protected openCreate(): void {
    this.editingId = null;
    this.isEditMode.set(false);
    this.form.reset({ facilityId: null, code: '', name: '', arabicName: '' });
    this.form.controls['facilityId'].enable();
    this.form.controls['code'].enable();
    this.showDialog.set(true);
  }

  protected openEdit(costCenter: CostCenter): void {
    this.editingId = costCenter.id;
    this.isEditMode.set(true);
    this.isActive.set(costCenter.isActive);
    this.form.reset({
      facilityId: costCenter.facilityId,
      code: costCenter.code,
      name: costCenter.name,
      arabicName: costCenter.arabicName ?? '',
    });
    this.form.controls['facilityId'].disable();
    this.form.controls['code'].disable();
    this.showDialog.set(true);
  }

  protected toggleActive(): void {
    if (!this.editingId) {
      return;
    }

    const nextActive = !this.isActive();
    this.togglingActive.set(true);

    this.costCenterService.setActive(this.editingId, nextActive).subscribe({
      next: () => {
        this.isActive.set(nextActive);
        this.toastService.success(this.translate.instant(nextActive ? 'costCenters.toast.activated' : 'costCenters.toast.deactivated'));
        this.togglingActive.set(false);
        this.load();
      },
      error: () => {
        this.toastService.error(this.translate.instant('costCenters.toast.updateStatusFailed'));
        this.togglingActive.set(false);
      },
    });
  }

  protected save(): void {
    if (this.form.invalid) {
      return;
    }

    const value = this.form.getRawValue();

    if (value.facilityId === null) {
      return;
    }

    this.saving.set(true);

    const request$: Observable<unknown> = this.isEditMode()
      ? this.costCenterService.update({
          id: this.editingId as string,
          name: value.name,
          arabicName: value.arabicName || null,
        })
      : this.costCenterService.create(
          {
            facilityId: value.facilityId,
            code: value.code,
            name: value.name,
            arabicName: value.arabicName || null,
          },
          crypto.randomUUID(),
        );

    request$.subscribe({
      next: () => {
        this.toastService.success(this.translate.instant(this.isEditMode() ? 'costCenters.toast.updated' : 'costCenters.toast.created'));
        this.saving.set(false);
        this.showDialog.set(false);
        this.load();
      },
      error: () => {
        this.toastService.error(this.translate.instant('costCenters.toast.saveFailed'));
        this.saving.set(false);
      },
    });
  }

  private load(): void {
    this.loading.set(true);

    this.costCenterService.list(this.facilityId(), this.search() || null, false, this.pageNumber(), PAGE_SIZE).subscribe({
      next: (page) => {
        this.costCenters.set([...page.items]);
        this.totalCount.set(page.totalCount);
        this.loading.set(false);
      },
      error: () => {
        this.toastService.error(this.translate.instant('costCenters.toast.loadFailed'));
        this.loading.set(false);
      },
    });
  }
}
