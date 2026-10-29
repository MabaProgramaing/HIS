import { ChangeDetectionStrategy, Component, computed, inject, signal } from '@angular/core';
import { Router, RouterLink } from '@angular/router';
import { FormsModule } from '@angular/forms';
import {
  AppShellLayoutComponent, ButtonComponent, DataTableCellDirective, DataTableComponent, DataTableFiltersDirective,
  ToastService, type DataTableColumn, type DataTableRowAction,
  statusBadgeTone,
} from '@greenland/his-shared';
import type { FieldDefinition, FieldOption, FormDefinition } from '@greenland/forms';
import { DynamicFormComponent, FieldRegistryService, buildFormGroup, registerDefaultFields, trackFormInstanceState } from '@greenland/forms';
import { TranslatePipe, TranslateService } from '@ngx-translate/core';
import { TagModule } from 'primeng/tag';
import { TabsModule } from 'primeng/tabs';
import { CheckboxModule } from 'primeng/checkbox';
import { HrNavComponent } from '../shared/hr-nav.component';
import { Employee } from '../employees/employee.models';
import { EmployeeService } from '../employees/employee.service';
import { OnboardingInstanceSummary, OnboardingTemplateSummary } from './onboarding.models';
import { OnboardingService } from './onboarding.service';

type OnboardingTab = 'templates' | 'instances';

@Component({
  selector: 'his-hr-onboarding-page',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [
    AppShellLayoutComponent,
    ButtonComponent,
    DynamicFormComponent,
    FormsModule,
    RouterLink,
    DataTableCellDirective,
    DataTableComponent,
    DataTableFiltersDirective,
    TagModule,
    TabsModule,
    CheckboxModule,
    HrNavComponent,
    TranslatePipe,
  ],
  template: `
    <gl-app-shell-layout [showThemeToggle]="true">
      <div gl-sidebar-nav>
        <his-hr-nav />
      </div>

      <div class="master-data-page">
        <h1>{{ 'onboarding.list.title' | translate }}</h1>

        <p-tabs [value]="activeTab()" (valueChange)="onTabChange($event)" class="master-data-page__tabs">
          <p-tablist>
            <p-tab value="templates">{{ 'onboarding.list.tabTemplates' | translate }}</p-tab>
            <p-tab value="instances">{{ 'onboarding.list.employeeChecklists' | translate }}</p-tab>
          </p-tablist>
        </p-tabs>

        @if (activeTab() === 'templates') {
          <section class="master-data-page__card">
            <gl-data-table
              [items]="templates()"
              [columns]="templateColumns()"
              [lazy]="false"
              [clickableRows]="true"
              [rowKey]="'id'"
              [title]="'onboarding.list.templatesTitle' | translate"
              [showFiltersButton]="true"
              [activeFilterSummary]="templateFilterSummary()"
              (clearFilters)="showInactiveTemplates.set(false); loadTemplates()"
              [rowActions]="templateRowActions()"
              (rowClick)="editTemplate($event)"
            >
              <gl-button toolbar-actions routerLink="/onboarding/templates/new">{{ 'onboarding.list.newTemplate' | translate }}</gl-button>
              <ng-template glFilters>
                <label class="master-data-page__toggle" for="onboarding-show-inactive">
                  <p-checkbox
                    inputId="onboarding-show-inactive"
                    [binary]="true"
                    [ngModel]="showInactiveTemplates()"
                    (onChange)="toggleShowInactiveTemplates()"
                  />
                  {{ 'common.showInactive' | translate }}
                </label>
              </ng-template>
              <ng-template glCell="status" let-template>
                <p-tag
                  [severity]="template.isActive ? 'success' : 'secondary'"
                  [value]="(template.isActive ? 'common.active' : 'common.inactive') | translate"
                />
              </ng-template>
            </gl-data-table>
          </section>
        }

        @if (activeTab() === 'instances') {
          <div class="master-data-page__grid">
            <section class="master-data-page__card">
              <h2 class="master-data-page__card-title">{{ 'onboarding.list.startOnboarding' | translate }}</h2>

              <form (ngSubmit)="startOnboarding()" class="master-data-page__form">
                <pf-dynamic-form [definition]="startDefinition()" [form]="startForm" />

                <div class="master-data-page__form-actions">
                  <gl-button [loading]="starting()" [disabled]="!startFormState.valid()" (pressed)="startOnboarding()">
                    {{ 'onboarding.list.startOnboarding' | translate }}
                  </gl-button>
                </div>
              </form>
            </section>

            <section class="master-data-page__card">
              <gl-data-table
                [items]="instances()"
                [columns]="instanceColumns()"
                [lazy]="false"
                [clickableRows]="true"
                [rowKey]="'id'"
                [title]="'onboarding.list.employeeChecklists' | translate"
                (rowClick)="openInstance($event)"
              />
            </section>
          </div>
        }
      </div>
    </gl-app-shell-layout>
  `,
  styleUrl: './onboarding.page.scss',
})
export class OnboardingPage {
  private readonly onboardingService = inject(OnboardingService);
  private readonly employeeService = inject(EmployeeService);
  private readonly toastService = inject(ToastService);
  private readonly router = inject(Router);
  private readonly translate = inject(TranslateService);

  protected readonly activeTab = signal<OnboardingTab>('templates');

  protected onTabChange(value: string | number | undefined): void {
    if (value !== undefined) {
      this.activeTab.set(value as OnboardingTab);
    }
  }
  protected readonly templateColumns = computed<DataTableColumn<OnboardingTemplateSummary>[]>(() => {
    this.translate.currentLang();
    return [
      { key: 'name', header: this.translate.instant('common.name'), alwaysVisible: true, cell: (row) => row.name },
      { key: 'scope', header: this.translate.instant('onboarding.list.scope'), cell: (row) => this.scopeSummary(row) },
      { key: 'tasks', header: this.translate.instant('onboarding.list.tasksColumn'), cell: (row) => String(row.taskCount) },
      { key: 'status', header: this.translate.instant('common.status'), exportable: false },
    ];
  });

  protected readonly templateFilterSummary = computed(() =>
    this.showInactiveTemplates() ? [this.translate.instant('common.showInactive')] : [],
  );

  protected readonly templateRowActions = computed<DataTableRowAction<OnboardingTemplateSummary>[]>(() => {
    this.translate.currentLang();
    return [
      { icon: 'pi pi-eye-slash', label: this.translate.instant('common.deactivate'), visible: (row) => row.isActive, onClick: (row) => this.toggleTemplateActive(row) },
      { icon: 'pi pi-eye', label: this.translate.instant('common.activate'), visible: (row) => !row.isActive, onClick: (row) => this.toggleTemplateActive(row) },
    ];
  });

  protected readonly instanceColumns = computed<DataTableColumn<OnboardingInstanceSummary>[]>(() => {
    this.translate.currentLang();
    return [
      { key: 'employee', header: this.translate.instant('onboarding.list.employee'), alwaysVisible: true, cell: (row) => `${row.employeeName} (${row.employeeNumber})` },
      { key: 'template', header: this.translate.instant('onboarding.list.template'), cell: (row) => row.templateName },
      { key: 'progress', header: this.translate.instant('onboarding.list.progress'), cell: (row) => `${row.completedTaskCount} / ${row.totalTaskCount}` },
      { key: 'status', header: this.translate.instant('common.status'), cell: (row) => this.translate.instant('onboarding.instanceStatuses.' + this.statusKey(row.status)), tone: (row) => statusBadgeTone(row.status) },
    ];
  });

  protected readonly templates = signal<OnboardingTemplateSummary[]>([]);
  protected readonly instances = signal<OnboardingInstanceSummary[]>([]);
  protected readonly employees = signal<Employee[]>([]);
  protected readonly employeeOptions = computed<readonly FieldOption[]>(() =>
    this.employees().map((e) => ({ id: e.id, label: `${e.fullName} (${e.employeeNumber})` })),
  );
  protected readonly activeTemplateOptions = computed<readonly FieldOption[]>(() =>
    this.activeTemplates().map((t) => ({ id: t.id, label: t.name })),
  );
  protected readonly showInactiveTemplates = signal(false);
  protected readonly starting = signal(false);

  private static readonly START_FIELDS: readonly FieldDefinition[] = [
    { key: 'employeeId', fieldType: 'select', required: true },
    { key: 'templateId', fieldType: 'select' },
  ];

  protected readonly startForm = buildFormGroup({ id: 'onboarding-start', fields: OnboardingPage.START_FIELDS });
  protected readonly startFormState = trackFormInstanceState(this.startForm);

  protected readonly startDefinition = computed<FormDefinition>(() => {
    this.translate.currentLang();
    return {
      id: 'onboarding-start',
      fields: [
        { ...OnboardingPage.START_FIELDS[0], label: this.translate.instant('onboarding.list.employee'), props: { options: this.employeeOptions(), filter: true, placeholder: this.translate.instant('onboarding.list.selectEmployeePlaceholder') } },
        { ...OnboardingPage.START_FIELDS[1], label: this.translate.instant('onboarding.list.templateAutoMatchLabel'), props: { options: this.activeTemplateOptions(), placeholder: this.translate.instant('onboarding.list.autoSelectPlaceholder') } },
      ],
    };
  });

  constructor() {
    registerDefaultFields(inject(FieldRegistryService));
    this.loadTemplates();
    this.loadInstances();
    this.employeeService.list(null, null, null, false, 1, 200).subscribe((page) => this.employees.set([...page.items]));
  }

  protected get activeTemplates(): () => OnboardingTemplateSummary[] {
    return () => this.templates().filter((t) => t.isActive);
  }

  protected statusKey(status: string): string {
    return status.charAt(0).toLowerCase() + status.slice(1);
  }

  protected scopeSummary(template: OnboardingTemplateSummary): string {
    const parts = [template.jobName, template.employeeType, template.orgUnitName, template.facilityName].filter(Boolean);
    return parts.length > 0 ? parts.join(' · ') : this.translate.instant('onboarding.list.allEmployees');
  }

  protected toggleShowInactiveTemplates(): void {
    this.showInactiveTemplates.update((value) => !value);
    this.loadTemplates();
  }

  protected editTemplate(template: OnboardingTemplateSummary): void {
    this.router.navigate(['/onboarding/templates', template.id]);
  }

  protected toggleTemplateActive(template: OnboardingTemplateSummary): void {
    const nextActive = !template.isActive;

    this.onboardingService.setTemplateActive(template.id, nextActive).subscribe({
      next: () => {
        this.toastService.success(this.translate.instant(nextActive ? 'onboarding.toast.templateActivated' : 'onboarding.toast.templateDeactivated'));
        this.loadTemplates();
      },
      error: () => this.toastService.error(this.translate.instant('onboarding.toast.updateTemplateStatusFailed')),
    });
  }

  protected openInstance(instance: OnboardingInstanceSummary): void {
    this.router.navigate(['/onboarding/instances', instance.id]);
  }

  protected startOnboarding(): void {
    if (this.startForm.invalid) {
      return;
    }

    const value = this.startForm.getRawValue();

    if (!value.employeeId) {
      return;
    }

    this.starting.set(true);

    this.onboardingService.start(value.employeeId, value.templateId, crypto.randomUUID()).subscribe({
      next: (result) => {
        this.toastService.success(this.translate.instant('onboarding.toast.instanceStarted'));
        this.starting.set(false);
        this.startForm.reset();
        this.router.navigate(['/onboarding/instances', result.id]);
      },
      error: () => {
        this.toastService.error(this.translate.instant('onboarding.toast.startFailed'));
        this.starting.set(false);
      },
    });
  }

  protected loadTemplates(): void {
    this.onboardingService.listTemplates(this.showInactiveTemplates(), 1, 200).subscribe((page) => this.templates.set([...page.items]));
  }

  private loadInstances(): void {
    this.onboardingService.listInstances(null, null, 1, 200).subscribe((page) => this.instances.set([...page.items]));
  }
}
