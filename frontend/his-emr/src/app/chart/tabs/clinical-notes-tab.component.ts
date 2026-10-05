import { TranslatePipe, TranslateService } from '@ngx-translate/core';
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
import { AuthService, ButtonComponent, ConfirmDialogService, InputComponent, ToastService } from '@greenland/his-shared';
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
  ClinicalNoteStatus,
  ClinicalNoteSummary,
  ClinicalNoteType,
} from '../../clinical-notes/clinical-note.models';
import { ClinicalNoteService } from '../../clinical-notes/clinical-note.service';
import { Encounter } from '../../encounters/encounter.models';
import { EncounterService } from '../../encounters/encounter.service';
import { SectionCardComponent } from '../../shared/section-card.component';
import { StatusBadgeComponent } from '../../shared/status-badge.component';
import { EmptyStateComponent } from '../../shared/empty-state.component';
import { EmrEnumPipe } from '../../shared/enum-label';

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

/**
 * Screens 13 and 14 -- clinical documentation. Unfinished work leads: drafts and completed-but-
 * unsigned notes are the clinician's own outstanding queue, and burying them in a chronological
 * list is how notes go unsigned for a week (spec §22, §52).
 *
 * Saving, completing and signing are three visibly different actions, and signing asks for
 * confirmation because it closes the note to editing -- from then on the record changes only by
 * addendum or correction, never silently (spec §77, §78).
 */
@Component({
  selector: 'his-emr-clinical-notes-tab',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [EmrEnumPipe, TranslatePipe, 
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
    SectionCardComponent,
    StatusBadgeComponent,
    EmptyStateComponent,
  ],
  template: `
    <div class="clinical-notes-tab">
      @if (outstandingNotes().length > 0) {
        <his-emr-section [heading]="'emr.s.awaitingCompletionOrSignature' | translate" [count]="outstandingNotes().length">
          <p-table [value]="outstandingNotes()" styleClass="gl-dense">
            <ng-template #header>
              <tr>
                <th>{{ 'emr.s.note' | translate }}</th>
                <th>{{ 'emr.s.type' | translate }}</th>
                <th>{{ 'emr.s.author' | translate }}</th>
                <th>{{ 'emr.s.authored' | translate }}</th>
                <th>{{ 'emr.s.status' | translate }}</th>
                <th class="clinical-notes-tab__actions-col">{{ 'emr.s.actions' | translate }}</th>
              </tr>
            </ng-template>
            <ng-template #body let-note>
              <tr class="gl-row--warning">
                <td class="clinical-notes-tab__name">{{ note.title }}</td>
                <td>{{ note.noteType | emrEnum }}</td>
                <td>{{ note.author }}</td>
                <td>{{ note.authoredAt | slice: 0 : 16 }}</td>
                <td><his-emr-status-badge [value]="note.status" /></td>
                <td class="clinical-notes-tab__actions-col">
                  <gl-button variant="secondary" (pressed)="viewNote(note.id)">{{ 'emr.s.open' | translate }}</gl-button>
                </td>
              </tr>
            </ng-template>
          </p-table>
        </his-emr-section>
      }

      <his-emr-section [heading]="'emr.s.clinicalNotes' | translate" [count]="loading() ? null : filteredNotes().length">
        <div section-actions class="clinical-notes-tab__filters">
          <p-select
            [ngModel]="typeFilter()"
            (ngModelChange)="typeFilter.set($event)"
            [options]="typeFilterOptions"
            optionLabel="label"
            optionValue="value"
            [placeholder]="'emr.s.allTypes' | translate"
          />
          <p-select
            [ngModel]="statusFilter()"
            (ngModelChange)="statusFilter.set($event)"
            [options]="statusFilterOptions"
            optionLabel="label"
            optionValue="value"
            [placeholder]="'emr.s.allStatuses' | translate"
          />
          <gl-button variant="secondary" (pressed)="toggleEditor()">
            {{ editorOpen() ? ('emr.s.closeEditor' | translate) : ('emr.s.newNote' | translate) }}
          </gl-button>
        </div>

        @if (loading() && notes().length === 0) {
          <p class="clinical-notes-tab__meta">{{ 'emr.s.loadingClinicalNotes' | translate }}</p>
        } @else if (filteredNotes().length === 0) {
          <his-emr-empty
            [message]="notes().length === 0 ? ('emr.s.noClinicalNotesDocumented' | translate) : ('emr.s.noNotesMatchTheSelectedFilters' | translate)"
            [actionLabel]="notes().length === 0 && !editorOpen() ? ('emr.s.writeANote' | translate) : null"
            (action)="toggleEditor()"
          />
        } @else {
          <p-table [value]="filteredNotes()" styleClass="gl-dense" [rowHover]="true">
            <ng-template #header>
              <tr>
                <th>{{ 'emr.s.authored' | translate }}</th>
                <th>{{ 'emr.s.type' | translate }}</th>
                <th>{{ 'emr.s.title' | translate }}</th>
                <th>{{ 'emr.s.author' | translate }}</th>
                <th>{{ 'emr.s.encounter' | translate }}</th>
                <th>{{ 'emr.s.status' | translate }}</th>
                <th class="clinical-notes-tab__actions-col">{{ 'emr.s.actions' | translate }}</th>
              </tr>
            </ng-template>
            <ng-template #body let-note>
              <tr [class.gl-row--inactive]="note.status === 'EnteredInError'">
                <td>{{ note.authoredAt | slice: 0 : 16 }}</td>
                <td>{{ note.noteType | emrEnum }}</td>
                <td class="clinical-notes-tab__name">{{ note.title }}</td>
                <td>{{ note.author }}</td>
                <td class="clinical-notes-tab__meta">{{ encounterLabel(note.encounterId) }}</td>
                <td><his-emr-status-badge [value]="note.status" /></td>
                <td class="clinical-notes-tab__actions-col">
                  <gl-button variant="secondary" (pressed)="viewNote(note.id)">{{ 'emr.s.open' | translate }}</gl-button>
                </td>
              </tr>
            </ng-template>
          </p-table>
          @if (hasMore()) {
            <gl-button variant="secondary" [loading]="loading()" (pressed)="loadMore()">{{ 'emr.s.loadOlderNotes' | translate }}</gl-button>
          }
        }
      </his-emr-section>

      @if (editorOpen()) {
        <his-emr-section [heading]="'emr.s.newClinicalNote' | translate" [subtitle]="'emr.s.savedAsADraftUntilYouCompleteAndSignIt' | translate">
          @if (encounters().length === 0) {
            <p class="clinical-notes-tab__gap-notice">
              {{ 'emr.s.aNoteBelongsToAnEncounterOpenAnEncounterForT' | translate }}
            </p>
          } @else {
            <form class="clinical-notes-tab__inline-form" [formGroup]="draftForm" (ngSubmit)="createDraft()">
              <label class="clinical-notes-tab__field" for="clinical-notes-tab-encounter">
                {{ 'emr.s.encounter' | translate }}
                <p-select
                  inputId="clinical-notes-tab-encounter"
                  formControlName="encounterId"
                  [options]="encounterOptions()"
                  optionLabel="label"
                  optionValue="value"
                  [placeholder]="'emr.s.selectEncounter' | translate"
                />
              </label>

              <label class="clinical-notes-tab__field" for="clinical-notes-tab-note-type">
                {{ 'emr.s.noteType' | translate }}
                <p-select
                  inputId="clinical-notes-tab-note-type"
                  formControlName="noteType"
                  [options]="noteTypeOptions"
                  (onChange)="onNoteTypeChange($event.value)">
                  <ng-template #item let-option>{{ option | emrEnum }}</ng-template>
                  <ng-template #selectedItem let-option>{{ option | emrEnum }}</ng-template>
                </p-select>
              </label>

              <label class="clinical-notes-tab__field" for="clinical-notes-tab-template">
                {{ 'emr.s.template' | translate }}
                <p-select
                  inputId="clinical-notes-tab-template"
                  formControlName="templateId"
                  [options]="templateOptions()"
                  optionLabel="label"
                  optionValue="value"
                  [placeholder]="'emr.s.freeTextNoTemplate' | translate"
                  (onChange)="onTemplateChange($event.value)"
                />
              </label>

              <gl-input [label]="'emr.s.title' | translate" formControlName="title" />

              <label class="clinical-notes-tab__field">
                {{ 'emr.s.noteText' | translate }}
                <textarea pTextarea formControlName="noteText" rows="8"></textarea>
              </label>

              @if (supportedFields().length > 0 || unsupportedFields().length > 0) {
                <fieldset class="clinical-notes-tab__structured">
                  <legend>{{ 'emr.s.structuredFields' | translate }}</legend>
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
                            [placeholder]="'emr.s.select' | translate"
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
                          <input
                            pInputText
                            type="date"
                            [value]="dynamicAnswers()[field.id] ?? ''"
                            (input)="setAnswer(field.id, $any($event.target).value)"
                          />
                        </label>
                      }
                      @case ('Time') {
                        <label class="clinical-notes-tab__field">
                          {{ field.label }}
                          <input
                            pInputText
                            type="time"
                            [value]="dynamicAnswers()[field.id] ?? ''"
                            (input)="setAnswer(field.id, $any($event.target).value)"
                          />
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
                      {{ 'emr.s.unsupportedTemplateFieldsNotice' | translate: { fields: unsupportedFieldLabels() } }}
                    </p>
                  }
                </fieldset>
              }

              <gl-button [loading]="creating()" [disabled]="draftForm.invalid" (pressed)="createDraft()">{{ 'emr.s.saveDraft' | translate }}</gl-button>
            </form>
          }
        </his-emr-section>
      }

      @if (selectedNote(); as note) {
        <his-emr-section
          [heading]="note.title"
          [subtitle]="'emr.s.noteTypeAuthoredAt' | translate: { type: note.noteType, time: note.authoredAt.slice(0, 16).replace('T', ' ') }"
        >
          <div section-actions class="clinical-notes-tab__detail-actions">
            <his-emr-status-badge [value]="note.status" />
            <gl-button variant="secondary" (pressed)="selectedNote.set(null)">{{ 'emr.s.close' | translate }}</gl-button>
          </div>

          @if (editingDraft()) {
            <form class="clinical-notes-tab__inline-form" [formGroup]="editForm" (ngSubmit)="saveDraftEdit(note.id)">
              <gl-input [label]="'emr.s.title' | translate" formControlName="title" />
              <label class="clinical-notes-tab__field">
                {{ 'emr.s.noteText' | translate }}
                <textarea pTextarea formControlName="noteText" rows="8"></textarea>
              </label>
              <gl-button [loading]="savingEdit()" [disabled]="editForm.invalid" (pressed)="saveDraftEdit(note.id)">{{ 'emr.s.saveDraft' | translate }}</gl-button>
              <gl-button variant="secondary" (pressed)="cancelEdit()">{{ 'emr.s.discardChanges' | translate }}</gl-button>
            </form>
          } @else {
            <p class="clinical-notes-tab__note-text">{{ note.noteText }}</p>
          }

          @if (note.enteredInErrorReason) {
            <p class="clinical-notes-tab__error-notice">{{ 'emr.s.enteredInErrorWithReason' | translate: { reason: note.enteredInErrorReason } }}</p>
          }

          @if (note.amendments.length > 0) {
            <h3>{{ 'emr.s.amendments' | translate }}</h3>
            <ul class="clinical-notes-tab__amendments">
              @for (amendment of note.amendments; track amendment.id) {
                <li>
                  <strong>{{ amendment.amendmentType | emrEnum }}</strong> ({{ amendment.amendedAt | slice: 0 : 16 }}): {{ amendment.amendedText }}
                  <em>— {{ amendment.reason }}</em>
                </li>
              }
            </ul>
          }

          <div class="clinical-notes-tab__actions">
            @if (note.status === 'Draft' && !editingDraft()) {
              <gl-button variant="secondary" (pressed)="startEditDraft(note)">{{ 'emr.s.editDraft' | translate }}</gl-button>
              <gl-button variant="secondary" [loading]="transitioning()" (pressed)="complete(note.id)">{{ 'emr.s.complete' | translate }}</gl-button>
            }
            @if (note.status === 'Completed' && canSign()) {
              <gl-button [loading]="transitioning()" (pressed)="sign(note)">{{ 'emr.s.signNote' | translate }}</gl-button>
            }
            @if (note.status === 'Signed' && canSign()) {
              <gl-button [loading]="transitioning()" (pressed)="cosign(note.id)">{{ 'emr.s.cosign' | translate }}</gl-button>
            }
            @if (isFinalized(note.status)) {
              <gl-button variant="secondary" (pressed)="openAmendForm()">{{ 'emr.s.addAddendumCorrection' | translate }}</gl-button>
            }
            @if (note.status !== 'EnteredInError' && canSign()) {
              <gl-button variant="danger" (pressed)="openEnteredInErrorForm()">{{ 'emr.s.markEnteredInError' | translate }}</gl-button>
            }
          </div>

          @if (isFinalized(note.status)) {
            <p class="clinical-notes-tab__meta">
              {{ 'emr.s.thisNoteIsSignedItCanNoLongerBeEditedRecordC' | translate }}
            </p>
          }

          @if (amendingNote()) {
            <form class="clinical-notes-tab__inline-form" [formGroup]="amendForm" (ngSubmit)="submitAmend(note.id)">
              <label class="clinical-notes-tab__field" for="clinical-notes-tab-amendment-type">
                {{ 'emr.s.amendmentType' | translate }}
                <p-select inputId="clinical-notes-tab-amendment-type" formControlName="amendmentType" [options]="amendmentTypeOptions">
                  <ng-template #item let-option>{{ option | emrEnum }}</ng-template>
                  <ng-template #selectedItem let-option>{{ option | emrEnum }}</ng-template>
                </p-select>
              </label>
              <gl-input [label]="'emr.s.amendedText' | translate" formControlName="amendedText" />
              <gl-input [label]="'emr.s.reason' | translate" formControlName="reason" />
              <gl-button [loading]="transitioning()" [disabled]="amendForm.invalid" (pressed)="submitAmend(note.id)">{{ 'emr.s.submit' | translate }}</gl-button>
              <gl-button variant="secondary" (pressed)="amendingNote.set(false)">{{ 'emr.s.cancel' | translate }}</gl-button>
            </form>
          }

          @if (markingEnteredInError()) {
            <form class="clinical-notes-tab__inline-form" [formGroup]="enteredInErrorForm" (ngSubmit)="submitEnteredInError(note.id)">
              <gl-input [label]="'emr.s.reason' | translate" formControlName="reason" />
              <gl-button
                variant="danger"
                [loading]="transitioning()"
                [disabled]="enteredInErrorForm.invalid"
                (pressed)="submitEnteredInError(note.id)"
              >{{ 'emr.s.markEnteredInError' | translate }}</gl-button>
              <gl-button variant="secondary" (pressed)="markingEnteredInError.set(false)">{{ 'emr.s.cancel' | translate }}</gl-button>
            </form>
          }
        </his-emr-section>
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
  private readonly confirmDialogService = inject(ConfirmDialogService);
  private readonly formBuilder = inject(FormBuilder);
  private readonly translate = inject(TranslateService);

  protected readonly notes = signal<ClinicalNoteSummary[]>([]);
  protected readonly encounters = signal<Encounter[]>([]);
  protected readonly templates = signal<ClinicalNoteTemplate[]>([]);
  protected readonly loading = signal(false);
  protected readonly creating = signal(false);
  protected readonly transitioning = signal(false);
  protected readonly savingEdit = signal(false);
  protected readonly hasMore = signal(false);
  protected readonly editorOpen = signal(false);

  protected readonly selectedNote = signal<ClinicalNote | null>(null);
  protected readonly editingDraft = signal(false);
  protected readonly amendingNote = signal(false);
  protected readonly markingEnteredInError = signal(false);

  protected readonly typeFilter = signal<ClinicalNoteType | null>(null);
  protected readonly statusFilter = signal<ClinicalNoteStatus | null>(null);

  protected readonly outstandingNotes = computed(() =>
    this.notes().filter((note) => note.status === 'Draft' || note.status === 'Completed'),
  );

  protected readonly filteredNotes = computed(() => {
    const type = this.typeFilter();
    const status = this.statusFilter();

    return this.notes().filter(
      (note) => (type === null || note.noteType === type) && (status === null || note.status === status),
    );
  });

  protected readonly typeFilterOptions = [
    { label: this.translate.instant('emr.s.allTypes'), value: null },
    ...CLINICAL_NOTE_TYPE_OPTIONS.map((type) => ({ label: type, value: type })),
  ];

  protected readonly statusFilterOptions = [
    { label: this.translate.instant('emr.s.allStatuses'), value: null },
    ...(['Draft', 'Completed', 'Signed', 'Cosigned', 'Amended', 'Corrected', 'EnteredInError'] as ClinicalNoteStatus[]).map(
      (status) => ({ label: status, value: status }),
    ),
  ];

  protected readonly fieldDefinitions = signal<ClinicalNoteFieldDefinition[]>([]);
  protected readonly selectedTemplateVersionId = signal<string | null>(null);
  protected readonly dynamicAnswers = signal<Record<string, string | undefined>>({});
  protected readonly supportedFields = computed(() => this.fieldDefinitions().filter((f) => isSupportedFieldType(f.type)));
  protected readonly unsupportedFields = computed(() => this.fieldDefinitions().filter((f) => !isSupportedFieldType(f.type)));
  protected readonly unsupportedFieldLabels = computed(() =>
    this.unsupportedFields()
      .map((f) => `${f.label} (${f.type})`)
      .join(', '),
  );

  protected readonly canSign = computed(() => this.authService.currentUser()?.permissions.includes('emr:clinical-notes:sign') ?? false);

  protected readonly noteTypeOptions = CLINICAL_NOTE_TYPE_OPTIONS;
  protected readonly amendmentTypeOptions: ClinicalNoteAmendmentType[] = ['Addendum', 'Correction'];

  protected readonly encounterOptions = computed(() =>
    this.encounters().map((encounter) => ({
      label:
        encounter.status === 'InProgress'
          ? this.translate.instant('emr.s.openEncounterOption', { date: encounter.startedAt.slice(0, 10), reason: encounter.reason })
          : `${encounter.startedAt.slice(0, 10)} — ${encounter.reason}`,
      value: encounter.id,
    })),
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
      const encounters = [...page.items];
      this.encounters.set(encounters);

      const openEncounter = encounters.find((encounter) => encounter.status === 'InProgress');

      if (openEncounter && !this.draftForm.getRawValue().encounterId) {
        this.draftForm.patchValue({ encounterId: openEncounter.id });
      }
    });
  }

  protected encounterLabel(encounterId: string): string {
    const encounter = this.encounters().find((candidate) => candidate.id === encounterId);
    return encounter ? `${encounter.startedAt.slice(0, 10)} · ${encounter.encounterType}` : '—';
  }

  /** Closing the editor with unsaved text would silently discard documentation (spec §76). */
  protected toggleEditor(): void {
    if (!this.editorOpen()) {
      this.editorOpen.set(true);
      return;
    }

    const value = this.draftForm.getRawValue();

    if (value.title.trim().length === 0 && value.noteText.trim().length === 0) {
      this.editorOpen.set(false);
      return;
    }

    this.confirmDialogService
      .confirm({
        title: this.translate.instant('emr.s.discardThisNote'),
        message: this.translate.instant('emr.s.noteNotSavedDiscardWarning'),
        confirmLabel: this.translate.instant('emr.s.discard'),
        cancelLabel: this.translate.instant('emr.s.keepWriting'),
        variant: 'danger',
      })
      .then((confirmed) => {
        if (confirmed) {
          this.resetDraftForm();
          this.editorOpen.set(false);
        }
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
        this.toastService.error(this.translate.instant('emr.s.thisTemplateHasNoPublishedVersion'));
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
          this.toastService.success(this.translate.instant('emr.s.draftNoteSaved'));
          this.resetDraftForm();
          this.creating.set(false);
          this.editorOpen.set(false);
          this.load(true);
        },
        error: () => {
          this.toastService.error(this.translate.instant('emr.s.failedToSaveTheDraftTextStillOnScreen'));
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
      error: () => this.toastService.error(this.translate.instant('emr.s.failedToLoadTheClinicalNote')),
    });
  }

  protected startEditDraft(note: ClinicalNote): void {
    this.editForm.setValue({ title: note.title, noteText: note.noteText });
    this.editingDraft.set(true);
  }

  protected cancelEdit(): void {
    const note = this.selectedNote();
    const value = this.editForm.getRawValue();

    if (note && value.title === note.title && value.noteText === note.noteText) {
      this.editingDraft.set(false);
      return;
    }

    this.confirmDialogService
      .confirm({
        title: this.translate.instant('emr.s.discardChangesQuestion'),
        message: this.translate.instant('emr.s.yourEditsToThisDraftHaveNotBeenSaved'),
        confirmLabel: this.translate.instant('emr.s.discard'),
        cancelLabel: this.translate.instant('emr.s.keepEditing'),
        variant: 'danger',
      })
      .then((confirmed) => {
        if (confirmed) {
          this.editingDraft.set(false);
        }
      });
  }

  protected saveDraftEdit(id: string): void {
    if (this.editForm.invalid) {
      return;
    }

    const value = this.editForm.getRawValue();
    this.savingEdit.set(true);

    this.clinicalNoteService
      .updateDraft({
        id,
        title: value.title,
        noteText: value.noteText,
        structuredDataJson: this.selectedNote()?.structuredDataJson ?? null,
      })
      .subscribe({
        next: () => {
          this.toastService.success(this.translate.instant('emr.s.draftUpdated'));
          this.savingEdit.set(false);
          this.editingDraft.set(false);
          this.viewNote(id);
          this.load(true);
        },
        error: () => {
          this.toastService.error(this.translate.instant('emr.s.failedToUpdateTheDraftEditsStillOnScreen'));
          this.savingEdit.set(false);
        },
      });
  }

  protected complete(id: string): void {
    this.transitioning.set(true);

    this.clinicalNoteService.complete(id).subscribe({
      next: () => {
        this.toastService.success(this.translate.instant('emr.s.noteCompletedAndReadyToSign'));
        this.transitioning.set(false);
        this.viewNote(id);
        this.load(true);
      },
      error: () => {
        this.toastService.error(this.translate.instant('emr.s.failedToCompleteTheNote'));
        this.transitioning.set(false);
      },
    });
  }

  protected sign(note: ClinicalNote): void {
    this.confirmDialogService
      .confirm({
        title: this.translate.instant('emr.s.signThisNote'),
        message: this.translate.instant('emr.s.signNoteConfirmMessage', { title: note.title }),
        confirmLabel: this.translate.instant('emr.s.signNote'),
      })
      .then((confirmed) => {
        if (!confirmed) {
          return;
        }

        this.transitioning.set(true);

        this.clinicalNoteService.sign(note.id).subscribe({
          next: () => {
            this.toastService.success(this.translate.instant('emr.s.noteSigned'));
            this.transitioning.set(false);
            this.viewNote(note.id);
            this.load(true);
          },
          error: () => {
            this.toastService.error(this.translate.instant('emr.s.failedToSignTheNote'));
            this.transitioning.set(false);
          },
        });
      });
  }

  protected cosign(id: string): void {
    this.transitioning.set(true);

    this.clinicalNoteService.cosign(id).subscribe({
      next: () => {
        this.toastService.success(this.translate.instant('emr.s.noteCosigned'));
        this.transitioning.set(false);
        this.viewNote(id);
        this.load(true);
      },
      error: () => {
        this.toastService.error(this.translate.instant('emr.s.failedToCosignTheNote'));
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
        this.toastService.success(this.translate.instant('emr.s.amendmentRecordedOriginalUnchanged'));
        this.transitioning.set(false);
        this.amendingNote.set(false);
        this.viewNote(id);
        this.load(true);
      },
      error: () => {
        this.toastService.error(this.translate.instant('emr.s.failedToRecordTheAmendment'));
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
        this.toastService.success(this.translate.instant('emr.s.noteMarkedEnteredInError'));
        this.transitioning.set(false);
        this.markingEnteredInError.set(false);
        this.viewNote(id);
        this.load(true);
      },
      error: () => {
        this.toastService.error(this.translate.instant('emr.s.failedToMarkTheNoteEnteredInError'));
        this.transitioning.set(false);
      },
    });
  }

  protected isFinalized(status: ClinicalNote['status']): boolean {
    return status === 'Signed' || status === 'Cosigned' || status === 'Amended' || status === 'Corrected';
  }

  private resetDraftForm(): void {
    this.draftForm.reset({
      encounterId: this.draftForm.getRawValue().encounterId,
      noteType: 'ProgressNote',
      templateId: null,
      title: '',
      noteText: '',
    });
    this.fieldDefinitions.set([]);
    this.dynamicAnswers.set({});
    this.selectedTemplateVersionId.set(null);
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
        this.toastService.error(this.translate.instant('emr.s.failedToLoadClinicalNotes'));
        this.loading.set(false);
      },
    });
  }
}
