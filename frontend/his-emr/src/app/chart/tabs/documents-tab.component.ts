import { ChangeDetectionStrategy, Component, Input, OnInit, computed, inject, signal, viewChild } from '@angular/core';
import { FormBuilder, ReactiveFormsModule, Validators } from '@angular/forms';
import { SelectModule } from 'primeng/select';
import { TableModule } from 'primeng/table';
import { FileUpload, FileUploadModule, type FileSelectEvent } from 'primeng/fileupload';
import { ButtonComponent, InputComponent, ToastService } from '@greenland/his-shared';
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

@Component({
  selector: 'his-emr-documents-tab',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [ReactiveFormsModule, ButtonComponent, InputComponent, SelectModule, TableModule, FileUploadModule],
  template: `
    <div class="documents-tab">
      <section class="documents-tab__form">
        <h2>Upload Document</h2>
        <form [formGroup]="form" (ngSubmit)="upload()">
          <div class="documents-tab__field">
            <span>File (PDF, JPEG, or PNG, up to 25 MB)</span>
            <p-fileupload
              #fileUpload
              mode="basic"
              chooseLabel="Choose file"
              chooseIcon="pi pi-upload"
              accept=".pdf,.jpg,.jpeg,.png"
              [customUpload]="true"
              [auto]="false"
              (onSelect)="onFileSelected($event)"
            />
          </div>

          <label class="documents-tab__field" for="documents-tab-type">
            Document Type
            <p-select inputId="documents-tab-type" formControlName="documentType" [options]="documentTypeOptions" />
          </label>

          <label class="documents-tab__field" for="documents-tab-confidentiality">
            Confidentiality
            <p-select inputId="documents-tab-confidentiality" formControlName="confidentialityLevel" [options]="confidentialityOptions" />
          </label>

          @if (encounters().length > 0) {
            <label class="documents-tab__field" for="documents-tab-encounter">
              Encounter (optional)
              <p-select
                inputId="documents-tab-encounter"
                formControlName="encounterId"
                [options]="encounterOptions()"
                optionLabel="label"
                optionValue="value"
                placeholder="No specific encounter"
              />
            </label>
          }

          <gl-input label="Source Facility" formControlName="sourceFacility" />
          <gl-input label="Description" formControlName="description" />

          <gl-button [loading]="uploading()" [disabled]="form.invalid || !selectedFile()" (pressed)="upload()">
            Upload Document
          </gl-button>
        </form>
      </section>

      <section>
        <h2>Documents</h2>
        @if (loading()) {
          <p>Loading...</p>
        } @else if (documents().length === 0) {
          <p class="documents-tab__empty">No documents uploaded.</p>
        } @else {
          <p-table [value]="documents()">
            <ng-template #header>
              <tr><th>File</th><th>Type</th><th>Description</th><th>Status</th><th>Actions</th></tr>
            </ng-template>
            <ng-template #body let-document>
              <tr>
                <td>{{ document.fileName }}</td>
                <td>{{ document.documentType }}</td>
                <td>{{ document.description ?? '—' }}</td>
                <td>{{ document.verificationStatus }}</td>
                <td>
                  <gl-button variant="secondary" (pressed)="download(document)">Download</gl-button>
                  @if (document.verificationStatus === 'Unverified') {
                    <gl-button variant="secondary" (pressed)="verify(document)">Verify</gl-button>
                  }
                </td>
              </tr>
            </ng-template>
          </p-table>
          @if (hasMore()) {
            <gl-button variant="secondary" [loading]="loading()" (pressed)="loadMore()">Load more</gl-button>
          }
        }
      </section>
    </div>
  `,
})
export class DocumentsTabComponent implements OnInit {
  @Input({ required: true }) patientId!: string;

  private readonly documentService = inject(ClinicalDocumentService);
  private readonly encounterService = inject(EncounterService);
  private readonly toastService = inject(ToastService);
  private readonly formBuilder = inject(FormBuilder);

  protected readonly documents = signal<ClinicalDocument[]>([]);
  protected readonly encounters = signal<Encounter[]>([]);
  protected readonly loading = signal(false);
  protected readonly uploading = signal(false);
  protected readonly hasMore = signal(false);
  protected readonly selectedFile = signal<File | null>(null);

  protected readonly documentTypeOptions = CLINICAL_DOCUMENT_TYPE_OPTIONS;
  protected readonly confidentialityOptions = DOCUMENT_CONFIDENTIALITY_OPTIONS;

  protected readonly encounterOptions = computed(() =>
    this.encounters().map((encounter) => ({ label: `${encounter.startedAt.slice(0, 10)} — ${encounter.reason}`, value: encounter.id })),
  );

  private nextCursor: string | null = null;

  protected readonly form = this.formBuilder.nonNullable.group({
    documentType: ['Other' as ClinicalDocumentType, Validators.required],
    confidentialityLevel: ['Normal' as DocumentConfidentialityLevel, Validators.required],
    encounterId: [null as string | null],
    sourceFacility: [''],
    description: [''],
  });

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
          this.toastService.success('Document uploaded.');
          this.form.reset({ documentType: 'Other', confidentialityLevel: 'Normal', encounterId: null, sourceFacility: '', description: '' });
          this.selectedFile.set(null);
          this.fileUpload()?.clear();
          this.uploading.set(false);
          this.load(true);
        },
        error: () => {
          this.toastService.error('Failed to upload document.');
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
      error: () => this.toastService.error('Failed to download document.'),
    });
  }

  protected verify(document: ClinicalDocument): void {
    this.documentService.verify(document.id).subscribe({
      next: () => {
        this.toastService.success('Document verified.');
        this.load(true);
      },
      error: () => this.toastService.error('Failed to verify document.'),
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
        this.toastService.error('Failed to load documents.');
        this.loading.set(false);
      },
    });
  }
}
