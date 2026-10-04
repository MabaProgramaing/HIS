import { DatePipe } from '@angular/common';
import { ChangeDetectionStrategy, Component, computed, inject, signal } from '@angular/core';
import { FormsModule } from '@angular/forms';
import { AppShellLayoutComponent, PermissionService, ToastService } from '@greenland/his-shared';
import { TranslatePipe, TranslateService } from '@ngx-translate/core';
import { ButtonModule } from 'primeng/button';
import { InputTextModule } from 'primeng/inputtext';
import { MessageModule } from 'primeng/message';
import { SelectModule } from 'primeng/select';
import { TableModule } from 'primeng/table';
import { TagModule } from 'primeng/tag';
import { PharmacyNavComponent } from '../shared/pharmacy-nav.component';
import {
  BREAK_GLASS_OUTCOMES,
  BreakGlassAccess,
  BreakGlassReviewOutcome,
  PharmacyDiagnostics,
  diagnosticsTone,
  outcomeTone,
  reviewNeedsNote,
  sourceIsSilent,
} from './governance.models';
import { PharmacyGovernanceService } from './governance.service';

/**
 * Break-glass review and integration diagnostics (spec §47, §51; HIS-099).
 *
 * Two pages' worth of facts that belong together because they answer the same question: is anything
 * happening here that nobody is watching? A break-glass access log nobody reads permits everything,
 * and an outbox nobody looks at loses charges quietly.
 */
@Component({
  selector: 'his-pharmacy-governance-page',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [
    AppShellLayoutComponent,
    ButtonModule,
    DatePipe,
    FormsModule,
    InputTextModule,
    MessageModule,
    PharmacyNavComponent,
    SelectModule,
    TableModule,
    TagModule,
    TranslatePipe,
  ],
  template: `
    <gl-app-shell-layout>
      <div gl-sidebar-nav>
        <his-pharmacy-nav />
      </div>

      <div class="governance">
        <header class="governance__header">
          <div>
            <h1>{{ 'governance.title' | translate }}</h1>
            <p class="governance__subtitle">{{ 'governance.subtitle' | translate }}</p>
          </div>
          <p-button icon="pi pi-refresh" [text]="true" [label]="'queue.refresh' | translate" (onClick)="load()" />
        </header>

        @if (error(); as message) {
          <p-message severity="error" [closable]="false">{{ message }}</p-message>
        }

        <h2>{{ 'governance.breakGlass' | translate }}</h2>
        <p-message severity="info" [closable]="false">{{ 'governance.breakGlassNotice' | translate }}</p-message>

        <p-table [value]="accesses()" dataKey="id" [loading]="loading()" styleClass="pharmacy-table">
          <ng-template #header>
            <tr>
              <th>{{ 'governance.who' | translate }}</th>
              <th>{{ 'queue.patient' | translate }}</th>
              <th>{{ 'governance.reason' | translate }}</th>
              <th>{{ 'governance.opened' | translate }}</th>
              <th>{{ 'governance.verdict' | translate }}</th>
            </tr>
          </ng-template>

          <ng-template #body let-row>
            <tr>
              <td>{{ row.userName }}</td>
              <td>
                {{ row.patientName }}
                @if (row.mrn) {
                  <div class="governance__meta">{{ row.mrn }}</div>
                }
              </td>
              <td>{{ row.reason }}</td>
              <td>
                {{ row.openedAt | date: 'short' }}
                @if (row.isOpen) {
                  <p-tag severity="warn" [value]="'governance.stillOpen' | translate" />
                }
              </td>
              <td>
                @if (row.needsReview) {
                  @if (canReview()) {
                    <div class="governance__verdict">
                      <p-select
                        [options]="outcomes"
                        [ngModel]="verdicts[row.id] ?? null"
                        (ngModelChange)="verdicts[row.id] = $event"
                        [placeholder]="'governance.chooseVerdict' | translate"
                        optionLabel="label"
                        optionValue="value"
                        appendTo="body"
                      />
                      @if (verdicts[row.id] && noteNeeded(verdicts[row.id]!)) {
                        <input
                          pInputText
                          [id]="'note-' + row.id"
                          [ngModel]="notes[row.id] ?? ''"
                          (ngModelChange)="notes[row.id] = $event"
                          [placeholder]="'governance.notePlaceholder' | translate"
                        />
                      }
                      <p-button
                        size="small"
                        [label]="'governance.record' | translate"
                        [disabled]="!canSubmit(row)"
                        (onClick)="review(row)"
                      />
                    </div>
                  } @else {
                    <p-tag severity="secondary" [value]="'governance.awaitingReview' | translate" />
                  }
                } @else {
                  <p-tag [severity]="toneOf(row.reviewOutcome)" [value]="'governance.outcomes.' + row.reviewOutcome | translate" />
                  @if (row.reviewNote) {
                    <div class="governance__meta">{{ row.reviewNote }}</div>
                  }
                }
              </td>
            </tr>
          </ng-template>

          <ng-template #emptymessage>
            <tr>
              <td colspan="5">{{ 'governance.noBreakGlass' | translate }}</td>
            </tr>
          </ng-template>
        </p-table>

        @if (diagnostics(); as health) {
          <h2>{{ 'governance.integration' | translate }}</h2>

          <dl class="governance__figures">
            <div>
              <dt>{{ 'governance.pending' | translate }}</dt>
              <dd>{{ health.outboxPending }}</dd>
            </div>
            <div>
              <dt>{{ 'governance.failed' | translate }}</dt>
              <dd>
                {{ health.outboxFailed }}
                <p-tag [severity]="healthTone(health)" [value]="'governance.health.' + healthTone(health) | translate" />
              </dd>
            </div>
            <div>
              <dt>{{ 'governance.published' | translate }}</dt>
              <dd>{{ health.outboxPublished }}</dd>
            </div>
          </dl>

          <p-table [value]="health.inbound" dataKey="source" styleClass="pharmacy-table">
            <ng-template #header>
              <tr>
                <th>{{ 'governance.source' | translate }}</th>
                <th>{{ 'governance.handled' | translate }}</th>
                <th>{{ 'governance.lastHeard' | translate }}</th>
              </tr>
            </ng-template>

            <ng-template #body let-source>
              <tr>
                <td>{{ source.source }}</td>
                <td>
                  {{ source.handled }}
                  @if (silent(source)) {
                    <p-tag severity="warn" [value]="'governance.silent' | translate" />
                  }
                </td>
                <td>
                  {{ source.lastHandledAt ? (source.lastHandledAt | date: 'short') : '—' }}
                  @if (source.lastMessageType) {
                    <div class="governance__meta">{{ source.lastMessageType }}</div>
                  }
                </td>
              </tr>
            </ng-template>
          </p-table>

          @if (health.recentFailures.length) {
            <h3>{{ 'governance.failures' | translate }}</h3>
            <p-table [value]="health.recentFailures" dataKey="eventId" styleClass="pharmacy-table">
              <ng-template #header>
                <tr>
                  <th>{{ 'governance.event' | translate }}</th>
                  <th>{{ 'governance.attempts' | translate }}</th>
                  <th>{{ 'common.error' | translate }}</th>
                </tr>
              </ng-template>

              <ng-template #body let-message>
                <tr>
                  <td>
                    {{ message.eventType }}
                    <div class="governance__meta">{{ message.occurredAt | date: 'short' }}</div>
                  </td>
                  <td>{{ message.attemptCount }}</td>
                  <td>{{ message.error }}</td>
                </tr>
              </ng-template>
            </p-table>
          }
        }
      </div>
    </gl-app-shell-layout>
  `,
  styleUrl: './governance.page.scss',
})
export class PharmacyGovernancePage {
  private readonly governance = inject(PharmacyGovernanceService);
  private readonly permissions = inject(PermissionService);
  private readonly toastService = inject(ToastService);
  private readonly translate = inject(TranslateService);

  protected readonly accesses = signal<BreakGlassAccess[]>([]);
  protected readonly diagnostics = signal<PharmacyDiagnostics | null>(null);
  protected readonly loading = signal(false);
  protected readonly error = signal<string | null>(null);

  protected verdicts: Record<string, BreakGlassReviewOutcome | null> = {};
  protected notes: Partial<Record<string, string>> = {};

  protected readonly canReview = computed(() => this.permissions.hasPermission('pharmacy:break-glass:review'));

  protected readonly toneOf = outcomeTone;
  protected readonly healthTone = diagnosticsTone;
  protected readonly silent = sourceIsSilent;
  protected readonly noteNeeded = reviewNeedsNote;

  protected readonly outcomes = BREAK_GLASS_OUTCOMES.map((value) => ({
    label: this.translate.instant('governance.outcomes.' + value),
    value,
  }));

  constructor() {
    this.load();
  }

  protected load(): void {
    this.loading.set(true);
    this.error.set(null);

    this.governance.breakGlass(false).subscribe({
      next: (rows) => {
        this.accesses.set(rows);
        this.loading.set(false);
      },
      error: () => {
        this.error.set(this.translate.instant('governance.loadFailed'));
        this.loading.set(false);
      },
    });

    // Read separately: a pharmacy without the diagnostics permission still sees the review list.
    this.governance.diagnostics().subscribe({
      next: (health) => this.diagnostics.set(health),
      error: () => this.diagnostics.set(null),
    });
  }

  /** The form asks for what the rule requires rather than letting the server refuse. */
  protected canSubmit(row: BreakGlassAccess): boolean {
    const outcome = this.verdicts[row.id];

    if (!outcome) {
      return false;
    }

    return !reviewNeedsNote(outcome) || !!this.notes[row.id]?.trim();
  }

  protected review(row: BreakGlassAccess): void {
    const outcome = this.verdicts[row.id];

    if (!outcome || !this.canSubmit(row)) {
      return;
    }

    this.governance.review(row.id, outcome, this.notes[row.id]?.trim() || null).subscribe({
      next: () => {
        this.toastService.success(this.translate.instant('governance.reviewed'));
        delete this.verdicts[row.id];
        delete this.notes[row.id];
        this.load();
      },
      error: (err: { message?: string }) =>
        this.toastService.error(err?.message || this.translate.instant('governance.saveFailed')),
    });
  }
}
