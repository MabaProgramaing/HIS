import { ChangeDetectionStrategy, Component, computed, inject, signal } from '@angular/core';
import { ActivatedRoute, Router } from '@angular/router';
import { FormBuilder, FormsModule, ReactiveFormsModule, Validators } from '@angular/forms';
import { AppShellLayoutComponent, ButtonComponent, InputComponent, ToastService } from '@greenland/his-shared';
import { CheckboxModule } from 'primeng/checkbox';
import { SelectModule } from 'primeng/select';
import { HrNavComponent } from '../shared/hr-nav.component';
import { Employee } from '../employees/employee.models';
import { EmployeeService } from '../employees/employee.service';
import { CREDENTIAL_CATEGORIES, Credential, CredentialVerification, PSV_RESULTS } from './credential.models';
import { CredentialService } from './credential.service';
import { DocumentService } from '../documents/document.service';

@Component({
  selector: 'his-hr-credential-form-page',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [
    AppShellLayoutComponent,
    ButtonComponent,
    InputComponent,
    ReactiveFormsModule,
    FormsModule,
    CheckboxModule,
    SelectModule,
    HrNavComponent,
  ],
  template: `
    <gl-app-shell-layout>
      <div gl-sidebar-nav>
        <his-hr-nav />
      </div>

      <div class="contract-form">
        <h1>{{ isEditMode() ? 'Credential ' + credentialNumber() : 'New Credential' }}</h1>

        @if (isEditMode() && status()) {
          <div class="contract-form__status-bar">
            <span>Status: <strong>{{ status() }}</strong> (v{{ version() }})</span>
            <div class="contract-form__status-actions">
              @if (status() === 'Draft') {
                <gl-button [loading]="actionLoading()" (pressed)="submit()">Submit for Verification</gl-button>
              }
              @if (status() === 'Verified') {
                <gl-button variant="secondary" [loading]="actionLoading()" (pressed)="suspend()">Suspend</gl-button>
                <gl-button variant="danger" [loading]="actionLoading()" (pressed)="revoke()">Revoke</gl-button>
              }
              @if (status() === 'Suspended') {
                <gl-button [loading]="actionLoading()" (pressed)="reinstate()">Reinstate</gl-button>
                <gl-button variant="danger" [loading]="actionLoading()" (pressed)="revoke()">Revoke</gl-button>
              }
              @if (status() === 'Verified' || status() === 'Expiring' || status() === 'Expired') {
                <gl-button variant="secondary" (pressed)="renewing.set(!renewing())">
                  {{ renewing() ? 'Cancel renewal' : 'Renew' }}
                </gl-button>
              }
            </div>
          </div>
        }

        @if (isEditMode() && status() === 'PendingVerification' && latestVerification(); as verification) {
          <div class="contract-form__card contract-form__actions-card">
            <div class="contract-form__section-title">Primary Source Verification ({{ verification.status }})</div>

            @if (verification.status === 'Requested') {
              <div class="contract-form__row">
                <gl-input label="Method" [(ngModel)]="verificationMethodInput" [ngModelOptions]="{ standalone: true }" />
                <gl-input label="Source" [(ngModel)]="verificationSourceInput" [ngModelOptions]="{ standalone: true }" />
              </div>
              <div class="contract-form__status-actions">
                <gl-button [loading]="actionLoading()" (pressed)="startVerification(verification.id)">Start Verification</gl-button>
              </div>
            }

            @if (verification.status === 'InProgress') {
              <label class="contract-form__field" for="credential-psv-result">
                Result
                <p-select
                  inputId="credential-psv-result"
                  [(ngModel)]="verificationResultInput"
                  [ngModelOptions]="{ standalone: true }"
                  [options]="psvResults"
                  optionLabel="label"
                  optionValue="value"
                  fluid
                />
              </label>
              <gl-input label="Evidence Notes" [(ngModel)]="evidenceNotesInput" [ngModelOptions]="{ standalone: true }" />
              <label class="contract-form__field" for="credential-psv-verified">
                <p-checkbox
                  inputId="credential-psv-verified"
                  [binary]="true"
                  [(ngModel)]="isPrimarySourceVerifiedInput"
                  [ngModelOptions]="{ standalone: true }"
                />
                Verified against primary source
              </label>
              <div class="contract-form__status-actions">
                <gl-button [loading]="actionLoading()" (pressed)="completeVerification(verification.id)">Complete Verification</gl-button>
              </div>
            }
          </div>
        }

        @if (isEditMode() && verificationHistory().length > 0) {
          <section class="contract-form__card">
            <div class="contract-form__section-title">Verification History</div>
            <div class="credential-form__history">
              @for (v of verificationHistory(); track v.id) {
                <div class="credential-form__history-item">
                  <span>{{ v.status }} — requested by {{ v.requestedBy }}</span>
                  <span>{{ v.requestedAt.substring(0, 10) }}</span>
                </div>
              }
            </div>
          </section>
        }

        @if (isEditMode() && renewing()) {
          <form [formGroup]="renewForm" (ngSubmit)="submitRenewal()" class="contract-form__card">
            <div class="contract-form__section-title">Renew Credential</div>
            <div class="contract-form__row">
              <gl-input label="New Credential Number" formControlName="credentialNumber" [required]="true" />
              <gl-input label="Issuing Authority" formControlName="issuingAuthority" [required]="true" />
            </div>
            <div class="contract-form__row">
              <gl-input label="Issue Date" type="date" placeholder="YYYY-MM-DD" formControlName="issueDate" />
              <gl-input label="Expiry Date" type="date" placeholder="YYYY-MM-DD" formControlName="expiryDate" />
            </div>
            <div class="contract-form__actions">
              <gl-button [loading]="actionLoading()" [disabled]="renewForm.invalid" (pressed)="submitRenewal()">Create Renewal</gl-button>
            </div>
          </form>
        }

        @if (!isEditMode() || status() === 'Draft') {
          <form [formGroup]="form" (ngSubmit)="save()" class="contract-form__card">
            <div class="contract-form__section-title">Credential</div>

            <div class="contract-form__row">
              <label class="contract-form__field" for="credential-employee">
                Employee <span class="contract-form__required" aria-hidden="true">*</span>
                <p-select
                  inputId="credential-employee"
                  formControlName="employeeId"
                  [options]="employeeOptions()"
                  optionLabel="label"
                  optionValue="value"
                  placeholder="Select employee..."
                  [filter]="true"
                  fluid
                />
              </label>
              <label class="contract-form__field" for="credential-category">
                Category <span class="contract-form__required" aria-hidden="true">*</span>
                <p-select
                  inputId="credential-category"
                  formControlName="category"
                  [options]="categories"
                  optionLabel="label"
                  optionValue="value"
                  fluid
                />
              </label>
            </div>

            <div class="contract-form__row">
              <label class="contract-form__field">
                Extract from Document (optional)
                <input type="file" (change)="onCredentialFileSelected($event)" />
              </label>
              <gl-button
                type="button"
                variant="secondary"
                [loading]="extractingCredentialOcr()"
                [disabled]="!credentialFile()"
                (pressed)="extractCredentialFromDocument()"
              >
                Extract with AI (OCR)
              </gl-button>
            </div>

            <div class="contract-form__row">
              <gl-input label="Credential Number" formControlName="credentialNumber" [required]="true" />
              <gl-input label="Issuing Authority" formControlName="issuingAuthority" [required]="true" />
            </div>

            <div class="contract-form__row">
              <gl-input label="Issuing Country" formControlName="issuingCountry" />
              <gl-input label="Issue Date" type="date" placeholder="YYYY-MM-DD" formControlName="issueDate" />
            </div>

            <gl-input label="Expiry Date" type="date" placeholder="YYYY-MM-DD" formControlName="expiryDate" />
            <gl-input label="Notes" formControlName="notes" />
            <gl-input label="Restrictions" formControlName="restrictions" />

            <div class="contract-form__actions">
              <gl-button variant="secondary" (pressed)="cancel()">Cancel</gl-button>
              <gl-button [loading]="saving()" [disabled]="form.invalid" (pressed)="save()">Save</gl-button>
            </div>
          </form>
        }
      </div>
    </gl-app-shell-layout>
  `,
  styleUrl: './credential-form.page.scss',
})
export class CredentialFormPage {
  private readonly credentialService = inject(CredentialService);
  private readonly documentService = inject(DocumentService);
  private readonly employeeService = inject(EmployeeService);
  private readonly toastService = inject(ToastService);
  private readonly router = inject(Router);
  private readonly route = inject(ActivatedRoute);
  private readonly formBuilder = inject(FormBuilder);

  protected readonly categories = [...CREDENTIAL_CATEGORIES];
  protected readonly psvResults = [...PSV_RESULTS];
  protected readonly employees = signal<Employee[]>([]);
  protected readonly employeeOptions = computed(() =>
    this.employees().map((e) => ({ label: `${e.fullName} (${e.employeeNumber})`, value: e.id })),
  );
  protected readonly verificationHistory = signal<CredentialVerification[]>([]);
  protected readonly saving = signal(false);
  protected readonly actionLoading = signal(false);
  protected readonly credentialFile = signal<File | null>(null);
  protected readonly extractingCredentialOcr = signal(false);
  protected readonly isEditMode = signal(false);
  protected readonly status = signal<string | null>(null);
  protected readonly version = signal(1);
  protected readonly credentialNumber = signal('');
  protected readonly renewing = signal(false);

  protected verificationMethodInput = '';
  protected verificationSourceInput = '';
  protected verificationResultInput = 3;
  protected evidenceNotesInput = '';
  protected isPrimarySourceVerifiedInput = true;

  private credentialId: string | null = null;

  protected readonly form = this.formBuilder.nonNullable.group({
    employeeId: [null as string | null, Validators.required],
    category: [1, Validators.required],
    credentialNumber: ['', Validators.required],
    issuingAuthority: ['', Validators.required],
    issuingCountry: [null as string | null],
    issueDate: [null as string | null],
    expiryDate: [null as string | null],
    notes: [null as string | null],
    restrictions: [null as string | null],
  });

  protected readonly renewForm = this.formBuilder.nonNullable.group({
    credentialNumber: ['', Validators.required],
    issuingAuthority: ['', Validators.required],
    issueDate: [null as string | null],
    expiryDate: [null as string | null],
  });

  protected get latestVerification(): () => CredentialVerification | null {
    return () => {
      const history = this.verificationHistory();
      return history.length === 0 ? null : history[history.length - 1];
    };
  }

  constructor() {
    this.employeeService.list(null, null, null, false, 1, 200).subscribe((page) => this.employees.set([...page.items]));

    this.route.paramMap.subscribe((params) => {
      const id = params.get('id');

      if (id) {
        this.credentialId = id;
        this.isEditMode.set(true);
        this.form.controls.employeeId.disable();
        this.load();
      }
    });
  }

  private load(): void {
    if (!this.credentialId) {
      return;
    }

    this.renewing.set(false);
    this.credentialService.getById(this.credentialId).subscribe((detail) => this.applyDetail(detail));
  }

  private applyDetail(detail: { credential: Credential; verificationHistory: CredentialVerification[] }): void {
    const c = detail.credential;
    this.status.set(c.status);
    this.version.set(c.version);
    this.credentialNumber.set(c.credentialNumber);
    this.verificationHistory.set([...detail.verificationHistory]);
    this.employees.set([{ id: c.employeeId, fullName: c.employeeName, employeeNumber: c.employeeNumber } as Employee]);

    this.form.patchValue({
      employeeId: c.employeeId,
      category: this.categories.find((cat) => cat.name === c.category)?.value ?? 1,
      credentialNumber: c.credentialNumber,
      issuingAuthority: c.issuingAuthority,
      issuingCountry: c.issuingCountry,
      issueDate: c.issueDate,
      expiryDate: c.expiryDate,
      notes: c.notes,
      restrictions: c.restrictions,
    });

    this.renewForm.patchValue({
      credentialNumber: c.credentialNumber,
      issuingAuthority: c.issuingAuthority,
    });
  }

  protected cancel(): void {
    this.router.navigate(['/credentials']);
  }

  protected onCredentialFileSelected(event: Event): void {
    const input = event.target as HTMLInputElement;
    this.credentialFile.set(input.files?.[0] ?? null);
  }

  protected extractCredentialFromDocument(): void {
    const file = this.credentialFile();

    if (!file) {
      return;
    }

    this.extractingCredentialOcr.set(true);

    this.documentService.generateOcrExtraction(file).subscribe({
      next: (extraction) => {
        this.form.patchValue({
          credentialNumber: extraction.documentNumber ?? undefined,
          issuingAuthority: extraction.issuer ?? undefined,
          issuingCountry: extraction.country,
          issueDate: extraction.issueDate,
          expiryDate: extraction.expiryDate,
        });
        this.extractingCredentialOcr.set(false);
        this.toastService.success('AI extraction complete -- review and edit before saving.');
      },
      error: () => {
        this.toastService.error('Failed to extract credential data with AI.');
        this.extractingCredentialOcr.set(false);
      },
    });
  }

  protected save(): void {
    if (this.form.invalid) {
      return;
    }

    const value = this.form.getRawValue();
    this.saving.set(true);

    if (this.isEditMode() && this.credentialId) {
      this.credentialService
        .update({
          id: this.credentialId,
          category: value.category,
          credentialNumber: value.credentialNumber,
          issuingAuthority: value.issuingAuthority,
          issuingCountry: value.issuingCountry,
          issueDate: value.issueDate,
          expiryDate: value.expiryDate,
          notes: value.notes,
          restrictions: value.restrictions,
        })
        .subscribe({
          next: () => {
            this.toastService.success('Credential updated.');
            this.load();
            this.saving.set(false);
          },
          error: () => {
            this.toastService.error('Failed to save credential.');
            this.saving.set(false);
          },
        });
      return;
    }

    if (value.employeeId === null) {
      return;
    }

    this.credentialService
      .create(
        {
          employeeId: value.employeeId,
          category: value.category,
          credentialNumber: value.credentialNumber,
          issuingAuthority: value.issuingAuthority,
          issuingCountry: value.issuingCountry,
          issueDate: value.issueDate,
          expiryDate: value.expiryDate,
          notes: value.notes,
          restrictions: value.restrictions,
        },
        crypto.randomUUID(),
      )
      .subscribe({
        next: (result) => {
          this.toastService.success('Credential created.');
          this.router.navigate(['/credentials', result.id]);
        },
        error: () => {
          this.toastService.error('Failed to save credential.');
          this.saving.set(false);
        },
      });
  }

  protected submit(): void {
    if (!this.credentialId) {
      return;
    }

    this.actionLoading.set(true);

    this.credentialService.submitForVerification(this.credentialId, crypto.randomUUID()).subscribe({
      next: () => {
        this.toastService.success('Submitted for verification.');
        this.actionLoading.set(false);
        this.load();
      },
      error: () => {
        this.toastService.error('Failed to submit for verification.');
        this.actionLoading.set(false);
      },
    });
  }

  protected startVerification(verificationId: string): void {
    this.actionLoading.set(true);

    this.credentialService.startVerification(verificationId, this.verificationMethodInput || null, this.verificationSourceInput || null).subscribe({
      next: () => {
        this.toastService.success('Verification started.');
        this.actionLoading.set(false);
        this.load();
      },
      error: () => {
        this.toastService.error('Failed to start verification.');
        this.actionLoading.set(false);
      },
    });
  }

  protected completeVerification(verificationId: string): void {
    this.actionLoading.set(true);

    this.credentialService
      .completeVerification(verificationId, this.verificationResultInput, this.evidenceNotesInput || null, this.isPrimarySourceVerifiedInput)
      .subscribe({
        next: () => {
          this.toastService.success('Verification completed.');
          this.actionLoading.set(false);
          this.load();
        },
        error: () => {
          this.toastService.error('Failed to complete verification.');
          this.actionLoading.set(false);
        },
      });
  }

  protected suspend(): void {
    this.runAction(this.credentialService.suspend(this.credentialId as string), 'Credential suspended.');
  }

  protected reinstate(): void {
    this.runAction(this.credentialService.reinstate(this.credentialId as string), 'Credential reinstated.');
  }

  protected revoke(): void {
    this.runAction(this.credentialService.revoke(this.credentialId as string), 'Credential revoked.');
  }

  protected submitRenewal(): void {
    if (this.renewForm.invalid || !this.credentialId) {
      return;
    }

    const value = this.renewForm.getRawValue();
    this.actionLoading.set(true);

    this.credentialService
      .renew(
        {
          credentialId: this.credentialId,
          credentialNumber: value.credentialNumber,
          issuingAuthority: value.issuingAuthority,
          issuingCountry: null,
          issueDate: value.issueDate,
          expiryDate: value.expiryDate,
          notes: null,
          restrictions: null,
        },
        crypto.randomUUID(),
      )
      .subscribe({
        next: (result) => {
          this.toastService.success('Renewal created as a new draft credential.');
          this.actionLoading.set(false);
          this.router.navigate(['/credentials', result.id]);
        },
        error: () => {
          this.toastService.error('Failed to renew credential.');
          this.actionLoading.set(false);
        },
      });
  }

  private runAction(request$: import('rxjs').Observable<void>, successMessage: string): void {
    if (!this.credentialId) {
      return;
    }

    this.actionLoading.set(true);

    request$.subscribe({
      next: () => {
        this.toastService.success(successMessage);
        this.actionLoading.set(false);
        this.load();
      },
      error: () => {
        this.toastService.error('That action is not valid for this credential right now.');
        this.actionLoading.set(false);
      },
    });
  }
}
