import { ChangeDetectionStrategy, Component, computed, inject, signal } from '@angular/core';
import { ActivatedRoute, Router } from '@angular/router';
import { FormsModule } from '@angular/forms';
import {
  AppShellLayoutComponent, ButtonComponent, DataTableCellDirective, DataTableComponent, FormDialogComponent,
  SelectComponent, ToastService, type DataTableColumn,
} from '@greenland/his-shared';
import type { FieldDefinition, FieldOption, FormDefinition } from '@greenland/forms';
import { DynamicFormComponent, FieldRegistryService, buildFormGroup, registerDefaultFields, trackFormInstanceState } from '@greenland/forms';
import { TagModule } from 'primeng/tag';
import { TranslatePipe, TranslateService } from '@ngx-translate/core';
import { HrNavComponent } from '../shared/hr-nav.component';
import { Facility } from '../facilities/facility.models';
import { FacilityService } from '../facilities/facility.service';
import { CostCenter } from '../cost-centers/cost-center.models';
import { CostCenterService } from '../cost-centers/cost-center.service';
import { ORG_UNIT_TYPES, OrgUnit } from './org-unit.models';
import { OrgUnitService } from './org-unit.service';

const PAGE_SIZE = 50;

@Component({
  selector: 'his-hr-org-unit-list-page',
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
    TagModule,
    HrNavComponent,
    TranslatePipe,
  ],
  template: `
    <gl-app-shell-layout [showThemeToggle]="true">
      <div gl-sidebar-nav>
        <his-hr-nav />
      </div>

      <div class="org-unit-list">
        <div class="org-unit-list__filters">
          <gl-select
            [label]="'common.facility' | translate"
            [required]="true"
            [options]="facilities()"
            optionLabel="name"
            optionValue="id"
            [ngModel]="facilityId()"
            (ngModelChange)="onFacilityChange($event)"
            [placeholder]="'orgUnits.list.selectFacility' | translate"
          />
        </div>

        @if (!facilityId()) {
          <p class="org-unit-list__hint">{{ 'orgUnits.list.hint' | translate }}</p>
        } @else {
          <gl-data-table
            [items]="orgUnits()"
            [columns]="columns()"
            [loading]="loading()"
            [lazy]="false"
            [clickableRows]="true"
            [rowKey]="'id'"
            [title]="'orgUnits.list.title' | translate"
            [searchable]="true"
            [search]="search()"
            (searchChange)="onSearchChange($event)"
            (rowClick)="edit($event)"
          >
            <gl-button toolbar-actions (pressed)="openCreate()">
              {{ 'orgUnits.list.new' | translate }}
            </gl-button>
            <ng-template glCell="status" let-unit>
              <p-tag
                [severity]="unit.isActive ? 'success' : 'secondary'"
                [value]="(unit.isActive ? 'common.active' : 'common.inactive') | translate"
              />
            </ng-template>
          </gl-data-table>
        }
      </div>

      <gl-form-dialog
        [visible]="showDialog()"
        (visibleChange)="showDialog.set($event)"
        [header]="'orgUnits.form.newTitle' | translate"
        [saving]="saving()"
        [saveDisabled]="!formState.valid()"
        [saveLabel]="'common.save' | translate"
        [cancelLabel]="'common.cancel' | translate"
        (save)="save()"
        (cancel)="showDialog.set(false)"
      >
        <form class="org-unit-list__dialog-form">
          <pf-dynamic-form [definition]="formDefinition()" [form]="form" />
        </form>
      </gl-form-dialog>
    </gl-app-shell-layout>
  `,
  styleUrl: './org-unit-list.page.scss',
})
export class OrgUnitListPage {
  private readonly orgUnitService = inject(OrgUnitService);
  private readonly facilityService = inject(FacilityService);
  private readonly costCenterService = inject(CostCenterService);
  private readonly toastService = inject(ToastService);
  private readonly router = inject(Router);
  private readonly route = inject(ActivatedRoute);
  private readonly translate = inject(TranslateService);

  protected readonly orgUnitTypes = computed(() => {
    this.translate.currentLang();
    return ORG_UNIT_TYPES.map((t) => ({ value: t.value, label: this.translate.instant(`orgUnits.types.${t.translationKey}`) }));
  });

  protected readonly columns = computed<DataTableColumn<OrgUnit>[]>(() => {
    this.translate.currentLang();
    return [
      { key: 'code', header: this.translate.instant('common.code'), alwaysVisible: true, cell: (row) => row.code },
      { key: 'name', header: this.translate.instant('common.name'), cell: (row) => row.name },
      { key: 'type', header: this.translate.instant('common.type'), cell: (row) => this.orgUnitTypeLabel(row.type) },
      { key: 'parent', header: this.translate.instant('orgUnits.list.parent'), cell: (row) => row.parentName || this.translate.instant('orgUnits.list.rootPlaceholder') },
      { key: 'costCenter', header: this.translate.instant('orgUnits.list.costCenter'), cell: (row) => row.costCenterName || '—' },
      { key: 'status', header: this.translate.instant('common.status'), exportable: false },
    ];
  });
  protected readonly orgUnitTypeFieldOptions = computed<readonly FieldOption[]>(() => this.orgUnitTypes().map((t) => ({ id: String(t.value), label: t.label })));
  protected readonly orgUnits = signal<OrgUnit[]>([]);
  protected readonly facilities = signal<Facility[]>([]);
  protected readonly facilityId = signal<string | null>(null);
  protected readonly search = signal('');
  protected readonly loading = signal(false);

  protected readonly showDialog = signal(false);
  protected readonly saving = signal(false);
  protected readonly dialogParentOptions = signal<OrgUnit[]>([]);
  protected readonly dialogParentFieldOptions = computed<readonly FieldOption[]>(() => this.dialogParentOptions().map((u) => ({ id: u.id, label: u.name })));
  protected readonly dialogCostCenters = signal<CostCenter[]>([]);
  protected readonly dialogCostCenterFieldOptions = computed<readonly FieldOption[]>(() => this.dialogCostCenters().map((c) => ({ id: c.id, label: c.name })));

  private static readonly FIELDS: readonly FieldDefinition[] = [
    { key: 'code', fieldType: 'text', required: true },
    { key: 'name', fieldType: 'text', required: true },
    { key: 'arabicName', fieldType: 'text', props: { dir: 'rtl' } },
    { key: 'type', fieldType: 'select', required: true },
    { key: 'parentId', fieldType: 'select' },
    { key: 'costCenterId', fieldType: 'select' },
  ];

  protected readonly form = buildFormGroup({ id: 'org-unit', fields: OrgUnitListPage.FIELDS }, { type: '5' });
  protected readonly formState = trackFormInstanceState(this.form);

  protected readonly formDefinition = computed<FormDefinition>(() => {
    this.translate.currentLang();
    return {
      id: 'org-unit',
      fields: [
        { ...OrgUnitListPage.FIELDS[0], label: this.translate.instant('common.code'), props: { placeholder: 'e.g. ICU' } },
        { ...OrgUnitListPage.FIELDS[1], label: this.translate.instant('common.nameEnglish'), props: { placeholder: 'ICU Ward' } },
        { ...OrgUnitListPage.FIELDS[2], label: this.translate.instant('common.nameArabic'), props: { dir: 'rtl', placeholder: 'وحدة العناية المركزة' } },
        { ...OrgUnitListPage.FIELDS[3], label: this.translate.instant('common.type'), props: { options: this.orgUnitTypeFieldOptions() } },
        { ...OrgUnitListPage.FIELDS[4], label: this.translate.instant('orgUnits.form.parent'), props: { options: this.dialogParentFieldOptions(), showClear: true, placeholder: this.translate.instant('orgUnits.form.noParent') } },
        { ...OrgUnitListPage.FIELDS[5], label: this.translate.instant('orgUnits.form.costCenter'), props: { options: this.dialogCostCenterFieldOptions(), showClear: true, placeholder: this.translate.instant('orgUnits.form.noCostCenter') } },
      ],
    };
  });

  private searchDebounce: ReturnType<typeof setTimeout> | undefined;

  constructor() {
    registerDefaultFields(inject(FieldRegistryService));
    this.facilityService.list(null, null, false, 1, 200).subscribe((page) => this.facilities.set([...page.items]));

    // Kept in the URL so returning from the edit page (or a page refresh) doesn't force
    // re-picking the facility every time.
    const initialFacilityId = this.route.snapshot.queryParamMap.get('facilityId');

    if (initialFacilityId) {
      this.facilityId.set(initialFacilityId);
      this.load();
    }
  }

  protected onFacilityChange(value: string | null): void {
    this.facilityId.set(value);
    this.search.set('');
    this.router.navigate([], { relativeTo: this.route, queryParams: { facilityId: value }, replaceUrl: true });

    if (value) {
      this.load();
    } else {
      this.orgUnits.set([]);
    }
  }

  protected openCreate(): void {
    const facilityId = this.facilityId();

    if (!facilityId) {
      return;
    }

    this.form.reset({ code: '', name: '', arabicName: '', type: '5', parentId: null, costCenterId: null });

    this.orgUnitService.list(facilityId, null, false, 1, 500).subscribe((page) => this.dialogParentOptions.set([...page.items]));
    this.costCenterService.list(facilityId, null, false, 1, 200).subscribe((page) => this.dialogCostCenters.set([...page.items]));

    this.showDialog.set(true);
  }

  protected save(): void {
    const facilityId = this.facilityId();

    if (this.form.invalid || !facilityId) {
      return;
    }

    const value = this.form.getRawValue();
    this.saving.set(true);

    this.orgUnitService
      .create(
        {
          facilityId,
          code: value.code,
          name: value.name,
          type: Number(value.type),
          parentId: value.parentId,
          costCenterId: value.costCenterId,
          arabicName: value.arabicName || null,
        },
        crypto.randomUUID(),
      )
      .subscribe({
        next: () => {
          this.toastService.success(this.translate.instant('orgUnits.toast.created'));
          this.saving.set(false);
          this.showDialog.set(false);
          this.load();
        },
        error: () => {
          this.toastService.error(this.translate.instant('orgUnits.toast.saveFailed'));
          this.saving.set(false);
        },
      });
  }

  protected onSearchChange(value: string): void {
    this.search.set(value);
    clearTimeout(this.searchDebounce);
    this.searchDebounce = setTimeout(() => this.load(), 300);
  }

  protected edit(unit: OrgUnit): void {
    this.router.navigate(['/org-units', unit.id]);
  }

  protected orgUnitTypeLabel(typeName: string): string {
    const type = ORG_UNIT_TYPES.find((t) => t.name === typeName);
    return type ? this.translate.instant(`orgUnits.types.${type.translationKey}`) : typeName;
  }

  private load(): void {
    const facilityId = this.facilityId();

    if (!facilityId) {
      return;
    }

    this.loading.set(true);

    this.orgUnitService.list(facilityId, this.search() || null, false, 1, PAGE_SIZE).subscribe({
      next: (page) => {
        this.orgUnits.set([...page.items]);
        this.loading.set(false);
      },
      error: () => {
        this.toastService.error(this.translate.instant('orgUnits.toast.loadFailed'));
        this.loading.set(false);
      },
    });
  }
}
