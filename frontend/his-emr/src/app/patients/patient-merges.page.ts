import { ChangeDetectionStrategy, Component, computed, inject, signal } from '@angular/core';
import { DatePipe } from '@angular/common';
import { FormBuilder, ReactiveFormsModule, Validators } from '@angular/forms';
import {
  ApiClient,
  AppShellLayoutComponent,
  ButtonComponent,
  ConfirmDialogService,
  InputComponent,
  PermissionService,
  ToastService,
} from '@greenland/his-shared';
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
  imports: [
    ReactiveFormsModule,
    DatePipe,
    AppShellLayoutComponent,
    ButtonComponent,
    InputComponent,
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
          <h1>Patient Merges</h1>
        </header>
        <p class="patient-merges__hint">
          Merging makes two charts one: every clinical record moves to the surviving chart and the duplicate is
          deactivated pointing at it — nothing is deleted. A merge needs a second person's approval and cannot be
          reviewed by whoever requested it. Requests are raised from the duplicates panel on the patient's record.
        </p>

        <his-emr-section heading="Requests" [count]="loading() ? null : items().length">
          @if (loading()) {
            <p class="patient-merges__meta">Loading…</p>
          } @else if (items().length === 0) {
            <his-emr-empty
              message="No merge requests."
              hint="Duplicate detection flags likely matches on the patient form; a merge starts there."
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
                    {{ item.reason }} — requested by {{ item.requestedByName ?? 'unknown' }} on
                    {{ item.requestedAt | date: 'short' }}
                    @if (item.reviewedAt) {
                      · reviewed by {{ item.reviewedByName ?? 'unknown' }}{{ item.reviewNotes ? ': ' + item.reviewNotes : '' }}
                    }
                  </p>

                  @if (item.status === 'Executed' && item.executionSummary) {
                    <p class="patient-merges__receipt">Moved: {{ formatSummary(item.executionSummary) }}</p>
                  }

                  <div class="patient-merges__actions">
                    @if (item.status === 'Requested' && canReview()) {
                      @if (deciding() === item.id) {
                        <form [formGroup]="reviewForm" (ngSubmit)="review(item, false)" class="patient-merges__review">
                          <gl-input label="Notes (required to reject)" formControlName="notes" />
                          <gl-button [loading]="acting()" (pressed)="review(item, true)">Approve</gl-button>
                          <gl-button variant="danger" [loading]="acting()" [disabled]="!canReject()" (pressed)="review(item, false)">
                            Reject
                          </gl-button>
                          <gl-button variant="secondary" (pressed)="deciding.set(null)">Cancel</gl-button>
                        </form>
                      } @else {
                        <gl-button variant="secondary" (pressed)="openReview(item)">Review</gl-button>
                      }
                    }
                    @if (item.status === 'Approved' && canExecute()) {
                      <gl-button variant="danger" [loading]="acting()" (pressed)="execute(item)">Execute merge</gl-button>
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
  private readonly formBuilder = inject(FormBuilder);

  protected readonly items = signal<PatientMergeRequest[]>([]);
  protected readonly loading = signal(true);
  protected readonly acting = signal(false);
  protected readonly deciding = signal<string | null>(null);

  protected readonly canReview = computed(() => this.permissionService.hasPermission('emr:patient-merge:review'));
  protected readonly canExecute = computed(() => this.permissionService.hasPermission('emr:patient-merge:execute'));

  protected readonly reviewForm = this.formBuilder.nonNullable.group({
    notes: ['', Validators.maxLength(2000)],
  });

  constructor() {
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
        return 'no clinical records (both charts were empty)';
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
        this.toastService.success(approve ? 'Merge approved — it can now be executed.' : 'Merge rejected.');
        this.acting.set(false);
        this.deciding.set(null);
        this.load();
      },
      error: () => {
        this.toastService.error('Failed to record the decision. No change was saved.');
        this.acting.set(false);
      },
    });
  }

  protected execute(item: PatientMergeRequest): void {
    this.confirmDialogService
      .confirm({
        title: 'Execute this merge?',
        message: `Every clinical record of ${item.sourceName ?? 'the duplicate chart'} (${item.sourceMrn}) moves to ${item.targetName ?? 'the surviving chart'} (${item.targetMrn}). The duplicate chart is deactivated. This is not casually reversible.`,
        confirmLabel: 'Execute merge',
      })
      .then((confirmed) => {
        if (!confirmed) {
          return;
        }

        this.acting.set(true);

        this.apiClient.post<string>(`/emr/patient-merges/${item.id}/execute`, {}).subscribe({
          next: () => {
            this.toastService.success('Merge executed. The duplicate chart now points at the surviving one.');
            this.acting.set(false);
            this.load();
          },
          error: () => {
            this.toastService.error('The merge failed and was rolled back — both charts are unchanged.');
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
        this.toastService.error('Failed to load merge requests.');
        this.loading.set(false);
      },
    });
  }
}
