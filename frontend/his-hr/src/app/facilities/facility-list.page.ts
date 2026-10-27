import { ChangeDetectionStrategy, Component, computed, inject, signal } from '@angular/core';
import { Router } from '@angular/router';
import { FormsModule } from '@angular/forms';
import {
  AppShellLayoutComponent, ButtonComponent, DataTableCellDirective, DataTableComponent, DataTableFiltersDirective,
  FormDialogComponent, SelectComponent, ToastService, type DataTableColumn,
} from '@greenland/his-shared';
import type { FieldDefinition, FieldOption, FormDefinition } from '@greenland/forms';
import { DynamicFormComponent, FieldRegistryService, buildFormGroup, registerDefaultFields, trackFormInstanceState } from '@greenland/forms';
import { TagModule } from 'primeng/tag';
import { TranslatePipe, TranslateService } from '@ngx-translate/core';
import { HrNavComponent } from '../shared/hr-nav.component';
import { Organization } from '../organizations/organization.models';
import { OrganizationService } from '../organizations/organization.service';
import { FACILITY_TYPES, Facility } from './facility.models';
import { FacilityService } from './facility.service';

const PAGE_SIZE = 20;

@Component({
  selector: 'his-hr-facility-list-page',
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

      <div class="facility-list">
        <gl-data-table
          [items]="facilities()"
          [columns]="columns()"
          [loading]="loading()"
          [totalCount]="totalCount()"
          [pageSize]="pageSize"
          [pageIndex]="pageNumber() - 1"
          [clickableRows]="true"
          [rowKey]="'id'"
          [title]="'facilities.list.title' | translate"
          [searchable]="true"
          [search]="search()"
          (searchChange)="onSearchChange($event)"
          [showFiltersButton]="true"
          [activeFilterSummary]="activeFilterSummary()"
          (clearFilters)="onOrganizationChange(null)"
          (pageChange)="onPageChange($event)"
          (rowClick)="edit($event)"
        >
          <gl-button toolbar-actions (pressed)="openCreate()">{{ 'facilities.list.new' | translate }}</gl-button>
          <ng-template glFilters>
            <gl-select
              [label]="'facilities.list.organization' | translate"
              [options]="organizationOptions()"
              optionLabel="label"
              optionValue="value"
              [ngModel]="organizationId()"
              (ngModelChange)="onOrganizationChange($event)"
              [placeholder]="'facilities.list.allOrganizations' | translate"
              [showClear]="true"
            />
          </ng-template>
          <ng-template glCell="status" let-facility>
            <p-tag
              [severity]="facility.isActive ? 'success' : 'secondary'"
              [value]="(facility.isActive ? 'common.active' : 'common.inactive') | translate"
            />
          </ng-template>
        </gl-data-table>
      </div>

      <gl-form-dialog
        [visible]="showDialog()"
        (visibleChange)="showDialog.set($event)"
        [header]="'facilities.form.newTitle' | translate"
        [saving]="saving()"
        [saveDisabled]="!formState.valid()"
        [saveLabel]="'common.save' | translate"
        [cancelLabel]="'common.cancel' | translate"
        (save)="save()"
        (cancel)="showDialog.set(false)"
      >
        <pf-dynamic-form [definition]="formDefinition()" [form]="form" />
      </gl-form-dialog>
    </gl-app-shell-layout>
  `,
  styleUrl: './facility-list.page.scss',
})
export class FacilityListPage {
  private readonly facilityService = inject(FacilityService);
  private readonly organizationService = inject(OrganizationService);
  private readonly toastService = inject(ToastService);
  private readonly router = inject(Router);
  protected readonly translate = inject(TranslateService);

  protected readonly facilityTypes = computed(() => {
    this.translate.currentLang();
    return FACILITY_TYPES.map((t) => ({ value: t.value, label: this.translate.instant(`facilities.types.${t.translationKey}`) }));
  });
  protected readonly facilityTypeFieldOptions = computed<readonly FieldOption[]>(() => this.facilityTypes().map((t) => ({ id: String(t.value), label: t.label })));
  protected readonly facilities = signal<Facility[]>([]);
  protected readonly organizations = signal<Organization[]>([]);
  protected readonly organizationOptions = computed(() => this.organizations().map((o) => ({ label: o.name, value: o.id })));
  protected readonly organizationFieldOptions = computed<readonly FieldOption[]>(() => this.organizations().map((o) => ({ id: o.id, label: o.name })));
  protected readonly search = signal('');
  protected readonly organizationId = signal<string | null>(null);
  protected readonly loading = signal(false);
  protected readonly pageNumber = signal(1);
  protected readonly totalCount = signal(0);
  protected readonly pageSize = PAGE_SIZE;

  protected readonly activeFilterSummary = computed(() => {
    const organizationId = this.organizationId();
    if (!organizationId) return [];
    const organization = this.organizations().find((o) => o.id === organizationId);
    return organization ? [organization.name] : [];
  });

  protected readonly columns = computed<DataTableColumn<Facility>[]>(() => {
    this.translate.currentLang();
    return [
      { key: 'code', header: this.translate.instant('common.code'), alwaysVisible: true, cell: (row) => row.code },
      { key: 'name', header: this.translate.instant('common.name'), cell: (row) => row.name },
      { key: 'organization', header: this.translate.instant('facilities.list.organization'), cell: (row) => row.organizationName },
      { key: 'type', header: this.translate.instant('common.type'), cell: (row) => this.facilityTypeLabel(row.type) },
      { key: 'city', header: this.translate.instant('common.city'), cell: (row) => row.city || '—' },
      { key: 'status', header: this.translate.instant('common.status'), exportable: false },
    ];
  });

  protected readonly showDialog = signal(false);
  protected readonly saving = signal(false);

  private static readonly FIELDS: readonly FieldDefinition[] = [
    { key: 'organizationId', fieldType: 'select', required: true },
    { key: 'code', fieldType: 'text', required: true },
    { key: 'name', fieldType: 'text', required: true },
    { key: 'type', fieldType: 'select', required: true },
    { key: 'arabicName', fieldType: 'text', props: { dir: 'rtl' } },
    { key: 'country', fieldType: 'text' },
    { key: 'city', fieldType: 'text' },
    { key: 'address', fieldType: 'text' },
    { key: 'timeZone', fieldType: 'text' },
    { key: 'currency', fieldType: 'text' },
  ];

  protected readonly form = buildFormGroup({ id: 'facility', fields: FacilityListPage.FIELDS }, { type: '1' });
  protected readonly formState = trackFormInstanceState(this.form);

  protected readonly formDefinition = computed<FormDefinition>(() => {
    this.translate.currentLang();
    return {
      id: 'facility',
      fields: [
        { ...FacilityListPage.FIELDS[0], label: this.translate.instant('facilities.form.organization'), props: { options: this.organizationFieldOptions(), placeholder: this.translate.instant('facilities.form.selectOrganization') } },
        { ...FacilityListPage.FIELDS[1], label: this.translate.instant('common.code'), props: { placeholder: 'e.g. GLH-MAIN' } },
        { ...FacilityListPage.FIELDS[2], label: this.translate.instant('common.nameEnglish'), props: { placeholder: 'GreenLand Main Hospital' } },
        { ...FacilityListPage.FIELDS[3], label: this.translate.instant('common.type'), props: { options: this.facilityTypeFieldOptions() } },
        { ...FacilityListPage.FIELDS[4], label: this.translate.instant('common.nameArabic'), props: { dir: 'rtl', placeholder: 'مستشفى جرين لاند الرئيسي' } },
        { ...FacilityListPage.FIELDS[5], label: this.translate.instant('common.country'), props: { placeholder: 'e.g. JO' } },
        { ...FacilityListPage.FIELDS[6], label: this.translate.instant('common.city'), props: { placeholder: 'e.g. Ramallah' } },
        { ...FacilityListPage.FIELDS[7], label: this.translate.instant('common.address'), props: { placeholder: 'Street address' } },
        { ...FacilityListPage.FIELDS[8], label: this.translate.instant('common.timeZone'), props: { placeholder: 'e.g. Asia/Hebron' } },
        { ...FacilityListPage.FIELDS[9], label: this.translate.instant('common.currency'), props: { placeholder: 'e.g. USD' } },
      ],
    };
  });

  private searchDebounce: ReturnType<typeof setTimeout> | undefined;

  constructor() {
    registerDefaultFields(inject(FieldRegistryService));
    this.organizationService.list(null, false, 1, 200).subscribe((page) => this.organizations.set([...page.items]));
    this.load();
  }

  protected openCreate(): void {
    this.form.reset({ organizationId: null, code: '', name: '', type: '1', arabicName: '', country: '', city: '', address: '', timeZone: '', currency: '' });
    this.showDialog.set(true);
  }

  protected save(): void {
    if (this.form.invalid) {
      return;
    }

    const value = this.form.getRawValue();

    if (value.organizationId === null) {
      return;
    }

    this.saving.set(true);

    this.facilityService
      .create(
        {
          organizationId: value.organizationId,
          code: value.code,
          name: value.name,
          type: Number(value.type),
          arabicName: value.arabicName || null,
          country: value.country || null,
          city: value.city || null,
          address: value.address || null,
          timeZone: value.timeZone || null,
          currency: value.currency || null,
        },
        crypto.randomUUID(),
      )
      .subscribe({
        next: () => {
          this.toastService.success(this.translate.instant('facilities.toast.created'));
          this.saving.set(false);
          this.showDialog.set(false);
          this.load();
        },
        error: () => {
          this.toastService.error(this.translate.instant('facilities.toast.saveFailed'));
          this.saving.set(false);
        },
      });
  }

  protected onSearchChange(value: string): void {
    this.search.set(value);
    clearTimeout(this.searchDebounce);
    this.searchDebounce = setTimeout(() => {
      this.pageNumber.set(1);
      this.load();
    }, 300);
  }

  protected onOrganizationChange(value: string | null | undefined): void {
    this.organizationId.set(value ?? null);
    this.pageNumber.set(1);
    this.load();
  }

  protected onPageChange(pageIndex: number): void {
    this.pageNumber.set(pageIndex + 1);
    this.load();
  }

  protected edit(facility: Facility): void {
    this.router.navigate(['/facilities', facility.id]);
  }

  protected facilityTypeLabel(typeName: string): string {
    const type = FACILITY_TYPES.find((t) => t.name === typeName);
    return type ? this.translate.instant(`facilities.types.${type.translationKey}`) : typeName;
  }

  private load(): void {
    this.loading.set(true);

    this.facilityService.list(this.organizationId(), this.search() || null, false, this.pageNumber(), PAGE_SIZE).subscribe({
      next: (page) => {
        this.facilities.set([...page.items]);
        this.totalCount.set(page.totalCount);
        this.loading.set(false);
      },
      error: () => {
        this.toastService.error(this.translate.instant('facilities.toast.loadFailed'));
        this.loading.set(false);
      },
    });
  }
}
