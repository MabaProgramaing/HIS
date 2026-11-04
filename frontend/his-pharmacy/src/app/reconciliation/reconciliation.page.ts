import { DatePipe } from '@angular/common';
import { ChangeDetectionStrategy, Component, computed, inject, signal } from '@angular/core';
import { FormsModule } from '@angular/forms';
import { RouterLink } from '@angular/router';
import { AppShellLayoutComponent, DataTableCellDirective, DataTableComponent, PermissionService, ToastService, type DataTableColumn } from '@greenland/his-shared';
import { TranslatePipe, TranslateService } from '@ngx-translate/core';
import { ButtonModule } from 'primeng/button';
import { MessageModule } from 'primeng/message';
import { SelectModule } from 'primeng/select';
import { TagModule } from 'primeng/tag';
import { TextareaModule } from 'primeng/textarea';
import { PharmacyLookupItem, PharmacyReferenceService } from '../shared/pharmacy-reference.service';
import { PharmacyNavComponent } from '../shared/pharmacy-nav.component';
import {
  HISTORY_CONFIDENCES,
  HISTORY_SOURCES,
  MedicationHistoryConfidence,
  MedicationHistorySource,
  RECONCILIATION_ACTIONS,
  ReconciliationAction,
  ReconciliationItem,
  ReconciliationReview,
  actionTone,
  confidenceFor,
  needsAReason,
  needsThePrescriber,
} from './reconciliation.models';
import { ReconciliationService } from './reconciliation.service';

/**
 * Pharmacist medication reconciliation (spec §29; HIS-095).
 *
 * Two facts make this screen worth opening. Where the list came from — a list read off the patient's
 * own bottles is not the same evidence as one recited from memory, and the second is where
 * reconciliation errors live. And which medicines nobody could decide, because a review signed off
 * with an open question reads downstream as "a pharmacist checked this".
 *
 * So the sign-off button is disabled while a question is open, and the screen says why.
 */
@Component({
  selector: 'his-pharmacy-reconciliation-page',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [
    AppShellLayoutComponent,
    ButtonModule,
    DataTableCellDirective,
    DataTableComponent,
    DatePipe,
    FormsModule,
    MessageModule,
    PharmacyNavComponent,
    RouterLink,
    SelectModule,
    TagModule,
    TextareaModule,
    TranslatePipe,
  ],
  template: `
    <gl-app-shell-layout>
      <div gl-sidebar-nav>
        <his-pharmacy-nav />
      </div>

      <div class="recon">
        <header class="recon__header">
          <div>
            <h1>{{ 'medRec.title' | translate }}</h1>
            <p class="recon__subtitle">{{ 'medRec.subtitle' | translate }}</p>
          </div>
          <p-button icon="pi pi-refresh" [text]="true" [label]="'queue.refresh' | translate" (onClick)="load()" />
        </header>

        @if (error(); as message) {
          <p-message severity="error" [closable]="false">{{ message }}</p-message>
        }

        @if (!reviews().length && !loading()) {
          <p-message severity="info" [closable]="false">{{ 'medRec.empty' | translate }}</p-message>
        }

        @for (review of reviews(); track review.id) {
          <section class="recon__review">
            <header class="recon__review-head">
              <div>
                <h2>{{ review.patientName }}</h2>
                <span class="recon__meta">
                  {{ review.mrn }} · {{ 'medRec.transitions.' + review.transitionType | translate }}
                </span>
              </div>

              @if (review.openDiscrepancyCount > 0) {
                <p-tag
                  severity="danger"
                  [value]="'medRec.openDiscrepancies' | translate: { count: review.openDiscrepancyCount }"
                />
              }
            </header>

            <div class="recon__history">
              <label [for]="'source-' + review.id">{{ 'medRec.historySource' | translate }}</label>
              <p-select
                [inputId]="'source-' + review.id"
                [options]="sources"
                [ngModel]="review.historySource"
                (ngModelChange)="setSource(review, $event)"
                [disabled]="!canRecord() || review.status === 'Completed'"
                optionLabel="label"
                optionValue="value"
                appendTo="body"
              />

              <label [for]="'confidence-' + review.id">{{ 'medRec.confidence' | translate }}</label>
              <p-select
                [inputId]="'confidence-' + review.id"
                [options]="confidences"
                [ngModel]="review.historyConfidence"
                (ngModelChange)="setConfidence(review, $event)"
                [disabled]="!canRecord() || review.status === 'Completed' || review.historySource === 'NotObtained'"
                optionLabel="label"
                optionValue="value"
                appendTo="body"
              />

              @if (review.historySource === 'NotObtained') {
                <p-message severity="warn" [closable]="false">{{ 'medRec.notObtained' | translate }}</p-message>
              }

              @if (review.historyObtainedAt) {
                <span class="recon__meta">{{ review.historyObtainedAt | date: 'short' }}</span>
              }
            </div>

            <gl-data-table [items]="review.items" [columns]="itemColumns()" [lazy]="false" [rowKey]="'id'">
              <ng-template glCell="medication" let-item>
                {{ item.medicationDisplay }}
                @if (item.pharmacyOrderId) {
                  <p-button
                    size="small"
                    [text]="true"
                    icon="pi pi-external-link"
                    [routerLink]="['/queue', item.pharmacyOrderId]"
                    [label]="'profile.pending.openInQueue' | translate"
                  />
                }
              </ng-template>
              <ng-template glCell="decision" let-item>
                <p-tag [severity]="toneOf(item.action)" [value]="'medRec.actions.' + item.action | translate" />
                @if (canRecord() && review.status === 'InProgress') {
                  <p-select
                    [options]="actions"
                    [ngModel]="pending[item.id] ?? item.action"
                    (ngModelChange)="pending[item.id] = $event"
                    optionLabel="label"
                    optionValue="value"
                    appendTo="body"
                  />
                }
              </ng-template>
              <ng-template glCell="reason" let-item>
                @if (canRecord() && review.status === 'InProgress' && reasonNeeded(item)) {
                  <p-select
                    [options]="reasons()"
                    [ngModel]="pendingReason[item.id] ?? item.reasonItemId"
                    (ngModelChange)="pendingReason[item.id] = $event"
                    [placeholder]="'medRec.chooseReason' | translate"
                    optionLabel="nameEn"
                    optionValue="id"
                    appendTo="body"
                  />
                } @else {
                  <span class="recon__meta">{{ item.reasonName }}</span>
                }
              </ng-template>
              <ng-template glCell="prescriber" let-item>
                @if (item.clarificationQuestion) {
                  <span class="recon__meta">{{ item.clarificationQuestion }}</span>
                  <p-tag
                    [severity]="item.clarificationStatus === 'Answered' ? 'success' : 'warn'"
                    [value]="'medRec.clarification.' + item.clarificationStatus | translate"
                  />
                } @else if (canRecord() && review.status === 'InProgress' && questionNeeded(item)) {
                  <textarea
                    pTextarea
                    rows="2"
                    [ngModel]="pendingQuestion[item.id] ?? ''"
                    (ngModelChange)="pendingQuestion[item.id] = $event"
                    [placeholder]="'medRec.questionPlaceholder' | translate"
                  ></textarea>
                }

                @if (canRecord() && review.status === 'InProgress') {
                  <p-button
                    size="small"
                    [label]="'medRec.record' | translate"
                    [disabled]="!canSubmit(item)"
                    (onClick)="decide(item)"
                  />
                }
              </ng-template>
            </gl-data-table>

            <footer class="recon__review-foot">
              @if (review.openDiscrepancyCount > 0) {
                <p-message severity="warn" [closable]="false">{{ 'medRec.blocked' | translate }}</p-message>
              }
              <p-button
                [label]="'medRec.complete' | translate"
                [disabled]="!canRecord() || review.status === 'Completed' || review.openDiscrepancyCount > 0 || !review.historySource"
                (onClick)="complete(review)"
              />
            </footer>
          </section>
        }
      </div>
    </gl-app-shell-layout>
  `,
  styleUrl: './reconciliation.page.scss',
})
export class ReconciliationPage {
  private readonly reconciliation = inject(ReconciliationService);
  private readonly reference = inject(PharmacyReferenceService);
  private readonly permissions = inject(PermissionService);
  private readonly toastService = inject(ToastService);
  private readonly translate = inject(TranslateService);

  protected readonly reviews = signal<ReconciliationReview[]>([]);
  protected readonly reasons = signal<PharmacyLookupItem[]>([]);
  protected readonly loading = signal(false);
  protected readonly error = signal<string | null>(null);

  protected pending: Partial<Record<string, ReconciliationAction>> = {};
  protected pendingReason: Record<string, string | null> = {};
  protected pendingQuestion: Partial<Record<string, string>> = {};

  protected readonly canRecord = computed(() => this.permissions.hasPermission('pharmacy:reconciliation:record'));

  protected readonly toneOf = actionTone;

  protected readonly actions = RECONCILIATION_ACTIONS.map((value) => ({
    label: this.translate.instant('medRec.actions.' + value),
    value,
  }));

  protected readonly sources = HISTORY_SOURCES.map((value) => ({
    label: this.translate.instant('medRec.sources.' + value),
    value,
  }));

  protected readonly confidences = HISTORY_CONFIDENCES.map((value) => ({
    label: this.translate.instant('medRec.confidences.' + value),
    value,
  }));

  protected readonly itemColumns = computed<DataTableColumn<ReconciliationItem>[]>(() => {
    this.translate.currentLang();
    return [
      { key: 'medication', header: this.translate.instant('medRec.medication'), alwaysVisible: true, exportable: false },
      { key: 'decision', header: this.translate.instant('medRec.decision'), exportable: false },
      { key: 'reason', header: this.translate.instant('medRec.reason'), exportable: false },
      { key: 'prescriber', header: this.translate.instant('medRec.prescriber'), exportable: false },
    ];
  });

  constructor() {
    this.load();
    this.reference.lookup('reason-reconciliation-change', null, 50).subscribe({
      next: (items) => this.reasons.set(items),
      error: () => this.reasons.set([]),
    });
  }

  protected load(): void {
    this.loading.set(true);
    this.error.set(null);

    this.reconciliation.worklist().subscribe({
      next: (rows) => {
        this.reviews.set(rows);
        this.loading.set(false);
      },
      error: () => {
        this.error.set(this.translate.instant('medRec.loadFailed'));
        this.loading.set(false);
      },
    });
  }

  protected actionOf(item: ReconciliationItem): ReconciliationAction {
    return this.pending[item.id] ?? item.action;
  }

  protected reasonNeeded(item: ReconciliationItem): boolean {
    return needsAReason(this.actionOf(item));
  }

  protected questionNeeded(item: ReconciliationItem): boolean {
    return needsThePrescriber(this.actionOf(item));
  }

  /** The form asks for what the rule requires, rather than letting the server refuse. */
  protected canSubmit(item: ReconciliationItem): boolean {
    const action = this.actionOf(item);

    if (needsAReason(action) && !(this.pendingReason[item.id] ?? item.reasonItemId)) {
      return false;
    }

    if (needsThePrescriber(action) && !this.pendingQuestion[item.id]?.trim()) {
      return false;
    }

    return true;
  }

  protected setSource(review: ReconciliationReview, source: MedicationHistorySource): void {
    this.saveHistory(review, source, confidenceFor(source, review.historyConfidence ?? 'Moderate'));
  }

  protected setConfidence(review: ReconciliationReview, confidence: MedicationHistoryConfidence): void {
    if (!review.historySource) {
      return;
    }

    this.saveHistory(review, review.historySource, confidenceFor(review.historySource, confidence));
  }

  private saveHistory(
    review: ReconciliationReview,
    source: MedicationHistorySource,
    confidence: MedicationHistoryConfidence,
  ): void {
    this.reconciliation.recordHistory(review.id, source, confidence).subscribe({
      next: () => {
        this.toastService.success(this.translate.instant('medRec.historySaved'));
        this.load();
      },
      error: () => this.toastService.error(this.translate.instant('medRec.saveFailed')),
    });
  }

  protected decide(item: ReconciliationItem): void {
    const action = this.actionOf(item);

    this.reconciliation
      .decide(
        item.id,
        action,
        this.pendingReason[item.id] ?? item.reasonItemId,
        null,
        this.pendingQuestion[item.id]?.trim() || null,
      )
      .subscribe({
        next: () => {
          this.toastService.success(this.translate.instant('medRec.decisionSaved'));
          delete this.pending[item.id];
          delete this.pendingQuestion[item.id];
          this.load();
        },
        error: (err: { message?: string }) =>
          this.toastService.error(err?.message || this.translate.instant('medRec.saveFailed')),
      });
  }

  protected complete(review: ReconciliationReview): void {
    this.reconciliation.complete(review.id).subscribe({
      next: () => {
        this.toastService.success(this.translate.instant('medRec.completed'));
        this.load();
      },
      error: (err: { message?: string }) =>
        this.toastService.error(err?.message || this.translate.instant('medRec.saveFailed')),
    });
  }
}
