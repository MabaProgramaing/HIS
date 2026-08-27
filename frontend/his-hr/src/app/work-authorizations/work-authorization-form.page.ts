import { ChangeDetectionStrategy, Component, inject, signal } from '@angular/core';
import { ActivatedRoute, Router } from '@angular/router';
import { FormBuilder, FormsModule, ReactiveFormsModule, Validators } from '@angular/forms';
import { AppShellLayoutComponent, ButtonComponent, InputComponent, ToastService } from '@greenland/his-shared';
import { HrNavComponent } from '../shared/hr-nav.component';
import { Employee } from '../employees/employee.models';
import { EmployeeService } from '../employees/employee.service';
import { WORK_AUTHORIZATION_TYPES, WorkAuthorization } from './work-authorization.models';
import { WorkAuthorizationService } from './work-authorization.service';

@Component({
  selector: 'his-hr-work-authorization-form-page',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [AppShellLayoutComponent, ButtonComponent, InputComponent, ReactiveFormsModule, FormsModule, HrNavComponent],
  template: `
    <gl-app-shell-layout>
      <div gl-sidebar-nav>
        <his-hr-nav />
      </div>

      <div class="contract-form">
        <h1>{{ isEditMode() ? 'Work Authorization: ' + (current()?.documentNumber ?? '') : 'New Work Authorization' }}</h1>

        @if (isEditMode() && current(); as wa) {
          <div class="contract-form__status-bar">
            <span>Status: <strong>{{ wa.status }}</strong> (v{{ wa.version }})</span>
            <div class="contract-form__status-actions">
              @if (wa.isCurrentVersion && (wa.status === 'Active' || wa.status === 'Expired')) {
                <gl-button variant="secondary" (pressed)="renewing.set(!renewing())">
                  {{ renewing() ? 'Cancel renewal' : 'Renew' }}
                </gl-button>
              }
              @if (wa.isCurrentVersion && wa.status !== 'Revoked') {
                <gl-button variant="danger" [loading]="actionLoading()" (pressed)="revoke()">Revoke</gl-button>
              }
            </div>
          </div>

          <section class="contract-form__card">
            <div class="contract-form__section-title">Details</div>
            <div class="contract-form__row">
              <div>Employee<br /><strong>{{ wa.employeeName }} ({{ wa.employeeNumber }})</strong></div>
              <div>Type<br /><strong>{{ wa.authorizationType }}</strong></div>
            </div>
            <div class="contract-form__row">
              <div>Document Number<br /><strong>{{ wa.documentNumber }}</strong></div>
              <div>Issuing Authority<br /><strong>{{ wa.issuingAuthority }}</strong></div>
            </div>
            <div class="contract-form__row">
              <div>Sponsor<br /><strong>{{ wa.sponsorName ?? '—' }}</strong></div>
              <div>Issue Date<br /><strong>{{ wa.issueDate ?? '—' }}</strong></div>
            </div>
            <div class="contract-form__row">
              <div>Expiration Date<br /><strong>{{ wa.expirationDate ?? '—' }}</strong></div>
              <div>Notes<br /><strong>{{ wa.notes ?? '—' }}</strong></div>
            </div>
          </section>
        }

        @if (isEditMode() && versionHistory().length > 0) {
          <section class="contract-form__card">
            <div class="contract-form__section-title">Version History</div>
            <div class="credential-form__history">
              @for (v of versionHistory(); track v.id) {
                <div class="credential-form__history-item">
                  <span>
                    v{{ v.version }} — {{ v.authorizationType }} {{ v.documentNumber }} — {{ v.status }}
                    @if (v.id === current()?.id) {
                      (viewing)
                    }
                  </span>
                  <span>{{ v.expirationDate ?? '—' }}</span>
                </div>
              }
            </div>
          </section>
        }

        @if (isEditMode() && renewing()) {
          <form [formGroup]="renewForm" (ngSubmit)="submitRenewal()" class="contract-form__card">
            <div class="contract-form__section-title">Renew Work Authorization</div>
            <div class="contract-form__row">
              <label class="contract-form__field">
                Type <span class="contract-form__required" aria-hidden="true">*</span>
                <select class="contract-form__select" formControlName="authorizationType">
                  @for (t of types; track t.value) {
                    <option [ngValue]="t.value">{{ t.label }}</option>
                  }
                </select>
              </label>
              <gl-input label="Document Number" formControlName="documentNumber" [required]="true" />
            </div>
            <div class="contract-form__row">
              <gl-input label="Issuing Authority" formControlName="issuingAuthority" [required]="true" />
              <gl-input label="Sponsor Name" formControlName="sponsorName" />
            </div>
            <div class="contract-form__row">
              <gl-input label="Issue Date" type="date" placeholder="YYYY-MM-DD" formControlName="issueDate" />
              <gl-input label="Expiration Date" type="date" placeholder="YYYY-MM-DD" formControlName="expirationDate" />
            </div>
            <gl-input label="Notes" formControlName="notes" />
            <div class="contract-form__actions">
              <gl-button [loading]="actionLoading()" [disabled]="renewForm.invalid" (pressed)="submitRenewal()">Create Renewal</gl-button>
            </div>
          </form>
        }

        @if (!isEditMode()) {
          <form [formGroup]="form" (ngSubmit)="save()" class="contract-form__card">
            <div class="contract-form__section-title">Work Authorization</div>

            <div class="contract-form__row">
              <label class="contract-form__field">
                Employee <span class="contract-form__required" aria-hidden="true">*</span>
                <select class="contract-form__select" formControlName="employeeId">
                  <option [ngValue]="null">Select employee...</option>
                  @for (employee of employees(); track employee.id) {
                    <option [ngValue]="employee.id">{{ employee.fullName }} ({{ employee.employeeNumber }})</option>
                  }
                </select>
              </label>
              <label class="contract-form__field">
                Type <span class="contract-form__required" aria-hidden="true">*</span>
                <select class="contract-form__select" formControlName="authorizationType">
                  @for (t of types; track t.value) {
                    <option [ngValue]="t.value">{{ t.label }}</option>
                  }
                </select>
              </label>
            </div>

            <div class="contract-form__row">
              <gl-input label="Document Number" formControlName="documentNumber" [required]="true" />
              <gl-input label="Issuing Authority" formControlName="issuingAuthority" [required]="true" />
            </div>

            <div class="contract-form__row">
              <gl-input label="Sponsor Name" formControlName="sponsorName" />
              <gl-input label="Issue Date" type="date" placeholder="YYYY-MM-DD" formControlName="issueDate" />
            </div>

            <gl-input label="Expiration Date" type="date" placeholder="YYYY-MM-DD" formControlName="expirationDate" />
            <gl-input label="Notes" formControlName="notes" />

            <div class="contract-form__actions">
              <gl-button variant="secondary" (pressed)="cancel()">Cancel</gl-button>
              <gl-button [loading]="saving()" [disabled]="form.invalid" (pressed)="save()">Save</gl-button>
            </div>
          </form>
        }
      </div>
    </gl-app-shell-layout>
  `,
  styleUrl: '../credentials/credential-form.page.scss',
})
export class WorkAuthorizationFormPage {
  private readonly workAuthorizationService = inject(WorkAuthorizationService);
  private readonly employeeService = inject(EmployeeService);
  private readonly toastService = inject(ToastService);
  private readonly router = inject(Router);
  private readonly route = inject(ActivatedRoute);
  private readonly formBuilder = inject(FormBuilder);

  protected readonly types = WORK_AUTHORIZATION_TYPES;
  protected readonly employees = signal<Employee[]>([]);
  protected readonly saving = signal(false);
  protected readonly actionLoading = signal(false);
  protected readonly isEditMode = signal(false);
  protected readonly current = signal<WorkAuthorization | null>(null);
  protected readonly renewing = signal(false);
  protected readonly versionHistory = signal<WorkAuthorization[]>([]);

  private workAuthorizationId: string | null = null;

  protected readonly form = this.formBuilder.nonNullable.group({
    employeeId: [null as string | null, Validators.required],
    authorizationType: [1, Validators.required],
    documentNumber: ['', Validators.required],
    issuingAuthority: ['', Validators.required],
    sponsorName: [null as string | null],
    issueDate: [null as string | null],
    expirationDate: [null as string | null],
    notes: [null as string | null],
  });

  protected readonly renewForm = this.formBuilder.nonNullable.group({
    authorizationType: [1, Validators.required],
    documentNumber: ['', Validators.required],
    issuingAuthority: ['', Validators.required],
    sponsorName: [null as string | null],
    issueDate: [null as string | null],
    expirationDate: [null as string | null],
    notes: [null as string | null],
  });

  constructor() {
    this.employeeService.list(null, null, null, false, 1, 200).subscribe((page) => this.employees.set([...page.items]));

    this.route.paramMap.subscribe((params) => {
      const id = params.get('id');

      if (id) {
        this.workAuthorizationId = id;
        this.isEditMode.set(true);
        this.load();
      }
    });
  }

  protected cancel(): void {
    this.router.navigate(['/work-authorizations']);
  }

  protected save(): void {
    if (this.form.invalid) {
      return;
    }

    const value = this.form.getRawValue();

    if (value.employeeId === null) {
      return;
    }

    this.saving.set(true);

    this.workAuthorizationService
      .create(
        {
          employeeId: value.employeeId,
          authorizationType: value.authorizationType,
          documentNumber: value.documentNumber,
          issuingAuthority: value.issuingAuthority,
          sponsorName: value.sponsorName,
          issueDate: value.issueDate,
          expirationDate: value.expirationDate,
          notes: value.notes,
        },
        crypto.randomUUID(),
      )
      .subscribe({
        next: (result) => {
          this.toastService.success('Work authorization created.');
          this.router.navigate(['/work-authorizations', result.id]);
        },
        error: () => {
          this.toastService.error('Failed to save work authorization.');
          this.saving.set(false);
        },
      });
  }

  protected submitRenewal(): void {
    if (this.renewForm.invalid || !this.workAuthorizationId) {
      return;
    }

    const value = this.renewForm.getRawValue();
    this.actionLoading.set(true);

    this.workAuthorizationService
      .renew(
        {
          workAuthorizationId: this.workAuthorizationId,
          authorizationType: value.authorizationType,
          documentNumber: value.documentNumber,
          issuingAuthority: value.issuingAuthority,
          sponsorName: value.sponsorName,
          issueDate: value.issueDate,
          expirationDate: value.expirationDate,
          notes: value.notes,
        },
        crypto.randomUUID(),
      )
      .subscribe({
        next: (result) => {
          this.toastService.success('Renewal created as the new current version.');
          this.actionLoading.set(false);
          this.router.navigate(['/work-authorizations', result.id]);
        },
        error: () => {
          this.toastService.error('Failed to renew work authorization.');
          this.actionLoading.set(false);
        },
      });
  }

  protected revoke(): void {
    if (!this.workAuthorizationId) {
      return;
    }

    this.actionLoading.set(true);

    this.workAuthorizationService.revoke(this.workAuthorizationId).subscribe({
      next: () => {
        this.toastService.success('Work authorization revoked.');
        this.actionLoading.set(false);
        this.load();
      },
      error: () => {
        this.toastService.error('That action is not valid for this work authorization right now.');
        this.actionLoading.set(false);
      },
    });
  }

  private load(): void {
    if (!this.workAuthorizationId) {
      return;
    }

    this.renewing.set(false);
    this.workAuthorizationService.getById(this.workAuthorizationId).subscribe((wa) => this.applyDetail(wa));
  }

  private applyDetail(wa: WorkAuthorization): void {
    this.current.set(wa);

    this.renewForm.patchValue({
      authorizationType: this.types.find((t) => t.name === wa.authorizationType)?.value ?? 1,
      documentNumber: wa.documentNumber,
      issuingAuthority: wa.issuingAuthority,
      sponsorName: wa.sponsorName,
      issueDate: wa.issueDate,
      expirationDate: wa.expirationDate,
      notes: wa.notes,
    });

    this.loadVersionHistory(wa);
  }

  /** Reconstructs the full renewal chain for `wa` from the employee's whole work-authorization
   * history: the API exposes only a backward `supersedesWorkAuthorizationId` pointer per row, so the
   * chain (older AND newer versions relative to whichever version is currently open) is rebuilt here
   * client-side rather than requiring a dedicated backend endpoint. */
  private loadVersionHistory(wa: WorkAuthorization): void {
    this.workAuthorizationService.list(wa.employeeId, null, false, 1, 100).subscribe((page) => {
      const all = [...page.items];
      const byId = new Map(all.map((item) => [item.id, item]));
      const chain = new Map<string, WorkAuthorization>([[wa.id, wa]]);

      let cursor: WorkAuthorization | undefined = byId.get(wa.id) ?? wa;
      while (cursor?.supersedesWorkAuthorizationId && !chain.has(cursor.supersedesWorkAuthorizationId)) {
        const prior = byId.get(cursor.supersedesWorkAuthorizationId);
        if (!prior) {
          break;
        }
        chain.set(prior.id, prior);
        cursor = prior;
      }

      let changed = true;
      while (changed) {
        changed = false;
        for (const item of all) {
          if (item.supersedesWorkAuthorizationId && chain.has(item.supersedesWorkAuthorizationId) && !chain.has(item.id)) {
            chain.set(item.id, item);
            changed = true;
          }
        }
      }

      this.versionHistory.set([...chain.values()].sort((a, b) => a.version - b.version));
    });
  }
}
