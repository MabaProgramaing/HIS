import { ChangeDetectionStrategy, Component, computed, inject, signal } from '@angular/core';
import { FormBuilder, FormsModule, ReactiveFormsModule, Validators } from '@angular/forms';
import {
  AppShellLayoutComponent, ButtonComponent, DataTableCellDirective, DataTableComponent, DataTableFiltersDirective,
  InputComponent, ToastService, type DataTableColumn, type DataTableRowAction,
} from '@greenland/his-shared';
import { TranslatePipe, TranslateService } from '@ngx-translate/core';
import { CheckboxModule } from 'primeng/checkbox';
import { SelectModule } from 'primeng/select';
import { TabsModule } from 'primeng/tabs';
import { TagModule } from 'primeng/tag';
import { TextareaModule } from 'primeng/textarea';
import { HrNavComponent } from '../shared/hr-nav.component';
import { Employee } from '../employees/employee.models';
import { EmployeeService } from '../employees/employee.service';
import { GeneratedLetter, LETTER_PLACEHOLDERS, LETTER_TYPES, LetterTemplate } from './letter.models';
import { LetterService } from './letter.service';

type LettersTab = 'templates' | 'generated';

@Component({
  selector: 'his-hr-letters-page',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [
    AppShellLayoutComponent,
    ButtonComponent,
    InputComponent,
    ReactiveFormsModule,
    FormsModule,
    CheckboxModule,
    SelectModule,
    DataTableCellDirective,
    DataTableComponent,
    DataTableFiltersDirective,
    TabsModule,
    TagModule,
    TextareaModule,
    HrNavComponent,
    TranslatePipe,
  ],
  template: `
    <gl-app-shell-layout [showThemeToggle]="true">
      <div gl-sidebar-nav>
        <his-hr-nav />
      </div>

      <div class="master-data-page">
        <h1>{{ 'letters.title' | translate }}</h1>

        <p-tabs [value]="activeTab()" (valueChange)="onTabChange($event)" class="master-data-page__tabs">
          <p-tablist>
            <p-tab value="templates">{{ 'letters.tabs.templates' | translate }}</p-tab>
            <p-tab value="generated">{{ 'letters.tabs.generated' | translate }}</p-tab>
          </p-tablist>
        </p-tabs>

        @if (activeTab() === 'templates') {
          <div class="master-data-page__grid">
            <section class="master-data-page__card">
              <h2 class="master-data-page__card-title">
                {{ (editingTemplateId() ? 'letters.form.editTitle' : 'letters.form.newTitle') | translate }}
              </h2>

              <form [formGroup]="templateForm" (ngSubmit)="saveTemplate()" class="master-data-page__form">
                <gl-input
                  [label]="'common.code' | translate"
                  formControlName="code"
                  [required]="true"
                  [placeholder]="'letters.form.codePlaceholder' | translate"
                />
                <gl-input [label]="'common.name' | translate" formControlName="name" [required]="true" />

                <label class="letters-page__field" for="letter-type">
                  {{ 'letters.form.letterType' | translate }} <span class="letters-page__required" aria-hidden="true">*</span>
                  <p-select
                    inputId="letter-type"
                    formControlName="letterType"
                    [options]="letterTypes()"
                    optionLabel="label"
                    optionValue="value"
                    fluid
                  />
                </label>

                <label class="letters-page__field" for="letter-body-template">
                  {{ 'letters.form.bodyTemplate' | translate }} <span class="letters-page__required" aria-hidden="true">*</span>
                  <textarea pTextarea id="letter-body-template" class="letters-page__textarea" formControlName="bodyTemplate" rows="8"></textarea>
                </label>

                <p class="letters-page__hint">
                  {{ 'letters.form.placeholdersLabel' | translate }}
                  @for (p of placeholders; track p) { <code>{{ '{{' + p + '}}' }}</code>{{ ' ' }} }
                </p>

                <div class="master-data-page__form-actions">
                  @if (editingTemplateId()) {
                    <gl-button type="button" variant="secondary" (pressed)="cancelEditTemplate()">{{ 'common.cancel' | translate }}</gl-button>
                  }
                  <gl-button [loading]="savingTemplate()" [disabled]="templateForm.invalid" (pressed)="saveTemplate()">
                    {{ (editingTemplateId() ? 'common.update' : 'common.create') | translate }}
                  </gl-button>
                </div>
              </form>
            </section>

            <section class="master-data-page__card">
              <gl-data-table
                [items]="templates()"
                [columns]="templateColumns()"
                [lazy]="false"
                [clickableRows]="true"
                [rowKey]="'id'"
                [title]="'letters.list.cardTitle' | translate"
                [showFiltersButton]="true"
                [activeFilterSummary]="templateFilterSummary()"
                (clearFilters)="showInactiveTemplates.set(false); loadTemplates()"
                [rowActions]="templateRowActions()"
                (rowClick)="editTemplate($event)"
              >
                <ng-template glFilters>
                  <label class="master-data-page__toggle" for="letter-templates-show-inactive">
                    <p-checkbox
                      inputId="letter-templates-show-inactive"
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
          </div>
        }

        @if (activeTab() === 'generated') {
          <div class="master-data-page__grid">
            <section class="master-data-page__card">
              <h2 class="master-data-page__card-title">{{ 'letters.generate.cardTitle' | translate }}</h2>

              <form [formGroup]="generateForm" (ngSubmit)="generateLetter()" class="master-data-page__form">
                <label class="letters-page__field" for="letter-employee">
                  {{ 'letters.generate.employee' | translate }} <span class="letters-page__required" aria-hidden="true">*</span>
                  <p-select
                    inputId="letter-employee"
                    formControlName="employeeId"
                    [options]="employeeOptions()"
                    optionLabel="label"
                    optionValue="value"
                    [placeholder]="'letters.generate.selectEmployee' | translate"
                    [filter]="true"
                    fluid
                  />
                </label>

                <label class="letters-page__field" for="letter-template">
                  {{ 'letters.generate.template' | translate }} <span class="letters-page__required" aria-hidden="true">*</span>
                  <p-select
                    inputId="letter-template"
                    formControlName="templateId"
                    [options]="activeTemplates()"
                    optionLabel="name"
                    optionValue="id"
                    [placeholder]="'letters.generate.selectTemplate' | translate"
                    fluid
                  />
                </label>

                <div class="master-data-page__form-actions">
                  <gl-button [loading]="generating()" [disabled]="generateForm.invalid" (pressed)="generateLetter()">
                    {{ 'letters.generate.submit' | translate }}
                  </gl-button>
                </div>
              </form>
            </section>

            <section class="master-data-page__card">
              <h2 class="master-data-page__card-title">{{ 'letters.generated.cardTitle' | translate }}</h2>

              @if (generatedLetters().length === 0) {
                <p class="master-data-page__empty">{{ 'letters.generated.noResults' | translate }}</p>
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
  private readonly translate = inject(TranslateService);

  protected readonly letterTypes = computed(() => {
    this.translate.currentLang();
    return LETTER_TYPES.map((t) => ({ value: t.value, label: this.translate.instant(`letters.types.${t.translationKey}`) }));
  });
  protected readonly placeholders = LETTER_PLACEHOLDERS;
  protected readonly activeTab = signal<LettersTab>('templates');
  protected readonly templates = signal<LetterTemplate[]>([]);
  protected readonly activeTemplates = computed(() => this.templates().filter((t) => t.isActive));
  protected readonly employees = signal<Employee[]>([]);
  protected readonly employeeOptions = computed(() =>
    this.employees().map((e) => ({ label: `${e.fullName} (${e.employeeNumber})`, value: e.id })),
  );
  protected readonly generatedLetters = signal<GeneratedLetter[]>([]);
  protected readonly showInactiveTemplates = signal(false);
  protected readonly savingTemplate = signal(false);
  protected readonly generating = signal(false);
  protected readonly editingTemplateId = signal<string | null>(null);
  protected readonly expandedId = signal<string | null>(null);

  protected readonly templateFilterSummary = computed(() => (this.showInactiveTemplates() ? [this.translate.instant('common.showInactive')] : []));

  protected readonly templateColumns = computed<DataTableColumn<LetterTemplate>[]>(() => {
    this.translate.currentLang();
    return [
      { key: 'code', header: this.translate.instant('common.code'), alwaysVisible: true, cell: (row) => row.code },
      { key: 'name', header: this.translate.instant('common.name'), cell: (row) => row.name },
      { key: 'type', header: this.translate.instant('common.type'), cell: (row) => this.translate.instant(this.letterTypeKey(row.letterType)) },
      { key: 'status', header: this.translate.instant('common.status'), exportable: false },
    ];
  });

  protected readonly templateRowActions = computed<DataTableRowAction<LetterTemplate>[]>(() => {
    this.translate.currentLang();
    return [
      {
        icon: 'pi pi-power-off',
        label: this.translate.instant('common.deactivate'),
        visible: (row) => row.isActive,
        onClick: (row) => this.toggleTemplateActive(row),
      },
      {
        icon: 'pi pi-check-circle',
        label: this.translate.instant('common.activate'),
        visible: (row) => !row.isActive,
        onClick: (row) => this.toggleTemplateActive(row),
      },
    ];
  });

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

  protected onTabChange(value: string | number | undefined): void {
    if (value !== undefined) {
      this.activeTab.set(value as LettersTab);
    }
  }

  protected toggleShowInactiveTemplates(): void {
    this.showInactiveTemplates.update((value) => !value);
    this.loadTemplates();
  }

  protected letterTypeKey(name: string): string {
    const match = LETTER_TYPES.find((t) => t.name === name);
    return match ? `letters.types.${match.translationKey}` : name;
  }

  protected editTemplate(template: LetterTemplate): void {
    this.editingTemplateId.set(template.id);
    this.templateForm.patchValue({
      code: template.code,
      name: template.name,
      letterType: LETTER_TYPES.find((t) => t.name === template.letterType)?.value ?? 0,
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
        this.toastService.success(this.translate.instant(nextActive ? 'letters.toast.templateActivated' : 'letters.toast.templateDeactivated'));
        this.loadTemplates();
      },
      error: () => this.toastService.error(this.translate.instant('letters.toast.updateTemplateStatusFailed')),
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
          this.toastService.success(this.translate.instant('letters.toast.templateUpdated'));
          this.savingTemplate.set(false);
          this.cancelEditTemplate();
          this.loadTemplates();
        },
        error: () => {
          this.toastService.error(this.translate.instant('letters.toast.saveTemplateFailed'));
          this.savingTemplate.set(false);
        },
      });
      return;
    }

    this.letterService.createTemplate(value, crypto.randomUUID()).subscribe({
      next: () => {
        this.toastService.success(this.translate.instant('letters.toast.templateCreated'));
        this.savingTemplate.set(false);
        this.cancelEditTemplate();
        this.loadTemplates();
      },
      error: () => {
        this.toastService.error(this.translate.instant('letters.toast.saveTemplateFailed'));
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
        this.toastService.success(this.translate.instant('letters.toast.letterGenerated'));
        this.generating.set(false);
        this.generateForm.reset();
        this.loadGenerated();
      },
      error: () => {
        this.toastService.error(this.translate.instant('letters.toast.generateLetterFailed'));
        this.generating.set(false);
      },
    });
  }

  protected loadTemplates(): void {
    this.letterService.listTemplates(this.showInactiveTemplates()).subscribe((page) => this.templates.set([...page.items]));
  }

  private loadGenerated(): void {
    this.letterService.listGenerated(null).subscribe((page) => this.generatedLetters.set([...page.items]));
  }
}
