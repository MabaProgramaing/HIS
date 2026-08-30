import { ChangeDetectionStrategy, Component, computed, inject, signal } from '@angular/core';
import { ActivatedRoute, Router } from '@angular/router';
import { FormBuilder, FormsModule, ReactiveFormsModule, Validators } from '@angular/forms';
import { AppShellLayoutComponent, ButtonComponent, InputComponent, ToastService } from '@greenland/his-shared';
import { TranslatePipe, TranslateService } from '@ngx-translate/core';
import { HrNavComponent } from '../shared/hr-nav.component';
import { Employee } from '../employees/employee.models';
import { EmployeeService } from '../employees/employee.service';
import { WORK_AUTHORIZATION_STATUSES, WORK_AUTHORIZATION_TYPES, WorkAuthorization } from './work-authorization.models';
import { WorkAuthorizationService } from './work-authorization.service';

@Component({
  selector: 'his-hr-work-authorization-form-page',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [AppShellLayoutComponent, ButtonComponent, InputComponent, ReactiveFormsModule, FormsModule, HrNavComponent, TranslatePipe],
  template: `
    <gl-app-shell-layout>
      <div gl-sidebar-nav>
        <his-hr-nav />
      </div>

      <div class="contract-form">
        <h1>
          {{
            translate.instant(isEditMode() ? 'workAuthorizations.form.editTitle' : 'workAuthorizations.form.newTitle', {
              number: current()?.documentNumber ?? ''
            })
          }}
        </h1>

        @if (isEditMode() && current(); as wa) {
          <div class="contract-form__status-bar">
            <span>
              {{ 'common.status' | translate }}: <strong>{{ lookupLabel(WORK_AUTHORIZATION_STATUSES, wa.status, 'workAuthorizations.statuses') }}</strong>
              ({{ translate.instant('workAuthorizations.form.versionLabel', { version: wa.version }) }})
            </span>
            <div class="contract-form__status-actions">
              @if (wa.isCurrentVersion && (wa.status === 'Active' || wa.status === 'Expired')) {
                <gl-button variant="secondary" (pressed)="renewing.set(!renewing())">
                  {{ (renewing() ? 'workAuthorizations.form.cancelRenewal' : 'workAuthorizations.form.renewButton') | translate }}
                </gl-button>
              }
              @if (wa.isCurrentVersion && wa.status !== 'Revoked') {
                <gl-button variant="danger" [loading]="actionLoading()" (pressed)="revoke()">{{ 'workAuthorizations.form.revokeButton' | translate }}</gl-button>
              }
            </div>
          </div>

          <section class="contract-form__card">
            <div class="contract-form__section-title">{{ 'workAuthorizations.form.sectionDetails' | translate }}</div>
            <div class="contract-form__row">
              <div>{{ 'workAuthorizations.form.employee' | translate }}<br /><strong>{{ wa.employeeName }} ({{ wa.employeeNumber }})</strong></div>
              <div>{{ 'common.type' | translate }}<br /><strong>{{ lookupLabel(WORK_AUTHORIZATION_TYPES, wa.authorizationType, 'workAuthorizations.types') }}</strong></div>
            </div>
            <div class="contract-form__row">
              <div>{{ 'workAuthorizations.form.documentNumber' | translate }}<br /><strong>{{ wa.documentNumber }}</strong></div>
              <div>{{ 'workAuthorizations.form.issuingAuthority' | translate }}<br /><strong>{{ wa.issuingAuthority }}</strong></div>
            </div>
            <div class="contract-form__row">
              <div>{{ 'workAuthorizations.form.sponsor' | translate }}<br /><strong>{{ wa.sponsorName ?? '—' }}</strong></div>
              <div>{{ 'workAuthorizations.form.issueDate' | translate }}<br /><strong>{{ wa.issueDate ?? '—' }}</strong></div>
            </div>
            <div class="contract-form__row">
              <div>{{ 'workAuthorizations.form.expirationDate' | translate }}<br /><strong>{{ wa.expirationDate ?? '—' }}</strong></div>
              <div>{{ 'workAuthorizations.form.notes' | translate }}<br /><strong>{{ wa.notes ?? '—' }}</strong></div>
            </div>
          </section>
        }

        @if (isEditMode() && versionHistory().length > 0) {
          <section class="contract-form__card">
            <div class="contract-form__section-title">{{ 'workAuthorizations.form.sectionVersionHistory' | translate }}</div>
            <div class="credential-form__history">
              @for (v of versionHistory(); track v.id) {
                <div class="credential-form__history-item">
                  <span>
                    {{ translate.instant('workAuthorizations.form.versionLabel', { version: v.version }) }} —
                    {{ lookupLabel(WORK_AUTHORIZATION_TYPES, v.authorizationType, 'workAuthorizations.types') }} {{ v.documentNumber }} —
                    {{ lookupLabel(WORK_AUTHORIZATION_STATUSES, v.status, 'workAuthorizations.statuses') }}
                    @if (v.id === current()?.id) {
                      {{ 'workAuthorizations.form.viewingSuffix' | translate }}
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
            <div class="contract-form__section-title">{{ 'workAuthorizations.form.sectionRenew' | translate }}</div>
            <div class="contract-form__row">
              <label class="contract-form__field">
                {{ 'common.type' | translate }} <span class="contract-form__required" aria-hidden="true">*</span>
                <select class="contract-form__select" formControlName="authorizationType">
                  @for (t of typeOptions(); track t.value) {
                    <option [ngValue]="t.value">{{ t.label }}</option>
                  }
                </select>
              </label>
              <gl-input [label]="'workAuthorizations.form.documentNumber' | translate" formControlName="documentNumber" [required]="true" />
            </div>
            <div class="contract-form__row">
              <gl-input [label]="'workAuthorizations.form.issuingAuthority' | translate" formControlName="issuingAuthority" [required]="true" />
              <gl-input [label]="'workAuthorizations.form.sponsorName' | translate" formControlName="sponsorName" />
            </div>
            <div class="contract-form__row">
              <gl-input [label]="'workAuthorizations.form.issueDate' | translate" type="date" placeholder="YYYY-MM-DD" formControlName="issueDate" />
              <gl-input [label]="'workAuthorizations.form.expirationDate' | translate" type="date" placeholder="YYYY-MM-DD" formControlName="expirationDate" />
            </div>
            <gl-input [label]="'workAuthorizations.form.notes' | translate" formControlName="notes" />
            <div class="contract-form__actions">
              <gl-button [loading]="actionLoading()" [disabled]="renewForm.invalid" (pressed)="submitRenewal()">{{ 'workAuthorizations.form.createRenewalButton' | translate }}</gl-button>
            </div>
          </form>
        }

        @if (!isEditMode()) {
          <form [formGroup]="form" (ngSubmit)="save()" class="contract-form__card">
            <div class="contract-form__section-title">{{ 'workAuthorizations.form.sectionWorkAuthorization' | translate }}</div>

            <div class="contract-form__row">
              <label class="contract-form__field">
                {{ 'workAuthorizations.form.employee' | translate }} <span class="contract-form__required" aria-hidden="true">*</span>
                <select class="contract-form__select" formControlName="employeeId">
                  <option [ngValue]="null">{{ 'workAuthorizations.form.selectEmployee' | translate }}</option>
                  @for (employee of employees(); track employee.id) {
                    <option [ngValue]="employee.id">{{ employee.fullName }} ({{ employee.employeeNumber }})</option>
                  }
                </select>
              </label>
              <label class="contract-form__field">
                {{ 'common.type' | translate }} <span class="contract-form__required" aria-hidden="true">*</span>
                <select class="contract-form__select" formControlName="authorizationType">
                  @for (t of typeOptions(); track t.value) {
                    <option [ngValue]="t.value">{{ t.label }}</option>
                  }
                </select>
              </label>
            </div>

            <div class="contract-form__row">
              <gl-input [label]="'workAuthorizations.form.documentNumber' | translate" formControlName="documentNumber" [required]="true" />
              <gl-input [label]="'workAuthorizations.form.issuingAuthority' | translate" formControlName="issuingAuthority" [required]="true" />
            </div>

            <div class="contract-form__row">
              <gl-input [label]="'workAuthorizations.form.sponsorName' | translate" formControlName="sponsorName" />
              <gl-input [label]="'workAuthorizations.form.issueDate' | translate" type="date" placeholder="YYYY-MM-DD" formControlName="issueDate" />
            </div>

            <gl-input [label]="'workAuthorizations.form.expirationDate' | translate" type="date" placeholder="YYYY-MM-DD" formControlName="expirationDate" />
            <gl-input [label]="'workAuthorizations.form.notes' | translate" formControlName="notes" />

            <div class="contract-form__actions">
              <gl-button variant="secondary" (pressed)="cancel()">{{ 'common.cancel' | translate }}</gl-button>
              <gl-button [loading]="saving()" [disabled]="form.invalid" (pressed)="save()">{{ 'common.save' | translate }}</gl-button>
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
  protected readonly translate = inject(TranslateService);

  protected readonly WORK_AUTHORIZATION_STATUSES = WORK_AUTHORIZATION_STATUSES;
  protected readonly WORK_AUTHORIZATION_TYPES = WORK_AUTHORIZATION_TYPES;

  protected readonly typeOptions = computed(() => {
    this.translate.currentLang();
    return WORK_AUTHORIZATION_TYPES.map((t) => ({ value: t.value, label: this.translate.instant(`workAuthorizations.types.${t.translationKey}`) }));
  });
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

  protected lookupLabel(entries: ReadonlyArray<{ name: string; translationKey: string }>, name: string, namespace: string): string {
    const match = entries.find((e) => e.name === name);
    return match ? this.translate.instant(`${namespace}.${match.translationKey}`) : name;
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
          this.toastService.success(this.translate.instant('workAuthorizations.toast.created'));
          this.router.navigate(['/work-authorizations', result.id]);
        },
        error: () => {
          this.toastService.error(this.translate.instant('workAuthorizations.toast.saveFailed'));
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
          this.toastService.success(this.translate.instant('workAuthorizations.toast.renewalCreated'));
          this.actionLoading.set(false);
          this.router.navigate(['/work-authorizations', result.id]);
        },
        error: () => {
          this.toastService.error(this.translate.instant('workAuthorizations.toast.renewFailed'));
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
        this.toastService.success(this.translate.instant('workAuthorizations.toast.revoked'));
        this.actionLoading.set(false);
        this.load();
      },
      error: () => {
        this.toastService.error(this.translate.instant('workAuthorizations.toast.actionInvalid'));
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
      authorizationType: WORK_AUTHORIZATION_TYPES.find((t) => t.name === wa.authorizationType)?.value ?? 1,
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
