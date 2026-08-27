import { ChangeDetectionStrategy, Component, inject, signal } from '@angular/core';
import { FormsModule } from '@angular/forms';
import { AppShellLayoutComponent, ButtonComponent, InputComponent, ToastService } from '@greenland/his-shared';
import { HrNavComponent } from '../shared/hr-nav.component';
import { PolicyDocument } from './policy-document.models';
import { PolicyDocumentService } from './policy-document.service';

@Component({
  selector: 'his-hr-policy-documents-page',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [AppShellLayoutComponent, ButtonComponent, InputComponent, FormsModule, HrNavComponent],
  template: `
    <gl-app-shell-layout>
      <div gl-sidebar-nav>
        <his-hr-nav />
      </div>

      <div class="documents-page">
        <h1>Policy Documents</h1>

        <section class="documents-page__card">
          <h2 class="documents-page__card-title">Ask the AI Policy Assistant</h2>
          <p class="documents-page__empty">Answers using only the uploaded policy documents below -- not general knowledge.</p>

          <gl-input label="Your question" [(ngModel)]="questionInput" [ngModelOptions]="{ standalone: true }" />

          <div class="documents-page__form-actions">
            <gl-button [loading]="asking()" [disabled]="!questionInput" (pressed)="ask()">Ask</gl-button>
          </div>

          @if (answer(); as text) {
            <p class="documents-page__ai-answer">{{ text }}</p>
          }
        </section>

        <div class="documents-page__grid">
          <section class="documents-page__card">
            <h2 class="documents-page__card-title">Upload Policy Document</h2>

            <div class="documents-page__form">
              <gl-input label="Title" [(ngModel)]="uploadTitle" [ngModelOptions]="{ standalone: true }" [required]="true" />
              <gl-input label="Category (optional)" [(ngModel)]="uploadCategory" [ngModelOptions]="{ standalone: true }" />

              <label class="documents-page__field">
                File <span class="documents-page__required" aria-hidden="true">*</span>
                <input type="file" class="documents-page__file-input" (change)="onFileSelected($event)" />
              </label>

              <div class="documents-page__form-actions">
                <gl-button [loading]="uploading()" [disabled]="!uploadTitle || !selectedFile()" (pressed)="upload()">Upload</gl-button>
              </div>
            </div>
          </section>

          <section class="documents-page__card">
            <div class="documents-page__card-header">
              <h2 class="documents-page__card-title">Documents</h2>
              <label class="documents-page__field">
                <input type="checkbox" [(ngModel)]="includeInactive" [ngModelOptions]="{ standalone: true }" (ngModelChange)="load()" />
                Show inactive
              </label>
            </div>

            @if (documents().length === 0) {
              <p class="documents-page__empty">No policy documents uploaded yet.</p>
            } @else {
              <div class="documents-page__table-wrap">
                <table class="documents-page__table">
                  <thead>
                    <tr>
                      <th>Title</th>
                      <th>Category</th>
                      <th>File</th>
                      <th>Status</th>
                      <th class="documents-page__actions-col">Actions</th>
                    </tr>
                  </thead>
                  <tbody>
                    @for (doc of documents(); track doc.id) {
                      <tr>
                        <td>{{ doc.title }}</td>
                        <td>{{ doc.category ?? '—' }}</td>
                        <td>{{ doc.fileName }}</td>
                        <td>{{ doc.isActive ? 'Active' : 'Inactive' }}</td>
                        <td class="documents-page__actions-col">
                          <gl-button variant="ghost" (pressed)="download(doc)">Download</gl-button>
                          @if (doc.isActive) {
                            <gl-button variant="ghost" (pressed)="setActive(doc, false)">Deactivate</gl-button>
                          } @else {
                            <gl-button variant="ghost" (pressed)="setActive(doc, true)">Activate</gl-button>
                          }
                        </td>
                      </tr>
                    }
                  </tbody>
                </table>
              </div>
            }
          </section>
        </div>
      </div>
    </gl-app-shell-layout>
  `,
  styleUrl: '../documents/employee-documents.page.scss',
})
export class PolicyDocumentsPage {
  private readonly policyDocumentService = inject(PolicyDocumentService);
  private readonly toastService = inject(ToastService);

  protected readonly documents = signal<PolicyDocument[]>([]);
  protected readonly uploading = signal(false);
  protected readonly selectedFile = signal<File | null>(null);
  protected readonly asking = signal(false);
  protected readonly answer = signal<string | null>(null);

  protected uploadTitle = '';
  protected uploadCategory = '';
  protected questionInput = '';
  protected includeInactive = false;

  constructor() {
    this.load();
  }

  protected onFileSelected(event: Event): void {
    const input = event.target as HTMLInputElement;
    this.selectedFile.set(input.files?.[0] ?? null);
  }

  protected upload(): void {
    const file = this.selectedFile();

    if (!file || !this.uploadTitle) {
      return;
    }

    this.uploading.set(true);

    this.policyDocumentService.upload(this.uploadTitle, this.uploadCategory || null, file).subscribe({
      next: () => {
        this.toastService.success('Policy document uploaded.');
        this.uploading.set(false);
        this.uploadTitle = '';
        this.uploadCategory = '';
        this.selectedFile.set(null);
        this.load();
      },
      error: () => {
        this.toastService.error('Failed to upload policy document.');
        this.uploading.set(false);
      },
    });
  }

  protected setActive(doc: PolicyDocument, isActive: boolean): void {
    this.policyDocumentService.setActive(doc.id, isActive).subscribe({
      next: () => {
        this.toastService.success(isActive ? 'Document activated.' : 'Document deactivated.');
        this.load();
      },
      error: () => this.toastService.error('Failed to update document status.'),
    });
  }

  protected download(doc: PolicyDocument): void {
    this.policyDocumentService.download(doc.id, doc.fileName);
  }

  protected ask(): void {
    if (!this.questionInput) {
      return;
    }

    this.asking.set(true);
    this.answer.set(null);

    this.policyDocumentService.ask(this.questionInput).subscribe({
      next: (result) => {
        this.answer.set(result.summary);
        this.asking.set(false);
      },
      error: () => {
        this.toastService.error('Failed to get an answer from the AI policy assistant.');
        this.asking.set(false);
      },
    });
  }

  protected load(): void {
    this.policyDocumentService.list(this.includeInactive).subscribe((documents) => this.documents.set([...documents]));
  }
}
