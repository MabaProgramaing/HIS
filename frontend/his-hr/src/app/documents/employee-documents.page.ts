import { ChangeDetectionStrategy, Component, computed, inject, signal } from '@angular/core';
import { FormBuilder, ReactiveFormsModule, Validators } from '@angular/forms';
import { FormsModule } from '@angular/forms';
import { AppShellLayoutComponent, ButtonComponent, InputComponent, ToastService } from '@greenland/his-shared';
import { SelectModule } from 'primeng/select';
import { TableModule } from 'primeng/table';
import { HrNavComponent } from '../shared/hr-nav.component';
import { Employee } from '../employees/employee.models';
import { EmployeeService } from '../employees/employee.service';
import { CONFIDENTIALITY_LEVELS, DOCUMENT_TYPES, EmployeeDocument } from './document.models';
import { DocumentService } from './document.service';

@Component({
  selector: 'his-hr-employee-documents-page',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [
    AppShellLayoutComponent,
    ButtonComponent,
    InputComponent,
    ReactiveFormsModule,
    FormsModule,
    SelectModule,
    TableModule,
    HrNavComponent,
  ],
  template: `
    <gl-app-shell-layout>
      <div gl-sidebar-nav>
        <his-hr-nav />
      </div>

      <div class="documents-page">
        <h1>Employee Documents</h1>

        <div class="documents-page__grid">
          <section class="documents-page__card">
            <h2 class="documents-page__card-title">Upload Document</h2>

            <form [formGroup]="uploadForm" (ngSubmit)="upload()" class="documents-page__form">
              <label class="documents-page__field" for="document-employee">
                Employee <span class="documents-page__required" aria-hidden="true">*</span>
                <p-select
                  inputId="document-employee"
                  formControlName="employeeId"
                  [options]="employeeOptions()"
                  optionLabel="label"
                  optionValue="value"
                  placeholder="Select employee..."
                  [filter]="true"
                  fluid
                />
              </label>

              <label class="documents-page__field" for="document-type">
                Document Type <span class="documents-page__required" aria-hidden="true">*</span>
                <p-select
                  inputId="document-type"
                  formControlName="documentType"
                  [options]="documentTypes"
                  optionLabel="label"
                  optionValue="value"
                  fluid
                />
              </label>

              <label class="documents-page__field" for="document-confidentiality">
                Confidentiality <span class="documents-page__required" aria-hidden="true">*</span>
                <p-select
                  inputId="document-confidentiality"
                  formControlName="confidentialityLevel"
                  [options]="confidentialityLevels"
                  optionLabel="label"
                  optionValue="value"
                  fluid
                />
              </label>

              <gl-input label="Document Number" formControlName="documentNumber" />
              <gl-input label="Issue Date" type="date" placeholder="YYYY-MM-DD" formControlName="issueDate" />
              <gl-input label="Expiry Date" type="date" placeholder="YYYY-MM-DD" formControlName="expiryDate" />
              <gl-input label="Issuer" formControlName="issuer" />
              <gl-input label="Country" formControlName="country" />

              <label class="documents-page__field">
                File <span class="documents-page__required" aria-hidden="true">*</span>
                <input type="file" class="documents-page__file-input" (change)="onFileSelected($event)" />
              </label>

              <div class="documents-page__form-actions">
                <gl-button
                  type="button"
                  variant="secondary"
                  [loading]="extractingOcr()"
                  [disabled]="!selectedFile()"
                  (pressed)="extractWithAi()"
                >
                  Extract with AI (OCR)
                </gl-button>
                <gl-button [loading]="uploading()" [disabled]="uploadForm.invalid || !selectedFile()" (pressed)="upload()">Upload</gl-button>
              </div>
            </form>
          </section>

          <section class="documents-page__card">
            <div class="documents-page__card-header">
              <h2 class="documents-page__card-title">Documents</h2>
              <label class="documents-page__field documents-page__filter-field" for="document-filter-employee">
                Filter by employee
                <p-select
                  inputId="document-filter-employee"
                  [options]="employees()"
                  optionLabel="fullName"
                  optionValue="id"
                  [ngModel]="filterEmployeeId()"
                  (ngModelChange)="onFilterEmployeeChange($event)"
                  placeholder="All employees"
                  [showClear]="true"
                  [filter]="true"
                  fluid
                />
              </label>
            </div>

            <p-table [value]="documents()" [rowHover]="true">
              <ng-template #header>
                <tr>
                  <th>Employee</th>
                  <th>Type</th>
                  <th>File</th>
                  <th>Version</th>
                  <th>Expiry</th>
                  <th>Verification</th>
                  <th class="documents-page__actions-col">Actions</th>
                </tr>
              </ng-template>
              <ng-template #body let-doc>
                <tr>
                  <td>{{ doc.employeeName }} ({{ doc.employeeNumber }})</td>
                  <td>{{ doc.documentType }}</td>
                  <td>{{ doc.fileName }}</td>
                  <td>v{{ doc.version }}{{ doc.isCurrentVersion ? '' : ' (superseded)' }}</td>
                  <td>{{ doc.expiryDate ?? '—' }}</td>
                  <td>
                    <span class="documents-page__status" [attr.data-status]="doc.verificationStatus">{{ doc.verificationStatus }}</span>
                  </td>
                  <td class="documents-page__actions-col">
                    <gl-button variant="ghost" (pressed)="download(doc)">Download</gl-button>
                    @if (doc.verificationStatus === 'Pending') {
                      <gl-button variant="ghost" (pressed)="verify(doc, 1)">Verify</gl-button>
                      <gl-button variant="ghost" (pressed)="verify(doc, 2)">Reject</gl-button>
                    }
                  </td>
                </tr>
              </ng-template>
              <ng-template #emptymessage>
                <tr><td colspan="7" class="documents-page__empty">No documents found.</td></tr>
              </ng-template>
            </p-table>
          </section>
        </div>
      </div>
    </gl-app-shell-layout>
  `,
  styleUrl: './employee-documents.page.scss',
})
export class EmployeeDocumentsPage {
  private readonly documentService = inject(DocumentService);
  private readonly employeeService = inject(EmployeeService);
  private readonly toastService = inject(ToastService);
  private readonly formBuilder = inject(FormBuilder);

  protected readonly documentTypes = [...DOCUMENT_TYPES];
  protected readonly confidentialityLevels = [...CONFIDENTIALITY_LEVELS];
  protected readonly employees = signal<Employee[]>([]);
  protected readonly employeeOptions = computed(() =>
    this.employees().map((e) => ({ label: `${e.fullName} (${e.employeeNumber})`, value: e.id })),
  );
  protected readonly documents = signal<EmployeeDocument[]>([]);
  protected readonly uploading = signal(false);
  protected readonly selectedFile = signal<File | null>(null);
  protected readonly filterEmployeeId = signal<string | null>(null);
  protected readonly extractingOcr = signal(false);

  protected readonly uploadForm = this.formBuilder.nonNullable.group({
    employeeId: [null as string | null, Validators.required],
    documentType: [0, Validators.required],
    confidentialityLevel: [1, Validators.required],
    documentNumber: [null as string | null],
    issueDate: [null as string | null],
    expiryDate: [null as string | null],
    issuer: [null as string | null],
    country: [null as string | null],
  });

  constructor() {
    this.employeeService.list(null, null, null, false, 1, 200).subscribe((page) => this.employees.set([...page.items]));
    this.load();
  }

  protected onFileSelected(event: Event): void {
    const input = event.target as HTMLInputElement;
    this.selectedFile.set(input.files?.[0] ?? null);
  }

  protected onFilterEmployeeChange(employeeId: string | null | undefined): void {
    this.filterEmployeeId.set(employeeId ?? null);
    this.load();
  }

  protected extractWithAi(): void {
    const file = this.selectedFile();

    if (!file) {
      return;
    }

    this.extractingOcr.set(true);

    this.documentService.generateOcrExtraction(file).subscribe({
      next: (extraction) => {
        this.uploadForm.patchValue(extraction);
        this.extractingOcr.set(false);
        this.toastService.success('AI extraction complete -- review and edit before uploading.');
      },
      error: () => {
        this.toastService.error('Failed to extract document data with AI.');
        this.extractingOcr.set(false);
      },
    });
  }

  protected upload(): void {
    const file = this.selectedFile();

    if (this.uploadForm.invalid || !file) {
      return;
    }

    const value = this.uploadForm.getRawValue();

    if (!value.employeeId) {
      return;
    }

    this.uploading.set(true);

    this.documentService
      .upload({
        employeeId: value.employeeId,
        documentType: value.documentType,
        documentNumber: value.documentNumber,
        issueDate: value.issueDate,
        expiryDate: value.expiryDate,
        issuer: value.issuer,
        country: value.country,
        confidentialityLevel: value.confidentialityLevel,
        relatedEntityType: null,
        relatedEntityId: null,
        supersedesDocumentId: null,
        file,
      })
      .subscribe({
        next: () => {
          this.toastService.success('Document uploaded.');
          this.uploading.set(false);
          this.uploadForm.reset({ documentType: 0, confidentialityLevel: 1 });
          this.selectedFile.set(null);
          this.load();
        },
        error: () => {
          this.toastService.error('Failed to upload document.');
          this.uploading.set(false);
        },
      });
  }

  protected verify(doc: EmployeeDocument, status: number): void {
    this.documentService.verify(doc.id, status, null).subscribe({
      next: () => {
        this.toastService.success(status === 1 ? 'Document verified.' : 'Document rejected.');
        this.load();
      },
      error: () => this.toastService.error('Failed to update verification status.'),
    });
  }

  protected download(doc: EmployeeDocument): void {
    this.documentService.download(doc.id, doc.fileName);
  }

  private load(): void {
    this.documentService.list(this.filterEmployeeId(), null, true, 1, 200).subscribe((page) => this.documents.set([...page.items]));
  }
}
