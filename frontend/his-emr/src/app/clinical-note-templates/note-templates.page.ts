import { TranslatePipe, TranslateService } from '@ngx-translate/core';
import { ChangeDetectionStrategy, Component, inject, signal } from '@angular/core';
import { FormBuilder, FormsModule, ReactiveFormsModule, Validators } from '@angular/forms';
import { InputTextModule } from 'primeng/inputtext';
import { AppShellLayoutComponent, ButtonComponent, InputComponent, ToastService } from '@greenland/his-shared';
import { CheckboxModule } from 'primeng/checkbox';
import { SelectModule } from 'primeng/select';
import { TableModule } from 'primeng/table';
import { TagModule } from 'primeng/tag';
import { EmrNavComponent } from '../shared/emr-nav.component';
import { CLINICAL_NOTE_TYPE_OPTIONS, ClinicalNoteType } from '../clinical-notes/clinical-note.models';
import {
  ClinicalNoteFieldDefinition,
  ClinicalNoteTemplate,
  ClinicalNoteTemplateVersion,
  SUPPORTED_FIELD_TYPES,
} from './clinical-note-template.models';
import { ClinicalNoteTemplateService } from './clinical-note-template.service';
import { ClinicalLookupComponent } from '../clinical-reference/clinical-lookup.component';
import { ClinicalLookupItem, ClinicalLookupSource } from '../clinical-reference/clinical-reference.service';
import { EmrEnumPipe } from '../shared/enum-label';
import { EmrWhenPipe } from '../shared/local-time';

interface DesignerField {
  id: string;
  label: string;
  type: string;
  required: boolean;
  optionsText: string;
}

/**
 * Admin catalog for clinical note templates, with the field DESIGNER (spec §24): fields are
 * composed as rows — label, type, required, choices — never as hand-typed JSON. The designer
 * emits exactly the schema the Clinical Notes tab renders; publishing creates a new immutable
 * version, and notes already written keep the version they were authored under.
 */
@Component({
  selector: 'his-emr-note-templates-page',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [EmrWhenPipe, EmrEnumPipe, TranslatePipe, 
    ClinicalLookupComponent,
    AppShellLayoutComponent,
    ButtonComponent,
    InputComponent,
    ReactiveFormsModule,
    FormsModule,
    InputTextModule,
    CheckboxModule,
    SelectModule,
    TableModule,
    TagModule,
    EmrNavComponent,
  ],
  template: `
    <gl-app-shell-layout>
      <div gl-sidebar-nav>
        <his-emr-nav />
      </div>

      <div class="note-templates">
        <header class="note-templates__header">
          <h1>{{ 'emr.s.noteTemplates' | translate }}</h1>
        </header>

        <div class="note-templates__grid">
          <section class="note-templates__card">
            <h2 class="note-templates__card-title">{{ 'emr.s.newTemplate' | translate }}</h2>

            <form [formGroup]="createForm" (ngSubmit)="create()" class="note-templates__form">
              <gl-input [label]="'emr.s.name' | translate" formControlName="name" [required]="true" [placeholder]="'emr.s.templateNamePlaceholder' | translate" />

              <label class="note-templates__field" for="note-template-type">
                {{ 'emr.s.noteType' | translate }}
                <p-select inputId="note-template-type" formControlName="noteType" [options]="noteTypes" fluid>
                  <ng-template #item let-option>{{ option | emrEnum }}</ng-template>
                  <ng-template #selectedItem let-option>{{ option | emrEnum }}</ng-template>
                </p-select>
              </label>

              <!-- Specialty and department come from their catalogs (structured-data policy §1). -->
              <his-emr-clinical-lookup [source]="specialtySource" [label]="'emr.s.specialty' | translate"
                [item]="specialtyItem()" (itemChange)="specialtyItem.set($event)" />
              <his-emr-clinical-lookup [source]="departmentSource" [label]="'emr.s.department' | translate"
                [item]="departmentItem()" (itemChange)="departmentItem.set($event)" />

              <label class="note-templates__field note-templates__field--inline" for="note-template-cosign">
                <p-checkbox inputId="note-template-cosign" [binary]="true" formControlName="requiresCosignature" />
                {{ 'emr.s.requiresCoSignature' | translate }}
              </label>

              <div class="note-templates__form-actions">
                <gl-button [loading]="creating()" [disabled]="createForm.invalid" (pressed)="create()">{{ 'emr.s.createTemplate' | translate }}</gl-button>
              </div>
            </form>
          </section>

          <section class="note-templates__card">
            <h2 class="note-templates__card-title">{{ 'emr.s.templates' | translate }}</h2>

            <p-table [value]="templates()" [loading]="loading()" [rowHover]="true">
              <ng-template #header>
                <tr>
                  <th>{{ 'emr.s.name' | translate }}</th>
                  <th>{{ 'emr.s.type' | translate }}</th>
                  <th>{{ 'emr.s.specialty' | translate }}</th>
                  <th>{{ 'emr.s.cosign' | translate }}</th>
                  <th>{{ 'emr.s.status' | translate }}</th>
                </tr>
              </ng-template>
              <ng-template #body let-template>
                <tr (click)="select(template)" class="note-templates__row">
                  <td>{{ template.name }}</td>
                  <td>{{ template.noteType | emrEnum }}</td>
                  <td>{{ template.specialty ?? '—' }}</td>
                  <td>{{ template.requiresCosignature ? ('emr.s.yes' | translate) : ('emr.s.no' | translate) }}</td>
                  <td><p-tag [severity]="template.isActive ? 'success' : 'secondary'" [value]="template.isActive ? ('emr.s.active' | translate) : ('emr.s.inactive' | translate)" /></td>
                </tr>
              </ng-template>
              <ng-template #emptymessage>
                <tr><td colspan="5" class="note-templates__empty">{{ 'emr.s.noNoteTemplatesYet' | translate }}</td></tr>
              </ng-template>
            </p-table>
          </section>
        </div>

        @if (selectedTemplate(); as template) {
          <section class="note-templates__card">
            <h2 class="note-templates__card-title">{{ 'emr.s.templateVersionsHeading' | translate: { name: template.name } }}</h2>

            @if (loadingVersion()) {
              <p class="note-templates__empty">{{ 'emr.s.loadingActiveVersion' | translate }}</p>
            } @else if (activeVersion(); as version) {
              <p class="note-templates__hint">
                {{ 'emr.s.activeVersionPublished' | translate: { version: version.versionNumber, date: (version.publishedAt | emrWhen: 'date') } }}
              </p>
              <pre class="note-templates__json">{{ formatJson(version.fieldDefinitionsJson) }}</pre>
            } @else {
              <p class="note-templates__empty">{{ 'emr.s.noPublishedVersionYetTheTemplateIsUnusableUn' | translate }}</p>
            }

            <div class="note-templates__designer">
              <div class="note-templates__designer-head">
                <h3>{{ 'emr.s.designTheNextVersion' | translate }}</h3>
                @if (activeVersion()) {
                  <gl-button variant="secondary" (pressed)="loadFromActive()">{{ 'emr.s.startFromTheActiveVersion' | translate }}</gl-button>
                }
                <gl-button variant="secondary" (pressed)="addField()">{{ 'emr.s.addField' | translate }}</gl-button>
              </div>

              @if (designerFields().length === 0) {
                <p class="note-templates__empty">
                  {{ 'emr.s.noFieldsYetAddFieldsOrStartFromTheActiveVers' | translate }}
                </p>
              }

              @for (field of designerFields(); track $index; let index = $index) {
                <div class="note-templates__designer-row">
                  <span class="note-templates__designer-order">{{ index + 1 }}</span>

                  <label class="note-templates__field">
                    {{ 'emr.s.label' | translate }}
                    <input
                      pInputText
                      [value]="field.label"
                      (input)="patchField(index, { label: $any($event.target).value })"
                      [placeholder]="'emr.s.fieldLabelPlaceholder' | translate"
                    />
                  </label>

                  <label class="note-templates__field" [for]="'designer-type-' + index">
                    {{ 'emr.s.type' | translate }}
                    <p-select
                      [inputId]="'designer-type-' + index"
                      [options]="fieldTypes"
                      [ngModel]="field.type"
                      [ngModelOptions]="{ standalone: true }"
                      (ngModelChange)="patchField(index, { type: $event })">
                      <ng-template #item let-option>{{ option | emrEnum }}</ng-template>
                      <ng-template #selectedItem let-option>{{ option | emrEnum }}</ng-template>
                    </p-select>
                  </label>

                  @if (needsOptions(field.type)) {
                    <label class="note-templates__field note-templates__field--options">
                      {{ 'emr.s.choicesCommaSeparated' | translate }}
                      <input
                        pInputText
                        [value]="field.optionsText"
                        (input)="patchField(index, { optionsText: $any($event.target).value })"
                        [placeholder]="'emr.s.choicesPlaceholder' | translate"
                      />
                    </label>
                  }

                  <label class="note-templates__field note-templates__field--inline" [for]="'designer-required-' + index">
                    <p-checkbox
                      [inputId]="'designer-required-' + index"
                      [binary]="true"
                      [ngModel]="field.required"
                      [ngModelOptions]="{ standalone: true }"
                      (ngModelChange)="patchField(index, { required: $event })"
                    />
                    {{ 'emr.s.required' | translate }}
                  </label>

                  <div class="note-templates__designer-actions">
                    <gl-button variant="secondary" [disabled]="index === 0" (pressed)="moveField(index, -1)">↑</gl-button>
                    <gl-button variant="secondary" [disabled]="index === designerFields().length - 1" (pressed)="moveField(index, 1)">↓</gl-button>
                    <gl-button variant="secondary" (pressed)="removeField(index)">{{ 'emr.s.remove' | translate }}</gl-button>
                  </div>
                </div>
              }

              @if (designerError(); as error) {
                <p class="note-templates__designer-error">{{ error }}</p>
              }

              <div class="note-templates__form-actions">
                <gl-button [loading]="publishing()" [disabled]="designerFields().length === 0" (pressed)="publish(template.id)">
                  {{ 'emr.s.publishVersionNumber' | translate: { version: (activeVersion()?.versionNumber ?? 0) + 1 } }}
                </gl-button>
              </div>
            </div>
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
  private readonly translate = inject(TranslateService);

  protected readonly noteTypes = CLINICAL_NOTE_TYPE_OPTIONS;
  protected readonly fieldTypes = SUPPORTED_FIELD_TYPES;
  protected readonly templates = signal<ClinicalNoteTemplate[]>([]);
  protected readonly specialtySource: ClinicalLookupSource = { kind: 'catalog', catalog: 'specialty' };
  protected readonly departmentSource: ClinicalLookupSource = { kind: 'catalog', catalog: 'department' };
  protected readonly specialtyItem = signal<ClinicalLookupItem | null>(null);
  protected readonly departmentItem = signal<ClinicalLookupItem | null>(null);
  protected readonly designerFields = signal<DesignerField[]>([]);
  protected readonly designerError = signal<string | null>(null);
  protected readonly selectedTemplate = signal<ClinicalNoteTemplate | null>(null);
  protected readonly activeVersion = signal<ClinicalNoteTemplateVersion | null>(null);
  protected readonly loading = signal(false);
  protected readonly loadingVersion = signal(false);
  protected readonly creating = signal(false);
  protected readonly publishing = signal(false);

  protected readonly createForm = this.formBuilder.nonNullable.group({
    name: ['', Validators.required],
    noteType: ['ProgressNote' as ClinicalNoteType, Validators.required],
    requiresCosignature: [false],
  });

  constructor() {
    this.load();
  }

  protected needsOptions(type: string): boolean {
    return type === 'Dropdown' || type === 'Radio';
  }

  protected addField(): void {
    this.designerFields.update((fields) => [...fields, { id: '', label: '', type: 'Text', required: false, optionsText: '' }]);
  }

  protected removeField(index: number): void {
    this.designerFields.update((fields) => fields.filter((_, i) => i !== index));
  }

  protected moveField(index: number, delta: number): void {
    this.designerFields.update((fields) => {
      const next = [...fields];
      const [moved] = next.splice(index, 1);
      next.splice(index + delta, 0, moved);
      return next;
    });
  }

  protected patchField(index: number, patch: Partial<DesignerField>): void {
    this.designerFields.update((fields) => fields.map((field, i) => (i === index ? { ...field, ...patch } : field)));
  }

  protected loadFromActive(): void {
    const version = this.activeVersion();

    if (!version) {
      return;
    }

    try {
      const parsed = JSON.parse(version.fieldDefinitionsJson) as ClinicalNoteFieldDefinition[];

      this.designerFields.set(
        (Array.isArray(parsed) ? parsed : []).map((field) => ({
          id: field.id,
          label: field.label,
          type: field.type,
          required: field.required,
          optionsText: (field.options ?? []).join(', '),
        })),
      );
      this.designerError.set(null);
    } catch {
      this.toastService.error(this.translate.instant('emr.s.theActiveVersionCouldNotBeParsed'));
    }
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
    this.designerFields.set([]);
    this.designerError.set(null);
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
        specialty: null,
        department: null,
        specialtyItemId: this.specialtyItem()?.id ?? null,
        departmentItemId: this.departmentItem()?.id ?? null,
      })
      .subscribe({
        next: () => {
          this.toastService.success(this.translate.instant('emr.s.templateCreatedPublishAVersion'));
          this.creating.set(false);
          this.createForm.reset({ noteType: 'ProgressNote', requiresCosignature: false });
          this.specialtyItem.set(null);
          this.departmentItem.set(null);
          this.load();
        },
        error: () => {
          this.toastService.error(this.translate.instant('emr.s.failedToCreateTemplate'));
          this.creating.set(false);
        },
      });
  }

  protected publish(templateId: string): void {
    const schema = this.buildSchema();

    if (schema === null) {
      return;
    }

    this.publishing.set(true);

    this.templateService.publishVersion(templateId, JSON.stringify(schema)).subscribe({
      next: () => {
        this.toastService.success(this.translate.instant('emr.s.versionPublishedUsedImmediately'));
        this.publishing.set(false);
        const template = this.selectedTemplate();

        if (template) {
          this.select(template);
        }
      },
      error: () => {
        this.toastService.error(this.translate.instant('emr.s.failedToPublishTheVersion'));
        this.publishing.set(false);
      },
    });
  }

  /** Turns designer rows into the schema the notes tab consumes; returns null (with the reason shown) if a row is incomplete. */
  private buildSchema(): ClinicalNoteFieldDefinition[] | null {
    const fields = this.designerFields();
    const usedIds = new Set<string>();
    const schema: ClinicalNoteFieldDefinition[] = [];

    for (const [index, field] of fields.entries()) {
      const label = field.label.trim();

      if (!label) {
        this.designerError.set(this.translate.instant('emr.s.fieldNeedsALabel', { number: index + 1 }));
        return null;
      }

      let id = field.id || this.deriveId(label);

      while (usedIds.has(id)) {
        id = `${id}2`;
      }

      usedIds.add(id);

      const options = field.optionsText
        .split(',')
        .map((option) => option.trim())
        .filter(Boolean);

      if (this.needsOptions(field.type) && options.length < 2) {
        this.designerError.set(this.translate.instant('emr.s.fieldNeedsAtLeastTwoChoices', { label, type: field.type }));
        return null;
      }

      schema.push({
        id,
        label,
        type: field.type,
        required: field.required,
        ...(this.needsOptions(field.type) ? { options } : {}),
      });
    }

    this.designerError.set(null);
    return schema;
  }

  private deriveId(label: string): string {
    const words = label
      .replace(/[^\p{L}\p{N} ]/gu, '')
      .split(/\s+/)
      .filter(Boolean);

    const id = words
      .map((word, i) => (i === 0 ? word.toLowerCase() : word[0].toUpperCase() + word.slice(1).toLowerCase()))
      .join('');

    return id || 'field';
  }

  private load(): void {
    this.loading.set(true);

    this.templateService.list().subscribe({
      next: (templates) => {
        this.templates.set(templates);
        this.loading.set(false);
      },
      error: () => {
        this.toastService.error(this.translate.instant('emr.s.failedToLoadNoteTemplates'));
        this.loading.set(false);
      },
    });
  }
}
