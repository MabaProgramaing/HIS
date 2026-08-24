import { ChangeDetectionStrategy, Component, inject, signal } from '@angular/core';
import { FormBuilder, ReactiveFormsModule, Validators } from '@angular/forms';
import { AppShellLayoutComponent, ButtonComponent, InputComponent, ToastService } from '@greenland/his-shared';
import { HrNavComponent } from '../shared/hr-nav.component';
import { Employee } from '../employees/employee.models';
import { EmployeeService } from '../employees/employee.service';
import { GeneratedLetter, LETTER_PLACEHOLDERS, LETTER_TYPES, LetterTemplate } from './letter.models';
import { LetterService } from './letter.service';

type LettersTab = 'templates' | 'generated';

@Component({
  selector: 'his-hr-letters-page',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [AppShellLayoutComponent, ButtonComponent, InputComponent, ReactiveFormsModule, HrNavComponent],
  template: `
    <gl-app-shell-layout>
      <div gl-sidebar-nav>
        <his-hr-nav />
      </div>

      <div class="master-data-page">
        <h1>HR Letter Generation</h1>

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
            [class.master-data-page__tab--active]="activeTab() === 'generated'"
            [attr.aria-selected]="activeTab() === 'generated'"
            (click)="activeTab.set('generated')"
          >
            Generated Letters
          </button>
        </div>

        @if (activeTab() === 'templates') {
          <div class="master-data-page__grid">
            <section class="master-data-page__card">
              <h2 class="master-data-page__card-title">{{ editingTemplateId() ? 'Edit Template' : 'New Template' }}</h2>

              <form [formGroup]="templateForm" (ngSubmit)="saveTemplate()" class="master-data-page__form">
                <gl-input label="Code" formControlName="code" [required]="true" placeholder="e.g. EMP-CERT" />
                <gl-input label="Name" formControlName="name" [required]="true" />

                <label class="letters-page__field">
                  Letter Type <span class="letters-page__required" aria-hidden="true">*</span>
                  <select class="letters-page__select" formControlName="letterType">
                    @for (type of letterTypes; track type.value) {
                      <option [ngValue]="type.value">{{ type.label }}</option>
                    }
                  </select>
                </label>

                <label class="letters-page__field">
                  Body Template <span class="letters-page__required" aria-hidden="true">*</span>
                  <textarea class="letters-page__textarea" formControlName="bodyTemplate" rows="8"></textarea>
                </label>

                <p class="letters-page__hint">
                  Placeholders: @for (p of placeholders; track p) { <code>{{ '{{' + p + '}}' }}</code>{{ ' ' }} }
                </p>

                <div class="master-data-page__form-actions">
                  @if (editingTemplateId()) {
                    <gl-button type="button" variant="secondary" (pressed)="cancelEditTemplate()">Cancel</gl-button>
                  }
                  <gl-button [loading]="savingTemplate()" [disabled]="templateForm.invalid" (pressed)="saveTemplate()">
                    {{ editingTemplateId() ? 'Update' : 'Create' }}
                  </gl-button>
                </div>
              </form>
            </section>

            <section class="master-data-page__card">
              <div class="master-data-page__card-header">
                <h2 class="master-data-page__card-title">Letter Templates</h2>
                <label class="master-data-page__toggle">
                  <input type="checkbox" [checked]="showInactiveTemplates()" (change)="toggleShowInactiveTemplates()" />
                  Show inactive
                </label>
              </div>

              @if (templates().length === 0) {
                <p class="master-data-page__empty">No letter templates yet.</p>
              } @else {
                <div class="master-data-page__table-wrap">
                  <table class="master-data-page__table">
                    <thead>
                      <tr>
                        <th>Code</th>
                        <th>Name</th>
                        <th>Type</th>
                        <th>Status</th>
                        <th class="master-data-page__actions-col">Actions</th>
                      </tr>
                    </thead>
                    <tbody>
                      @for (template of templates(); track template.id) {
                        <tr (click)="editTemplate(template)" class="master-data-page__row">
                          <td class="master-data-page__code">{{ template.code }}</td>
                          <td>{{ template.name }}</td>
                          <td>{{ template.letterType }}</td>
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
          </div>
        }

        @if (activeTab() === 'generated') {
          <div class="master-data-page__grid">
            <section class="master-data-page__card">
              <h2 class="master-data-page__card-title">Generate Letter</h2>

              <form [formGroup]="generateForm" (ngSubmit)="generateLetter()" class="master-data-page__form">
                <label class="letters-page__field">
                  Employee <span class="letters-page__required" aria-hidden="true">*</span>
                  <select class="letters-page__select" formControlName="employeeId">
                    <option [ngValue]="null">Select employee...</option>
                    @for (employee of employees(); track employee.id) {
                      <option [ngValue]="employee.id">{{ employee.fullName }} ({{ employee.employeeNumber }})</option>
                    }
                  </select>
                </label>

                <label class="letters-page__field">
                  Template <span class="letters-page__required" aria-hidden="true">*</span>
                  <select class="letters-page__select" formControlName="templateId">
                    <option [ngValue]="null">Select template...</option>
                    @for (template of activeTemplates(); track template.id) {
                      <option [ngValue]="template.id">{{ template.name }}</option>
                    }
                  </select>
                </label>

                <div class="master-data-page__form-actions">
                  <gl-button [loading]="generating()" [disabled]="generateForm.invalid" (pressed)="generateLetter()">Generate</gl-button>
                </div>
              </form>
            </section>

            <section class="master-data-page__card">
              <h2 class="master-data-page__card-title">Generated Letters</h2>

              @if (generatedLetters().length === 0) {
                <p class="master-data-page__empty">No letters generated yet.</p>
              } @else {
                <div class="letters-page__generated-list">
                  @for (letter of generatedLetters(); track letter.id) {
                    <div class="letters-page__generated-item">
                      <button type="button" class="letters-page__generated-header" (click)="toggleExpanded(letter.id)">
                        <span class="master-data-page__code">{{ letter.letterNumber }}</span>
                        <span>{{ letter.employeeName }} ({{ letter.employeeNumber }})</span>
                        <span>{{ letter.templateName }}</span>
                        <span>{{ letter.createdAt.substring(0, 10) }}</span>
                      </button>
                      @if (expandedId() === letter.id) {
                        <pre class="letters-page__generated-content">{{ letter.renderedContent }}</pre>
                      }
                    </div>
                  }
                </div>
              }
            </section>
          </div>
        }
      </div>
    </gl-app-shell-layout>
  `,
  styleUrl: './letters.page.scss',
})
export class LettersPage {
  private readonly letterService = inject(LetterService);
  private readonly employeeService = inject(EmployeeService);
  private readonly toastService = inject(ToastService);
  private readonly formBuilder = inject(FormBuilder);

  protected readonly letterTypes = LETTER_TYPES;
  protected readonly placeholders = LETTER_PLACEHOLDERS;
  protected readonly activeTab = signal<LettersTab>('templates');
  protected readonly templates = signal<LetterTemplate[]>([]);
  protected readonly employees = signal<Employee[]>([]);
  protected readonly generatedLetters = signal<GeneratedLetter[]>([]);
  protected readonly showInactiveTemplates = signal(false);
  protected readonly savingTemplate = signal(false);
  protected readonly generating = signal(false);
  protected readonly editingTemplateId = signal<string | null>(null);
  protected readonly expandedId = signal<string | null>(null);

  protected readonly templateForm = this.formBuilder.nonNullable.group({
    code: ['', Validators.required],
    name: ['', Validators.required],
    letterType: [0, Validators.required],
    bodyTemplate: ['', Validators.required],
  });

  protected readonly generateForm = this.formBuilder.nonNullable.group({
    employeeId: [null as string | null, Validators.required],
    templateId: [null as string | null, Validators.required],
  });

  constructor() {
    this.loadTemplates();
    this.loadGenerated();
    this.employeeService.list(null, null, null, false, 1, 200).subscribe((page) => this.employees.set([...page.items]));
  }

  protected get activeTemplates(): () => LetterTemplate[] {
    return () => this.templates().filter((t) => t.isActive);
  }

  protected toggleShowInactiveTemplates(): void {
    this.showInactiveTemplates.update((value) => !value);
    this.loadTemplates();
  }

  protected editTemplate(template: LetterTemplate): void {
    this.editingTemplateId.set(template.id);
    this.templateForm.patchValue({
      code: template.code,
      name: template.name,
      letterType: this.letterTypes.find((t) => t.name === template.letterType)?.value ?? 0,
      bodyTemplate: template.bodyTemplate,
    });
    this.templateForm.controls.code.disable();
  }

  protected cancelEditTemplate(): void {
    this.editingTemplateId.set(null);
    this.templateForm.reset({ letterType: 0 });
    this.templateForm.controls.code.enable();
  }

  protected toggleTemplateActive(template: LetterTemplate): void {
    const nextActive = !template.isActive;

    this.letterService.setTemplateActive(template.id, nextActive).subscribe({
      next: () => {
        this.toastService.success(nextActive ? 'Template activated.' : 'Template deactivated.');
        this.loadTemplates();
      },
      error: () => this.toastService.error('Failed to update template status.'),
    });
  }

  protected saveTemplate(): void {
    if (this.templateForm.invalid) {
      return;
    }

    const value = this.templateForm.getRawValue();
    this.savingTemplate.set(true);
    const editingId = this.editingTemplateId();

    if (editingId) {
      this.letterService.updateTemplate(editingId, value.name, value.letterType, value.bodyTemplate).subscribe({
        next: () => {
          this.toastService.success('Template updated.');
          this.savingTemplate.set(false);
          this.cancelEditTemplate();
          this.loadTemplates();
        },
        error: () => {
          this.toastService.error('Failed to save template.');
          this.savingTemplate.set(false);
        },
      });
      return;
    }

    this.letterService.createTemplate(value, crypto.randomUUID()).subscribe({
      next: () => {
        this.toastService.success('Template created.');
        this.savingTemplate.set(false);
        this.cancelEditTemplate();
        this.loadTemplates();
      },
      error: () => {
        this.toastService.error('Failed to save template.');
        this.savingTemplate.set(false);
      },
    });
  }

  protected toggleExpanded(id: string): void {
    this.expandedId.set(this.expandedId() === id ? null : id);
  }

  protected generateLetter(): void {
    if (this.generateForm.invalid) {
      return;
    }

    const value = this.generateForm.getRawValue();

    if (!value.employeeId || !value.templateId) {
      return;
    }

    this.generating.set(true);

    this.letterService.generate(value.employeeId, value.templateId, crypto.randomUUID()).subscribe({
      next: () => {
        this.toastService.success('Letter generated.');
        this.generating.set(false);
        this.generateForm.reset();
        this.loadGenerated();
      },
      error: () => {
        this.toastService.error('Failed to generate letter.');
        this.generating.set(false);
      },
    });
  }

  private loadTemplates(): void {
    this.letterService.listTemplates(this.showInactiveTemplates()).subscribe((page) => this.templates.set([...page.items]));
  }

  private loadGenerated(): void {
    this.letterService.listGenerated(null).subscribe((page) => this.generatedLetters.set([...page.items]));
  }
}
