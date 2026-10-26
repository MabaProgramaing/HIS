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
    DynamicFormComponent,
    FormsModule,
    BillingNavComponent,
    ButtonModule,
    CardModule,
    DataTableCellDirective,
    DataTableComponent,
    DatePipe,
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

      <ng-template #eventPicker let-selected let-appScopes="appScopes">
        <div class="wh-page__events" role="group" [attr.aria-label]="'integrations.webhooks.events' | translate">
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
                    {{ 'integrations.webhooks.needsScope' | translate: { scope: event.requiredScope } }}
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
            <h1>{{ 'integrations.webhooks.title' | translate }}</h1>
            <p class="wh-page__subtitle">
              {{ 'integrations.webhooks.subtitle' | translate }}
            </p>
          </div>
          <p-button [label]="'integrations.webhooks.newWebhook' | translate" icon="pi pi-plus" (onClick)="createDialogOpen.set(true)" />
        </header>

        <div class="wh-page__grid">
          <p-dialog [header]="'integrations.webhooks.newWebhook' | translate" [modal]="true" [(visible)]="createDialogOpen" [style]="{ width: 'min(40rem, 95vw)' }">
            <form (ngSubmit)="create()" class="wh-page__form">
              <label class="wh-page__field">
                {{ 'integrations.webhooks.clientApplication' | translate }} <span class="wh-page__required" aria-hidden="true">*</span>
                <select class="wh-page__select" [value]="newApplicationId()" (change)="selectApplication($any($event.target).value)">
                  <option value="">{{ 'integrations.webhooks.choose' | translate }}</option>
                  @for (application of applications(); track application.id) {
                    <option [value]="application.id">{{ application.name }}</option>
                  }
                </select>
              </label>
              <pf-dynamic-form [definition]="createDefinition()" [form]="form" />
              <div class="wh-page__field">
                <span>{{ 'integrations.webhooks.events' | translate }} <span class="wh-page__required" aria-hidden="true">*</span></span>
                @if (newApplicationId() === '') {
                  <span class="wh-page__hint">{{ 'integrations.webhooks.chooseApplicationHint' | translate }}</span>
                } @else {
                  <ng-container *ngTemplateOutlet="eventPicker; context: { $implicit: newEvents, appScopes: scopesOf(newApplicationId()) }" />
                }
              </div>
              <div class="wh-page__form-actions">
                <p-button
                  type="submit"
                  [label]="'integrations.webhooks.addWebhook' | translate"
                  [loading]="creating()"
                  [disabled]="!formState.valid() || newApplicationId() === '' || newEvents().size === 0"
                />
              </div>
            </form>
          </p-dialog>

          <div class="wh-page__column">
            @if (webhooks().length === 0) {
              <p-card>
                <div class="wh-page__empty">
                  <span class="billing-empty__icon"><i class="pi pi-send" aria-hidden="true"></i></span>
                  <p class="billing-empty__title">{{ 'integrations.webhooks.noWebhooks' | translate }}</p>
                  <p class="billing-empty__subtitle">{{ 'integrations.webhooks.noWebhooksHint' | translate }}</p>
                </div>
              </p-card>
            }

            @for (webhook of webhooks(); track webhook.id) {
              <p-card>
                <ng-template #header>
                  <div class="wh-page__card-header">
                    <span class="wh-page__card-title">{{ webhook.url }}</span>
                    <p-tag [severity]="webhook.isActive ? 'success' : 'secondary'" [value]="(webhook.isActive ? 'common.active' : 'integrations.webhooks.off') | translate" />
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
                  <span>{{ 'integrations.webhooks.deliveredCount' | translate: { count: webhook.delivered } }}</span>
                  <span [class.wh-page__stat--warn]="webhook.pending > 0">{{ 'integrations.webhooks.waitingCount' | translate: { count: webhook.pending } }}</span>
                  <span [class.wh-page__stat--bad]="webhook.failed > 0">{{ 'integrations.webhooks.failedCount' | translate: { count: webhook.failed } }}</span>
                  <span>
                    {{ 'integrations.webhooks.lastDelivered' | translate }}
                    {{ webhook.lastDeliveredAt ? (webhook.lastDeliveredAt | date: 'medium') : ('integrations.webhooks.never' | translate) }}
                  </span>
                  <span>{{ 'integrations.webhooks.secretVersion' | translate: { version: webhook.secretVersion } }}</span>
                </p>

                <div class="wh-page__form-actions wh-page__card-actions">
                  <p-button severity="secondary" [outlined]="true" [disabled]="!webhook.isActive" [label]="'integrations.webhooks.sendTest' | translate" (onClick)="sendTest(webhook)" />
                  <p-button severity="secondary" [text]="true" [label]="(expandedId() === webhook.id ? 'integrations.webhooks.hideDeliveries' : 'integrations.webhooks.deliveries') | translate" (onClick)="toggleDeliveries(webhook)" />
                  <p-button severity="secondary" [text]="true" [label]="'common.edit' | translate" (onClick)="openEdit(webhook)" />
                  <p-button severity="secondary" [text]="true" [label]="'integrations.webhooks.rotateSecret' | translate" (onClick)="rotateSecret(webhook)" />
                  <p-button
                    [severity]="webhook.isActive ? 'danger' : 'secondary'"
                    [text]="true"
                    [label]="(webhook.isActive ? 'integrations.webhooks.switchOff' : 'integrations.webhooks.switchOn') | translate"
                    (onClick)="toggleActive(webhook)"
                  />
                </div>

                @if (expandedId() === webhook.id) {
                  <gl-data-table
                    [items]="deliveries()"
                    [columns]="deliveryColumns()"
                    [lazy]="false"
                    [rowKey]="'id'"
                    [rowActions]="deliveryRowActions(webhook)"
                  >
                    <ng-template glCell="status" let-delivery>
                      <p-tag [severity]="deliverySeverity(delivery.status)" [value]="('integrations.webhooks.deliveryStatus.' + delivery.status) | translate" />
                    </ng-template>
                    <ng-template glCell="lastTry" let-delivery>
                      {{ delivery.lastAttemptAt ? (delivery.lastAttemptAt | date: 'medium') : '—' }}
                    </ng-template>
                  </gl-data-table>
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
            {{ 'integrations.webhooks.onlySecretShown' | translate }}
          </p>
          <div class="wh-page__key-box">
            <input pInputText readonly class="wh-page__key" [value]="shown.secret" [attr.aria-label]="'integrations.webhooks.signingSecret' | translate" (focus)="$any($event.target).select()" />
            <p-button icon="pi pi-copy" [label]="(copied() ? 'integrations.copied' : 'integrations.copy') | translate" severity="secondary" (onClick)="copySecret(shown.secret)" />
          </div>
          <p class="wh-page__dialog-note" [innerHTML]="'integrations.webhooks.signatureHelp' | translate"></p>
          <div class="wh-page__form-actions">
            <p-button [label]="'integrations.haveCopied' | translate" (onClick)="dismissSecret()" />
          </div>
        }
      </p-dialog>

      <!-- Edit -->
      <p-dialog
        [header]="'integrations.webhooks.editWebhook' | translate"
        [modal]="true"
        [visible]="editTarget() !== null"
        (visibleChange)="!$event && closeEdit()"
        [style]="{ width: '36rem' }"
      >
        @if (editTarget(); as target) {
          <label class="wh-page__field">
            {{ 'integrations.webhooks.url' | translate }}
            <input pInputText maxlength="2000" [value]="editUrl()" (input)="editUrl.set($any($event.target).value)" />
          </label>
          <label class="wh-page__field">
            {{ 'common.description' | translate }}
            <input pInputText maxlength="500" [value]="editDescription()" (input)="editDescription.set($any($event.target).value)" />
          </label>
          <div class="wh-page__field">
            <span>{{ 'integrations.webhooks.events' | translate }}</span>
            <ng-container *ngTemplateOutlet="eventPicker; context: { $implicit: editEvents, appScopes: scopesOf(target.clientApplicationId) }" />
          </div>
          <div class="wh-page__form-actions">
            <p-button severity="secondary" [outlined]="true" [label]="'common.cancel' | translate" (onClick)="closeEdit()" />
            <p-button [label]="'common.save' | translate" [disabled]="!editUrl().trim() || editEvents().size === 0" [loading]="busy()" (onClick)="saveEdit()" />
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
  private readonly translate = inject(TranslateService);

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

  private static readonly CREATE_FIELDS: readonly FieldDefinition[] = [
    { key: 'url', fieldType: 'text', required: true, validators: [Validators.maxLength(2000)] },
    { key: 'description', fieldType: 'text', props: { maxLength: 500 } },
  ];

  protected readonly form = buildFormGroup({ id: 'webhook-create', fields: WebhookListPage.CREATE_FIELDS });
  protected readonly formState = trackFormInstanceState(this.form);

  protected readonly createDefinition = computed<FormDefinition>(() => {
    this.translate.currentLang();
    return {
      id: 'webhook-create',
      fields: [
        { ...WebhookListPage.CREATE_FIELDS[0], label: this.translate.instant('integrations.webhooks.url'), props: { placeholder: 'https://example.com/hooks/greenland', maxLength: 2000 } },
        { ...WebhookListPage.CREATE_FIELDS[1], label: this.translate.instant('common.description') },
      ],
    };
  });

  constructor() {
    registerDefaultFields(inject(FieldRegistryService));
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

  protected readonly deliveryColumns = computed<DataTableColumn<WebhookDelivery>[]>(() => {
    this.translate.currentLang();
    return [
      { key: 'event', header: this.translate.instant('integrations.webhooks.event'), alwaysVisible: true, cell: (row) => row.eventType },
      { key: 'status', header: this.translate.instant('common.status'), exportable: false },
      { key: 'tries', header: this.translate.instant('integrations.webhooks.tries'), cell: (row) => String(row.attempts) },
      { key: 'lastTry', header: this.translate.instant('integrations.webhooks.lastTry'), exportable: false },
      { key: 'answer', header: this.translate.instant('integrations.webhooks.answer'), cell: (row) => row.lastError ?? (row.lastStatusCode ? 'HTTP ' + row.lastStatusCode : '—') },
    ];
  });

  protected deliveryRowActions(webhook: WebhookSubscription): DataTableRowAction<WebhookDelivery>[] {
    return [
      {
        icon: 'pi pi-refresh',
        label: this.translate.instant('common.retry'),
        visible: (delivery) => delivery.status === 'Failed',
        onClick: (delivery) => this.requeue(webhook, delivery),
      },
    ];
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
          this.showSecret(this.translate.instant('integrations.webhooks.copyNewSecret'), created.signingSecret);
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
        this.toastService.success(this.translate.instant('integrations.webhooks.testQueued'));
        this.refreshSoon(webhook);
      },
      error: (err: AppError) => this.toastService.error(err.detail),
    });
  }

  protected async rotateSecret(webhook: WebhookSubscription): Promise<void> {
    const confirmed = await this.confirmDialogService.confirm({
      title: this.translate.instant('integrations.webhooks.rotateSecretTitle'),
      message: this.translate.instant('integrations.webhooks.rotateSecretMessage', { url: webhook.url }),
      confirmLabel: this.translate.instant('integrations.rotate'),
      variant: 'danger',
    });

    if (!confirmed) {
      return;
    }

    this.webhookService.rotateSecret(webhook.id).subscribe({
      next: (rotated) => {
        this.showSecret(this.translate.instant('integrations.webhooks.copyNewSecret'), rotated.signingSecret);
        this.load();
      },
      error: (err: AppError) => this.toastService.error(err.detail),
    });
  }

  protected async toggleActive(webhook: WebhookSubscription): Promise<void> {
    const next = !webhook.isActive;

    if (!next) {
      const confirmed = await this.confirmDialogService.confirm({
        title: this.translate.instant('integrations.webhooks.switchOffTitle'),
        message: this.translate.instant('integrations.webhooks.switchOffMessage', { url: webhook.url }),
        confirmLabel: this.translate.instant('integrations.webhooks.switchOff'),
        variant: 'danger',
      });

      if (!confirmed) {
        return;
      }
    }

    this.webhookService.setActive(webhook.id, next).subscribe({
      next: () => {
        this.toastService.success(this.translate.instant(next ? 'integrations.webhooks.switchedOn' : 'integrations.webhooks.switchedOff'));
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
        this.toastService.success(this.translate.instant('integrations.webhooks.queuedAgain'));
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
      this.toastService.error(this.translate.instant('integrations.webhooks.copyFailed'));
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
          this.toastService.success(this.translate.instant('integrations.webhooks.updated'));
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
