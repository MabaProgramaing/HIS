import { ChangeDetectionStrategy, Component, computed, inject, signal } from '@angular/core';
import { FormsModule } from '@angular/forms';
import {
  AppShellLayoutComponent, ButtonComponent, DataTableCellDirective, DataTableComponent, DataTableFiltersDirective,
  ToastService, type DataTableColumn, type DataTableRowAction,
} from '@greenland/his-shared';
import type { FieldDefinition, FieldOption, FormDefinition } from '@greenland/forms';
import { DynamicFormComponent, FieldRegistryService, buildFormGroup, registerDefaultFields, trackFormInstanceState } from '@greenland/forms';
import { TranslatePipe, TranslateService } from '@ngx-translate/core';
import { SelectModule } from 'primeng/select';
import { HrNavComponent } from '../shared/hr-nav.component';
import { Employee } from '../employees/employee.models';
import { EmployeeService } from '../employees/employee.service';
import { CONFIDENTIALITY_LEVELS, DOCUMENT_TYPES, EmployeeDocument, VERIFICATION_STATUSES } from './document.models';
import { DocumentService } from './document.service';

@Component({
  selector: 'his-hr-employee-documents-page',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [
    AppShellLayoutComponent,
    ButtonComponent,
    DynamicFormComponent,
    FormsModule,
    SelectModule,
    DataTableCellDirective,
    DataTableComponent,
    DataTableFiltersDirective,
    HrNavComponent,
    TranslatePipe,
  ],
  template: `
    <gl-app-shell-layout [showThemeToggle]="true">
      <div gl-sidebar-nav>
        <his-hr-nav />
      </div>

      <div class="documents-page">
        <h1>{{ 'documents.title' | translate }}</h1>

        <div class="documents-page__grid">
          <section class="documents-page__card">
            <h2 class="documents-page__card-title">{{ 'documents.form.cardTitle' | translate }}</h2>

            <form (ngSubmit)="upload()" class="documents-page__form">
              <pf-dynamic-form [definition]="formDefinition()" [form]="uploadForm" />

              <label class="documents-page__field">
                {{ 'documents.form.file' | translate }} <span class="documents-page__required" aria-hidden="true">*</span>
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
                  {{ 'documents.form.extractWithAi' | translate }}
                </gl-button>
                <gl-button [loading]="uploading()" [disabled]="!formState.valid() || !selectedFile()" (pressed)="upload()">
                  {{ 'documents.form.upload' | translate }}
                </gl-button>
              </div>
            </form>
          </section>

          <section class="documents-page__card">
            <gl-data-table
              [items]="documents()"
              [columns]="columns()"
              [lazy]="false"
              [rowKey]="'id'"
              [title]="'documents.list.cardTitle' | translate"
              [showFiltersButton]="true"
              [activeFilterSummary]="activeFilterSummary()"
              (clearFilters)="onFilterEmployeeChange(null)"
              [rowActions]="rowActions()"
            >
              <ng-template glFilters>
                <label class="documents-page__field" for="document-filter-employee">
                  {{ 'documents.list.filterByEmployee' | translate }}
                  <p-select
                    inputId="document-filter-employee"
                    [options]="employees()"
                    optionLabel="fullName"
                    optionValue="id"
                    [ngModel]="filterEmployeeId()"
                    (ngModelChange)="onFilterEmployeeChange($event)"
                    [placeholder]="'documents.list.allEmployees' | translate"
                    [showClear]="true"
                    [filter]="true"
                    fluid
                  />
                </label>
              </ng-template>
              <ng-template glCell="verification" let-doc>
                <span class="documents-page__status" [attr.data-status]="doc.verificationStatus">
                  {{ verificationStatusKey(doc.verificationStatus) | translate }}
                </span>
              </ng-template>
            </gl-data-table>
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
  private readonly translate = inject(TranslateService);

  protected readonly documentTypes = computed(() => {
    this.translate.currentLang();
    return DOCUMENT_TYPES.map((t) => ({ value: t.value, label: this.translate.instant(`documents.types.${t.translationKey}`) }));
  });
  protected readonly documentTypeFieldOptions = computed<readonly FieldOption[]>(() => this.documentTypes().map((t) => ({ id: String(t.value), label: t.label })));
  protected readonly confidentialityLevels = computed(() => {
    this.translate.currentLang();
    return CONFIDENTIALITY_LEVELS.map((c) => ({ value: c.value, label: this.translate.instant(`documents.confidentialityLevels.${c.translationKey}`) }));
  });
  protected readonly confidentialityLevelFieldOptions = computed<readonly FieldOption[]>(() => this.confidentialityLevels().map((c) => ({ id: String(c.value), label: c.label })));
  protected readonly employees = signal<Employee[]>([]);
  protected readonly employeeOptions = computed(() =>
    this.employees().map((e) => ({ label: `${e.fullName} (${e.employeeNumber})`, value: e.id })),
  );
  protected readonly employeeFieldOptions = computed<readonly FieldOption[]>(() => this.employees().map((e) => ({ id: e.id, label: `${e.fullName} (${e.employeeNumber})` })));
  protected readonly documents = signal<EmployeeDocument[]>([]);
  protected readonly uploading = signal(false);
  protected readonly selectedFile = signal<File | null>(null);
  protected readonly filterEmployeeId = signal<string | null>(null);
  protected readonly extractingOcr = signal(false);

  protected readonly activeFilterSummary = computed(() => {
    const id = this.filterEmployeeId();
    const employee = id ? this.employees().find((e) => e.id === id) : null;
    return employee ? [employee.fullName] : [];
  });

  protected readonly columns = computed<DataTableColumn<EmployeeDocument>[]>(() => {
    this.translate.currentLang();
    return [
      { key: 'employee', header: this.translate.instant('documents.form.employee'), alwaysVisible: true, cell: (row) => `${row.employeeName} (${row.employeeNumber})` },
      { key: 'type', header: this.translate.instant('documents.list.columnType'), cell: (row) => this.translate.instant(this.documentTypeKey(row.documentType)) },
      { key: 'file', header: this.translate.instant('documents.list.columnFile'), cell: (row) => row.fileName },
      {
        key: 'version',
        header: this.translate.instant('documents.list.columnVersion'),
        cell: (row) => `v${row.version}${row.isCurrentVersion ? '' : ' ' + this.translate.instant('documents.list.superseded')}`,
      },
      { key: 'expiry', header: this.translate.instant('documents.list.columnExpiry'), cell: (row) => row.expiryDate ?? '—' },
      { key: 'verification', header: this.translate.instant('documents.list.columnVerification'), exportable: false },
    ];
  });

  protected readonly rowActions = computed<DataTableRowAction<EmployeeDocument>[]>(() => {
    this.translate.currentLang();
    return [
      { icon: 'pi pi-download', label: this.translate.instant('documents.list.download'), onClick: (row) => this.download(row) },
      {
        icon: 'pi pi-check',
        label: this.translate.instant('documents.list.verify'),
        severity: 'success',
        visible: (row) => row.verificationStatus === 'Pending',
        onClick: (row) => this.verify(row, 1),
      },
      {
        icon: 'pi pi-times',
        label: this.translate.instant('documents.list.reject'),
        severity: 'danger',
        visible: (row) => row.verificationStatus === 'Pending',
        onClick: (row) => this.verify(row, 2),
      },
    ];
  });

  private static readonly FIELDS: readonly FieldDefinition[] = [
    { key: 'employeeId', fieldType: 'select', required: true },
    { key: 'documentType', fieldType: 'select', required: true },
    { key: 'confidentialityLevel', fieldType: 'select', required: true },
    { key: 'documentNumber', fieldType: 'text' },
    { key: 'issueDate', fieldType: 'date' },
    { key: 'expiryDate', fieldType: 'date' },
    { key: 'issuer', fieldType: 'text' },
    { key: 'country', fieldType: 'text' },
  ];

  protected readonly uploadForm = buildFormGroup({ id: 'employee-document-upload', fields: EmployeeDocumentsPage.FIELDS }, { documentType: '0', confidentialityLevel: '1' });
  protected readonly formState = trackFormInstanceState(this.uploadForm);

  protected readonly formDefinition = computed<FormDefinition>(() => {
    this.translate.currentLang();
    return {
      id: 'employee-document-upload',
      fields: [
        { ...EmployeeDocumentsPage.FIELDS[0], label: this.translate.instant('documents.form.employee'), props: { options: this.employeeFieldOptions(), filter: true, placeholder: this.translate.instant('documents.form.selectEmployee') } },
        { ...EmployeeDocumentsPage.FIELDS[1], label: this.translate.instant('documents.form.documentType'), props: { options: this.documentTypeFieldOptions() } },
        { ...EmployeeDocumentsPage.FIELDS[2], label: this.translate.instant('documents.form.confidentiality'), props: { options: this.confidentialityLevelFieldOptions() } },
        { ...EmployeeDocumentsPage.FIELDS[3], label: this.translate.instant('documents.form.documentNumber') },
        { ...EmployeeDocumentsPage.FIELDS[4], label: this.translate.instant('documents.form.issueDate'), props: { placeholder: this.translate.instant('documents.form.datePlaceholder') } },
        { ...EmployeeDocumentsPage.FIELDS[5], label: this.translate.instant('documents.form.expiryDate'), props: { placeholder: this.translate.instant('documents.form.datePlaceholder') } },
        { ...EmployeeDocumentsPage.FIELDS[6], label: this.translate.instant('documents.form.issuer') },
        { ...EmployeeDocumentsPage.FIELDS[7], label: this.translate.instant('common.country') },
      ],
    };
  });

  constructor() {
    registerDefaultFields(inject(FieldRegistryService));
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

  protected documentTypeKey(name: string): string {
    const match = DOCUMENT_TYPES.find((t) => t.name === name);
    return match ? `documents.types.${match.translationKey}` : name;
  }

  protected verificationStatusKey(name: string): string {
    const match = VERIFICATION_STATUSES.find((s) => s.name === name);
    return match ? `documents.verificationStatuses.${match.translationKey}` : name;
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
        this.toastService.success(this.translate.instant('documents.toast.aiExtractionComplete'));
      },
      error: () => {
        this.toastService.error(this.translate.instant('documents.toast.aiExtractionFailed'));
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
        documentType: Number(value.documentType),
        documentNumber: value.documentNumber,
        issueDate: value.issueDate,
        expiryDate: value.expiryDate,
        issuer: value.issuer,
        country: value.country,
        confidentialityLevel: Number(value.confidentialityLevel),
        relatedEntityType: null,
        relatedEntityId: null,
        supersedesDocumentId: null,
        file,
      })
      .subscribe({
        next: () => {
          this.toastService.success(this.translate.instant('documents.toast.uploaded'));
          this.uploading.set(false);
          this.uploadForm.reset({ documentType: '0', confidentialityLevel: '1' });
          this.selectedFile.set(null);
          this.load();
        },
        error: () => {
          this.toastService.error(this.translate.instant('documents.toast.uploadFailed'));
          this.uploading.set(false);
        },
      });
  }

  protected verify(doc: EmployeeDocument, status: number): void {
    this.documentService.verify(doc.id, status, null).subscribe({
      next: () => {
        this.toastService.success(this.translate.instant(status === 1 ? 'documents.toast.verified' : 'documents.toast.rejected'));
        this.load();
      },
      error: () => this.toastService.error(this.translate.instant('documents.toast.verificationUpdateFailed')),
    });
  }

  protected download(doc: EmployeeDocument): void {
    this.documentService.download(doc.id, doc.fileName);
  }

  private load(): void {
    this.documentService.list(this.filterEmployeeId(), null, true, 1, 200).subscribe((page) => this.documents.set([...page.items]));
  }
}
