import { ChangeDetectionStrategy, Component, inject, signal } from '@angular/core';
import { Router, RouterLink } from '@angular/router';
import { FormBuilder, ReactiveFormsModule, Validators } from '@angular/forms';
import { AppShellLayoutComponent, ButtonComponent, ToastService } from '@greenland/his-shared';
import { HrNavComponent } from '../shared/hr-nav.component';
import { Employee } from '../employees/employee.models';
import { EmployeeService } from '../employees/employee.service';
import { OnboardingInstanceSummary, OnboardingTemplateSummary } from './onboarding.models';
import { OnboardingService } from './onboarding.service';

type OnboardingTab = 'templates' | 'instances';

@Component({
  selector: 'his-hr-onboarding-page',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [AppShellLayoutComponent, ButtonComponent, ReactiveFormsModule, RouterLink, HrNavComponent],
  template: `
    <gl-app-shell-layout>
      <div gl-sidebar-nav>
        <his-hr-nav />
      </div>

      <div class="master-data-page">
        <h1>Onboarding</h1>

        <div class="master-data-page__tabs" role="tablist">
          <button
            type="button"
            role="tab"
            class="master-data-page__tab"
            [class.master-data-page__tab--active]="activeTab() === 'templates'"
            [attr.aria-selected]="activeTab() === 'templates'"
            (click)="activeTab.set('templates')"
          >
            Templates
          </button>
          <button
            type="button"
            role="tab"
            class="master-data-page__tab"
            [class.master-data-page__tab--active]="activeTab() === 'instances'"
            [attr.aria-selected]="activeTab() === 'instances'"
            (click)="activeTab.set('instances')"
          >
            Employee Checklists
          </button>
        </div>

        @if (activeTab() === 'templates') {
          <section class="master-data-page__card">
            <div class="master-data-page__card-header">
              <h2 class="master-data-page__card-title">Onboarding Templates</h2>
              <div class="onboarding-page__header-actions">
                <label class="master-data-page__toggle">
                  <input type="checkbox" [checked]="showInactiveTemplates()" (change)="toggleShowInactiveTemplates()" />
                  Show inactive
                </label>
                <gl-button routerLink="/onboarding/templates/new">+ New Template</gl-button>
              </div>
            </div>

            @if (templates().length === 0) {
              <p class="master-data-page__empty">No onboarding templates yet.</p>
            } @else {
              <div class="master-data-page__table-wrap">
                <table class="master-data-page__table">
                  <thead>
                    <tr>
                      <th>Name</th>
                      <th>Scope</th>
                      <th>Tasks</th>
                      <th>Status</th>
                      <th class="master-data-page__actions-col">Actions</th>
                    </tr>
                  </thead>
                  <tbody>
                    @for (template of templates(); track template.id) {
                      <tr (click)="editTemplate(template)" class="master-data-page__row">
                        <td class="master-data-page__code">{{ template.name }}</td>
                        <td>{{ scopeSummary(template) }}</td>
                        <td>{{ template.taskCount }}</td>
                        <td>{{ template.isActive ? 'Active' : 'Inactive' }}</td>
                        <td class="master-data-page__actions-col" (click)="$event.stopPropagation()">
                          <gl-button variant="ghost" (pressed)="toggleTemplateActive(template)">
                            {{ template.isActive ? 'Deactivate' : 'Activate' }}
                          </gl-button>
                        </td>
                      </tr>
                    }
                  </tbody>
                </table>
              </div>
            }
          </section>
        }

        @if (activeTab() === 'instances') {
          <div class="master-data-page__grid">
            <section class="master-data-page__card">
              <h2 class="master-data-page__card-title">Start Onboarding</h2>

              <form [formGroup]="startForm" (ngSubmit)="startOnboarding()" class="master-data-page__form">
                <label class="onboarding-page__field">
                  Employee
                  <select class="onboarding-page__select" formControlName="employeeId">
                    <option [ngValue]="null">Select employee...</option>
                    @for (employee of employees(); track employee.id) {
                      <option [ngValue]="employee.id">{{ employee.fullName }} ({{ employee.employeeNumber }})</option>
                    }
                  </select>
                </label>

                <label class="onboarding-page__field">
                  Template (leave blank to auto-match)
                  <select class="onboarding-page__select" formControlName="templateId">
                    <option [ngValue]="null">Auto-select best match</option>
                    @for (template of activeTemplates(); track template.id) {
                      <option [ngValue]="template.id">{{ template.name }}</option>
                    }
                  </select>
                </label>

                <div class="master-data-page__form-actions">
                  <gl-button [loading]="starting()" [disabled]="startForm.invalid" (pressed)="startOnboarding()">
                    Start Onboarding
                  </gl-button>
                </div>
              </form>
            </section>

            <section class="master-data-page__card">
              <h2 class="master-data-page__card-title">Employee Checklists</h2>

              @if (instances().length === 0) {
                <p class="master-data-page__empty">No onboarding checklists started yet.</p>
              } @else {
                <div class="master-data-page__table-wrap">
                  <table class="master-data-page__table">
                    <thead>
                      <tr>
                        <th>Employee</th>
                        <th>Template</th>
                        <th>Progress</th>
                        <th>Status</th>
                      </tr>
                    </thead>
                    <tbody>
                      @for (instance of instances(); track instance.id) {
                        <tr (click)="openInstance(instance)" class="master-data-page__row">
                          <td class="master-data-page__code">{{ instance.employeeName }} ({{ instance.employeeNumber }})</td>
                          <td>{{ instance.templateName }}</td>
                          <td>{{ instance.completedTaskCount }} / {{ instance.totalTaskCount }}</td>
                          <td>{{ instance.status }}</td>
                        </tr>
                      }
                    </tbody>
                  </table>
                </div>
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

  protected readonly activeTab = signal<OnboardingTab>('templates');
  protected readonly templates = signal<OnboardingTemplateSummary[]>([]);
  protected readonly instances = signal<OnboardingInstanceSummary[]>([]);
  protected readonly employees = signal<Employee[]>([]);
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

  protected scopeSummary(template: OnboardingTemplateSummary): string {
    const parts = [template.jobName, template.employeeType, template.orgUnitName, template.facilityName].filter(Boolean);
    return parts.length > 0 ? parts.join(' · ') : 'All employees';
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
        this.toastService.success(nextActive ? 'Template activated.' : 'Template deactivated.');
        this.loadTemplates();
      },
      error: () => this.toastService.error('Failed to update template status.'),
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
        this.toastService.success('Onboarding started.');
        this.starting.set(false);
        this.startForm.reset();
        this.router.navigate(['/onboarding/instances', result.id]);
      },
      error: () => {
        this.toastService.error('Failed to start onboarding. This employee may already have an active checklist.');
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
