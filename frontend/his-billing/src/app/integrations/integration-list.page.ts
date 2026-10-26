import { DatePipe, NgTemplateOutlet } from '@angular/common';
import { ChangeDetectionStrategy, Component, computed, inject, signal, WritableSignal } from '@angular/core';
import { FormsModule, Validators } from '@angular/forms';
import {
  AppShellLayoutComponent, ConfirmDialogService, DataTableCellDirective, DataTableComponent, ToastService,
  type AppError, type DataTableColumn, type DataTableRowAction,
} from '@greenland/his-shared';
import type { FieldDefinition, FormDefinition } from '@greenland/forms';
import { DynamicFormComponent, FieldRegistryService, buildFormGroup, registerDefaultFields, trackFormInstanceState } from '@greenland/forms';
import { TranslatePipe, TranslateService } from '@ngx-translate/core';
import { ButtonModule } from 'primeng/button';
import { CardModule } from 'primeng/card';
import { DialogModule } from 'primeng/dialog';
import { InputTextModule } from 'primeng/inputtext';
import { TagModule } from 'primeng/tag';
import { BillingNavComponent } from '../shared/billing-nav.component';
import { ApiKeyStatus, ApiKeySummary, ClientApplication, GrantableScope, IntegrationAuditEntry, IssuedApiKey } from './integration.models';
import { IntegrationService } from './integration.service';

type KeyDialog =
  | { kind: 'issue'; application: ClientApplication }
  | { kind: 'rotate'; application: ClientApplication; key: ApiKeySummary }
  | { kind: 'revoke'; application: ClientApplication; key: ApiKeySummary };

@Component({
  selector: 'his-billing-integration-list-page',
  changeDetection: ChangeDetectionStrategy.OnPush,
  providers: [DatePipe],
  imports: [
    AppShellLayoutComponent,
    DynamicFormComponent,
    FormsModule,
    BillingNavComponent,
    ButtonModule,
    CardModule,
    DataTableCellDirective,
    DataTableComponent,
    DialogModule,
    InputTextModule,
    NgTemplateOutlet,
    TagModule,
    TranslatePipe,
  ],
  template: `
    <gl-app-shell-layout>
      <div gl-sidebar-nav>
        <his-billing-nav />
      </div>

      <ng-template #scopePicker let-selected>
        <div class="int-page__scopes" role="group" [attr.aria-label]="'integrations.scopes' | translate">
          @for (scope of grantableScopes(); track scope.code) {
            <label class="int-page__scope">
              <input type="checkbox" [checked]="selected().has(scope.code)" (change)="toggleScope(selected, scope.code)" />
              <span>
                <span class="int-page__scope-code">{{ scope.code }}</span>
                <span class="int-page__scope-desc">{{ scope.description }}</span>
              </span>
            </label>
          }
        </div>
      </ng-template>

      <div class="int-page">
        <header class="int-page__header">
          <div>
            <h1>{{ 'integrations.title' | translate }}</h1>
            <p class="int-page__subtitle">
              {{ 'integrations.subtitle' | translate }}
            </p>
          </div>
          <p-button [label]="'integrations.newApplication' | translate" icon="pi pi-plus" (onClick)="createDialogOpen.set(true)" />
        </header>

        <div class="int-page__grid">
          <p-dialog [header]="'integrations.newApplication' | translate" [modal]="true" [(visible)]="createDialogOpen" [style]="{ width: 'min(40rem, 95vw)' }">
            <form (ngSubmit)="create()" class="int-page__form">
              <pf-dynamic-form [definition]="createDefinition()" [form]="form" />
              <div class="int-page__field">
                <span>{{ 'integrations.scopes' | translate }} <span class="int-page__required" aria-hidden="true">*</span></span>
                <ng-container *ngTemplateOutlet="scopePicker; context: { $implicit: newScopes }" />
              </div>
              <div class="int-page__form-actions">
                <p-button type="submit" [loading]="creating()" [disabled]="!formState.valid() || newScopes().size === 0" [label]="'integrations.addApplication' | translate" />
              </div>
            </form>
          </p-dialog>

          <div class="int-page__column">
            @if (applications().length === 0) {
              <p-card>
                <div class="int-page__empty">
                  <span class="billing-empty__icon"><i class="pi pi-key" aria-hidden="true"></i></span>
                  <p class="billing-empty__title">{{ 'integrations.noApplications' | translate }}</p>
                  <p class="billing-empty__subtitle">{{ 'integrations.noApplicationsHint' | translate }}</p>
                </div>
              </p-card>
            }

            @for (application of applications(); track application.id) {
              <p-card>
                <ng-template #header>
                  <div class="int-page__card-header">
                    <span class="int-page__card-title">{{ application.name }}</span>
                    <p-tag [severity]="application.isActive ? 'success' : 'secondary'" [value]="(application.isActive ? 'common.active' : 'common.inactive') | translate" />
                  </div>
                </ng-template>

                @if (application.description) {
                  <p class="int-page__description">{{ application.description }}</p>
                }

                <div class="int-page__tags">
                  @for (scope of application.scopes; track scope) {
                    <p-tag severity="info" [value]="scope" />
                  }
                </div>

                <p class="int-page__limits">
                  <span><strong>{{ 'integrations.callsFrom' | translate }}</strong> {{ application.allowedIpRanges.length === 0 ? ('integrations.anywhere' | translate) : application.allowedIpRanges.join(', ') }}</span>
                  <span><strong>{{ 'integrations.rateLimit' | translate }}</strong> {{ (application.rateLimitPerMinute === null ? 'integrations.perMinuteDefault' : 'integrations.perMinute') | translate: { count: application.rateLimitPerMinute ?? 600 } }}</span>
                </p>

                <gl-data-table
                  [items]="application.keys"
                  [columns]="keyColumns()"
                  [lazy]="false"
                  [rowKey]="'id'"
                  [rowActions]="keyRowActions(application)"
                >
                  <ng-template glCell="status" let-key>
                    <p-tag [severity]="keySeverity(key.status)" [value]="('integrations.keyStatus.' + key.status) | translate" [title]="key.revokedReason ?? ''" />
                  </ng-template>
                </gl-data-table>

                <div class="int-page__form-actions int-page__card-actions">
                  <p-button
                    severity="secondary"
                    [outlined]="true"
                    [disabled]="!application.isActive"
                    [label]="'integrations.issueKey' | translate"
                    (onClick)="openKeyDialog({ kind: 'issue', application })"
                  />
                  <p-button severity="secondary" [text]="true" [label]="'integrations.editScopes' | translate" (onClick)="openEdit(application)" />
                  <p-button severity="secondary" [text]="true" [label]="'integrations.accessLimits' | translate" (onClick)="openLimits(application)" />
                  <p-button
                    [severity]="application.isActive ? 'danger' : 'secondary'"
                    [text]="true"
                    [label]="(application.isActive ? 'common.deactivate' : 'integrations.reactivate') | translate"
                    (onClick)="toggleActive(application)"
                  />
                </div>
              </p-card>
            }

            <gl-data-table [items]="audit()" [columns]="auditColumns()" [lazy]="false" [rowKey]="'id'" [title]="'integrations.recentActivity' | translate">
              <ng-template glCell="event" let-entry>
                <p-tag [severity]="auditSeverity(entry)" [value]="('integrations.auditEvent.' + entry.event) | translate" />
              </ng-template>
            </gl-data-table>
          </div>
        </div>
      </div>

      <!-- Issue / rotate / revoke -->
      <p-dialog
        [header]="keyDialogTitle()"
        [modal]="true"
        [visible]="keyDialog() !== null"
        (visibleChange)="!$event && closeKeyDialog()"
        [style]="{ width: '30rem' }"
      >
        @if (keyDialog(); as dialog) {
          @switch (dialog.kind) {
            @case ('issue') {
              <p class="int-page__dialog-note">
                {{ 'integrations.issueNote' | translate: { name: dialog.application.name } }}
              </p>
              <label class="int-page__field">
                {{ 'integrations.label' | translate }}
                <input pInputText maxlength="100" [placeholder]="'integrations.labelPlaceholder' | translate" [value]="dialogLabel()" (input)="dialogLabel.set($any($event.target).value)" />
              </label>
              <label class="int-page__field">
                {{ 'integrations.expiresAfter' | translate }}
                <input pInputText type="number" min="1" max="3650" [value]="dialogDays()" (input)="dialogDays.set($any($event.target).value)" />
              </label>
            }
            @case ('rotate') {
              <p class="int-page__dialog-note">
                {{ 'integrations.rotateNote' | translate: { key: 'glk_' + dialog.key.keyPrefix + '…' } }}
              </p>
              <label class="int-page__field">
                {{ 'integrations.graceWindow' | translate }}
                <input pInputText type="number" min="0" max="168" [value]="dialogGrace()" (input)="dialogGrace.set($any($event.target).value)" />
              </label>
            }
            @case ('revoke') {
              <p class="int-page__dialog-note">
                {{ 'integrations.revokeNote' | translate: { key: 'glk_' + dialog.key.keyPrefix + '…' } }}
              </p>
              <label class="int-page__field">
                <span>{{ 'integrations.reason' | translate }} <span class="int-page__required" aria-hidden="true">*</span></span>
                <textarea pInputText rows="3" maxlength="500" [value]="dialogReason()" (input)="dialogReason.set($any($event.target).value)"></textarea>
              </label>
            }
          }
          <div class="int-page__form-actions">
            <p-button severity="secondary" [outlined]="true" [label]="'common.cancel' | translate" (onClick)="closeKeyDialog()" />
            <p-button
              [severity]="dialog.kind === 'revoke' ? 'danger' : 'primary'"
              [label]="(dialog.kind === 'issue' ? 'integrations.issueKey' : dialog.kind === 'rotate' ? 'integrations.rotate' : 'integrations.revoke') | translate"
              [loading]="dialogBusy()"
              [disabled]="dialog.kind === 'revoke' && !dialogReason().trim()"
              (onClick)="confirmKeyDialog()"
            />
          </div>
        }
      </p-dialog>

      <!-- The one and only showing of a new key -->
      <p-dialog
        [header]="'integrations.copyNewKey' | translate"
        [modal]="true"
        [closable]="false"
        [visible]="issuedKey() !== null"
        [style]="{ width: '36rem' }"
      >
        @if (issuedKey(); as issued) {
          <p class="int-page__dialog-note int-page__dialog-note--warn">
            {{ 'integrations.onlyTimeShown' | translate }}
          </p>
          <div class="int-page__key-box">
            <input pInputText readonly class="int-page__key" [value]="issued.apiKey" [attr.aria-label]="'integrations.apiKey' | translate" (focus)="$any($event.target).select()" />
            <p-button icon="pi pi-copy" [label]="(copied() ? 'integrations.copied' : 'integrations.copy') | translate" severity="secondary" (onClick)="copyKey(issued.apiKey)" />
          </div>
          <p class="int-page__dialog-note" [innerHTML]="'integrations.sendAsHeader' | translate"></p>
          <div class="int-page__form-actions">
            <p-button [label]="'integrations.haveCopied' | translate" (onClick)="dismissIssuedKey()" />
          </div>
        }
      </p-dialog>

      <!-- Where the application may call from, and how fast -->
      <p-dialog
        [header]="'integrations.accessLimits' | translate"
        [modal]="true"
        [visible]="limitsTarget() !== null"
        (visibleChange)="!$event && closeLimits()"
        [style]="{ width: '34rem' }"
      >
        @if (limitsTarget(); as target) {
          <p class="int-page__dialog-note">
            {{ 'integrations.limitsNote' | translate: { name: target.name } }}
          </p>
          <label class="int-page__field">
            {{ 'integrations.allowedAddresses' | translate }}
            <textarea pInputText rows="4" [value]="limitsRanges()" (input)="limitsRanges.set($any($event.target).value)"></textarea>
          </label>
          <label class="int-page__field">
            {{ 'integrations.requestsPerMinute' | translate }}
            <input pInputText type="number" min="1" max="100000" [value]="limitsRate()" (input)="limitsRate.set($any($event.target).value)" />
          </label>
          <div class="int-page__form-actions">
            <p-button severity="secondary" [outlined]="true" [label]="'common.cancel' | translate" (onClick)="closeLimits()" />
            <p-button [label]="'common.save' | translate" [loading]="dialogBusy()" (onClick)="saveLimits()" />
          </div>
        }
      </p-dialog>

      <!-- Edit description and scopes -->
      <p-dialog
        [header]="'integrations.editApplication' | translate"
        [modal]="true"
        [visible]="editTarget() !== null"
        (visibleChange)="!$event && closeEdit()"
        [style]="{ width: '36rem' }"
      >
        @if (editTarget(); as target) {
          <p class="int-page__dialog-note">
            {{ 'integrations.editNote' | translate: { name: target.name } }}
          </p>
          <label class="int-page__field">
            {{ 'common.description' | translate }}
            <input pInputText maxlength="500" [value]="editDescription()" (input)="editDescription.set($any($event.target).value)" />
          </label>
          <div class="int-page__field">
            <span>{{ 'integrations.scopes' | translate }}</span>
            <ng-container *ngTemplateOutlet="scopePicker; context: { $implicit: editScopes }" />
          </div>
          <div class="int-page__form-actions">
            <p-button severity="secondary" [outlined]="true" [label]="'common.cancel' | translate" (onClick)="closeEdit()" />
            <p-button [label]="'common.save' | translate" [disabled]="editScopes().size === 0" [loading]="dialogBusy()" (onClick)="saveEdit()" />
          </div>
        }
      </p-dialog>
    </gl-app-shell-layout>
  `,
  styleUrl: './integration-list.page.scss',
})
export class IntegrationListPage {
  private readonly integrationService = inject(IntegrationService);
  private readonly toastService = inject(ToastService);
  private readonly confirmDialogService = inject(ConfirmDialogService);
  private readonly translate = inject(TranslateService);
  private readonly datePipe = inject(DatePipe);

  protected readonly createDialogOpen = signal(false);
  protected readonly applications = signal<ClientApplication[]>([]);
  protected readonly grantableScopes = signal<GrantableScope[]>([]);
  protected readonly audit = signal<IntegrationAuditEntry[]>([]);
  protected readonly creating = signal(false);
  protected readonly newScopes = signal<ReadonlySet<string>>(new Set());

  protected readonly keyDialog = signal<KeyDialog | null>(null);
  protected readonly dialogLabel = signal('');
  protected readonly dialogDays = signal('');
  protected readonly dialogGrace = signal('24');
  protected readonly dialogReason = signal('');
  protected readonly dialogBusy = signal(false);

  protected readonly issuedKey = signal<IssuedApiKey | null>(null);
  protected readonly copied = signal(false);

  protected readonly limitsTarget = signal<ClientApplication | null>(null);
  protected readonly limitsRanges = signal('');
  protected readonly limitsRate = signal('');

  protected readonly editTarget = signal<ClientApplication | null>(null);
  protected readonly editDescription = signal('');
  protected readonly editScopes = signal<ReadonlySet<string>>(new Set());

  private static readonly CREATE_FIELDS: readonly FieldDefinition[] = [
    { key: 'name', fieldType: 'text', required: true, validators: [Validators.maxLength(100)] },
    { key: 'description', fieldType: 'text', props: { maxLength: 500 } },
  ];

  protected readonly form = buildFormGroup({ id: 'integration-create', fields: IntegrationListPage.CREATE_FIELDS });
  protected readonly formState = trackFormInstanceState(this.form);

  protected readonly createDefinition = computed<FormDefinition>(() => {
    this.translate.currentLang();
    return {
      id: 'integration-create',
      fields: [
        { ...IntegrationListPage.CREATE_FIELDS[0], label: this.translate.instant('common.name'), props: { maxLength: 100 } },
        { ...IntegrationListPage.CREATE_FIELDS[1], label: this.translate.instant('common.description') },
      ],
    };
  });

  constructor() {
    registerDefaultFields(inject(FieldRegistryService));
    this.integrationService.scopes().subscribe((scopes) => this.grantableScopes.set(scopes));
    this.load();
  }

  protected toggleScope(selected: WritableSignal<ReadonlySet<string>>, code: string): void {
    selected.update((current) => {
      const next = new Set(current);

      if (!next.delete(code)) {
        next.add(code);
      }

      return next;
    });
  }

  protected keySeverity(status: ApiKeyStatus): 'success' | 'danger' | 'secondary' {
    return status === 'Active' ? 'success' : status === 'Revoked' ? 'danger' : 'secondary';
  }

  protected auditSeverity(entry: IntegrationAuditEntry): 'danger' | 'warn' | 'info' {
    if (entry.event === 'AuthenticationFailed') {
      return 'danger';
    }

    return entry.event.includes('Revoked') || entry.event.includes('Deactivated') ? 'warn' : 'info';
  }

  protected readonly keyColumns = computed<DataTableColumn<ApiKeySummary>[]>(() => {
    this.translate.currentLang();
    return [
      { key: 'key', header: this.translate.instant('integrations.key'), alwaysVisible: true, cell: (row) => `glk_${row.keyPrefix}…` },
      { key: 'label', header: this.translate.instant('integrations.label'), cell: (row) => row.label ?? '—' },
      { key: 'status', header: this.translate.instant('common.status'), exportable: false },
      { key: 'issued', header: this.translate.instant('integrations.issued'), cell: (row) => this.datePipe.transform(row.issuedAt, 'mediumDate') ?? '' },
      {
        key: 'expires',
        header: this.translate.instant('integrations.expires'),
        cell: (row) => (row.expiresAt ? (this.datePipe.transform(row.expiresAt, 'medium') ?? '') : this.translate.instant('integrations.never')),
      },
      {
        key: 'lastUsed',
        header: this.translate.instant('integrations.lastUsed'),
        cell: (row) => (row.lastUsedAt ? (this.datePipe.transform(row.lastUsedAt, 'medium') ?? '') : this.translate.instant('integrations.never')),
      },
    ];
  });

  protected keyRowActions(application: ClientApplication): DataTableRowAction<ApiKeySummary>[] {
    return [
      {
        icon: 'pi pi-sync',
        label: this.translate.instant('integrations.rotate'),
        visible: (key) => key.status === 'Active' && application.isActive,
        onClick: (key) => this.openKeyDialog({ kind: 'rotate', application, key }),
      },
      {
        icon: 'pi pi-ban',
        label: this.translate.instant('integrations.revoke'),
        severity: 'danger',
        visible: (key) => key.status === 'Active',
        onClick: (key) => this.openKeyDialog({ kind: 'revoke', application, key }),
      },
    ];
  }

  protected readonly auditColumns = computed<DataTableColumn<IntegrationAuditEntry>[]>(() => {
    this.translate.currentLang();
    return [
      { key: 'when', header: this.translate.instant('integrations.when'), alwaysVisible: true, cell: (row) => this.datePipe.transform(row.occurredAt, 'medium') ?? '' },
      { key: 'event', header: this.translate.instant('integrations.event'), exportable: false },
      { key: 'detail', header: this.translate.instant('integrations.detail'), cell: (row) => row.detail },
      { key: 'by', header: this.translate.instant('integrations.by'), cell: (row) => row.actor ?? row.ipAddress ?? this.translate.instant('integrations.theApplication') },
    ];
  });

  protected create(): void {
    if (this.form.invalid || this.newScopes().size === 0) {
      return;
    }

    const value = this.form.getRawValue();
    this.creating.set(true);

    this.integrationService
      .create({ name: value.name, description: value.description || null, scopes: [...this.newScopes()] }, crypto.randomUUID())
      .subscribe({
        next: () => {
          this.createDialogOpen.set(false);
          this.toastService.success(this.translate.instant('integrations.applicationCreated'));
          this.form.reset();
          this.newScopes.set(new Set());
          this.creating.set(false);
          this.load();
        },
        error: (err: AppError) => {
          this.toastService.error(err.detail);
          this.creating.set(false);
        },
      });
  }

  protected async toggleActive(application: ClientApplication): Promise<void> {
    const nextActive = !application.isActive;

    if (!nextActive) {
      const confirmed = await this.confirmDialogService.confirm({
        title: this.translate.instant('integrations.deactivateTitle'),
        message: this.translate.instant('integrations.deactivateMessage', { name: application.name }),
        confirmLabel: this.translate.instant('common.deactivate'),
        variant: 'danger',
      });

      if (!confirmed) {
        return;
      }
    }

    this.integrationService.setActive(application.id, nextActive).subscribe({
      next: () => {
        this.toastService.success(this.translate.instant(nextActive ? 'integrations.applicationReactivated' : 'integrations.applicationDeactivated'));
        this.load();
      },
      error: (err: AppError) => this.toastService.error(err.detail),
    });
  }

  // ---------------------------------------------------------------- issue / rotate / revoke

  protected keyDialogTitle(): string {
    const dialog = this.keyDialog();

    if (!dialog) {
      return '';
    }

    return this.translate.instant(dialog.kind === 'issue' ? 'integrations.issueApiKey' : dialog.kind === 'rotate' ? 'integrations.rotateApiKey' : 'integrations.revokeApiKey');
  }

  protected openKeyDialog(dialog: KeyDialog): void {
    this.dialogLabel.set('');
    this.dialogDays.set('');
    this.dialogGrace.set('24');
    this.dialogReason.set('');
    this.keyDialog.set(dialog);
  }

  protected closeKeyDialog(): void {
    this.keyDialog.set(null);
  }

  protected confirmKeyDialog(): void {
    const dialog = this.keyDialog();

    if (!dialog) {
      return;
    }

    this.dialogBusy.set(true);

    const fail = (err: AppError): void => {
      this.toastService.error(err.detail);
      this.dialogBusy.set(false);
    };

    const showKey = (issued: IssuedApiKey): void => {
      this.dialogBusy.set(false);
      this.closeKeyDialog();
      this.copied.set(false);
      this.issuedKey.set(issued);
      this.load();
    };

    if (dialog.kind === 'issue') {
      const days = this.dialogDays().trim();

      this.integrationService
        .issueKey(dialog.application.id, this.dialogLabel().trim() || null, days ? Number(days) : null)
        .subscribe({ next: showKey, error: fail });
    } else if (dialog.kind === 'rotate') {
      this.integrationService
        .rotateKey(dialog.application.id, dialog.key.id, Number(this.dialogGrace() || 0))
        .subscribe({ next: showKey, error: fail });
    } else {
      this.integrationService.revokeKey(dialog.application.id, dialog.key.id, this.dialogReason().trim()).subscribe({
        next: () => {
          this.toastService.success(this.translate.instant('integrations.keyRevoked'));
          this.dialogBusy.set(false);
          this.closeKeyDialog();
          this.load();
        },
        error: fail,
      });
    }
  }

  protected async copyKey(apiKey: string): Promise<void> {
    try {
      await navigator.clipboard.writeText(apiKey);
      this.copied.set(true);
    } catch {
      this.toastService.error(this.translate.instant('integrations.copyFailed'));
    }
  }

  protected dismissIssuedKey(): void {
    this.issuedKey.set(null);
  }

  // ---------------------------------------------------------------- edit

  protected openLimits(application: ClientApplication): void {
    this.limitsRanges.set(application.allowedIpRanges.join('\n'));
    this.limitsRate.set(application.rateLimitPerMinute === null ? '' : String(application.rateLimitPerMinute));
    this.limitsTarget.set(application);
  }

  protected closeLimits(): void {
    this.limitsTarget.set(null);
  }

  protected saveLimits(): void {
    const target = this.limitsTarget();

    if (!target) {
      return;
    }

    const ranges = this.limitsRanges()
      .split(/[\n,;]+/)
      .map((entry) => entry.trim())
      .filter((entry) => entry !== '');
    const rate = this.limitsRate().trim();

    this.dialogBusy.set(true);

    this.integrationService.setAccessLimits(target.id, ranges, rate === '' ? null : Number(rate)).subscribe({
      next: () => {
        this.toastService.success(this.translate.instant('integrations.limitsSaved'));
        this.dialogBusy.set(false);
        this.closeLimits();
        this.load();
      },
      error: (err: AppError) => {
        this.toastService.error(err.detail);
        this.dialogBusy.set(false);
      },
    });
  }

  protected openEdit(application: ClientApplication): void {
    this.editDescription.set(application.description ?? '');
    this.editScopes.set(new Set(application.scopes));
    this.editTarget.set(application);
  }

  protected closeEdit(): void {
    this.editTarget.set(null);
  }

  protected saveEdit(): void {
    const target = this.editTarget();

    if (!target || this.editScopes().size === 0) {
      return;
    }

    this.dialogBusy.set(true);

    this.integrationService
      .update(target.id, { description: this.editDescription().trim() || null, scopes: [...this.editScopes()] })
      .subscribe({
        next: () => {
          this.toastService.success(this.translate.instant('integrations.applicationUpdated'));
          this.dialogBusy.set(false);
          this.closeEdit();
          this.load();
        },
        error: (err: AppError) => {
          this.toastService.error(err.detail);
          this.dialogBusy.set(false);
        },
      });
  }

  private load(): void {
    this.integrationService.list().subscribe((applications) => this.applications.set(applications));
    this.integrationService.audit().subscribe((entries) => this.audit.set(entries));
  }
}
