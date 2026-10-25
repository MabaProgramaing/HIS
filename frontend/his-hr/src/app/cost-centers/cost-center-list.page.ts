import { ChangeDetectionStrategy, Component, computed, inject, signal } from '@angular/core';
import { FormBuilder, FormsModule, ReactiveFormsModule, Validators } from '@angular/forms';
import {
  AppShellLayoutComponent, ButtonComponent, DataTableCellDirective, DataTableComponent, DataTableFiltersDirective,
  FormDialogComponent, InputComponent, SelectComponent, ToastService, type DataTableColumn,
} from '@greenland/his-shared';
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
    InputComponent,
    SelectComponent,
    FormDialogComponent,
    FormsModule,
    ReactiveFormsModule,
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
        [saveDisabled]="form.invalid"
        [saveLabel]="'common.save' | translate"
        [cancelLabel]="'common.cancel' | translate"
        (save)="save()"
        (cancelled)="showDialog.set(false)"
      >
        <form [formGroup]="form" class="cost-center-list__dialog-form">
          @if (isEditMode()) {
            <div class="cost-center-list__dialog-status">
              <p-tag [severity]="isActive() ? 'success' : 'secondary'" [value]="(isActive() ? 'common.active' : 'common.inactive') | translate" />
              <gl-button variant="ghost" [loading]="togglingActive()" (pressed)="toggleActive()">
                {{ (isActive() ? 'common.deactivate' : 'common.activate') | translate }}
              </gl-button>
            </div>
          }

          @if (!isEditMode()) {
            <div class="cost-center-list__dialog-row">
              <gl-select
                [label]="'common.facility' | translate"
                formControlName="facilityId"
                [required]="true"
                [options]="facilities()"
                optionLabel="name"
                optionValue="id"
                [placeholder]="'costCenters.form.selectFacility' | translate"
              />
              <gl-input [label]="'common.code' | translate" formControlName="code" [required]="true" placeholder="e.g. CC-ICU" />
            </div>
          }

          <div class="cost-center-list__dialog-row">
            <gl-input [label]="'common.nameEnglish' | translate" formControlName="name" [required]="true" placeholder="ICU Cost Center" />
            <gl-input [label]="'common.nameArabic' | translate" formControlName="arabicName" dir="rtl" placeholder="مركز تكلفة العناية المركزة" />
          </div>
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
  private readonly formBuilder = inject(FormBuilder);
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

  protected readonly form = this.formBuilder.nonNullable.group({
    facilityId: [null as string | null, Validators.required],
    code: ['', Validators.required],
    name: ['', Validators.required],
    arabicName: [''],
  });

  constructor() {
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
    this.form.controls.facilityId.enable();
    this.form.controls.code.enable();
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
    this.form.controls.facilityId.disable();
    this.form.controls.code.disable();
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
