import { ChangeDetectionStrategy, Component, computed, inject, signal } from '@angular/core';
import { Router } from '@angular/router';
import { FormsModule } from '@angular/forms';
import {
  AppShellLayoutComponent, ButtonComponent, DataTableCellDirective, DataTableComponent, DataTableFiltersDirective,
  statusBadgeTone, ToastService, type DataTableColumn, type DataTableRowAction,
} from '@greenland/his-shared';
import type { FieldDefinition, FieldOption, FormDefinition } from '@greenland/forms';
import { DynamicFormComponent, FieldRegistryService, buildFormGroup, registerDefaultFields, trackFormInstanceState } from '@greenland/forms';
import { TranslatePipe, TranslateService } from '@ngx-translate/core';
import { CheckboxModule } from 'primeng/checkbox';
import { TabsModule } from 'primeng/tabs';
import { TagModule } from 'primeng/tag';
import { HrNavComponent } from '../shared/hr-nav.component';
import { Employee } from '../employees/employee.models';
import { EmployeeService } from '../employees/employee.service';
import {
  CREDENTIAL_CATEGORIES,
  ClinicalPrivilege,
  PRIVILEGE_APPROVAL_STAGES,
  PRIVILEGE_REQUEST_STATUSES,
  PRIVILEGE_TYPES,
  PrivilegeRequest,
} from './privilege.models';
import { PrivilegeService } from './privilege.service';

type PrivilegesTab = 'catalog' | 'requests';

/** `CREDENTIAL_CATEGORIES` is shared with the credentials feature and keeps plain English `label`s
 * there; this local map supplies `privileges.credentialCategories.*` translation keys without
 * touching that shared model file. */
const CREDENTIAL_CATEGORY_TRANSLATION_KEYS: Record<string, string> = {
  ProfessionalLicense: 'professionalLicense',
  ProfessionalRegistration: 'professionalRegistration',
  UniversityDegree: 'universityDegree',
  BoardCertification: 'boardCertification',
  Residency: 'residency',
  Fellowship: 'fellowship',
  Specialty: 'specialty',
  Subspecialty: 'subspecialty',
  Bls: 'bls',
  Acls: 'acls',
  Pals: 'pals',
  Atls: 'atls',
  ProfessionalMembership: 'professionalMembership',
  Other: 'other',
};

@Component({
  selector: 'his-hr-privileges-page',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [
    AppShellLayoutComponent,
    ButtonComponent,
    DynamicFormComponent,
    FormsModule,
    CheckboxModule,
    DataTableCellDirective,
    DataTableComponent,
    DataTableFiltersDirective,
    TabsModule,
    TagModule,
    HrNavComponent,
    TranslatePipe,
  ],
  template: `
    <gl-app-shell-layout [showThemeToggle]="true">
      <div gl-sidebar-nav>
        <his-hr-nav />
      </div>

      <div class="master-data-page">
        <h1>{{ 'privileges.list.title' | translate }}</h1>

        <p-tabs [value]="activeTab()" (valueChange)="onTabChange($event)" class="master-data-page__tabs">
          <p-tablist>
            <p-tab value="catalog">{{ 'privileges.list.tabCatalog' | translate }}</p-tab>
            <p-tab value="requests">{{ 'privileges.list.tabRequests' | translate }}</p-tab>
          </p-tablist>
        </p-tabs>

        @if (activeTab() === 'catalog') {
          <div class="master-data-page__grid">
            <section class="master-data-page__card">
              <h2 class="master-data-page__card-title">{{ 'privileges.list.newPrivilegeTitle' | translate }}</h2>

              <form (ngSubmit)="createCatalogEntry()" class="master-data-page__form">
                <pf-dynamic-form [definition]="catalogFormDefinition()" [form]="catalogForm" />
                <div class="master-data-page__form-actions">
                  <gl-button [loading]="creatingCatalogEntry()" [disabled]="!catalogFormState.valid()" (pressed)="createCatalogEntry()">
                    {{ 'privileges.list.addPrivilege' | translate }}
                  </gl-button>
                </div>
              </form>
            </section>

            <section class="master-data-page__card">
              <gl-data-table
                [items]="catalog()"
                [columns]="catalogColumns()"
                [lazy]="false"
                [rowKey]="'id'"
                [title]="'privileges.list.catalogTitle' | translate"
                [showFiltersButton]="true"
                [activeFilterSummary]="catalogFilterSummary()"
                (clearFilters)="showInactiveCatalog.set(false); loadCatalog()"
                [rowActions]="catalogRowActions()"
              >
                <ng-template glFilters>
                  <label class="master-data-page__toggle" for="privilege-catalog-show-inactive">
                    <p-checkbox
                      inputId="privilege-catalog-show-inactive"
                      [binary]="true"
                      [ngModel]="showInactiveCatalog()"
                      (onChange)="toggleShowInactiveCatalog()"
                    />
                    {{ 'common.showInactive' | translate }}
                  </label>
                </ng-template>
                <ng-template glCell="status" let-p>
                  <p-tag [severity]="p.isActive ? 'success' : 'secondary'" [value]="(p.isActive ? 'common.active' : 'common.inactive') | translate" />
                </ng-template>
              </gl-data-table>
            </section>
          </div>
        }

        @if (activeTab() === 'requests') {
          <div class="master-data-page__grid">
            <section class="master-data-page__card">
              <h2 class="master-data-page__card-title">{{ 'privileges.list.newRequestTitle' | translate }}</h2>

              <form (ngSubmit)="createRequest()" class="master-data-page__form">
                <pf-dynamic-form [definition]="requestFormDefinition()" [form]="requestForm" />
                <div class="master-data-page__form-actions">
                  <gl-button [loading]="creatingRequest()" [disabled]="!requestFormState.valid()" (pressed)="createRequest()">
                    {{ 'privileges.list.createRequest' | translate }}
                  </gl-button>
                </div>
              </form>
            </section>

            <section class="master-data-page__card">
              <gl-data-table
                [items]="requests()"
                [columns]="requestColumns()"
                [lazy]="false"
                [clickableRows]="true"
                [rowKey]="'id'"
                [title]="'privileges.list.requestsTitle' | translate"
                (rowClick)="openRequest($event)"
              >
                <ng-template glCell="status" let-r>
                  <span class="master-data-page__badge" [class]="'master-data-page__badge--' + badgeTone(r.status)">{{ requestStatusLabel(r.status) }}</span>
                </ng-template>
              </gl-data-table>
            </section>
          </div>
        }
      </div>
    </gl-app-shell-layout>
  `,
  styleUrl: './privileges.page.scss',
})
export class PrivilegesPage {
  private readonly privilegeService = inject(PrivilegeService);
  private readonly employeeService = inject(EmployeeService);
  private readonly toastService = inject(ToastService);
  private readonly router = inject(Router);
  private readonly translate = inject(TranslateService);

  protected readonly credentialCategoryOptions = computed(() => {
    this.translate.currentLang();
    return CREDENTIAL_CATEGORIES.map((c) => ({
      value: c.value,
      label: this.translate.instant(`privileges.credentialCategories.${CREDENTIAL_CATEGORY_TRANSLATION_KEYS[c.name] ?? c.name}`),
    }));
  });
  protected readonly credentialCategoryFieldOptions = computed<readonly FieldOption[]>(() => this.credentialCategoryOptions().map((c) => ({ id: String(c.value), label: c.label })));
  protected readonly privilegeTypeOptions = computed(() => {
    this.translate.currentLang();
    return PRIVILEGE_TYPES.map((t) => ({ value: t.value, label: this.translate.instant(`privileges.types.${t.translationKey}`) }));
  });
  protected readonly privilegeTypeFieldOptions = computed<readonly FieldOption[]>(() => this.privilegeTypeOptions().map((t) => ({ id: String(t.value), label: t.label })));
  protected readonly badgeTone = statusBadgeTone;
  protected readonly activeTab = signal<PrivilegesTab>('catalog');
  protected readonly catalog = signal<ClinicalPrivilege[]>([]);
  protected readonly activeCatalog = computed(() => this.catalog().filter((p) => p.isActive));
  protected readonly activeCatalogFieldOptions = computed<readonly FieldOption[]>(() => this.activeCatalog().map((p) => ({ id: p.id, label: p.name })));
  protected readonly requests = signal<PrivilegeRequest[]>([]);
  protected readonly employees = signal<Employee[]>([]);
  protected readonly employeeFieldOptions = computed<readonly FieldOption[]>(() => this.employees().map((e) => ({ id: e.id, label: e.fullName })));
  protected readonly showInactiveCatalog = signal(false);
  protected readonly creatingCatalogEntry = signal(false);
  protected readonly creatingRequest = signal(false);

  private static readonly CATALOG_FIELDS: readonly FieldDefinition[] = [
    { key: 'code', fieldType: 'text', required: true },
    { key: 'name', fieldType: 'text', required: true },
    { key: 'specialty', fieldType: 'text' },
    { key: 'requiredCredentialCategory', fieldType: 'select' },
    { key: 'description', fieldType: 'textarea' },
  ];
  private static readonly REQUEST_FIELDS: readonly FieldDefinition[] = [
    { key: 'employeeId', fieldType: 'select', required: true },
    { key: 'clinicalPrivilegeId', fieldType: 'select', required: true },
    { key: 'privilegeType', fieldType: 'select', required: true },
    { key: 'justification', fieldType: 'textarea', required: true },
    { key: 'supportingEvidence', fieldType: 'textarea' },
  ];

  protected readonly catalogForm = buildFormGroup({ id: 'privilege-catalog', fields: PrivilegesPage.CATALOG_FIELDS });
  protected readonly catalogFormState = trackFormInstanceState(this.catalogForm);

  protected readonly catalogFormDefinition = computed<FormDefinition>(() => {
    this.translate.currentLang();
    return {
      id: 'privilege-catalog',
      fields: [
        { ...PrivilegesPage.CATALOG_FIELDS[0], label: this.translate.instant('common.code'), props: { placeholder: this.translate.instant('privileges.list.codePlaceholder') } },
        { ...PrivilegesPage.CATALOG_FIELDS[1], label: this.translate.instant('common.name'), props: { placeholder: this.translate.instant('privileges.list.namePlaceholder') } },
        { ...PrivilegesPage.CATALOG_FIELDS[2], label: this.translate.instant('privileges.list.specialty') },
        { ...PrivilegesPage.CATALOG_FIELDS[3], label: this.translate.instant('privileges.list.requiredCredentialCategory'), props: { options: this.credentialCategoryFieldOptions(), showClear: true, placeholder: this.translate.instant('privileges.list.noneOption') } },
        { ...PrivilegesPage.CATALOG_FIELDS[4], label: this.translate.instant('privileges.list.description') },
      ],
    };
  });

  protected readonly requestForm = buildFormGroup({ id: 'privilege-request', fields: PrivilegesPage.REQUEST_FIELDS }, { privilegeType: '1' });
  protected readonly requestFormState = trackFormInstanceState(this.requestForm);

  protected readonly requestFormDefinition = computed<FormDefinition>(() => {
    this.translate.currentLang();
    return {
      id: 'privilege-request',
      fields: [
        { ...PrivilegesPage.REQUEST_FIELDS[0], label: this.translate.instant('privileges.list.employee'), props: { options: this.employeeFieldOptions(), filter: true, placeholder: this.translate.instant('privileges.list.selectEmployee') } },
        { ...PrivilegesPage.REQUEST_FIELDS[1], label: this.translate.instant('privileges.list.privilege'), props: { options: this.activeCatalogFieldOptions(), filter: true, placeholder: this.translate.instant('privileges.list.selectPrivilege') } },
        { ...PrivilegesPage.REQUEST_FIELDS[2], label: this.translate.instant('common.type'), props: { options: this.privilegeTypeFieldOptions() } },
        { ...PrivilegesPage.REQUEST_FIELDS[3], label: this.translate.instant('privileges.list.justification') },
        { ...PrivilegesPage.REQUEST_FIELDS[4], label: this.translate.instant('privileges.list.supportingEvidence') },
      ],
    };
  });

  protected onTabChange(value: string | number | undefined): void {
    if (value !== undefined) {
      this.activeTab.set(value as PrivilegesTab);
    }
  }

  constructor() {
    registerDefaultFields(inject(FieldRegistryService));
    this.employeeService.list(null, null, null, false, 1, 200).subscribe({
      next: (page) => this.employees.set([...page.items]),
      error: () => this.toastService.error(this.translate.instant('privileges.toast.loadFailed')),
    });
    this.loadCatalog();
    this.loadRequests();
  }

  protected toggleShowInactiveCatalog(): void {
    this.showInactiveCatalog.update((value) => !value);
    this.loadCatalog();
  }

  protected createCatalogEntry(): void {
    if (this.catalogForm.invalid) {
      return;
    }

    const value = this.catalogForm.getRawValue();
    this.creatingCatalogEntry.set(true);

    this.privilegeService
      .createCatalogEntry(
        { ...value, requiredCredentialCategory: value.requiredCredentialCategory === null ? null : Number(value.requiredCredentialCategory) },
        crypto.randomUUID(),
      )
      .subscribe({
        next: () => {
          this.toastService.success(this.translate.instant('privileges.toast.privilegeAdded'));
          this.creatingCatalogEntry.set(false);
          this.catalogForm.reset({ requiredCredentialCategory: null });
          this.loadCatalog();
        },
        error: () => {
          this.toastService.error(this.translate.instant('privileges.toast.addPrivilegeFailed'));
          this.creatingCatalogEntry.set(false);
        },
      });
  }

  protected toggleCatalogActive(privilege: ClinicalPrivilege): void {
    const nextActive = !privilege.isActive;

    this.privilegeService.setCatalogEntryActive(privilege.id, nextActive).subscribe({
      next: () => {
        this.toastService.success(this.translate.instant(nextActive ? 'privileges.toast.activated' : 'privileges.toast.deactivated'));
        this.loadCatalog();
      },
      error: () => this.toastService.error(this.translate.instant('privileges.toast.updateStatusFailed')),
    });
  }

  protected createRequest(): void {
    if (this.requestForm.invalid) {
      return;
    }

    const value = this.requestForm.getRawValue();

    if (!value.employeeId || !value.clinicalPrivilegeId) {
      return;
    }

    this.creatingRequest.set(true);

    this.privilegeService
      .createRequest(
        {
          employeeId: value.employeeId,
          clinicalPrivilegeId: value.clinicalPrivilegeId,
          privilegeType: Number(value.privilegeType),
          justification: value.justification,
          supportingEvidence: value.supportingEvidence,
        },
        crypto.randomUUID(),
      )
      .subscribe({
        next: (result) => {
          this.toastService.success(this.translate.instant('privileges.toast.requestCreated'));
          this.creatingRequest.set(false);
          this.router.navigate(['/privileges/requests', result.id]);
        },
        error: () => {
          this.toastService.error(this.translate.instant('privileges.toast.requestCreateFailed'));
          this.creatingRequest.set(false);
        },
      });
  }

  protected openRequest(request: PrivilegeRequest): void {
    this.router.navigate(['/privileges/requests', request.id]);
  }

  protected privilegeTypeLabel(name: string): string {
    const type = PRIVILEGE_TYPES.find((t) => t.name === name);
    return type ? this.translate.instant(`privileges.types.${type.translationKey}`) : name;
  }

  protected requestStatusLabel(name: string): string {
    const status = PRIVILEGE_REQUEST_STATUSES.find((s) => s.name === name);
    return status ? this.translate.instant(`privileges.requestStatuses.${status.translationKey}`) : name;
  }

  protected approvalStageLabel(name: string | null): string {
    if (!name) {
      return '—';
    }

    const stage = PRIVILEGE_APPROVAL_STAGES.find((s) => s.name === name);
    return stage ? this.translate.instant(`privileges.approvalStages.${stage.translationKey}`) : name;
  }

  protected loadCatalog(): void {
    this.privilegeService.listCatalog(this.showInactiveCatalog()).subscribe({
      next: (catalog) => this.catalog.set([...catalog]),
      error: () => this.toastService.error(this.translate.instant('privileges.toast.loadFailed')),
    });
  }

  private loadRequests(): void {
    this.privilegeService.listRequests(null, null, 1, 50).subscribe({
      next: (page) => this.requests.set([...page.items]),
      error: () => this.toastService.error(this.translate.instant('privileges.toast.loadFailed')),
    });
  }

  protected readonly catalogFilterSummary = computed(() => (this.showInactiveCatalog() ? [this.translate.instant('common.showInactive')] : []));

  protected readonly catalogColumns = computed<DataTableColumn<ClinicalPrivilege>[]>(() => {
    this.translate.currentLang();
    return [
      { key: 'code', header: this.translate.instant('common.code'), alwaysVisible: true, cell: (row) => row.code },
      { key: 'name', header: this.translate.instant('common.name'), cell: (row) => row.name },
      { key: 'specialty', header: this.translate.instant('privileges.list.specialty'), cell: (row) => row.specialty ?? '—' },
      { key: 'status', header: this.translate.instant('common.status'), exportable: false },
    ];
  });

  protected readonly catalogRowActions = computed<DataTableRowAction<ClinicalPrivilege>[]>(() => {
    this.translate.currentLang();
    return [
      {
        icon: 'pi pi-check',
        label: this.translate.instant('common.activate'),
        severity: 'success',
        visible: (row) => !row.isActive,
        onClick: (row) => this.toggleCatalogActive(row),
      },
      {
        icon: 'pi pi-ban',
        label: this.translate.instant('common.deactivate'),
        severity: 'danger',
        visible: (row) => row.isActive,
        onClick: (row) => this.toggleCatalogActive(row),
      },
    ];
  });

  protected readonly requestColumns = computed<DataTableColumn<PrivilegeRequest>[]>(() => {
    this.translate.currentLang();
    return [
      { key: 'employee', header: this.translate.instant('privileges.list.employee'), alwaysVisible: true, cell: (row) => row.employeeName },
      { key: 'privilege', header: this.translate.instant('privileges.list.privilege'), cell: (row) => row.clinicalPrivilegeName },
      { key: 'type', header: this.translate.instant('common.type'), cell: (row) => this.privilegeTypeLabel(row.privilegeType) },
      { key: 'status', header: this.translate.instant('common.status'), exportable: false },
      { key: 'stage', header: this.translate.instant('privileges.list.stage'), cell: (row) => this.approvalStageLabel(row.currentApprovalStage) },
    ];
  });
}
