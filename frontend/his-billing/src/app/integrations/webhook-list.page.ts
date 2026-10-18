import { DatePipe, NgTemplateOutlet } from '@angular/common';
import { ChangeDetectionStrategy, Component, computed, inject, signal, WritableSignal } from '@angular/core';
import { FormBuilder, ReactiveFormsModule, Validators } from '@angular/forms';
import { AppShellLayoutComponent, ConfirmDialogService, ToastService, type AppError } from '@greenland/his-shared';
import { ButtonModule } from 'primeng/button';
import { CardModule } from 'primeng/card';
import { DialogModule } from 'primeng/dialog';
import { InputTextModule } from 'primeng/inputtext';
import { TableModule } from 'primeng/table';
import { TagModule } from 'primeng/tag';
import { BillingNavComponent } from '../shared/billing-nav.component';
import { ClientApplication } from './integration.models';
import { IntegrationService } from './integration.service';
import { WebhookDelivery, WebhookDeliveryStatus, WebhookEventType, WebhookSubscription } from './webhook.models';
import { WebhookService } from './webhook.service';

interface ShownSecret {
  title: string;
  secret: string;
}

@Component({
  selector: 'his-billing-webhook-list-page',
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

      <ng-template #eventPicker let-selected let-appScopes="appScopes">
        <div class="wh-page__events" role="group" aria-label="Events">
          @for (event of eventTypes(); track event.type) {
            <label class="wh-page__event" [class.wh-page__event--off]="!appScopes.includes(event.requiredScope)">
              <input
                type="checkbox"
                [checked]="selected().has(event.type)"
                [disabled]="!appScopes.includes(event.requiredScope)"
                (change)="toggleEvent(selected, event.type)"
              />
              <span>
                <span class="wh-page__event-type">{{ event.type }}</span>
                <span class="wh-page__event-desc">
                  {{ event.description }}
                  @if (!appScopes.includes(event.requiredScope)) {
                    Needs the {{ event.requiredScope }} scope.
                  }
                </span>
              </span>
            </label>
          }
        </div>
      </ng-template>

      <div class="wh-page">
        <header class="wh-page__header">
          <div>
            <h1>Webhooks</h1>
            <p class="wh-page__subtitle">
              Tell an external system when something happens in Billing. Each delivery is signed so the receiver can check it
              came from here, retried if the receiver is down, and only carries data the application's scopes let it read.
            </p>
          </div>
          <p-button label="New webhook" icon="pi pi-plus" (onClick)="createDialogOpen.set(true)" />
        </header>

        <div class="wh-page__grid">
          <p-dialog header="New webhook" [modal]="true" [(visible)]="createDialogOpen" [style]="{ width: 'min(40rem, 95vw)' }">
            <form [formGroup]="form" (ngSubmit)="create()" class="wh-page__form">
              <label class="wh-page__field">
                Client application <span class="wh-page__required" aria-hidden="true">*</span>
                <select class="wh-page__select" [value]="newApplicationId()" (change)="selectApplication($any($event.target).value)">
                  <option value="">Choose…</option>
                  @for (application of applications(); track application.id) {
                    <option [value]="application.id">{{ application.name }}</option>
                  }
                </select>
              </label>
              <label class="wh-page__field">
                URL <span class="wh-page__required" aria-hidden="true">*</span>
                <input pInputText formControlName="url" placeholder="https://example.com/hooks/greenland" maxlength="2000" />
              </label>
              <label class="wh-page__field">
                Description
                <input pInputText formControlName="description" maxlength="500" />
              </label>
              <div class="wh-page__field">
                <span>Events <span class="wh-page__required" aria-hidden="true">*</span></span>
                @if (newApplicationId() === '') {
                  <span class="wh-page__hint">Choose an application to see which events it may be told about.</span>
                } @else {
                  <ng-container *ngTemplateOutlet="eventPicker; context: { $implicit: newEvents, appScopes: scopesOf(newApplicationId()) }" />
                }
              </div>
              <div class="wh-page__form-actions">
                <p-button
                  type="submit"
                  label="Add webhook"
                  [loading]="creating()"
                  [disabled]="form.invalid || newApplicationId() === '' || newEvents().size === 0"
                />
              </div>
            </form>
          </p-dialog>

          <div class="wh-page__column">
            @if (webhooks().length === 0) {
              <p-card>
                <div class="wh-page__empty">
                  <span class="billing-empty__icon"><i class="pi pi-send" aria-hidden="true"></i></span>
                  <p class="billing-empty__title">No webhooks yet</p>
                  <p class="billing-empty__subtitle">Add one to be told, as it happens, when an invoice is posted or paid.</p>
                </div>
              </p-card>
            }

            @for (webhook of webhooks(); track webhook.id) {
              <p-card>
                <ng-template #header>
                  <div class="wh-page__card-header">
                    <span class="wh-page__card-title">{{ webhook.url }}</span>
                    <p-tag [severity]="webhook.isActive ? 'success' : 'secondary'" [value]="webhook.isActive ? 'Active' : 'Off'" />
                  </div>
                </ng-template>

                <p class="wh-page__description">
                  {{ webhook.applicationName }}@if (webhook.description) { — {{ webhook.description }} }
                </p>

                <div class="wh-page__tags">
                  @for (type of webhook.eventTypes; track type) {
                    <p-tag severity="info" [value]="type" />
                  }
                </div>

                <p class="wh-page__stats">
                  <span>{{ webhook.delivered }} delivered</span>
                  <span [class.wh-page__stat--warn]="webhook.pending > 0">{{ webhook.pending }} waiting</span>
                  <span [class.wh-page__stat--bad]="webhook.failed > 0">{{ webhook.failed }} failed</span>
                  <span>
                    Last delivered:
                    {{ webhook.lastDeliveredAt ? (webhook.lastDeliveredAt | date: 'medium') : 'never' }}
                  </span>
                  <span>Secret version {{ webhook.secretVersion }}</span>
                </p>

                <div class="wh-page__form-actions wh-page__card-actions">
                  <p-button severity="secondary" [outlined]="true" [disabled]="!webhook.isActive" label="Send test" (onClick)="sendTest(webhook)" />
                  <p-button severity="secondary" [text]="true" [label]="expandedId() === webhook.id ? 'Hide deliveries' : 'Deliveries'" (onClick)="toggleDeliveries(webhook)" />
                  <p-button severity="secondary" [text]="true" label="Edit" (onClick)="openEdit(webhook)" />
                  <p-button severity="secondary" [text]="true" label="Rotate secret" (onClick)="rotateSecret(webhook)" />
                  <p-button
                    [severity]="webhook.isActive ? 'danger' : 'secondary'"
                    [text]="true"
                    [label]="webhook.isActive ? 'Switch off' : 'Switch on'"
                    (onClick)="toggleActive(webhook)"
                  />
                </div>

                @if (expandedId() === webhook.id) {
                  @if (deliveries().length === 0) {
                    <p class="wh-page__no-rows">Nothing has been sent to this address yet.</p>
                  } @else {
                    <p-table [value]="deliveries()" dataKey="id" styleClass="billing-table">
                      <ng-template #header>
                        <tr>
                          <th>Event</th>
                          <th>Status</th>
                          <th>Tries</th>
                          <th>Last try</th>
                          <th>Answer</th>
                          <th class="wh-page__actions-col"></th>
                        </tr>
                      </ng-template>
                      <ng-template #body let-delivery>
                        <tr>
                          <td class="wh-page__code">{{ delivery.eventType }}</td>
                          <td>
                            <p-tag [severity]="deliverySeverity(delivery.status)" [value]="delivery.status" />
                          </td>
                          <td>{{ delivery.attempts }}</td>
                          <td>{{ delivery.lastAttemptAt ? (delivery.lastAttemptAt | date: 'medium') : '—' }}</td>
                          <td>{{ delivery.lastError ?? (delivery.lastStatusCode ? 'HTTP ' + delivery.lastStatusCode : '—') }}</td>
                          <td class="wh-page__actions-col">
                            @if (delivery.status === 'Failed') {
                              <p-button severity="secondary" [text]="true" label="Retry" (onClick)="requeue(webhook, delivery)" />
                            }
                          </td>
                        </tr>
                      </ng-template>
                    </p-table>
                  }
                }
              </p-card>
            }
          </div>
        </div>
      </div>

      <!-- The one and only showing of a signing secret -->
      <p-dialog
        [header]="shownSecret()?.title ?? ''"
        [modal]="true"
        [closable]="false"
        [visible]="shownSecret() !== null"
        [style]="{ width: '36rem' }"
      >
        @if (shownSecret(); as shown) {
          <p class="wh-page__dialog-note wh-page__dialog-note--warn">
            This is the only time the signing secret is shown. It is not stored anywhere and cannot be recovered; if it is
            lost, rotate it to get a new one.
          </p>
          <div class="wh-page__key-box">
            <input pInputText readonly class="wh-page__key" [value]="shown.secret" aria-label="Signing secret" (focus)="$any($event.target).select()" />
            <p-button icon="pi pi-copy" [label]="copied() ? 'Copied' : 'Copy'" severity="secondary" (onClick)="copySecret(shown.secret)" />
          </div>
          <p class="wh-page__dialog-note">
            Every delivery carries <code>X-Webhook-Signature: v1=…</code>, the HMAC-SHA256 of <code>timestamp.body</code> using this
            secret, and the timestamp in <code>X-Webhook-Timestamp</code>. Reject a delivery whose signature does not match, or
            whose timestamp is old. <code>X-Webhook-Id</code> is stable across retries: use it to ignore a duplicate.
          </p>
          <div class="wh-page__form-actions">
            <p-button label="I have copied it" (onClick)="dismissSecret()" />
          </div>
        }
      </p-dialog>

      <!-- Edit -->
      <p-dialog
        header="Edit webhook"
        [modal]="true"
        [visible]="editTarget() !== null"
        (visibleChange)="!$event && closeEdit()"
        [style]="{ width: '36rem' }"
      >
        @if (editTarget(); as target) {
          <label class="wh-page__field">
            URL
            <input pInputText maxlength="2000" [value]="editUrl()" (input)="editUrl.set($any($event.target).value)" />
          </label>
          <label class="wh-page__field">
            Description
            <input pInputText maxlength="500" [value]="editDescription()" (input)="editDescription.set($any($event.target).value)" />
          </label>
          <div class="wh-page__field">
            <span>Events</span>
            <ng-container *ngTemplateOutlet="eventPicker; context: { $implicit: editEvents, appScopes: scopesOf(target.clientApplicationId) }" />
          </div>
          <div class="wh-page__form-actions">
            <p-button severity="secondary" [outlined]="true" label="Cancel" (onClick)="closeEdit()" />
            <p-button label="Save" [disabled]="!editUrl().trim() || editEvents().size === 0" [loading]="busy()" (onClick)="saveEdit()" />
          </div>
        }
      </p-dialog>
    </gl-app-shell-layout>
  `,
  styleUrl: './webhook-list.page.scss',
})
export class WebhookListPage {
  private readonly webhookService = inject(WebhookService);
  private readonly integrationService = inject(IntegrationService);
  private readonly toastService = inject(ToastService);
  private readonly confirmDialogService = inject(ConfirmDialogService);
  private readonly formBuilder = inject(FormBuilder);

  protected readonly createDialogOpen = signal(false);
  protected readonly webhooks = signal<WebhookSubscription[]>([]);
  protected readonly eventTypes = signal<WebhookEventType[]>([]);
  private readonly allApplications = signal<ClientApplication[]>([]);
  protected readonly applications = computed(() => this.allApplications().filter((a) => a.isActive));

  protected readonly creating = signal(false);
  protected readonly busy = signal(false);
  protected readonly newApplicationId = signal('');
  protected readonly newEvents = signal<ReadonlySet<string>>(new Set());

  protected readonly expandedId = signal<string | null>(null);
  protected readonly deliveries = signal<WebhookDelivery[]>([]);

  protected readonly shownSecret = signal<ShownSecret | null>(null);
  protected readonly copied = signal(false);

  protected readonly editTarget = signal<WebhookSubscription | null>(null);
  protected readonly editUrl = signal('');
  protected readonly editDescription = signal('');
  protected readonly editEvents = signal<ReadonlySet<string>>(new Set());

  protected readonly form = this.formBuilder.nonNullable.group({
    url: ['', [Validators.required, Validators.maxLength(2000)]],
    description: [''],
  });

  constructor() {
    this.webhookService.eventTypes().subscribe((types) => this.eventTypes.set(types));
    this.integrationService.list().subscribe((applications) => this.allApplications.set(applications));
    this.load();
  }

  protected scopesOf(applicationId: string): string[] {
    return this.allApplications().find((a) => a.id === applicationId)?.scopes ?? [];
  }

  protected selectApplication(applicationId: string): void {
    this.newApplicationId.set(applicationId);
    // What was ticked for another application may not be allowed for this one.
    this.newEvents.set(new Set());
  }

  protected toggleEvent(selected: WritableSignal<ReadonlySet<string>>, type: string): void {
    selected.update((current) => {
      const next = new Set(current);

      if (!next.delete(type)) {
        next.add(type);
      }

      return next;
    });
  }

  protected deliverySeverity(status: WebhookDeliveryStatus): 'success' | 'warn' | 'danger' {
    return status === 'Delivered' ? 'success' : status === 'Pending' ? 'warn' : 'danger';
  }

  protected create(): void {
    if (this.form.invalid || this.newApplicationId() === '' || this.newEvents().size === 0) {
      return;
    }

    const value = this.form.getRawValue();
    this.creating.set(true);

    this.webhookService
      .create(
        { clientApplicationId: this.newApplicationId(), url: value.url.trim(), description: value.description || null, eventTypes: [...this.newEvents()] },
        crypto.randomUUID(),
      )
      .subscribe({
        next: (created) => {
          this.createDialogOpen.set(false);
          this.form.reset();
          this.newApplicationId.set('');
          this.newEvents.set(new Set());
          this.creating.set(false);
          this.showSecret('Copy your new signing secret', created.signingSecret);
          this.load();
        },
        error: (err: AppError) => {
          this.toastService.error(err.detail);
          this.creating.set(false);
        },
      });
  }

  protected sendTest(webhook: WebhookSubscription): void {
    this.webhookService.sendTest(webhook.id).subscribe({
      next: () => {
        this.toastService.success('Test queued -- it is sent within a few seconds.');
        this.refreshSoon(webhook);
      },
      error: (err: AppError) => this.toastService.error(err.detail),
    });
  }

  protected async rotateSecret(webhook: WebhookSubscription): Promise<void> {
    const confirmed = await this.confirmDialogService.confirm({
      title: 'Rotate signing secret',
      message: `The current secret for ${webhook.url} stops matching straight away. The receiver must be given the new one, and until it is, its checks will fail.`,
      confirmLabel: 'Rotate',
      variant: 'danger',
    });

    if (!confirmed) {
      return;
    }

    this.webhookService.rotateSecret(webhook.id).subscribe({
      next: (rotated) => {
        this.showSecret('Copy your new signing secret', rotated.signingSecret);
        this.load();
      },
      error: (err: AppError) => this.toastService.error(err.detail),
    });
  }

  protected async toggleActive(webhook: WebhookSubscription): Promise<void> {
    const next = !webhook.isActive;

    if (!next) {
      const confirmed = await this.confirmDialogService.confirm({
        title: 'Switch off webhook',
        message: `Stop sending events to ${webhook.url}? Anything already waiting is parked and can be retried after it is switched on again.`,
        confirmLabel: 'Switch off',
        variant: 'danger',
      });

      if (!confirmed) {
        return;
      }
    }

    this.webhookService.setActive(webhook.id, next).subscribe({
      next: () => {
        this.toastService.success(next ? 'Webhook switched on.' : 'Webhook switched off.');
        this.load();
      },
      error: (err: AppError) => this.toastService.error(err.detail),
    });
  }

  protected toggleDeliveries(webhook: WebhookSubscription): void {
    if (this.expandedId() === webhook.id) {
      this.expandedId.set(null);
      return;
    }

    this.expandedId.set(webhook.id);
    this.loadDeliveries(webhook.id);
  }

  protected requeue(webhook: WebhookSubscription, delivery: WebhookDelivery): void {
    this.webhookService.requeue(webhook.id, delivery.id).subscribe({
      next: () => {
        this.toastService.success('Queued again.');
        this.loadDeliveries(webhook.id);
        this.load();
      },
      error: (err: AppError) => this.toastService.error(err.detail),
    });
  }

  // ---------------------------------------------------------------- secret

  protected async copySecret(secret: string): Promise<void> {
    try {
      await navigator.clipboard.writeText(secret);
      this.copied.set(true);
    } catch {
      this.toastService.error('Could not copy automatically -- select the secret and copy it by hand.');
    }
  }

  protected dismissSecret(): void {
    this.shownSecret.set(null);
  }

  private showSecret(title: string, secret: string): void {
    this.copied.set(false);
    this.shownSecret.set({ title, secret });
  }

  // ---------------------------------------------------------------- edit

  protected openEdit(webhook: WebhookSubscription): void {
    this.editUrl.set(webhook.url);
    this.editDescription.set(webhook.description ?? '');
    this.editEvents.set(new Set(webhook.eventTypes));
    this.editTarget.set(webhook);
  }

  protected closeEdit(): void {
    this.editTarget.set(null);
  }

  protected saveEdit(): void {
    const target = this.editTarget();

    if (!target || !this.editUrl().trim() || this.editEvents().size === 0) {
      return;
    }

    this.busy.set(true);

    this.webhookService
      .update(target.id, { url: this.editUrl().trim(), description: this.editDescription().trim() || null, eventTypes: [...this.editEvents()] })
      .subscribe({
        next: () => {
          this.toastService.success('Webhook updated.');
          this.busy.set(false);
          this.closeEdit();
          this.load();
        },
        error: (err: AppError) => {
          this.toastService.error(err.detail);
          this.busy.set(false);
        },
      });
  }

  private load(): void {
    this.webhookService.list().subscribe((webhooks) => this.webhooks.set(webhooks));
  }

  private loadDeliveries(id: string): void {
    this.webhookService.deliveries(id).subscribe((deliveries) => this.deliveries.set(deliveries));
  }

  /** The worker picks a test up within a few seconds; look again once it has had time to. */
  private refreshSoon(webhook: WebhookSubscription): void {
    setTimeout(() => {
      this.load();

      if (this.expandedId() === webhook.id) {
        this.loadDeliveries(webhook.id);
      }
    }, 12_000);
  }
}
