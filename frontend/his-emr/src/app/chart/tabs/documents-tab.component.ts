import { TranslatePipe, TranslateService } from '@ngx-translate/core';
import { ChangeDetectionStrategy, Component, Input, OnInit, computed, inject, signal, viewChild } from '@angular/core';
import { FormsModule } from '@angular/forms';
import { SelectModule } from 'primeng/select';
import { TableModule } from 'primeng/table';
import { FileUpload, FileUploadModule, type FileSelectEvent } from 'primeng/fileupload';
import { ButtonComponent, PermissionService, ToastService } from '@greenland/his-shared';
import {
  CLINICAL_DOCUMENT_TYPE_OPTIONS,
  ClinicalDocument,
  ClinicalDocumentType,
  DOCUMENT_CONFIDENTIALITY_OPTIONS,
  DocumentConfidentialityLevel,
} from '../../clinical-documents/clinical-document.models';
import { ClinicalDocumentService } from '../../clinical-documents/clinical-document.service';
import { Encounter } from '../../encounters/encounter.models';
import { EncounterService } from '../../encounters/encounter.service';
import { SectionCardComponent } from '../../shared/section-card.component';
import { StatusBadgeComponent } from '../../shared/status-badge.component';
import { EmptyStateComponent } from '../../shared/empty-state.component';
import { EmrEnumPipe, enumLabel } from '../../shared/enum-label';
import { EmrWhenPipe, localDay } from '../../shared/local-time';
import type { FieldDefinition, FieldOption, FormDefinition } from '@greenland/forms';
import { DynamicFormComponent, FieldRegistryService, buildFormGroup, registerDefaultFields, trackFormInstanceState } from '@greenland/forms';

@Component({
  selector: 'his-emr-documents-tab',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [EmrWhenPipe, EmrEnumPipe, TranslatePipe, DynamicFormComponent, ButtonComponent, SelectModule, TableModule, FileUploadModule, FormsModule, SectionCardComponent, StatusBadgeComponent, EmptyStateComponent],
  template: `
    <div class="documents-tab">
      <his-emr-section [heading]="'emr.s.patientDocuments' | translate" [count]="loading() ? null : filteredDocuments().length">
        <div section-actions class="documents-tab__filters">
          <p-select
            [ngModel]="typeFilter()"
            [ngModelOptions]="{ standalone: true }"
            (ngModelChange)="typeFilter.set($event)"
            [options]="typeFilterOptions()"
            optionLabel="label"
            optionValue="value"
            [placeholder]="'emr.s.allCategories' | translate"
          />
          @if (canWrite()) {
            <gl-button variant="secondary" (pressed)="formOpen.set(!formOpen())">
              {{ formOpen() ? ('emr.s.cancel' | translate) : ('emr.s.uploadDocument2' | translate) }}
            </gl-button>
          }
        </div>

        @if (formOpen()) {
        <form class="documents-tab__inline-form" (ngSubmit)="upload()">
          <div class="documents-tab__field">
            <span>{{ 'emr.s.documentFileHint' | translate }}</span>
            <p-fileupload
              #fileUpload
              mode="basic"
              [chooseLabel]="'emr.s.chooseFile' | translate"
              chooseIcon="pi pi-upload"
              accept=".pdf,.jpg,.jpeg,.png"
              [customUpload]="true"
              [auto]="false"
              (onSelect)="onFileSelected($event)"
            />
          </div>

          <pf-dynamic-form [definition]="formDefinition()" [form]="form" />

          <gl-button [loading]="uploading()" [disabled]="!formState.valid() || !selectedFile()" (pressed)="upload()">{{ 'emr.s.uploadDocument' | translate }}</gl-button>
        </form>
        }

        @if (loading() && documents().length === 0) {
          <p class="documents-tab__meta">{{ 'emr.s.loadingDocuments' | translate }}</p>
        } @else if (filteredDocuments().length === 0) {
          <his-emr-empty
            [message]="(typeFilter() ? 'emr.s.noDocumentsInCategory' : 'emr.s.noDocumentsOnChart') | translate"
            [hint]="'emr.s.scannedRecordsExternalResultsAndSignedFormsB' | translate"
            [actionLabel]="canWrite() && !formOpen() ? ('emr.s.uploadDocument2' | translate) : null"
            (action)="formOpen.set(true)"
          />
        } @else {
          <p-table [value]="filteredDocuments()" styleClass="gl-dense">
            <ng-template #header>
              <tr>
                <th>{{ 'emr.s.category' | translate }}</th>
                <th>{{ 'emr.s.file' | translate }}</th>
                <th>{{ 'emr.s.description' | translate }}</th>
                <th>{{ 'emr.s.source' | translate }}</th>
                <th>{{ 'emr.s.uploaded' | translate }}</th>
                <th>{{ 'emr.s.confidentiality' | translate }}</th>
                <th>{{ 'emr.s.verification' | translate }}</th>
                <th class="documents-tab__actions-col">{{ 'emr.s.actions' | translate }}</th>
              </tr>
            </ng-template>
            <ng-template #body let-document>
              <tr>
                <td class="documents-tab__name">{{ document.documentType | emrEnum }}</td>
                <td>{{ document.fileName }}</td>
                <td>{{ document.description ?? '—' }}</td>
                <td>{{ document.sourceFacility ?? ('emr.s.inHouse' | translate) }}</td>
                <td>{{ document.uploadedAt | emrWhen: 'date' }}</td>
                <td>{{ document.confidentialityLevel | emrEnum }}</td>
                <td><his-emr-status-badge [value]="document.verificationStatus" /></td>
                <td class="documents-tab__actions-col">
                  <gl-button variant="secondary" (pressed)="download(document)">{{ 'emr.s.download' | translate }}</gl-button>
                  @if (document.verificationStatus === 'Unverified' && canWrite()) {
                    <gl-button variant="secondary" (pressed)="verify(document)">{{ 'emr.s.verify' | translate }}</gl-button>
                  }
                </td>
              </tr>
            </ng-template>
          </p-table>
          @if (hasMore()) {
            <gl-button variant="secondary" [loading]="loading()" (pressed)="loadMore()">{{ 'emr.s.loadOlderDocuments' | translate }}</gl-button>
          }
        }
      </his-emr-section>
    </div>
  `,
})
export class DocumentsTabComponent implements OnInit {
  @Input({ required: true }) patientId!: string;

  private readonly documentService = inject(ClinicalDocumentService);
  private readonly encounterService = inject(EncounterService);
  private readonly toastService = inject(ToastService);
  private readonly translate = inject(TranslateService);
  private readonly permissionService = inject(PermissionService);

  protected readonly documents = signal<ClinicalDocument[]>([]);
  protected readonly encounters = signal<Encounter[]>([]);
  protected readonly loading = signal(false);
  protected readonly formOpen = signal(false);
  protected readonly canWrite = computed(() => this.permissionService.hasPermission('emr:documents:write'));

  protected readonly typeFilter = signal<string | null>(null);

  protected readonly filteredDocuments = computed(() => {
    const type = this.typeFilter();
    return type ? this.documents().filter((document) => document.documentType === type) : this.documents();
  });

  protected readonly typeFilterOptions = computed(() => {
    this.translate.currentLang();
    return [
      { label: this.translate.instant('emr.s.allCategories'), value: null },
      ...[...new Set(this.documents().map((document) => document.documentType))]
        .sort()
        .map((type) => ({ label: type, value: type })),
    ];
  });
  protected readonly uploading = signal(false);
  protected readonly hasMore = signal(false);
  protected readonly selectedFile = signal<File | null>(null);

  protected readonly documentTypeOptions = CLINICAL_DOCUMENT_TYPE_OPTIONS;
  protected readonly confidentialityOptions = DOCUMENT_CONFIDENTIALITY_OPTIONS;

  protected readonly encounterFieldOptions = computed<readonly FieldOption[]>(() =>
    this.encounters().map((encounter) => ({ id: encounter.id, label: `${localDay(encounter.startedAt)} — ${encounter.reason}` })),
  );

  protected readonly documentTypeFieldOptions = computed<readonly FieldOption[]>(() => {
    this.translate.currentLang();
    return this.documentTypeOptions.map((type) => ({ id: type, label: enumLabel(this.translate, type) }));
  });

  protected readonly confidentialityFieldOptions = computed<readonly FieldOption[]>(() => {
    this.translate.currentLang();
    return this.confidentialityOptions.map((level) => ({ id: level, label: enumLabel(this.translate, level) }));
  });

  private nextCursor: string | null = null;

  private static readonly FORM_FIELDS: readonly FieldDefinition[] = [
    { key: 'documentType', fieldType: 'select', required: true },
    { key: 'confidentialityLevel', fieldType: 'select', required: true },
    { key: 'encounterId', fieldType: 'select' },
    { key: 'sourceFacility', fieldType: 'text' },
    { key: 'description', fieldType: 'text' },
  ];

  protected readonly form = buildFormGroup(
    { id: 'document-upload', fields: DocumentsTabComponent.FORM_FIELDS },
    { documentType: 'Other' as ClinicalDocumentType, confidentialityLevel: 'Normal' as DocumentConfidentialityLevel },
  );
  protected readonly formState = trackFormInstanceState(this.form);

  protected readonly formDefinition = computed<FormDefinition>(() => {
    this.translate.currentLang();

    const fieldsByKey: Record<string, FieldDefinition> = {
      documentType: { ...DocumentsTabComponent.FORM_FIELDS[0], label: this.translate.instant('emr.s.documentType'), props: { options: this.documentTypeFieldOptions() } },
      confidentialityLevel: { ...DocumentsTabComponent.FORM_FIELDS[1], label: this.translate.instant('emr.s.confidentiality'), props: { options: this.confidentialityFieldOptions() } },
      encounterId: { ...DocumentsTabComponent.FORM_FIELDS[2], label: this.translate.instant('emr.s.encounterOptional'), props: { options: this.encounterFieldOptions(), placeholder: this.translate.instant('emr.s.noSpecificEncounter') } },
      sourceFacility: { ...DocumentsTabComponent.FORM_FIELDS[3], label: this.translate.instant('emr.s.sourceFacility') },
      description: { ...DocumentsTabComponent.FORM_FIELDS[4], label: this.translate.instant('emr.s.description') },
    };

    const keys =
      this.encounters().length > 0
        ? ['documentType', 'confidentialityLevel', 'encounterId', 'sourceFacility', 'description']
        : ['documentType', 'confidentialityLevel', 'sourceFacility', 'description'];

    return { id: 'document-upload', fields: keys.map((key) => fieldsByKey[key]) };
  });

  constructor() {
    registerDefaultFields(inject(FieldRegistryService));
  }

  ngOnInit(): void {
    this.load(true);
    this.encounterService.listForPatient(this.patientId, null, 50).subscribe((page) => {
      this.encounters.set([...page.items]);
    });
  }

  protected loadMore(): void {
    this.load(false);
  }

  private readonly fileUpload = viewChild<FileUpload>('fileUpload');

  protected onFileSelected(event: FileSelectEvent): void {
    this.selectedFile.set(event.files[0] ?? null);
  }

  protected upload(): void {
    const file = this.selectedFile();

    if (this.form.invalid || !file) {
      return;
    }

    const value = this.form.getRawValue();
    this.uploading.set(true);

    this.documentService
      .upload({
        patientId: this.patientId,
        file,
        documentType: value.documentType,
        encounterId: value.encounterId,
        documentDate: null,
        sourceFacility: value.sourceFacility || null,
        sourceProvider: null,
        department: null,
        description: value.description || null,
        confidentialityLevel: value.confidentialityLevel,
        diagnosisId: null,
      })
      .subscribe({
        next: () => {
          this.toastService.success(this.translate.instant('emr.s.documentUploaded'));
          this.form.reset({ documentType: 'Other', confidentialityLevel: 'Normal', encounterId: null, sourceFacility: '', description: '' });
          this.selectedFile.set(null);
          this.fileUpload()?.clear();
          this.uploading.set(false);
          this.load(true);
        },
        error: () => {
          this.toastService.error(this.translate.instant('emr.s.failedToUploadDocument'));
          this.uploading.set(false);
        },
      });
  }

  protected download(document: ClinicalDocument): void {
    this.documentService.download(document.id).subscribe({
      next: (blob) => {
        const url = URL.createObjectURL(blob);
        const anchor = window.document.createElement('a');
        anchor.href = url;
        anchor.download = document.fileName;
        anchor.click();
        URL.revokeObjectURL(url);
      },
      error: () => this.toastService.error(this.translate.instant('emr.s.failedToDownloadDocument')),
    });
  }

  protected verify(document: ClinicalDocument): void {
    this.documentService.verify(document.id).subscribe({
      next: () => {
        this.toastService.success(this.translate.instant('emr.s.documentVerified'));
        this.load(true);
      },
      error: () => this.toastService.error(this.translate.instant('emr.s.failedToVerifyDocument')),
    });
  }

  private load(reset: boolean): void {
    if (reset) {
      this.nextCursor = null;
      this.documents.set([]);
    }

    this.loading.set(true);

    this.documentService.listForPatient(this.patientId, this.nextCursor).subscribe({
      next: (page) => {
        this.documents.update((current) => [...current, ...page.items]);
        this.nextCursor = page.nextCursor;
        this.hasMore.set(page.hasMore);
        this.loading.set(false);
      },
      error: () => {
        this.toastService.error(this.translate.instant('emr.s.failedToLoadDocuments'));
        this.loading.set(false);
      },
    });
  }
}
