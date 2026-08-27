import { ChangeDetectionStrategy, Component, Input, OnInit, computed, inject, signal } from '@angular/core';
import { SlicePipe } from '@angular/common';
import { FormBuilder, FormsModule, ReactiveFormsModule, Validators } from '@angular/forms';
import { SelectModule } from 'primeng/select';
import { InputTextModule } from 'primeng/inputtext';
import { TableModule } from 'primeng/table';
import { CheckboxModule } from 'primeng/checkbox';
import { RadioButtonModule } from 'primeng/radiobutton';
import { InputNumberModule } from 'primeng/inputnumber';
import { TextareaModule } from 'primeng/textarea';
import { AuthService, ButtonComponent, InputComponent, ToastService } from '@greenland/his-shared';
import {
  ClinicalNoteFieldDefinition,
  ClinicalNoteTemplate,
  SUPPORTED_FIELD_TYPES,
  SupportedFieldType,
} from '../../clinical-note-templates/clinical-note-template.models';
import { ClinicalNoteTemplateService } from '../../clinical-note-templates/clinical-note-template.service';
import {
  CLINICAL_NOTE_TYPE_OPTIONS,
  ClinicalNote,
  ClinicalNoteAmendmentType,
  ClinicalNoteSummary,
  ClinicalNoteType,
} from '../../clinical-notes/clinical-note.models';
import { ClinicalNoteService } from '../../clinical-notes/clinical-note.service';
import { Encounter } from '../../encounters/encounter.models';
import { EncounterService } from '../../encounters/encounter.service';

/**
 * v1 dynamic form renderer only understands the simple scalar field types (spec §24's control
 * list also includes CodedConcept/DiagnosisSearch/BodyLocation/Medication/LaboratoryObservation/
 * RepeatingSection/CalculatedValue/Signature). Fields of those unsupported types are listed for
 * the clinician to capture in the free-text NoteText instead, rather than faking a control for
 * them -- same honesty policy as Phase 4's internal-organ dropdown fallback.
 */
function isSupportedFieldType(type: string): type is SupportedFieldType {
  return (SUPPORTED_FIELD_TYPES as string[]).includes(type);
}

@Component({
  selector: 'his-emr-clinical-notes-tab',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [
    ReactiveFormsModule,
    FormsModule,
    ButtonComponent,
    InputComponent,
    SlicePipe,
    SelectModule,
    TableModule,
    CheckboxModule,
    RadioButtonModule,
    InputNumberModule,
    TextareaModule,
    InputTextModule,
  ],
  template: `
    <div class="clinical-notes-tab">
      <section class="clinical-notes-tab__form">
        <h2>New Clinical Note</h2>
        @if (encounters().length === 0) {
          <p class="clinical-notes-tab__empty">Open an encounter first before authoring a clinical note.</p>
        } @else {
          <form [formGroup]="draftForm" (ngSubmit)="createDraft()">
            <label class="clinical-notes-tab__field" for="clinical-notes-tab-encounter">
              Encounter
              <p-select
                inputId="clinical-notes-tab-encounter"
                formControlName="encounterId"
                [options]="encounterOptions()"
                optionLabel="label"
                optionValue="value"
                placeholder="Select encounter..."
              />
            </label>

            <label class="clinical-notes-tab__field" for="clinical-notes-tab-note-type">
              Note Type
              <p-select
                inputId="clinical-notes-tab-note-type"
                formControlName="noteType"
                [options]="noteTypeOptions"
                (onChange)="onNoteTypeChange($event.value)"
              />
            </label>

            <label class="clinical-notes-tab__field" for="clinical-notes-tab-template">
              Template
              <p-select
                inputId="clinical-notes-tab-template"
                formControlName="templateId"
                [options]="templateOptions()"
                optionLabel="label"
                optionValue="value"
                placeholder="Free-text (no template)"
                (onChange)="onTemplateChange($event.value)"
              />
            </label>

            <gl-input label="Title" formControlName="title" />

            <label class="clinical-notes-tab__field">
              Note Text
              <textarea pTextarea formControlName="noteText" rows="6"></textarea>
            </label>

            @if (supportedFields().length > 0 || unsupportedFields().length > 0) {
              <fieldset class="clinical-notes-tab__structured">
                <legend>Structured Fields</legend>
                @for (field of supportedFields(); track field.id) {
                  @switch (field.type) {
                    @case ('Checkbox') {
                      <label class="clinical-notes-tab__field clinical-notes-tab__field--inline" [for]="field.id">
                        <p-checkbox
                          [inputId]="field.id"
                          [binary]="true"
                          [ngModel]="dynamicAnswers()[field.id] === 'true'"
                          [ngModelOptions]="{ standalone: true }"
                          (ngModelChange)="setAnswer(field.id, $event ? 'true' : 'false')"
                        />
                        {{ field.label }}
                      </label>
                    }
                    @case ('Dropdown') {
                      <label class="clinical-notes-tab__field" [for]="field.id">
                        {{ field.label }}
                        <p-select
                          [inputId]="field.id"
                          [options]="field.options ?? []"
                          [ngModel]="dynamicAnswers()[field.id] ?? null"
                          [ngModelOptions]="{ standalone: true }"
                          (ngModelChange)="setAnswer(field.id, $event)"
                          placeholder="Select..."
                        />
                      </label>
                    }
                    @case ('Radio') {
                      <fieldset class="clinical-notes-tab__field">
                        <legend>{{ field.label }}</legend>
                        @for (option of field.options ?? []; track option) {
                          <label class="clinical-notes-tab__radio-option" [for]="field.id + '-' + option">
                            <p-radiobutton
                              [inputId]="field.id + '-' + option"
                              [name]="field.id"
                              [value]="option"
                              [ngModel]="dynamicAnswers()[field.id] ?? null"
                              [ngModelOptions]="{ standalone: true }"
                              (ngModelChange)="setAnswer(field.id, option)"
                            />
                            {{ option }}
                          </label>
                        }
                      </fieldset>
                    }
                    @case ('Numeric') {
                      <label class="clinical-notes-tab__field" [for]="field.id">
                        {{ field.label }}
                        <p-inputnumber
                          [inputId]="field.id"
                          [ngModel]="numericAnswer(field.id)"
                          [ngModelOptions]="{ standalone: true }"
                          (ngModelChange)="setNumericAnswer(field.id, $event)"
                        />
                      </label>
                    }
                    @case ('Date') {
                      <label class="clinical-notes-tab__field">
                        {{ field.label }}
                        <input pInputText type="date" [value]="dynamicAnswers()[field.id] ?? ''" (input)="setAnswer(field.id, $any($event.target).value)" />
                      </label>
                    }
                    @case ('Time') {
                      <label class="clinical-notes-tab__field">
                        {{ field.label }}
                        <input pInputText type="time" [value]="dynamicAnswers()[field.id] ?? ''" (input)="setAnswer(field.id, $any($event.target).value)" />
                      </label>
                    }
                    @default {
                      <gl-input
                        [label]="field.label"
                        [ngModel]="dynamicAnswers()[field.id] ?? ''"
                        [ngModelOptions]="{ standalone: true }"
                        (ngModelChange)="setAnswer(field.id, $event)"
                      />
                    }
                  }
                }
                @if (unsupportedFields().length > 0) {
                  <p class="clinical-notes-tab__gap-notice">
                    This template also defines field(s) not supported by this form yet:
                    {{ unsupportedFieldLabels() }}. Capture them in the Note Text above.
                  </p>
                }
              </fieldset>
            }

            <gl-button [loading]="creating()" [disabled]="draftForm.invalid" (pressed)="createDraft()">Save Draft</gl-button>
          </form>
        }
      </section>

      <section>
        <h2>Clinical Notes</h2>
        @if (loading()) {
          <p>Loading...</p>
        } @else if (notes().length === 0) {
          <p class="clinical-notes-tab__empty">No clinical notes recorded.</p>
        } @else {
          <p-table [value]="notes()">
            <ng-template #header>
              <tr><th>Date</th><th>Type</th><th>Title</th><th>Status</th><th>Actions</th></tr>
            </ng-template>
            <ng-template #body let-note>
              <tr>
                <td>{{ note.authoredAt | slice: 0 : 10 }}</td>
                <td>{{ note.noteType }}</td>
                <td>{{ note.title }}</td>
                <td>{{ note.status }}</td>
                <td><gl-button variant="secondary" (pressed)="viewNote(note.id)">View</gl-button></td>
              </tr>
            </ng-template>
          </p-table>
          @if (hasMore()) {
            <gl-button variant="secondary" [loading]="loading()" (pressed)="loadMore()">Load more</gl-button>
          }
        }
      </section>

      @if (selectedNote(); as note) {
        <section class="clinical-notes-tab__detail">
          <h2>{{ note.title }}</h2>
          <p class="clinical-notes-tab__detail-meta">{{ note.noteType }} — {{ note.status }} — authored {{ note.authoredAt | slice: 0 : 10 }}</p>

          @if (editingDraft()) {
            <form [formGroup]="editForm" (ngSubmit)="saveDraftEdit(note.id)">
              <gl-input label="Title" formControlName="title" />
              <label class="clinical-notes-tab__field">
                Note Text
                <textarea pTextarea formControlName="noteText" rows="6"></textarea>
              </label>
              <gl-button [loading]="savingEdit()" [disabled]="editForm.invalid" (pressed)="saveDraftEdit(note.id)">Save</gl-button>
              <gl-button variant="secondary" (pressed)="editingDraft.set(false)">Cancel</gl-button>
            </form>
          } @else {
            <p class="clinical-notes-tab__note-text">{{ note.noteText }}</p>
          }

          @if (note.enteredInErrorReason) {
            <p class="clinical-notes-tab__error-notice">Entered in error: {{ note.enteredInErrorReason }}</p>
          }

          @if (note.amendments.length > 0) {
            <h3>Amendments</h3>
            <ul class="clinical-notes-tab__amendments">
              @for (amendment of note.amendments; track amendment.id) {
                <li>
                  <strong>{{ amendment.amendmentType }}</strong> ({{ amendment.amendedAt | slice: 0 : 10 }}): {{ amendment.amendedText }}
                  <em>— {{ amendment.reason }}</em>
                </li>
              }
            </ul>
          }

          <div class="clinical-notes-tab__actions">
            @if (note.status === 'Draft' && !editingDraft()) {
              <gl-button variant="secondary" (pressed)="startEditDraft(note)">Edit</gl-button>
              <gl-button [loading]="transitioning()" (pressed)="complete(note.id)">Complete</gl-button>
            }
            @if (note.status === 'Completed' && canSign()) {
              <gl-button [loading]="transitioning()" (pressed)="sign(note.id)">Sign</gl-button>
            }
            @if (note.status === 'Signed' && canSign()) {
              <gl-button [loading]="transitioning()" (pressed)="cosign(note.id)">Cosign</gl-button>
            }
            @if (isFinalized(note.status)) {
              <gl-button variant="secondary" (pressed)="openAmendForm()">Amend</gl-button>
            }
            @if (note.status !== 'EnteredInError' && canSign()) {
              <gl-button variant="secondary" (pressed)="openEnteredInErrorForm()">Mark Entered in Error</gl-button>
            }
          </div>

          @if (amendingNote()) {
            <form class="clinical-notes-tab__inline-form" [formGroup]="amendForm" (ngSubmit)="submitAmend(note.id)">
              <h3>Amend Note</h3>
              <label class="clinical-notes-tab__field" for="clinical-notes-tab-amendment-type">
                Amendment Type
                <p-select inputId="clinical-notes-tab-amendment-type" formControlName="amendmentType" [options]="amendmentTypeOptions" />
              </label>
              <gl-input label="Amended Text" formControlName="amendedText" />
              <gl-input label="Reason" formControlName="reason" />
              <gl-button [loading]="transitioning()" [disabled]="amendForm.invalid" (pressed)="submitAmend(note.id)">Submit</gl-button>
              <gl-button variant="secondary" (pressed)="amendingNote.set(false)">Cancel</gl-button>
            </form>
          }

          @if (markingEnteredInError()) {
            <form class="clinical-notes-tab__inline-form" [formGroup]="enteredInErrorForm" (ngSubmit)="submitEnteredInError(note.id)">
              <h3>Mark Entered in Error</h3>
              <gl-input label="Reason" formControlName="reason" />
              <gl-button [loading]="transitioning()" [disabled]="enteredInErrorForm.invalid" (pressed)="submitEnteredInError(note.id)">
                Submit
              </gl-button>
              <gl-button variant="secondary" (pressed)="markingEnteredInError.set(false)">Cancel</gl-button>
            </form>
          }
        </section>
      }
    </div>
  `,
})
export class ClinicalNotesTabComponent implements OnInit {
  @Input({ required: true }) patientId!: string;

  private readonly clinicalNoteService = inject(ClinicalNoteService);
  private readonly templateService = inject(ClinicalNoteTemplateService);
  private readonly encounterService = inject(EncounterService);
  private readonly authService = inject(AuthService);
  private readonly toastService = inject(ToastService);
  private readonly formBuilder = inject(FormBuilder);

  protected readonly notes = signal<ClinicalNoteSummary[]>([]);
  protected readonly encounters = signal<Encounter[]>([]);
  protected readonly templates = signal<ClinicalNoteTemplate[]>([]);
  protected readonly loading = signal(false);
  protected readonly creating = signal(false);
  protected readonly transitioning = signal(false);
  protected readonly savingEdit = signal(false);
  protected readonly hasMore = signal(false);

  protected readonly selectedNote = signal<ClinicalNote | null>(null);
  protected readonly editingDraft = signal(false);
  protected readonly amendingNote = signal(false);
  protected readonly markingEnteredInError = signal(false);

  protected readonly fieldDefinitions = signal<ClinicalNoteFieldDefinition[]>([]);
  protected readonly selectedTemplateVersionId = signal<string | null>(null);
  protected readonly dynamicAnswers = signal<Record<string, string | undefined>>({});
  protected readonly supportedFields = computed(() => this.fieldDefinitions().filter((f) => isSupportedFieldType(f.type)));
  protected readonly unsupportedFields = computed(() => this.fieldDefinitions().filter((f) => !isSupportedFieldType(f.type)));
  protected readonly unsupportedFieldLabels = computed(() => this.unsupportedFields().map((f) => `${f.label} (${f.type})`).join(', '));

  protected readonly canSign = computed(() => this.authService.currentUser()?.permissions.includes('emr:clinical-notes:sign') ?? false);

  protected readonly noteTypeOptions = CLINICAL_NOTE_TYPE_OPTIONS;
  protected readonly amendmentTypeOptions: ClinicalNoteAmendmentType[] = ['Addendum', 'Correction'];

  protected readonly encounterOptions = computed(() =>
    this.encounters().map((encounter) => ({ label: `${encounter.startedAt.slice(0, 10)} — ${encounter.reason}`, value: encounter.id })),
  );
  protected readonly templateOptions = computed(() => this.templates().map((template) => ({ label: template.name, value: template.id })));

  private nextCursor: string | null = null;

  protected readonly draftForm = this.formBuilder.nonNullable.group({
    encounterId: [null as string | null, Validators.required],
    noteType: ['ProgressNote' as ClinicalNoteType, Validators.required],
    templateId: [null as string | null],
    title: ['', Validators.required],
    noteText: ['', Validators.required],
  });

  protected readonly editForm = this.formBuilder.nonNullable.group({
    title: ['', Validators.required],
    noteText: ['', Validators.required],
  });

  protected readonly amendForm = this.formBuilder.nonNullable.group({
    amendmentType: ['Addendum' as ClinicalNoteAmendmentType, Validators.required],
    amendedText: ['', Validators.required],
    reason: ['', Validators.required],
  });

  protected readonly enteredInErrorForm = this.formBuilder.nonNullable.group({
    reason: ['', Validators.required],
  });

  ngOnInit(): void {
    this.load(true);
    this.loadTemplatesForNoteType(this.draftForm.controls.noteType.value);

    this.encounterService.listForPatient(this.patientId, null, 50).subscribe((page) => {
      this.encounters.set([...page.items]);
    });
  }

  protected loadMore(): void {
    this.load(false);
  }

  protected onNoteTypeChange(noteType: ClinicalNoteType): void {
    this.draftForm.controls.templateId.setValue(null);
    this.fieldDefinitions.set([]);
    this.dynamicAnswers.set({});
    this.loadTemplatesForNoteType(noteType);
  }

  protected onTemplateChange(templateId: string | null): void {
    this.dynamicAnswers.set({});
    this.selectedTemplateVersionId.set(null);

    if (!templateId) {
      this.fieldDefinitions.set([]);
      return;
    }

    this.templateService.getActiveVersion(templateId).subscribe({
      next: (version) => {
        this.selectedTemplateVersionId.set(version.id);
        try {
          const parsed = JSON.parse(version.fieldDefinitionsJson) as ClinicalNoteFieldDefinition[];
          this.fieldDefinitions.set(Array.isArray(parsed) ? parsed : []);
        } catch {
          this.fieldDefinitions.set([]);
        }
      },
      error: () => {
        this.toastService.error('This template has no published version.');
        this.fieldDefinitions.set([]);
      },
    });
  }

  protected setAnswer(fieldId: string, value: string): void {
    this.dynamicAnswers.update((current) => ({ ...current, [fieldId]: value }));
  }

  protected numericAnswer(fieldId: string): number | null {
    const value = this.dynamicAnswers()[fieldId];
    return value ? Number(value) : null;
  }

  protected setNumericAnswer(fieldId: string, value: number | null): void {
    this.setAnswer(fieldId, value === null ? '' : `${value}`);
  }

  protected createDraft(): void {
    if (this.draftForm.invalid) {
      return;
    }

    const value = this.draftForm.getRawValue();

    if (!value.encounterId) {
      return;
    }

    this.creating.set(true);

    const structuredDataJson = this.supportedFields().length > 0 ? JSON.stringify(this.dynamicAnswers()) : null;

    this.clinicalNoteService
      .createDraft({
        patientId: this.patientId,
        encounterId: value.encounterId,
        noteType: value.noteType,
        title: value.title,
        noteText: value.noteText,
        templateVersionId: this.selectedTemplateVersionId(),
        structuredDataJson,
      })
      .subscribe({
        next: () => {
          this.toastService.success('Draft note saved.');
          this.draftForm.reset({ encounterId: null, noteType: 'ProgressNote', templateId: null, title: '', noteText: '' });
          this.fieldDefinitions.set([]);
          this.dynamicAnswers.set({});
          this.selectedTemplateVersionId.set(null);
          this.creating.set(false);
          this.load(true);
        },
        error: () => {
          this.toastService.error('Failed to save draft note.');
          this.creating.set(false);
        },
      });
  }

  protected viewNote(id: string): void {
    this.editingDraft.set(false);
    this.amendingNote.set(false);
    this.markingEnteredInError.set(false);

    this.clinicalNoteService.getById(id).subscribe({
      next: (note) => this.selectedNote.set(note),
      error: () => this.toastService.error('Failed to load clinical note.'),
    });
  }

  protected startEditDraft(note: ClinicalNote): void {
    this.editForm.setValue({ title: note.title, noteText: note.noteText });
    this.editingDraft.set(true);
  }

  protected saveDraftEdit(id: string): void {
    if (this.editForm.invalid) {
      return;
    }

    const value = this.editForm.getRawValue();
    this.savingEdit.set(true);

    this.clinicalNoteService
      .updateDraft({ id, title: value.title, noteText: value.noteText, structuredDataJson: this.selectedNote()?.structuredDataJson ?? null })
      .subscribe({
        next: () => {
          this.toastService.success('Draft updated.');
          this.savingEdit.set(false);
          this.editingDraft.set(false);
          this.viewNote(id);
          this.load(true);
        },
        error: () => {
          this.toastService.error('Failed to update draft.');
          this.savingEdit.set(false);
        },
      });
  }

  protected complete(id: string): void {
    this.transitioning.set(true);

    this.clinicalNoteService.complete(id).subscribe({
      next: () => {
        this.toastService.success('Note completed.');
        this.transitioning.set(false);
        this.viewNote(id);
        this.load(true);
      },
      error: () => {
        this.toastService.error('Failed to complete note.');
        this.transitioning.set(false);
      },
    });
  }

  protected sign(id: string): void {
    this.transitioning.set(true);

    this.clinicalNoteService.sign(id).subscribe({
      next: () => {
        this.toastService.success('Note signed.');
        this.transitioning.set(false);
        this.viewNote(id);
        this.load(true);
      },
      error: () => {
        this.toastService.error('Failed to sign note.');
        this.transitioning.set(false);
      },
    });
  }

  protected cosign(id: string): void {
    this.transitioning.set(true);

    this.clinicalNoteService.cosign(id).subscribe({
      next: () => {
        this.toastService.success('Note cosigned.');
        this.transitioning.set(false);
        this.viewNote(id);
        this.load(true);
      },
      error: () => {
        this.toastService.error('Failed to cosign note.');
        this.transitioning.set(false);
      },
    });
  }

  protected openAmendForm(): void {
    this.amendForm.reset({ amendmentType: 'Addendum', amendedText: '', reason: '' });
    this.amendingNote.set(true);
    this.markingEnteredInError.set(false);
  }

  protected submitAmend(id: string): void {
    if (this.amendForm.invalid) {
      return;
    }

    const value = this.amendForm.getRawValue();
    this.transitioning.set(true);

    this.clinicalNoteService.amend(id, value).subscribe({
      next: () => {
        this.toastService.success('Amendment recorded.');
        this.transitioning.set(false);
        this.amendingNote.set(false);
        this.viewNote(id);
        this.load(true);
      },
      error: () => {
        this.toastService.error('Failed to record amendment.');
        this.transitioning.set(false);
      },
    });
  }

  protected openEnteredInErrorForm(): void {
    this.enteredInErrorForm.reset({ reason: '' });
    this.markingEnteredInError.set(true);
    this.amendingNote.set(false);
  }

  protected submitEnteredInError(id: string): void {
    if (this.enteredInErrorForm.invalid) {
      return;
    }

    const reason = this.enteredInErrorForm.getRawValue().reason;
    this.transitioning.set(true);

    this.clinicalNoteService.markEnteredInError(id, reason).subscribe({
      next: () => {
        this.toastService.success('Note marked entered in error.');
        this.transitioning.set(false);
        this.markingEnteredInError.set(false);
        this.viewNote(id);
        this.load(true);
      },
      error: () => {
        this.toastService.error('Failed to mark note entered in error.');
        this.transitioning.set(false);
      },
    });
  }

  protected isFinalized(status: ClinicalNote['status']): boolean {
    return status === 'Signed' || status === 'Cosigned' || status === 'Amended' || status === 'Corrected';
  }

  private loadTemplatesForNoteType(noteType: ClinicalNoteType): void {
    this.templateService.list(noteType).subscribe((templates) => this.templates.set(templates));
  }

  private load(reset: boolean): void {
    if (reset) {
      this.nextCursor = null;
      this.notes.set([]);
    }

    this.loading.set(true);

    this.clinicalNoteService.listForPatient(this.patientId, this.nextCursor).subscribe({
      next: (page) => {
        this.notes.update((current) => [...current, ...page.items]);
        this.nextCursor = page.nextCursor;
        this.hasMore.set(page.hasMore);
        this.loading.set(false);
      },
      error: () => {
        this.toastService.error('Failed to load clinical notes.');
        this.loading.set(false);
      },
    });
  }
}
