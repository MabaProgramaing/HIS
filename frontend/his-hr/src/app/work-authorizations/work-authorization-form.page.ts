import { ChangeDetectionStrategy, Component, computed, inject, signal } from '@angular/core';
import { ActivatedRoute } from '@angular/router';
import { AppShellLayoutComponent, ButtonComponent, ToastService } from '@greenland/his-shared';
import type { FieldDefinition, FieldOption, FormDefinition } from '@greenland/forms';
import { DynamicFormComponent, FieldRegistryService, buildFormGroup, registerDefaultFields, trackFormInstanceState } from '@greenland/forms';
import { TranslatePipe, TranslateService } from '@ngx-translate/core';
import { HrNavComponent } from '../shared/hr-nav.component';
import { WORK_AUTHORIZATION_STATUSES, WORK_AUTHORIZATION_TYPES, WorkAuthorization } from './work-authorization.models';
import { WorkAuthorizationService } from './work-authorization.service';

@Component({
  selector: 'his-hr-work-authorization-form-page',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [AppShellLayoutComponent, ButtonComponent, DynamicFormComponent, HrNavComponent, TranslatePipe],
  template: `
    <gl-app-shell-layout [showThemeToggle]="true">
      <div gl-sidebar-nav>
        <his-hr-nav />
      </div>

      <div class="contract-form">
        <h1>{{ translate.instant('workAuthorizations.form.editTitle', { number: current()?.documentNumber ?? '' }) }}</h1>

        @if (current(); as wa) {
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

        @if (versionHistory().length > 0) {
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

        @if (renewing()) {
          <form (ngSubmit)="submitRenewal()" class="contract-form__card">
            <div class="contract-form__section-title">{{ 'workAuthorizations.form.sectionRenew' | translate }}</div>
            <pf-dynamic-form [definition]="renewFormDefinition()" [form]="renewForm" />
            <div class="contract-form__actions">
              <gl-button [loading]="actionLoading()" [disabled]="!renewFormState.valid()" (pressed)="submitRenewal()">{{ 'workAuthorizations.form.createRenewalButton' | translate }}</gl-button>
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
  private readonly route = inject(ActivatedRoute);
  protected readonly translate = inject(TranslateService);

  protected readonly WORK_AUTHORIZATION_STATUSES = WORK_AUTHORIZATION_STATUSES;
  protected readonly WORK_AUTHORIZATION_TYPES = WORK_AUTHORIZATION_TYPES;

  protected readonly typeOptions = computed(() => {
    this.translate.currentLang();
    return WORK_AUTHORIZATION_TYPES.map((t) => ({ value: t.value, label: this.translate.instant(`workAuthorizations.types.${t.translationKey}`) }));
  });
  protected readonly typeFieldOptions = computed<readonly FieldOption[]>(() => this.typeOptions().map((t) => ({ id: String(t.value), label: t.label })));
  protected readonly actionLoading = signal(false);
  protected readonly current = signal<WorkAuthorization | null>(null);
  protected readonly renewing = signal(false);
  protected readonly versionHistory = signal<WorkAuthorization[]>([]);

  private workAuthorizationId: string | null = null;

  private static readonly RENEW_FIELDS: readonly FieldDefinition[] = [
    { key: 'authorizationType', fieldType: 'select', required: true },
    { key: 'documentNumber', fieldType: 'text', required: true },
    { key: 'issuingAuthority', fieldType: 'text', required: true },
    { key: 'sponsorName', fieldType: 'text' },
    { key: 'issueDate', fieldType: 'date' },
    { key: 'expirationDate', fieldType: 'date' },
    { key: 'notes', fieldType: 'textarea' },
  ];

  protected readonly renewForm = buildFormGroup({ id: 'work-authorization-renew', fields: WorkAuthorizationFormPage.RENEW_FIELDS }, { authorizationType: '1' });
  protected readonly renewFormState = trackFormInstanceState(this.renewForm);

  protected readonly renewFormDefinition = computed<FormDefinition>(() => {
    this.translate.currentLang();
    return {
      id: 'work-authorization-renew',
      fields: [
        { ...WorkAuthorizationFormPage.RENEW_FIELDS[0], label: this.translate.instant('common.type'), props: { options: this.typeFieldOptions() } },
        { ...WorkAuthorizationFormPage.RENEW_FIELDS[1], label: this.translate.instant('workAuthorizations.form.documentNumber') },
        { ...WorkAuthorizationFormPage.RENEW_FIELDS[2], label: this.translate.instant('workAuthorizations.form.issuingAuthority') },
        { ...WorkAuthorizationFormPage.RENEW_FIELDS[3], label: this.translate.instant('workAuthorizations.form.sponsorName') },
        { ...WorkAuthorizationFormPage.RENEW_FIELDS[4], label: this.translate.instant('workAuthorizations.form.issueDate') },
        { ...WorkAuthorizationFormPage.RENEW_FIELDS[5], label: this.translate.instant('workAuthorizations.form.expirationDate') },
        { ...WorkAuthorizationFormPage.RENEW_FIELDS[6], label: this.translate.instant('workAuthorizations.form.notes') },
      ],
    };
  });

  constructor() {
    registerDefaultFields(inject(FieldRegistryService));
    this.route.paramMap.subscribe((params) => {
      const id = params.get('id');

      if (id) {
        this.workAuthorizationId = id;
        this.load();
      }
    });
  }

  protected lookupLabel(entries: ReadonlyArray<{ name: string; translationKey: string }>, name: string, namespace: string): string {
    const match = entries.find((e) => e.name === name);
    return match ? this.translate.instant(`${namespace}.${match.translationKey}`) : name;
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
          authorizationType: Number(value.authorizationType),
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
          this.toastServiceSuccess('workAuthorizations.toast.renewalCreated');
          this.actionLoading.set(false);
          this.workAuthorizationId = result.id;
          this.load();
        },
        error: () => {
          this.toastServiceError('workAuthorizations.toast.renewFailed');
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
        this.toastServiceSuccess('workAuthorizations.toast.revoked');
        this.actionLoading.set(false);
        this.load();
      },
      error: () => {
        this.toastServiceError('workAuthorizations.toast.actionInvalid');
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
      authorizationType: String(WORK_AUTHORIZATION_TYPES.find((t) => t.name === wa.authorizationType)?.value ?? 1),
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

  private toastServiceSuccess(key: string): void {
    this.toastService.success(this.translate.instant(key));
  }

  private toastServiceError(key: string): void {
    this.toastService.error(this.translate.instant(key));
  }

  private readonly toastService = inject(ToastService);
}
