import { DatePipe, NgTemplateOutlet } from '@angular/common';
import { ChangeDetectionStrategy, Component, inject, signal, WritableSignal } from '@angular/core';
import { FormBuilder, ReactiveFormsModule, Validators } from '@angular/forms';
import { AppShellLayoutComponent, ConfirmDialogService, ToastService, type AppError } from '@greenland/his-shared';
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
  ],
  template: `
    <gl-app-shell-layout>
      <div gl-sidebar-nav>
        <his-billing-nav />
      </div>

      <ng-template #scopePicker let-selected>
        <div class="int-page__scopes" role="group" aria-label="Scopes">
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
            <h1>Integrations</h1>
            <p class="int-page__subtitle">
              External systems that call the Billing API with their own keys. A key can only do what its application's scopes
              allow, and only inside Billing.
            </p>
          </div>
          <p-button label="New client application" icon="pi pi-plus" (onClick)="createDialogOpen.set(true)" />
        </header>

        <div class="int-page__grid">
          <p-dialog header="New client application" [modal]="true" [(visible)]="createDialogOpen" [style]="{ width: 'min(40rem, 95vw)' }">
            <form [formGroup]="form" (ngSubmit)="create()" class="int-page__form">
              <label class="int-page__field">
                Name <span class="int-page__required" aria-hidden="true">*</span>
                <input pInputText formControlName="name" maxlength="100" />
              </label>
              <label class="int-page__field">
                Description
                <input pInputText formControlName="description" maxlength="500" />
              </label>
              <div class="int-page__field">
                <span>Scopes <span class="int-page__required" aria-hidden="true">*</span></span>
                <ng-container *ngTemplateOutlet="scopePicker; context: { $implicit: newScopes }" />
              </div>
              <div class="int-page__form-actions">
                <p-button type="submit" [loading]="creating()" [disabled]="form.invalid || newScopes().size === 0" label="Add application" />
              </div>
            </form>
          </p-dialog>

          <div class="int-page__column">
            @if (applications().length === 0) {
              <p-card>
                <div class="int-page__empty">
                  <span class="billing-empty__icon"><i class="pi pi-key" aria-hidden="true"></i></span>
                  <p class="billing-empty__title">No client applications yet</p>
                  <p class="billing-empty__subtitle">Add one to give an external system its own key.</p>
                </div>
              </p-card>
            }

            @for (application of applications(); track application.id) {
              <p-card>
                <ng-template #header>
                  <div class="int-page__card-header">
                    <span class="int-page__card-title">{{ application.name }}</span>
                    <p-tag [severity]="application.isActive ? 'success' : 'secondary'" [value]="application.isActive ? 'Active' : 'Inactive'" />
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
                  <span><strong>Calls from:</strong> {{ application.allowedIpRanges.length === 0 ? 'anywhere' : application.allowedIpRanges.join(', ') }}</span>
                  <span><strong>Rate limit:</strong> {{ application.rateLimitPerMinute ?? 600 }} a minute{{ application.rateLimitPerMinute === null ? ' (default)' : '' }}</span>
                </p>

                @if (application.keys.length === 0) {
                  <p class="int-page__no-keys">No keys issued.</p>
                } @else {
                  <p-table [value]="application.keys" dataKey="id" styleClass="billing-table">
                    <ng-template #header>
                      <tr>
                        <th>Key</th>
                        <th>Label</th>
                        <th>Status</th>
                        <th>Issued</th>
                        <th>Expires</th>
                        <th>Last used</th>
                        <th class="int-page__actions-col">Actions</th>
                      </tr>
                    </ng-template>
                    <ng-template #body let-key>
                      <tr>
                        <td class="int-page__code">glk_{{ key.keyPrefix }}…</td>
                        <td>{{ key.label ?? '—' }}</td>
                        <td>
                          <p-tag [severity]="keySeverity(key.status)" [value]="key.status" [title]="key.revokedReason ?? ''" />
                        </td>
                        <td>{{ key.issuedAt | date: 'mediumDate' }}</td>
                        <td>{{ key.expiresAt ? (key.expiresAt | date: 'medium') : 'Never' }}</td>
                        <td>{{ key.lastUsedAt ? (key.lastUsedAt | date: 'medium') : 'Never' }}</td>
                        <td class="int-page__actions-col">
                          @if (key.status === 'Active' && application.isActive) {
                            <p-button severity="secondary" [text]="true" label="Rotate" (onClick)="openKeyDialog({ kind: 'rotate', application, key })" />
                          }
                          @if (key.status === 'Active') {
                            <p-button severity="danger" [text]="true" label="Revoke" (onClick)="openKeyDialog({ kind: 'revoke', application, key })" />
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
                    label="Issue key"
                    (onClick)="openKeyDialog({ kind: 'issue', application })"
                  />
                  <p-button severity="secondary" [text]="true" label="Edit scopes" (onClick)="openEdit(application)" />
                  <p-button severity="secondary" [text]="true" label="Access limits" (onClick)="openLimits(application)" />
                  <p-button
                    [severity]="application.isActive ? 'danger' : 'secondary'"
                    [text]="true"
                    [label]="application.isActive ? 'Deactivate' : 'Reactivate'"
                    (onClick)="toggleActive(application)"
                  />
                </div>
              </p-card>
            }

            <p-card header="Recent activity">
              @if (audit().length === 0) {
                <p class="int-page__no-keys">Nothing recorded yet.</p>
              } @else {
                <p-table [value]="audit()" dataKey="id" styleClass="billing-table">
                  <ng-template #header>
                    <tr>
                      <th>When</th>
                      <th>Event</th>
                      <th>Detail</th>
                      <th>By</th>
                    </tr>
                  </ng-template>
                  <ng-template #body let-entry>
                    <tr>
                      <td>{{ entry.occurredAt | date: 'medium' }}</td>
                      <td>
                        <p-tag [severity]="auditSeverity(entry)" [value]="entry.event" />
                      </td>
                      <td>{{ entry.detail }}</td>
                      <td>{{ entry.actor ?? entry.ipAddress ?? 'the application' }}</td>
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
                A new key for {{ dialog.application.name }}. It is shown once, straight after this, and cannot be recovered.
              </p>
              <label class="int-page__field">
                Label
                <input pInputText maxlength="100" placeholder="e.g. Store 1 till" [value]="dialogLabel()" (input)="dialogLabel.set($any($event.target).value)" />
              </label>
              <label class="int-page__field">
                Expires after (days, blank for never)
                <input pInputText type="number" min="1" max="3650" [value]="dialogDays()" (input)="dialogDays.set($any($event.target).value)" />
              </label>
            }
            @case ('rotate') {
              <p class="int-page__dialog-note">
                Issues a replacement for glk_{{ dialog.key.keyPrefix }}…. The old key keeps working for the grace window so the
                system using it can switch over without an outage.
              </p>
              <label class="int-page__field">
                Grace window (hours, 0 to 168)
                <input pInputText type="number" min="0" max="168" [value]="dialogGrace()" (input)="dialogGrace.set($any($event.target).value)" />
              </label>
            }
            @case ('revoke') {
              <p class="int-page__dialog-note">
                glk_{{ dialog.key.keyPrefix }}… stops working immediately. This cannot be undone.
              </p>
              <label class="int-page__field">
                <span>Reason <span class="int-page__required" aria-hidden="true">*</span></span>
                <textarea pInputText rows="3" maxlength="500" [value]="dialogReason()" (input)="dialogReason.set($any($event.target).value)"></textarea>
              </label>
            }
          }
          <div class="int-page__form-actions">
            <p-button severity="secondary" [outlined]="true" label="Cancel" (onClick)="closeKeyDialog()" />
            <p-button
              [severity]="dialog.kind === 'revoke' ? 'danger' : 'primary'"
              [label]="dialog.kind === 'issue' ? 'Issue key' : dialog.kind === 'rotate' ? 'Rotate' : 'Revoke'"
              [loading]="dialogBusy()"
              [disabled]="dialog.kind === 'revoke' && !dialogReason().trim()"
              (onClick)="confirmKeyDialog()"
            />
          </div>
        }
      </p-dialog>

      <!-- The one and only showing of a new key -->
      <p-dialog
        header="Copy your new API key"
        [modal]="true"
        [closable]="false"
        [visible]="issuedKey() !== null"
        [style]="{ width: '36rem' }"
      >
        @if (issuedKey(); as issued) {
          <p class="int-page__dialog-note int-page__dialog-note--warn">
            This is the only time the full key is shown. It is not stored anywhere and cannot be recovered; if it is lost,
            issue a new one.
          </p>
          <div class="int-page__key-box">
            <input pInputText readonly class="int-page__key" [value]="issued.apiKey" aria-label="API key" (focus)="$any($event.target).select()" />
            <p-button icon="pi pi-copy" [label]="copied() ? 'Copied' : 'Copy'" severity="secondary" (onClick)="copyKey(issued.apiKey)" />
          </div>
          <p class="int-page__dialog-note">
            Send it as the <code>X-Api-Key</code> header on requests to <code>/api/v1/billing/…</code>.
          </p>
          <div class="int-page__form-actions">
            <p-button label="I have copied it" (onClick)="dismissIssuedKey()" />
          </div>
        }
      </p-dialog>

      <!-- Where the application may call from, and how fast -->
      <p-dialog
        header="Access limits"
        [modal]="true"
        [visible]="limitsTarget() !== null"
        (visibleChange)="!$event && closeLimits()"
        [style]="{ width: '34rem' }"
      >
        @if (limitsTarget(); as target) {
          <p class="int-page__dialog-note">
            Narrow what a stolen or runaway key of {{ target.name }} can do. Applies to all of its keys straight away.
          </p>
          <label class="int-page__field">
            Allowed addresses (one per line; an address or a range such as 203.0.113.0/24; blank means anywhere)
            <textarea pInputText rows="4" [value]="limitsRanges()" (input)="limitsRanges.set($any($event.target).value)"></textarea>
          </label>
          <label class="int-page__field">
            Requests a minute for all keys together (blank for the default of 600)
            <input pInputText type="number" min="1" max="100000" [value]="limitsRate()" (input)="limitsRate.set($any($event.target).value)" />
          </label>
          <div class="int-page__form-actions">
            <p-button severity="secondary" [outlined]="true" label="Cancel" (onClick)="closeLimits()" />
            <p-button label="Save" [loading]="dialogBusy()" (onClick)="saveLimits()" />
          </div>
        }
      </p-dialog>

      <!-- Edit description and scopes -->
      <p-dialog
        header="Edit client application"
        [modal]="true"
        [visible]="editTarget() !== null"
        (visibleChange)="!$event && closeEdit()"
        [style]="{ width: '36rem' }"
      >
        @if (editTarget(); as target) {
          <p class="int-page__dialog-note">
            Changes apply to every key of {{ target.name }} straight away.
          </p>
          <label class="int-page__field">
            Description
            <input pInputText maxlength="500" [value]="editDescription()" (input)="editDescription.set($any($event.target).value)" />
          </label>
          <div class="int-page__field">
            <span>Scopes</span>
            <ng-container *ngTemplateOutlet="scopePicker; context: { $implicit: editScopes }" />
          </div>
          <div class="int-page__form-actions">
            <p-button severity="secondary" [outlined]="true" label="Cancel" (onClick)="closeEdit()" />
            <p-button label="Save" [disabled]="editScopes().size === 0" [loading]="dialogBusy()" (onClick)="saveEdit()" />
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
          this.toastService.success('Client application created.');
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
        title: 'Deactivate client application',
        message: `Deactivate "${application.name}"? Every one of its keys stops working immediately.`,
        confirmLabel: 'Deactivate',
        variant: 'danger',
      });

      if (!confirmed) {
        return;
      }
    }

    this.integrationService.setActive(application.id, nextActive).subscribe({
      next: () => {
        this.toastService.success(nextActive ? 'Client application reactivated.' : 'Client application deactivated.');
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

    return dialog.kind === 'issue' ? 'Issue API key' : dialog.kind === 'rotate' ? 'Rotate API key' : 'Revoke API key';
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
          this.toastService.success('Key revoked.');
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
      this.toastService.error('Could not copy automatically -- select the key and copy it by hand.');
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
        this.toastService.success('Access limits saved.');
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
          this.toastService.success('Client application updated.');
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
