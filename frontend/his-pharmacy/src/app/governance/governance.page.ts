import { DatePipe } from '@angular/common';
import { ChangeDetectionStrategy, Component, computed, inject, signal } from '@angular/core';
import { FormsModule } from '@angular/forms';
import {
  AppShellLayoutComponent,
  DataTableCellDirective,
  DataTableComponent,
  PermissionService,
  ToastService,
  type DataTableColumn,
} from '@greenland/his-shared';
import { TranslatePipe, TranslateService } from '@ngx-translate/core';
import { ButtonModule } from 'primeng/button';
import { InputTextModule } from 'primeng/inputtext';
import { MessageModule } from 'primeng/message';
import { SelectModule } from 'primeng/select';
import { TagModule } from 'primeng/tag';
import { PharmacyNavComponent } from '../shared/pharmacy-nav.component';
import {
  BREAK_GLASS_OUTCOMES,
  BreakGlassAccess,
  BreakGlassReviewOutcome,
  PharmacyDiagnostics,
  PharmacyInboxSource,
  PharmacyOutboxSummary,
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
    DataTableCellDirective,
    DataTableComponent,
    DatePipe,
    FormsModule,
    InputTextModule,
    MessageModule,
    PharmacyNavComponent,
    SelectModule,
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

        <gl-data-table [items]="accesses()" [columns]="accessColumns()" [loading]="loading()" [lazy]="false" [rowKey]="'id'">
          <ng-template glCell="patient" let-row>
            {{ row.patientName }}
            @if (row.mrn) {
              <div class="governance__meta">{{ row.mrn }}</div>
            }
          </ng-template>
          <ng-template glCell="opened" let-row>
            {{ row.openedAt | date: 'short' }}
            @if (row.isOpen) {
              <p-tag severity="warn" [value]="'governance.stillOpen' | translate" />
            }
          </ng-template>
          <ng-template glCell="verdict" let-row>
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
          </ng-template>
        </gl-data-table>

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

          <gl-data-table [items]="health.inbound" [columns]="inboundColumns()" [lazy]="false" [rowKey]="'source'">
            <ng-template glCell="handled" let-row>
              {{ row.handled }}
              @if (silent(row)) {
                <p-tag severity="warn" [value]="'governance.silent' | translate" />
              }
            </ng-template>
            <ng-template glCell="lastHeard" let-row>
              {{ row.lastHandledAt ? (row.lastHandledAt | date: 'short') : '—' }}
              @if (row.lastMessageType) {
                <div class="governance__meta">{{ row.lastMessageType }}</div>
              }
            </ng-template>
          </gl-data-table>

          @if (health.recentFailures.length) {
            <h3>{{ 'governance.failures' | translate }}</h3>
            <gl-data-table [items]="health.recentFailures" [columns]="failureColumns()" [lazy]="false" [rowKey]="'eventId'">
              <ng-template glCell="event" let-row>
                {{ row.eventType }}
                <div class="governance__meta">{{ row.occurredAt | date: 'short' }}</div>
              </ng-template>
            </gl-data-table>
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

  protected readonly accessColumns = computed<DataTableColumn<BreakGlassAccess>[]>(() => {
    this.translate.currentLang();
    return [
      { key: 'userName', header: this.translate.instant('governance.who'), alwaysVisible: true },
      { key: 'patient', header: this.translate.instant('queue.patient') },
      { key: 'reason', header: this.translate.instant('governance.reason') },
      { key: 'opened', header: this.translate.instant('governance.opened') },
      { key: 'verdict', header: this.translate.instant('governance.verdict'), exportable: false },
    ];
  });

  protected readonly inboundColumns = computed<DataTableColumn<PharmacyInboxSource>[]>(() => {
    this.translate.currentLang();
    return [
      { key: 'source', header: this.translate.instant('governance.source'), alwaysVisible: true },
      { key: 'handled', header: this.translate.instant('governance.handled') },
      { key: 'lastHeard', header: this.translate.instant('governance.lastHeard') },
    ];
  });

  protected readonly failureColumns = computed<DataTableColumn<PharmacyOutboxSummary>[]>(() => {
    this.translate.currentLang();
    return [
      { key: 'event', header: this.translate.instant('governance.event'), alwaysVisible: true },
      { key: 'attemptCount', header: this.translate.instant('governance.attempts') },
      { key: 'error', header: this.translate.instant('common.error') },
    ];
  });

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
