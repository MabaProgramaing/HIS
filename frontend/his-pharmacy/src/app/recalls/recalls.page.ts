import { DatePipe } from '@angular/common';
import { ChangeDetectionStrategy, Component, computed, inject, signal } from '@angular/core';
import { FormsModule } from '@angular/forms';
import { AppShellLayoutComponent, PermissionService, ToastService } from '@greenland/his-shared';
import { TranslatePipe, TranslateService } from '@ngx-translate/core';
import { ButtonModule } from 'primeng/button';
import { DialogModule } from 'primeng/dialog';
import { InputNumberModule } from 'primeng/inputnumber';
import { InputTextModule } from 'primeng/inputtext';
import { MessageModule } from 'primeng/message';
import { SelectModule } from 'primeng/select';
import { TableModule } from 'primeng/table';
import { TagModule } from 'primeng/tag';
import { TextareaModule } from 'primeng/textarea';
import { NotifyIndicatorComponent } from '../shared/notify-indicator.component';
import { PHARMACY_ALERT_EVENTS } from '../shared/pharmacy-alerts.service';
import { PharmacyNavComponent } from '../shared/pharmacy-nav.component';
import {
  PharmacyRecall,
  RECALL_FOLLOW_UP_OUTCOMES,
  RecallFollowUp,
  RecallFollowUpStatus,
  RecallReconciliation,
  RecallTraceability,
} from './recall.models';
import { RecallBalanceComponent } from './recall-balance.component';
import { RecallService } from './recall.service';

/**
 * The clinical half of a recall (spec §39).
 *
 * Inventory owns the recall and has already blocked what is still on the shelf. Nothing it can do
 * reaches what was already dispensed — that is this screen. Tracing is safe to re-run, so a recall
 * that widens later picks up the new doses without disturbing the chase already done, and the
 * reconciliation line says plainly whether the pharmacy side can honestly be reported as closed.
 */
@Component({
  selector: 'his-pharmacy-recalls-page',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [
    AppShellLayoutComponent,
    DatePipe,
    FormsModule,
    PharmacyNavComponent,
    NotifyIndicatorComponent,
    RecallBalanceComponent,
    ButtonModule,
    DialogModule,
    InputNumberModule,
    InputTextModule,
    MessageModule,
    SelectModule,
    TableModule,
    TagModule,
    TextareaModule,
    TranslatePipe,
  ],
  template: `
    <gl-app-shell-layout>
      <div gl-sidebar-nav>
        <his-pharmacy-nav />
      </div>

      <div class="recalls">
        <header class="recalls__header">
          <div>
            <h1>{{ 'recalls.title' | translate }}</h1>
            <p class="recalls__subtitle">{{ 'recalls.subtitle' | translate }}</p>
          </div>
          <p-button icon="pi pi-refresh" [text]="true" [label]="'queue.refresh' | translate" (onClick)="load()" />
        </header>

        <p-table
          [value]="recalls()"
          dataKey="id"
          [rowHover]="true"
          [loading]="loading()"
          styleClass="pharmacy-table"
          selectionMode="single"
          [(selection)]="selectedRecall"
          (selectionChange)="onRecallSelected($event)"
        >
          <ng-template #header>
            <tr>
              <th>{{ 'recalls.number' | translate }}</th>
              <th>{{ 'recalls.item' | translate }}</th>
              <th>{{ 'recalls.classification' | translate }}</th>
              <th>{{ 'recalls.announced' | translate }}</th>
              <th>{{ 'recalls.lots' | translate }}</th>
              <th>{{ 'recalls.followUps' | translate }}</th>
              <th>{{ 'common.actions' | translate }}</th>
            </tr>
          </ng-template>
          <ng-template #body let-recall>
            <tr [pSelectableRow]="recall">
              <td>{{ recall.number }}</td>
              <td>
                {{ recall.itemName }}
                <div class="recalls__meta">{{ recall.reason }}</div>
              </td>
              <td>
                <p-tag
                  [severity]="classificationTone(recall.classification)"
                  [value]="'recalls.classifications.' + recall.classification | translate"
                />
              </td>
              <td>{{ recall.announcedAt | date: 'short' }}</td>
              <td>{{ recall.lotCount }}</td>
              <td>
                {{ recall.followUpCount }}
                @if (recall.openFollowUpCount > 0) {
                  <p-tag severity="warn" [value]="recall.openFollowUpCount + ' ' + ('recalls.open' | translate)" />
                }
              </td>
              <td>
                @if (canManage()) {
                  <p-button [text]="true" [label]="'recalls.trace' | translate" (onClick)="trace(recall)" />
                }
              </td>
            </tr>
          </ng-template>
          <ng-template #emptymessage>
            <tr>
              <td colspan="7" class="recalls__empty">{{ 'recalls.empty' | translate }}</td>
            </tr>
          </ng-template>
        </p-table>

        @if (selectedRecall(); as recall) {
          <h2 class="recalls__section">{{ 'recalls.affected' | translate }} · {{ recall.number }}</h2>
          <!-- Who the follow-ups were routed to, by the shared alert rules (HIS-057). -->
          <p class="recalls__notify">
            <his-pharmacy-notify-indicator [eventType]="recallFollowUpEvent" />
          </p>

          @if (reconciliation(); as summary) {
            <div class="pharmacy-kpi-grid">
              <article class="pharmacy-kpi-card">
                <div class="pharmacy-kpi-card__label">{{ 'recalls.distributed' | translate }}</div>
                <div class="pharmacy-kpi-card__value">{{ summary.quantityDistributed }}</div>
              </article>
              <article class="pharmacy-kpi-card pharmacy-kpi-card--success">
                <div class="pharmacy-kpi-card__label">{{ 'recalls.returned' | translate }}</div>
                <div class="pharmacy-kpi-card__value">{{ summary.quantityReturned }}</div>
              </article>
              <article class="pharmacy-kpi-card">
                <div class="pharmacy-kpi-card__label">{{ 'recalls.destroyed' | translate }}</div>
                <div class="pharmacy-kpi-card__value">{{ summary.quantityDestroyed }}</div>
              </article>
              <article class="pharmacy-kpi-card pharmacy-kpi-card--warning">
                <div class="pharmacy-kpi-card__label">{{ 'recalls.notRetrievable' | translate }}</div>
                <div class="pharmacy-kpi-card__value">{{ summary.quantityNotRetrievable }}</div>
              </article>
            </div>

            @if (summary.isReconciled) {
              <p-message severity="success" [closable]="false">{{ 'recalls.reconciled' | translate }}</p-message>
            } @else {
              <p-message severity="warn" [closable]="false">
                {{ 'recalls.notReconciled' | translate }} ({{ summary.openFollowUps }})
              </p-message>
            }
          }

          <his-pharmacy-recall-balance
            [traceability]="traceability()"
            [canManage]="canManage()"
            (quarantine)="quarantineShelfStock()"
            (closeRequested)="closeRecall($event)"
          />

          <p-table [value]="followUps()" dataKey="id" [rowHover]="true" styleClass="pharmacy-table">
            <ng-template #header>
              <tr>
                <th>{{ 'recalls.balance.wentTo' | translate }}</th>
                <th>{{ 'queue.patient' | translate }}</th>
                <th>{{ 'products.medication' | translate }}</th>
                <th>{{ 'recalls.source' | translate }}</th>
                <th>{{ 'compounding.quantity' | translate }}</th>
                <th>{{ 'common.status' | translate }}</th>
                <th>{{ 'common.actions' | translate }}</th>
              </tr>
            </ng-template>
            <ng-template #body let-followUp>
              <tr>
                <td>
                  <p-tag severity="secondary" [value]="'recalls.exposure.' + followUp.exposureKind | translate" />
                  @if (followUp.wardName) {
                    <div class="recalls__meta">{{ followUp.wardName }}</div>
                  }
                  @if (followUp.kitCode) {
                    <div class="recalls__meta">{{ followUp.kitCode }}</div>
                  }
                </td>
                <td>
                  {{ followUp.patientName || ('recalls.noPatient' | translate) }}
                  @if (followUp.patientMrn) {
                    <div class="recalls__meta">{{ followUp.patientMrn }}</div>
                  }
                </td>
                <td>
                  {{ followUp.medicationName }}
                  @if (followUp.lotNumber) {
                    <div class="recalls__meta">{{ followUp.lotNumber }}</div>
                  }
                </td>
                <td>
                  {{ followUp.dispenseNumber || followUp.batchNumber }}
                  @if (followUp.dispensedAt) {
                    <div class="recalls__meta">{{ followUp.dispensedAt | date: 'short' }}</div>
                  }
                </td>
                <td>
                  {{ followUp.quantity }}
                  @if (followUp.retrievedQuantity > 0) {
                    <div class="recalls__meta">
                      {{ 'recalls.balance.retrieved' | translate }}: {{ followUp.retrievedQuantity }}
                    </div>
                  }
                </td>
                <td>
                  <p-tag
                    [severity]="statusTone(followUp.status)"
                    [value]="'recalls.statuses.' + followUp.status | translate"
                  />
                  @if (followUp.evidenceReference) {
                    <div class="recalls__meta">{{ followUp.evidenceReference }}</div>
                  }
                </td>
                <td>
                  @if (!followUp.isClosed && canManage()) {
                    @if (!followUp.acknowledgedAt) {
                      <p-button
                        [text]="true"
                        [label]="'recalls.acknowledge' | translate"
                        (onClick)="acknowledge(followUp)"
                      />
                    }
                    <p-button [text]="true" [label]="'recalls.record' | translate" (onClick)="openOutcome(followUp)" />
                  }
                </td>
              </tr>
            </ng-template>
            <ng-template #emptymessage>
              <tr>
                <td colspan="7" class="recalls__empty">{{ 'recalls.noFollowUps' | translate }}</td>
              </tr>
            </ng-template>
          </p-table>
        }

        <p-dialog
          [(visible)]="outcomeVisible"
          [modal]="true"
          [style]="{ width: '34rem' }"
          [header]="'recalls.record' | translate"
        >
          <div class="recalls__form">
            <label class="recalls__field" for="followup-status">
              {{ 'recalls.outcome' | translate }} <span aria-hidden="true">*</span>
              <p-select
                inputId="followup-status"
                [(ngModel)]="outcomeStatus"
                [options]="outcomeOptions()"
                optionLabel="label"
                optionValue="value"
                appendTo="body"
              />
            </label>

            @if (outcomeStatus() === 'PatientContacted') {
              <label class="recalls__field" for="followup-contact">
                {{ 'recalls.contactReference' | translate }} <span aria-hidden="true">*</span>
                <input id="followup-contact" pInputText [(ngModel)]="contactReference" />
              </label>
            }

            @if (outcomeStatus() === 'Returned' || outcomeStatus() === 'Destroyed') {
              <label class="recalls__field" for="followup-evidence">
                {{ 'recalls.evidenceReference' | translate }} <span aria-hidden="true">*</span>
                <input id="followup-evidence" pInputText [(ngModel)]="evidenceReference" />
              </label>
              <p class="recalls__hint">{{ 'recalls.evidenceHint' | translate }}</p>

              <label class="recalls__field" for="followup-retrieved">
                {{ 'recalls.balance.retrieved' | translate }}
                <p-inputnumber
                  inputId="followup-retrieved"
                  [ngModel]="retrievedQuantity()"
                  (ngModelChange)="retrievedQuantity.set($event)"
                  [min]="0"
                  [max]="outcomeTargetQuantity()"
                />
              </label>
              <p class="recalls__hint">{{ 'recalls.balance.retrievedHint' | translate }}</p>
            }

            <label class="recalls__field" for="followup-notes">
              {{ 'common.notes' | translate }}
              @if (outcomeStatus() === 'NotRetrievable') {
                <span aria-hidden="true">*</span>
              }
              <textarea id="followup-notes" pTextarea rows="3" [(ngModel)]="outcomeNotes"></textarea>
            </label>

            @if (outcomeStatus() === 'NotRetrievable') {
              <p class="recalls__hint">{{ 'recalls.notRetrievableHint' | translate }}</p>
            }

            @if (errorMessage(); as message) {
              <p-message severity="error" [closable]="false">{{ message }}</p-message>
            }

            <div class="recalls__actions">
              <p-button severity="secondary" [text]="true" [label]="'common.cancel' | translate" (onClick)="outcomeVisible.set(false)" />
              <p-button [disabled]="!canSubmitOutcome()" [label]="'common.save' | translate" (onClick)="saveOutcome()" />
            </div>
          </div>
        </p-dialog>
      </div>
    </gl-app-shell-layout>
  `,
  styleUrl: './recalls.page.scss',
})
export class RecallsPage {
  protected readonly recallFollowUpEvent = PHARMACY_ALERT_EVENTS.recallFollowUpCreated;

  private readonly recallService = inject(RecallService);
  private readonly permissionService = inject(PermissionService);
  private readonly toastService = inject(ToastService);
  private readonly translate = inject(TranslateService);

  protected readonly recalls = signal<PharmacyRecall[]>([]);
  protected readonly followUps = signal<RecallFollowUp[]>([]);
  protected readonly reconciliation = signal<RecallReconciliation | null>(null);
  protected readonly traceability = signal<RecallTraceability | null>(null);
  protected readonly selectedRecall = signal<PharmacyRecall | null>(null);
  protected readonly loading = signal(false);
  protected readonly errorMessage = signal<string | null>(null);

  protected readonly outcomeVisible = signal(false);
  protected readonly outcomeStatus = signal<RecallFollowUpStatus>('Returned');
  protected readonly contactReference = signal('');
  protected readonly evidenceReference = signal('');
  protected readonly outcomeNotes = signal('');

  /**
   * How much actually came back. Partial is the normal case for floor stock and a kit: a ward
   * returns four of the six it was sent and used the other two, and the balance has to see that.
   */
  protected readonly retrievedQuantity = signal<number | null>(null);

  protected readonly outcomeTargetQuantity = signal<number>(0);
  private readonly outcomeTargetId = signal<string | null>(null);

  protected readonly canManage = computed(() => this.permissionService.hasPermission('pharmacy:recalls:manage'));

  protected readonly outcomeOptions = computed(() => {
    this.translate.currentLang();
    return RECALL_FOLLOW_UP_OUTCOMES.map((value) => ({
      value,
      label: this.translate.instant(`recalls.statuses.${value}`),
    }));
  });

  constructor() {
    this.load();
  }

  protected classificationTone(classification: string): 'danger' | 'warn' | 'info' {
    switch (classification) {
      case 'ClassI':
        return 'danger';
      case 'ClassII':
        return 'warn';
      default:
        return 'info';
    }
  }

  protected statusTone(status: RecallFollowUpStatus): 'success' | 'danger' | 'warn' | 'secondary' {
    switch (status) {
      case 'Returned':
      case 'Destroyed':
        return 'success';
      case 'NotRetrievable':
        return 'danger';
      case 'Pending':
        return 'warn';
      default:
        return 'secondary';
    }
  }

  protected onRecallSelected(recall: PharmacyRecall | null): void {
    this.selectedRecall.set(recall);

    if (recall) {
      this.loadFollowUps(recall.id);
    } else {
      this.followUps.set([]);
      this.reconciliation.set(null);
    }
  }

  protected trace(recall: PharmacyRecall): void {
    this.recallService.generate(recall.id, crypto.randomUUID()).subscribe({
      next: (created) => {
        this.toastService.success(
          this.translate.instant('recalls.tracedToast', { count: created }),
        );
        this.selectedRecall.set(recall);
        this.load();
        this.loadFollowUps(recall.id);
      },
      error: (error: { message?: string }) =>
        this.toastService.error(error?.message || this.translate.instant('recalls.saveError')),
    });
  }

  protected openOutcome(followUp: RecallFollowUp): void {
    this.errorMessage.set(null);
    this.outcomeTargetId.set(followUp.id);
    this.outcomeTargetQuantity.set(followUp.quantity);
    this.retrievedQuantity.set(followUp.quantity);
    this.outcomeStatus.set('Returned');
    this.contactReference.set('');
    this.evidenceReference.set('');
    this.outcomeNotes.set('');
    this.outcomeVisible.set(true);
  }

  protected canSubmitOutcome(): boolean {
    // Mirrors the server rules: retrieval needs its document, a lost dose needs its explanation, and
    // contacting a patient needs the reference of that contact.
    switch (this.outcomeStatus()) {
      case 'Returned':
      case 'Destroyed':
        return this.evidenceReference().trim().length > 0;
      case 'NotRetrievable':
        return this.outcomeNotes().trim().length > 0;
      case 'PatientContacted':
        return this.contactReference().trim().length > 0;
      default:
        return true;
    }
  }

  protected saveOutcome(): void {
    const id = this.outcomeTargetId();

    if (!id || !this.canSubmitOutcome()) {
      return;
    }

    this.recallService
      .recordOutcome(
        id,
        this.outcomeStatus(),
        this.contactReference().trim() || null,
        this.evidenceReference().trim() || null,
        this.outcomeNotes().trim() || null,
        this.retrievedQuantity(),
      )
      .subscribe({
        next: () => {
          this.toastService.success(this.translate.instant('recalls.recordedToast'));
          this.outcomeVisible.set(false);

          const recall = this.selectedRecall();
          if (recall) {
            this.loadFollowUps(recall.id);
          }

          this.load();
        },
        error: (error: { message?: string }) =>
          this.errorMessage.set(error?.message || this.translate.instant('recalls.saveError')),
      });
  }

  /** The ward has seen it. Progress, not closure — the balance keeps saying so. */
  protected acknowledge(followUp: RecallFollowUp): void {
    this.recallService.acknowledge(followUp.id).subscribe({
      next: () => {
        const recall = this.selectedRecall();
        if (recall) {
          this.loadFollowUps(recall.id);
        }
      },
      error: (error: { message?: string }) =>
        this.toastService.error(error?.message || this.translate.instant('recalls.saveError')),
    });
  }

  /** Takes what is still on the pharmacy's own shelves off them. Safe to re-run. */
  protected quarantineShelfStock(): void {
    const recall = this.selectedRecall();

    if (!recall) {
      return;
    }

    this.recallService.quarantine(recall.id, crypto.randomUUID()).subscribe({
      next: (quantity) => {
        this.toastService.success(this.translate.instant('recalls.balance.quarantinedToast', { count: quantity }));
        this.loadFollowUps(recall.id);
      },
      error: (error: { message?: string }) =>
        this.toastService.error(error?.message || this.translate.instant('recalls.saveError')),
    });
  }

  protected closeRecall(closureNote: string | null): void {
    const recall = this.selectedRecall();

    if (!recall) {
      return;
    }

    this.recallService.close(recall.id, closureNote).subscribe({
      next: () => {
        this.toastService.success(this.translate.instant('recalls.balance.closedToast'));
        this.loadFollowUps(recall.id);
        this.load();
      },
      error: (error: { message?: string }) =>
        this.toastService.error(error?.message || this.translate.instant('recalls.saveError')),
    });
  }

  private loadFollowUps(productRecallId: string): void {
    this.recallService.followUps(productRecallId).subscribe({
      next: (rows) => this.followUps.set(rows),
      error: () => this.followUps.set([]),
    });

    this.recallService.reconciliation(productRecallId).subscribe({
      next: (summary) => this.reconciliation.set(summary),
      error: () => this.reconciliation.set(null),
    });

    // The balance panel reads separately: a pharmacy without the report permission still sees the
    // follow-ups rather than an empty screen.
    this.recallService.traceability(productRecallId).subscribe({
      next: (report) => this.traceability.set(report),
      error: () => this.traceability.set(null),
    });
  }

  protected load(): void {
    this.loading.set(true);

    this.recallService.list().subscribe({
      next: (rows) => {
        this.recalls.set(rows);
        this.loading.set(false);
      },
      error: () => {
        this.toastService.error(this.translate.instant('recalls.loadError'));
        this.loading.set(false);
      },
    });
  }
}
