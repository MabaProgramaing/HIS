import { DatePipe, NgTemplateOutlet } from '@angular/common';
import { ChangeDetectionStrategy, Component, inject, signal, WritableSignal } from '@angular/core';
import { FormBuilder, ReactiveFormsModule, Validators } from '@angular/forms';
import { AppShellLayoutComponent, ConfirmDialogService, ToastService, type AppError } from '@greenland/his-shared';
import { TranslatePipe, TranslateService } from '@ngx-translate/core';
import { ButtonModule } from 'primeng/button';
import { CardModule } from 'primeng/card';
import { DialogModule } from 'primeng/dialog';
import { InputTextModule } from 'primeng/inputtext';
import { TableModule } from 'primeng/table';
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
  imports: [
    AppShellLayoutComponent,
    ReactiveFormsModule,
    BillingNavComponent,
    ButtonModule,
    CardModule,
    DatePipe,
    DialogModule,
    InputTextModule,
    NgTemplateOutlet,
    TableModule,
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
            <form [formGroup]="form" (ngSubmit)="create()" class="int-page__form">
              <label class="int-page__field">
                {{ 'common.name' | translate }} <span class="int-page__required" aria-hidden="true">*</span>
                <input pInputText formControlName="name" maxlength="100" />
              </label>
              <label class="int-page__field">
                {{ 'common.description' | translate }}
                <input pInputText formControlName="description" maxlength="500" />
              </label>
              <div class="int-page__field">
                <span>{{ 'integrations.scopes' | translate }} <span class="int-page__required" aria-hidden="true">*</span></span>
                <ng-container *ngTemplateOutlet="scopePicker; context: { $implicit: newScopes }" />
              </div>
              <div class="int-page__form-actions">
                <p-button type="submit" [loading]="creating()" [disabled]="form.invalid || newScopes().size === 0" [label]="'integrations.addApplication' | translate" />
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

                @if (application.keys.length === 0) {
                  <p class="int-page__no-keys">{{ 'integrations.noKeys' | translate }}</p>
                } @else {
                  <p-table [value]="application.keys" dataKey="id" styleClass="billing-table">
                    <ng-template #header>
                      <tr>
                        <th>{{ 'integrations.key' | translate }}</th>
                        <th>{{ 'integrations.label' | translate }}</th>
                        <th>{{ 'common.status' | translate }}</th>
                        <th>{{ 'integrations.issued' | translate }}</th>
                        <th>{{ 'integrations.expires' | translate }}</th>
                        <th>{{ 'integrations.lastUsed' | translate }}</th>
                        <th class="int-page__actions-col">{{ 'common.actions' | translate }}</th>
                      </tr>
                    </ng-template>
                    <ng-template #body let-key>
                      <tr>
                        <td class="int-page__code">glk_{{ key.keyPrefix }}…</td>
                        <td>{{ key.label ?? '—' }}</td>
                        <td>
                          <p-tag [severity]="keySeverity(key.status)" [value]="('integrations.keyStatus.' + key.status) | translate" [title]="key.revokedReason ?? ''" />
                        </td>
                        <td>{{ key.issuedAt | date: 'mediumDate' }}</td>
                        <td>{{ key.expiresAt ? (key.expiresAt | date: 'medium') : ('integrations.never' | translate) }}</td>
                        <td>{{ key.lastUsedAt ? (key.lastUsedAt | date: 'medium') : ('integrations.never' | translate) }}</td>
                        <td class="int-page__actions-col">
                          @if (key.status === 'Active' && application.isActive) {
                            <p-button severity="secondary" [text]="true" [label]="'integrations.rotate' | translate" (onClick)="openKeyDialog({ kind: 'rotate', application, key })" />
                          }
                          @if (key.status === 'Active') {
                            <p-button severity="danger" [text]="true" [label]="'integrations.revoke' | translate" (onClick)="openKeyDialog({ kind: 'revoke', application, key })" />
                          }
                        </td>
                      </tr>
                    </ng-template>
                  </p-table>
                }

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

            <p-card [header]="'integrations.recentActivity' | translate">
              @if (audit().length === 0) {
                <p class="int-page__no-keys">{{ 'integrations.nothingRecorded' | translate }}</p>
              } @else {
                <p-table [value]="audit()" dataKey="id" styleClass="billing-table">
                  <ng-template #header>
                    <tr>
                      <th>{{ 'integrations.when' | translate }}</th>
                      <th>{{ 'integrations.event' | translate }}</th>
                      <th>{{ 'integrations.detail' | translate }}</th>
                      <th>{{ 'integrations.by' | translate }}</th>
                    </tr>
                  </ng-template>
                  <ng-template #body let-entry>
                    <tr>
                      <td>{{ entry.occurredAt | date: 'medium' }}</td>
                      <td>
                        <p-tag [severity]="auditSeverity(entry)" [value]="('integrations.auditEvent.' + entry.event) | translate" />
                      </td>
                      <td>{{ entry.detail }}</td>
                      <td>{{ entry.actor ?? entry.ipAddress ?? ('integrations.theApplication' | translate) }}</td>
                    </tr>
                  </ng-template>
                </p-table>
              }
            </p-card>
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
  private readonly formBuilder = inject(FormBuilder);
  private readonly translate = inject(TranslateService);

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

  protected readonly form = this.formBuilder.nonNullable.group({
    name: ['', [Validators.required, Validators.maxLength(100)]],
    description: [''],
  });

  constructor() {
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
