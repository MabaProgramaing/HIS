import { TranslatePipe, TranslateService } from '@ngx-translate/core';
import { ChangeDetectionStrategy, Component, computed, inject, signal } from '@angular/core';
import { DatePipe } from '@angular/common';
import { Validators } from '@angular/forms';
import {
  ApiClient,
  AppShellLayoutComponent,
  AuthService,
  ButtonComponent,
  ConfirmDialogService,
  PermissionService,
  ToastService,
} from '@greenland/his-shared';
import type { FieldDefinition, FormDefinition } from '@greenland/forms';
import { DynamicFormComponent, FieldRegistryService, buildFormGroup, registerDefaultFields, trackFormInstanceState } from '@greenland/forms';
import { EmrNavComponent } from '../shared/emr-nav.component';
import { SectionCardComponent } from '../shared/section-card.component';
import { StatusBadgeComponent } from '../shared/status-badge.component';
import { EmptyStateComponent } from '../shared/empty-state.component';

interface PatientMergeRequest {
  id: string;
  sourcePatientId: string;
  sourceName: string | null;
  sourceMrn: string | null;
  targetPatientId: string;
  targetName: string | null;
  targetMrn: string | null;
  reason: string;
  status: 'Requested' | 'Approved' | 'Rejected' | 'Executed' | 'Withdrawn';
  requestedBy: string;
  requestedByName: string | null;
  requestedAt: string;
  reviewedByName: string | null;
  reviewedAt: string | null;
  reviewNotes: string | null;
  executedAt: string | null;
  executionSummary: string | null;
}

/**
 * Duplicate chart merges (spec §3). Request → second-person review → explicit execution. Nothing is
 * deleted at any step: the duplicate chart survives, deactivated, pointing at the chart that
 * absorbed it, and an executed merge keeps the receipt of exactly which records moved.
 */
@Component({
  selector: 'his-emr-patient-merges-page',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [TranslatePipe,
    DynamicFormComponent,
    DatePipe,
    AppShellLayoutComponent,
    ButtonComponent,
    EmrNavComponent,
    SectionCardComponent,
    StatusBadgeComponent,
    EmptyStateComponent,
  ],
  template: `
    <gl-app-shell-layout>
      <div gl-sidebar-nav>
        <his-emr-nav />
      </div>

      <div class="patient-merges">
        <header class="patient-merges__header">
          <h1>{{ 'emr.s.patientMerges' | translate }}</h1>
        </header>
        <p class="patient-merges__hint">
          {{ 'emr.s.mergingMakesTwoChartsOneEveryClinicalRecordM' | translate }}
        </p>

        <his-emr-section [heading]="'emr.s.requests' | translate" [count]="loading() ? null : items().length">
          @if (loading()) {
            <p class="patient-merges__meta">{{ 'emr.s.loading' | translate }}</p>
          } @else if (items().length === 0) {
            <his-emr-empty
              [message]="'emr.s.noMergeRequests' | translate"
              [hint]="'emr.s.duplicateDetectionMergeHint' | translate"
            />
          } @else {
            <ul class="patient-merges__list">
              @for (item of items(); track item.id) {
                <li class="patient-merges__item">
                  <div class="patient-merges__head">
                    <span class="patient-merges__pair">
                      <strong>{{ item.sourceName ?? item.sourcePatientId }}</strong>
                      <span class="patient-merges__code">{{ item.sourceMrn }}</span>
                      →
                      <strong>{{ item.targetName ?? item.targetPatientId }}</strong>
                      <span class="patient-merges__code">{{ item.targetMrn }}</span>
                    </span>
                    <his-emr-status-badge [value]="item.status" />
                  </div>

                  <p class="patient-merges__meta">
                    {{
                      'emr.s.mergeRequestedByOn'
                        | translate
                          : {
                              reason: item.reason,
                              name: item.requestedByName ?? ('emr.s.unknownLower' | translate),
                              date: (item.requestedAt | date: 'short'),
                            }
                    }}
                    @if (item.reviewedAt) {
                      {{ 'emr.s.mergeReviewedBy' | translate: { name: item.reviewedByName ?? ('emr.s.unknownLower' | translate) } }}{{ item.reviewNotes ? ': ' + item.reviewNotes : '' }}
                    }
                  </p>

                  @if (item.status === 'Executed' && item.executionSummary) {
                    <p class="patient-merges__receipt">{{ 'emr.s.movedRecords' | translate: { summary: formatSummary(item.executionSummary) } }}</p>
                  }

                  <div class="patient-merges__actions">
                    @if (item.status === 'Requested' && canReview()) {
                      @if (deciding() === item.id) {
                        <form (ngSubmit)="review(item, false)" class="patient-merges__review">
                          <pf-dynamic-form [definition]="reviewFormDefinition()" [form]="reviewForm" />
                          <gl-button [loading]="acting()" (pressed)="review(item, true)">{{ 'emr.s.approve' | translate }}</gl-button>
                          <gl-button variant="danger" [loading]="acting()" [disabled]="!canReject()" (pressed)="review(item, false)">{{ 'emr.s.reject' | translate }}</gl-button>
                          <gl-button variant="secondary" (pressed)="deciding.set(null)">{{ 'emr.s.cancel' | translate }}</gl-button>
                        </form>
                      } @else {
                        <gl-button variant="secondary" (pressed)="openReview(item)">{{ 'emr.s.review' | translate }}</gl-button>
                      }
                    }
                    @if (item.status === 'Requested' && item.requestedBy === currentUserId()) {
                      <gl-button variant="secondary" [loading]="acting()" (pressed)="withdraw(item)">{{ 'emr.s.withdrawRequest' | translate }}</gl-button>
                    }
                    @if (item.status === 'Approved' && canExecute()) {
                      <gl-button variant="danger" [loading]="acting()" (pressed)="execute(item)">{{ 'emr.s.executeMerge' | translate }}</gl-button>
                    }
                  </div>
                </li>
              }
            </ul>
          }
        </his-emr-section>
      </div>
    </gl-app-shell-layout>
  `,
})
export class PatientMergesPage {
  private readonly apiClient = inject(ApiClient);
  private readonly toastService = inject(ToastService);
  private readonly confirmDialogService = inject(ConfirmDialogService);
  private readonly permissionService = inject(PermissionService);
  private readonly authService = inject(AuthService);
  private readonly translate = inject(TranslateService);

  protected readonly items = signal<PatientMergeRequest[]>([]);
  protected readonly loading = signal(true);
  protected readonly acting = signal(false);
  protected readonly deciding = signal<string | null>(null);

  protected readonly canReview = computed(() => this.permissionService.hasPermission('emr:patient-merge:review'));
  /** Only the requester may withdraw their own open request (the domain enforces the same rule). */
  protected readonly currentUserId = computed(() => this.authService.currentUser()?.userId ?? null);
  protected readonly canExecute = computed(() => this.permissionService.hasPermission('emr:patient-merge:execute'));

  private static readonly REVIEW_FORM_FIELDS: readonly FieldDefinition[] = [
    { key: 'notes', fieldType: 'text', validators: [Validators.maxLength(2000)] },
  ];

  protected readonly reviewForm = buildFormGroup({ id: 'patient-merge-review', fields: PatientMergesPage.REVIEW_FORM_FIELDS }, { notes: '' });
  protected readonly reviewFormState = trackFormInstanceState(this.reviewForm);

  protected readonly reviewFormDefinition = computed<FormDefinition>(() => {
    this.translate.currentLang();
    return {
      id: 'patient-merge-review',
      fields: [{ ...PatientMergesPage.REVIEW_FORM_FIELDS[0], label: this.translate.instant('emr.s.notesRequiredToReject') }],
    };
  });

  constructor() {
    registerDefaultFields(inject(FieldRegistryService));
    this.load();
  }

  protected canReject(): boolean {
    return this.reviewForm.getRawValue().notes.trim().length > 0;
  }

  protected openReview(item: PatientMergeRequest): void {
    this.reviewForm.reset({ notes: '' });
    this.deciding.set(item.id);
  }

  protected formatSummary(summary: string): string {
    try {
      const parsed = JSON.parse(summary) as Record<string, number>;
      const entries = Object.entries(parsed);

      if (entries.length === 0) {
        return this.translate.instant('emr.s.noClinicalRecordsBothChartsEmpty');
      }

      return entries.map(([type, count]) => `${count} ${type}`).join(', ');
    } catch {
      return summary;
    }
  }

  protected review(item: PatientMergeRequest, approve: boolean): void {
    const notes = this.reviewForm.getRawValue().notes.trim();

    if (!approve && notes.length === 0) {
      return;
    }

    this.acting.set(true);

    this.apiClient.put<void>(`/emr/patient-merges/${item.id}/review`, { approve, notes: notes || null }).subscribe({
      next: () => {
        this.toastService.success(approve ? this.translate.instant('emr.s.mergeApprovedCanBeExecuted') : this.translate.instant('emr.s.mergeRejected'));
        this.acting.set(false);
        this.deciding.set(null);
        this.load();
      },
      error: () => {
        this.toastService.error(this.translate.instant('emr.s.failedToRecordTheDecision'));
        this.acting.set(false);
      },
    });
  }

  protected withdraw(item: PatientMergeRequest): void {
    this.confirmDialogService
      .confirm({
        title: this.translate.instant('emr.s.withdrawMergeTitle'),
        message: this.translate.instant('emr.s.withdrawMergeMessage', { source: item.sourceMrn, target: item.targetMrn }),
        confirmLabel: this.translate.instant('emr.s.withdrawRequest'),
      })
      .then((confirmed) => {
        if (!confirmed) {
          return;
        }

        this.acting.set(true);

        this.apiClient.put<void>(`/emr/patient-merges/${item.id}/withdraw`, {}).subscribe({
          next: () => {
            this.toastService.success(this.translate.instant('emr.s.mergeWithdrawn'));
            this.acting.set(false);
            this.load();
          },
          error: (error: { message?: string }) => {
            this.toastService.error(error?.message || this.translate.instant('emr.s.actionFailed'));
            this.acting.set(false);
          },
        });
      });
  }

  protected execute(item: PatientMergeRequest): void {
    this.confirmDialogService
      .confirm({
        title: this.translate.instant('emr.s.executeThisMerge'),
        message: this.translate.instant('emr.s.executeMergeConfirmMessage', {
          source: item.sourceName ?? this.translate.instant('emr.s.theDuplicateChart'),
          sourceMrn: item.sourceMrn,
          target: item.targetName ?? this.translate.instant('emr.s.theSurvivingChart'),
          targetMrn: item.targetMrn,
        }),
        confirmLabel: this.translate.instant('emr.s.executeMerge'),
      })
      .then((confirmed) => {
        if (!confirmed) {
          return;
        }

        this.acting.set(true);

        this.apiClient.post<string>(`/emr/patient-merges/${item.id}/execute`, {}).subscribe({
          next: () => {
            this.toastService.success(this.translate.instant('emr.s.mergeExecutedDuplicatePointsAtSurviving'));
            this.acting.set(false);
            this.load();
          },
          error: () => {
            this.toastService.error(this.translate.instant('emr.s.mergeFailedRolledBack'));
            this.acting.set(false);
          },
        });
      });
  }

  private load(): void {
    this.loading.set(true);

    this.apiClient.get<PatientMergeRequest[]>('/emr/patient-merges').subscribe({
      next: (items) => {
        this.items.set(items);
        this.loading.set(false);
      },
      error: () => {
        this.toastService.error(this.translate.instant('emr.s.failedToLoadMergeRequests'));
        this.loading.set(false);
      },
    });
  }
}
