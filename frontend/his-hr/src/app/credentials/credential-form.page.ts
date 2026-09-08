import { ChangeDetectionStrategy, Component, computed, inject, signal } from '@angular/core';
import { ActivatedRoute, Router } from '@angular/router';
import { FormBuilder, FormsModule, ReactiveFormsModule, Validators } from '@angular/forms';
import { AppShellLayoutComponent, ButtonComponent, InputComponent, statusBadgeTone, ToastService } from '@greenland/his-shared';
import { TranslatePipe, TranslateService } from '@ngx-translate/core';
import { CheckboxModule } from 'primeng/checkbox';
import { SelectModule } from 'primeng/select';
import { HrNavComponent } from '../shared/hr-nav.component';
import { Employee } from '../employees/employee.models';
import { EmployeeService } from '../employees/employee.service';
import { CREDENTIAL_CATEGORIES, CREDENTIAL_STATUSES, Credential, CredentialVerification, PSV_RESULTS, PSV_STATUSES } from './credential.models';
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
    TranslatePipe,
  ],
  template: `
    <gl-app-shell-layout [showThemeToggle]="true">
      <div gl-sidebar-nav>
        <his-hr-nav />
      </div>

      <div class="contract-form">
        <h1>
          {{
            isEditMode()
              ? translate.instant('credentials.form.editTitle', { number: credentialNumber() })
              : ('credentials.form.newTitle' | translate)
          }}
        </h1>

        @if (isEditMode() && status()) {
          <div class="contract-form__status-bar">
            <span>
              {{ 'common.status' | translate }}: <span class="contract-form__badge" [class]="'contract-form__badge--' + badgeTone(status())">{{ statusLabel(status()) }}</span>
              ({{ translate.instant('credentials.form.versionLabel', { version: version() }) }})
            </span>
            <div class="contract-form__status-actions">
              @if (status() === 'Draft') {
                <gl-button [loading]="actionLoading()" (pressed)="submit()">{{ 'credentials.form.submitForVerification' | translate }}</gl-button>
              }
              @if (status() === 'Verified') {
                <gl-button variant="secondary" [loading]="actionLoading()" (pressed)="suspend()">{{ 'credentials.form.suspend' | translate }}</gl-button>
                <gl-button variant="danger" [loading]="actionLoading()" (pressed)="revoke()">{{ 'credentials.form.revoke' | translate }}</gl-button>
              }
              @if (status() === 'Suspended') {
                <gl-button [loading]="actionLoading()" (pressed)="reinstate()">{{ 'credentials.form.reinstate' | translate }}</gl-button>
                <gl-button variant="danger" [loading]="actionLoading()" (pressed)="revoke()">{{ 'credentials.form.revoke' | translate }}</gl-button>
              }
              @if (status() === 'Verified' || status() === 'Expiring' || status() === 'Expired') {
                <gl-button variant="secondary" (pressed)="renewing.set(!renewing())">
                  {{ (renewing() ? 'credentials.form.cancelRenewal' : 'credentials.form.renew') | translate }}
                </gl-button>
              }
            </div>
          </div>
        }

        @if (isEditMode() && status() === 'PendingVerification' && latestVerification(); as verification) {
          <div class="contract-form__card contract-form__actions-card">
            <div class="contract-form__section-title">
              {{ translate.instant('credentials.form.psvSectionTitle', { status: psvStatusLabel(verification.status) }) }}
            </div>

            @if (verification.status === 'Requested') {
              <div class="contract-form__row">
                <gl-input [label]="'credentials.form.method' | translate" [(ngModel)]="verificationMethodInput" [ngModelOptions]="{ standalone: true }" />
                <gl-input [label]="'credentials.form.source' | translate" [(ngModel)]="verificationSourceInput" [ngModelOptions]="{ standalone: true }" />
              </div>
              <div class="contract-form__status-actions">
                <gl-button [loading]="actionLoading()" (pressed)="startVerification(verification.id)">
                  {{ 'credentials.form.startVerification' | translate }}
                </gl-button>
              </div>
            }

            @if (verification.status === 'InProgress') {
              <label class="contract-form__field" for="credential-psv-result">
                {{ 'credentials.form.result' | translate }}
                <p-select
                  inputId="credential-psv-result"
                  [(ngModel)]="verificationResultInput"
                  [ngModelOptions]="{ standalone: true }"
                  [options]="psvResults()"
                  optionLabel="label"
                  optionValue="value"
                  fluid
                />
              </label>
              <gl-input [label]="'credentials.form.evidenceNotes' | translate" [(ngModel)]="evidenceNotesInput" [ngModelOptions]="{ standalone: true }" />
              <label class="contract-form__field" for="credential-psv-verified">
                <p-checkbox
                  inputId="credential-psv-verified"
                  [binary]="true"
                  [(ngModel)]="isPrimarySourceVerifiedInput"
                  [ngModelOptions]="{ standalone: true }"
                />
                {{ 'credentials.form.verifiedAgainstPrimarySource' | translate }}
              </label>
              <div class="contract-form__status-actions">
                <gl-button [loading]="actionLoading()" (pressed)="completeVerification(verification.id)">
                  {{ 'credentials.form.completeVerification' | translate }}
                </gl-button>
              </div>
            }
          </div>
        }

        @if (isEditMode() && verificationHistory().length > 0) {
          <section class="contract-form__card">
            <div class="contract-form__section-title">{{ 'credentials.form.verificationHistoryTitle' | translate }}</div>
            <div class="credential-form__history">
              @for (v of verificationHistory(); track v.id) {
                <div class="credential-form__history-item">
                  <span>{{ translate.instant('credentials.form.historyItem', { status: psvStatusLabel(v.status), requestedBy: v.requestedBy }) }}</span>
                  <span>{{ v.requestedAt.substring(0, 10) }}</span>
                </div>
              }
            </div>
          </section>
        }

        @if (isEditMode() && renewing()) {
          <form [formGroup]="renewForm" (ngSubmit)="submitRenewal()" class="contract-form__card">
            <div class="contract-form__section-title">{{ 'credentials.form.renewTitle' | translate }}</div>
            <div class="contract-form__row">
              <gl-input [label]="'credentials.form.newCredentialNumber' | translate" formControlName="credentialNumber" [required]="true" />
              <gl-input [label]="'credentials.form.issuingAuthority' | translate" formControlName="issuingAuthority" [required]="true" />
            </div>
            <div class="contract-form__row">
              <gl-input [label]="'credentials.form.issueDate' | translate" type="date" placeholder="YYYY-MM-DD" formControlName="issueDate" />
              <gl-input [label]="'credentials.form.expiryDate' | translate" type="date" placeholder="YYYY-MM-DD" formControlName="expiryDate" />
            </div>
            <div class="contract-form__actions">
              <gl-button [loading]="actionLoading()" [disabled]="renewForm.invalid" (pressed)="submitRenewal()">
                {{ 'credentials.form.createRenewal' | translate }}
              </gl-button>
            </div>
          </form>
        }

        @if (!isEditMode() || status() === 'Draft') {
          <form [formGroup]="form" (ngSubmit)="save()" class="contract-form__card">
            <div class="contract-form__section-title">{{ 'credentials.form.sectionTitle' | translate }}</div>

            <div class="contract-form__row">
              <label class="contract-form__field" for="credential-employee">
                {{ 'credentials.form.employee' | translate }} <span class="contract-form__required" aria-hidden="true">*</span>
                <p-select
                  inputId="credential-employee"
                  formControlName="employeeId"
                  [options]="employeeOptions()"
                  optionLabel="label"
                  optionValue="value"
                  [placeholder]="'credentials.form.selectEmployee' | translate"
                  [filter]="true"
                  fluid
                />
              </label>
              <label class="contract-form__field" for="credential-category">
                {{ 'credentials.form.category' | translate }} <span class="contract-form__required" aria-hidden="true">*</span>
                <p-select
                  inputId="credential-category"
                  formControlName="category"
                  [options]="categories()"
                  optionLabel="label"
                  optionValue="value"
                  fluid
                />
              </label>
            </div>

            <div class="contract-form__row">
              <label class="contract-form__field">
                {{ 'credentials.form.extractFromDocument' | translate }}
                <input type="file" (change)="onCredentialFileSelected($event)" />
              </label>
              <gl-button
                type="button"
                variant="secondary"
                [loading]="extractingCredentialOcr()"
                [disabled]="!credentialFile()"
                (pressed)="extractCredentialFromDocument()"
              >
                {{ 'credentials.form.extractWithAi' | translate }}
              </gl-button>
            </div>

            <div class="contract-form__row">
              <gl-input [label]="'credentials.form.credentialNumber' | translate" formControlName="credentialNumber" [required]="true" />
              <gl-input [label]="'credentials.form.issuingAuthority' | translate" formControlName="issuingAuthority" [required]="true" />
            </div>

            <div class="contract-form__row">
              <gl-input [label]="'credentials.form.issuingCountry' | translate" formControlName="issuingCountry" />
              <gl-input [label]="'credentials.form.issueDate' | translate" type="date" placeholder="YYYY-MM-DD" formControlName="issueDate" />
            </div>

            <gl-input [label]="'credentials.form.expiryDate' | translate" type="date" placeholder="YYYY-MM-DD" formControlName="expiryDate" />
            <gl-input [label]="'credentials.form.notes' | translate" formControlName="notes" />
            <gl-input [label]="'credentials.form.restrictions' | translate" formControlName="restrictions" />

            <div class="contract-form__actions">
              <gl-button variant="secondary" (pressed)="cancel()">{{ 'common.cancel' | translate }}</gl-button>
              <gl-button [loading]="saving()" [disabled]="form.invalid" (pressed)="save()">{{ 'common.save' | translate }}</gl-button>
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
  protected readonly translate = inject(TranslateService);

  protected readonly badgeTone = statusBadgeTone;

  protected readonly categories = computed(() => {
    this.translate.currentLang();
    return CREDENTIAL_CATEGORIES.map((c) => ({ value: c.value, label: this.translate.instant(`privileges.credentialCategories.${c.translationKey}`) }));
  });
  protected readonly psvResults = computed(() => {
    this.translate.currentLang();
    return PSV_RESULTS.map((r) => ({ value: r.value, label: this.translate.instant(`credentials.psvStatuses.${r.translationKey}`) }));
  });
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

  protected statusLabel(status: string | null): string {
    if (!status) {
      return '';
    }

    const match = CREDENTIAL_STATUSES.find((s) => s.name === status);
    return match ? this.translate.instant(`credentials.verificationStatuses.${match.translationKey}`) : status;
  }

  protected psvStatusLabel(status: string): string {
    const match = PSV_STATUSES.find((s) => s.name === status);
    return match ? this.translate.instant(`credentials.psvStatuses.${match.translationKey}`) : status;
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
      category: CREDENTIAL_CATEGORIES.find((cat) => cat.name === c.category)?.value ?? 1,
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
        this.toastService.success(this.translate.instant('credentials.toast.ocrExtracted'));
      },
      error: () => {
        this.toastService.error(this.translate.instant('credentials.toast.ocrFailed'));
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
            this.toastService.success(this.translate.instant('credentials.toast.updated'));
            this.load();
            this.saving.set(false);
          },
          error: () => {
            this.toastService.error(this.translate.instant('credentials.toast.saveFailed'));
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
          this.toastService.success(this.translate.instant('credentials.toast.created'));
          this.router.navigate(['/credentials', result.id]);
        },
        error: () => {
          this.toastService.error(this.translate.instant('credentials.toast.saveFailed'));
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
        this.toastService.success(this.translate.instant('credentials.toast.submitted'));
        this.actionLoading.set(false);
        this.load();
      },
      error: () => {
        this.toastService.error(this.translate.instant('credentials.toast.submitFailed'));
        this.actionLoading.set(false);
      },
    });
  }

  protected startVerification(verificationId: string): void {
    this.actionLoading.set(true);

    this.credentialService.startVerification(verificationId, this.verificationMethodInput || null, this.verificationSourceInput || null).subscribe({
      next: () => {
        this.toastService.success(this.translate.instant('credentials.toast.verificationStarted'));
        this.actionLoading.set(false);
        this.load();
      },
      error: () => {
        this.toastService.error(this.translate.instant('credentials.toast.verificationStartFailed'));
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
          this.toastService.success(this.translate.instant('credentials.toast.verificationCompleted'));
          this.actionLoading.set(false);
          this.load();
        },
        error: () => {
          this.toastService.error(this.translate.instant('credentials.toast.verificationCompleteFailed'));
          this.actionLoading.set(false);
        },
      });
  }

  protected suspend(): void {
    this.runAction(this.credentialService.suspend(this.credentialId as string), 'credentials.toast.suspended');
  }

  protected reinstate(): void {
    this.runAction(this.credentialService.reinstate(this.credentialId as string), 'credentials.toast.reinstated');
  }

  protected revoke(): void {
    this.runAction(this.credentialService.revoke(this.credentialId as string), 'credentials.toast.revoked');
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
          this.toastService.success(this.translate.instant('credentials.toast.renewalCreated'));
          this.actionLoading.set(false);
          this.router.navigate(['/credentials', result.id]);
        },
        error: () => {
          this.toastService.error(this.translate.instant('credentials.toast.renewFailed'));
          this.actionLoading.set(false);
        },
      });
  }

  private runAction(request$: import('rxjs').Observable<void>, successMessageKey: string): void {
    if (!this.credentialId) {
      return;
    }

    this.actionLoading.set(true);

    request$.subscribe({
      next: () => {
        this.toastService.success(this.translate.instant(successMessageKey));
        this.actionLoading.set(false);
        this.load();
      },
      error: () => {
        this.toastService.error(this.translate.instant('credentials.toast.actionInvalid'));
        this.actionLoading.set(false);
      },
    });
  }
}
