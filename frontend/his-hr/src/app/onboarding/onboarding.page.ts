import { ChangeDetectionStrategy, Component, computed, inject, signal } from '@angular/core';
import { Router, RouterLink } from '@angular/router';
import { FormBuilder, FormsModule, ReactiveFormsModule, Validators } from '@angular/forms';
import { AppShellLayoutComponent, ButtonComponent, ToastService } from '@greenland/his-shared';
import { TranslatePipe, TranslateService } from '@ngx-translate/core';
import { SelectModule } from 'primeng/select';
import { TableModule } from 'primeng/table';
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
    ReactiveFormsModule,
    FormsModule,
    RouterLink,
    SelectModule,
    TableModule,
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
            <div class="master-data-page__card-header">
              <h2 class="master-data-page__card-title">{{ 'onboarding.list.templatesTitle' | translate }}</h2>
              <div class="onboarding-page__header-actions">
                <label class="master-data-page__toggle" for="onboarding-show-inactive">
                  <p-checkbox
                    inputId="onboarding-show-inactive"
                    [binary]="true"
                    [ngModel]="showInactiveTemplates()"
                    (onChange)="toggleShowInactiveTemplates()"
                  />
                  {{ 'common.showInactive' | translate }}
                </label>
                <gl-button routerLink="/onboarding/templates/new">{{ 'onboarding.list.newTemplate' | translate }}</gl-button>
              </div>
            </div>

            @if (templates().length === 0) {
              <p class="master-data-page__empty">{{ 'onboarding.list.noTemplates' | translate }}</p>
            } @else {
              <p-table [value]="templates()">
                <ng-template #header>
                  <tr>
                    <th>{{ 'common.name' | translate }}</th>
                    <th>{{ 'onboarding.list.scope' | translate }}</th>
                    <th>{{ 'onboarding.list.tasksColumn' | translate }}</th>
                    <th>{{ 'common.status' | translate }}</th>
                    <th class="master-data-page__actions-col">{{ 'common.actions' | translate }}</th>
                  </tr>
                </ng-template>
                <ng-template #body let-template>
                  <tr (click)="editTemplate(template)" class="master-data-page__row">
                    <td class="master-data-page__code">{{ template.name }}</td>
                    <td>{{ scopeSummary(template) }}</td>
                    <td>{{ template.taskCount }}</td>
                    <td>
                      <p-tag
                        [severity]="template.isActive ? 'success' : 'secondary'"
                        [value]="(template.isActive ? 'common.active' : 'common.inactive') | translate"
                      />
                    </td>
                    <td class="master-data-page__actions-col" (click)="$event.stopPropagation()">
                      <gl-button variant="ghost" (pressed)="toggleTemplateActive(template)">
                        {{ (template.isActive ? 'common.deactivate' : 'common.activate') | translate }}
                      </gl-button>
                    </td>
                  </tr>
                </ng-template>
              </p-table>
            }
          </section>
        }

        @if (activeTab() === 'instances') {
          <div class="master-data-page__grid">
            <section class="master-data-page__card">
              <h2 class="master-data-page__card-title">{{ 'onboarding.list.startOnboarding' | translate }}</h2>

              <form [formGroup]="startForm" (ngSubmit)="startOnboarding()" class="master-data-page__form">
                <label class="onboarding-page__field" for="onboarding-employee">
                  {{ 'onboarding.list.employee' | translate }}
                  <p-select
                    inputId="onboarding-employee"
                    formControlName="employeeId"
                    [options]="employeeOptions()"
                    optionLabel="label"
                    optionValue="value"
                    [placeholder]="'onboarding.list.selectEmployeePlaceholder' | translate"
                    [filter]="true"
                    fluid
                  />
                </label>

                <label class="onboarding-page__field" for="onboarding-templateId-1">
                  {{ 'onboarding.list.templateAutoMatchLabel' | translate }}
                  <p-select
                inputId="onboarding-templateId-1"
                formControlName="templateId"
                [options]="activeTemplates()"
                optionLabel="name"
                optionValue="id"
                [placeholder]="'onboarding.list.autoSelectPlaceholder' | translate"
                fluid
              />
            </label>

                <div class="master-data-page__form-actions">
                  <gl-button [loading]="starting()" [disabled]="startForm.invalid" (pressed)="startOnboarding()">
                    {{ 'onboarding.list.startOnboarding' | translate }}
                  </gl-button>
                </div>
              </form>
            </section>

            <section class="master-data-page__card">
              <h2 class="master-data-page__card-title">{{ 'onboarding.list.employeeChecklists' | translate }}</h2>

              @if (instances().length === 0) {
                <p class="master-data-page__empty">{{ 'onboarding.list.noInstances' | translate }}</p>
              } @else {
                <p-table [value]="instances()">
                  <ng-template #header>
                    <tr>
                      <th>{{ 'onboarding.list.employee' | translate }}</th>
                      <th>{{ 'onboarding.list.template' | translate }}</th>
                      <th>{{ 'onboarding.list.progress' | translate }}</th>
                      <th>{{ 'common.status' | translate }}</th>
                    </tr>
                  </ng-template>
                  <ng-template #body let-instance>
                    <tr (click)="openInstance(instance)" class="master-data-page__row">
                      <td class="master-data-page__code">{{ instance.employeeName }} ({{ instance.employeeNumber }})</td>
                      <td>{{ instance.templateName }}</td>
                      <td>{{ instance.completedTaskCount }} / {{ instance.totalTaskCount }}</td>
                      <td>{{ ('onboarding.instanceStatuses.' + statusKey(instance.status)) | translate }}</td>
                    </tr>
                  </ng-template>
                </p-table>
              }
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
  private readonly formBuilder = inject(FormBuilder);
  private readonly translate = inject(TranslateService);

  protected readonly activeTab = signal<OnboardingTab>('templates');

  protected onTabChange(value: string | number | undefined): void {
    if (value !== undefined) {
      this.activeTab.set(value as OnboardingTab);
    }
  }
  protected readonly templates = signal<OnboardingTemplateSummary[]>([]);
  protected readonly instances = signal<OnboardingInstanceSummary[]>([]);
  protected readonly employees = signal<Employee[]>([]);
  protected readonly employeeOptions = computed(() =>
    this.employees().map((e) => ({ label: `${e.fullName} (${e.employeeNumber})`, value: e.id })),
  );
  protected readonly showInactiveTemplates = signal(false);
  protected readonly starting = signal(false);

  protected readonly startForm = this.formBuilder.nonNullable.group({
    employeeId: [null as string | null, Validators.required],
    templateId: [null as string | null],
  });

  constructor() {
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

  private loadTemplates(): void {
    this.onboardingService.listTemplates(this.showInactiveTemplates(), 1, 200).subscribe((page) => this.templates.set([...page.items]));
  }

  private loadInstances(): void {
    this.onboardingService.listInstances(null, null, 1, 200).subscribe((page) => this.instances.set([...page.items]));
  }
}
