import { ChangeDetectionStrategy, Component, inject, signal } from '@angular/core';
import { FormBuilder, ReactiveFormsModule, Validators } from '@angular/forms';
import { AppShellLayoutComponent, ButtonComponent, InputComponent, ToastService } from '@greenland/his-shared';
import { CheckboxModule } from 'primeng/checkbox';
import { SelectModule } from 'primeng/select';
import { TableModule } from 'primeng/table';
import { TagModule } from 'primeng/tag';
import { TextareaModule } from 'primeng/textarea';
import { EmrNavComponent } from '../shared/emr-nav.component';
import { CLINICAL_NOTE_TYPE_OPTIONS, ClinicalNoteType } from '../clinical-notes/clinical-note.models';
import { ClinicalNoteTemplate, ClinicalNoteTemplateVersion } from './clinical-note-template.models';
import { ClinicalNoteTemplateService } from './clinical-note-template.service';

/**
 * Admin catalog for clinical note templates. The chart's Clinical Notes tab only consumes
 * templates; this page is where they are created and where new field-definition versions
 * are published (the service's create/publishVersion endpoints had no UI before).
 */
@Component({
  selector: 'his-emr-note-templates-page',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [
    AppShellLayoutComponent,
    ButtonComponent,
    InputComponent,
    ReactiveFormsModule,
    CheckboxModule,
    SelectModule,
    TableModule,
    TagModule,
    TextareaModule,
    EmrNavComponent,
  ],
  template: `
    <gl-app-shell-layout>
      <div gl-sidebar-nav>
        <his-emr-nav />
      </div>

      <div class="note-templates">
        <header class="note-templates__header">
          <h1>Note Templates</h1>
        </header>

        <div class="note-templates__grid">
          <section class="note-templates__card">
            <h2 class="note-templates__card-title">New Template</h2>

            <form [formGroup]="createForm" (ngSubmit)="create()" class="note-templates__form">
              <gl-input label="Name" formControlName="name" [required]="true" placeholder="e.g. ED Triage SOAP" />

              <label class="note-templates__field" for="note-template-type">
                Note Type
                <p-select inputId="note-template-type" formControlName="noteType" [options]="noteTypes" fluid />
              </label>

              <gl-input label="Specialty" formControlName="specialty" placeholder="optional" />
              <gl-input label="Department" formControlName="department" placeholder="optional" />

              <label class="note-templates__field note-templates__field--inline" for="note-template-cosign">
                <p-checkbox inputId="note-template-cosign" [binary]="true" formControlName="requiresCosignature" />
                Requires co-signature
              </label>

              <div class="note-templates__form-actions">
                <gl-button [loading]="creating()" [disabled]="createForm.invalid" (pressed)="create()">Create Template</gl-button>
              </div>
            </form>
          </section>

          <section class="note-templates__card">
            <h2 class="note-templates__card-title">Templates</h2>

            <p-table [value]="templates()" [loading]="loading()" [rowHover]="true">
              <ng-template #header>
                <tr>
                  <th>Name</th>
                  <th>Type</th>
                  <th>Specialty</th>
                  <th>Cosign</th>
                  <th>Status</th>
                </tr>
              </ng-template>
              <ng-template #body let-template>
                <tr (click)="select(template)" class="note-templates__row">
                  <td>{{ template.name }}</td>
                  <td>{{ template.noteType }}</td>
                  <td>{{ template.specialty ?? '—' }}</td>
                  <td>{{ template.requiresCosignature ? 'Yes' : 'No' }}</td>
                  <td><p-tag [severity]="template.isActive ? 'success' : 'secondary'" [value]="template.isActive ? 'Active' : 'Inactive'" /></td>
                </tr>
              </ng-template>
              <ng-template #emptymessage>
                <tr><td colspan="5" class="note-templates__empty">No note templates yet.</td></tr>
              </ng-template>
            </p-table>
          </section>
        </div>

        @if (selectedTemplate(); as template) {
          <section class="note-templates__card">
            <h2 class="note-templates__card-title">{{ template.name }} — Versions</h2>

            @if (loadingVersion()) {
              <p class="note-templates__empty">Loading active version...</p>
            } @else if (activeVersion(); as version) {
              <p class="note-templates__hint">
                Active version {{ version.versionNumber }}, published {{ version.publishedAt.substring(0, 10) }}.
              </p>
              <pre class="note-templates__json">{{ formatJson(version.fieldDefinitionsJson) }}</pre>
            } @else {
              <p class="note-templates__empty">No published version yet — the template is unusable until one is published.</p>
            }

            <form [formGroup]="publishForm" (ngSubmit)="publish(template.id)" class="note-templates__form">
              <label class="note-templates__field" for="note-template-fields">
                New Version Field Definitions (JSON array)
                <textarea
                  pTextarea
                  id="note-template-fields"
                  class="note-templates__textarea"
                  formControlName="fieldDefinitionsJson"
                  rows="10"
                  [placeholder]="fieldExample"
                ></textarea>
              </label>
              <p class="note-templates__hint">
                Supported field types: Text, Numeric, Date, Time, Dropdown (needs "options"), Checkbox, Radio (needs "options").
              </p>
              <div class="note-templates__form-actions">
                <gl-button [loading]="publishing()" [disabled]="publishForm.invalid" (pressed)="publish(template.id)">
                  Publish Version
                </gl-button>
              </div>
            </form>
          </section>
        }
      </div>
    </gl-app-shell-layout>
  `,
})
export class NoteTemplatesPage {
  private readonly templateService = inject(ClinicalNoteTemplateService);
  private readonly toastService = inject(ToastService);
  private readonly formBuilder = inject(FormBuilder);

  protected readonly noteTypes = CLINICAL_NOTE_TYPE_OPTIONS;
  protected readonly fieldExample = '[{"id": "chiefComplaint", "label": "Chief Complaint", "type": "Text", "required": true}]';
  protected readonly templates = signal<ClinicalNoteTemplate[]>([]);
  protected readonly selectedTemplate = signal<ClinicalNoteTemplate | null>(null);
  protected readonly activeVersion = signal<ClinicalNoteTemplateVersion | null>(null);
  protected readonly loading = signal(false);
  protected readonly loadingVersion = signal(false);
  protected readonly creating = signal(false);
  protected readonly publishing = signal(false);

  protected readonly createForm = this.formBuilder.nonNullable.group({
    name: ['', Validators.required],
    noteType: ['ProgressNote' as ClinicalNoteType, Validators.required],
    specialty: [''],
    department: [''],
    requiresCosignature: [false],
  });

  protected readonly publishForm = this.formBuilder.nonNullable.group({
    fieldDefinitionsJson: ['', Validators.required],
  });

  constructor() {
    this.load();
  }

  protected formatJson(json: string): string {
    try {
      return JSON.stringify(JSON.parse(json), null, 2);
    } catch {
      return json;
    }
  }

  protected select(template: ClinicalNoteTemplate): void {
    this.selectedTemplate.set(template);
    this.activeVersion.set(null);
    this.loadingVersion.set(true);

    this.templateService.getActiveVersion(template.id).subscribe({
      next: (version) => {
        this.activeVersion.set(version);
        this.loadingVersion.set(false);
      },
      error: () => {
        this.activeVersion.set(null);
        this.loadingVersion.set(false);
      },
    });
  }

  protected create(): void {
    if (this.createForm.invalid) {
      return;
    }

    const value = this.createForm.getRawValue();
    this.creating.set(true);

    this.templateService
      .create({
        name: value.name,
        noteType: value.noteType,
        requiresCosignature: value.requiresCosignature,
        specialty: value.specialty || null,
        department: value.department || null,
      })
      .subscribe({
        next: () => {
          this.toastService.success('Template created. Publish a version to make it usable.');
          this.creating.set(false);
          this.createForm.reset({ noteType: 'ProgressNote', requiresCosignature: false });
          this.load();
        },
        error: () => {
          this.toastService.error('Failed to create template.');
          this.creating.set(false);
        },
      });
  }

  protected publish(templateId: string): void {
    const json = this.publishForm.getRawValue().fieldDefinitionsJson;

    try {
      const parsed = JSON.parse(json);

      if (!Array.isArray(parsed)) {
        this.toastService.error('Field definitions must be a JSON array.');
        return;
      }
    } catch {
      this.toastService.error('Field definitions are not valid JSON.');
      return;
    }

    this.publishing.set(true);

    this.templateService.publishVersion(templateId, json).subscribe({
      next: () => {
        this.toastService.success('Version published.');
        this.publishing.set(false);
        this.publishForm.reset();
        const template = this.selectedTemplate();

        if (template) {
          this.select(template);
        }
      },
      error: () => {
        this.toastService.error('Failed to publish version.');
        this.publishing.set(false);
      },
    });
  }

  private load(): void {
    this.loading.set(true);

    this.templateService.list().subscribe({
      next: (templates) => {
        this.templates.set(templates);
        this.loading.set(false);
      },
      error: () => {
        this.toastService.error('Failed to load note templates.');
        this.loading.set(false);
      },
    });
  }
}
