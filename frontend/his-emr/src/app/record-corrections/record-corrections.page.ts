import { ChangeDetectionStrategy, Component, computed, inject, signal } from '@angular/core';
import { DatePipe } from '@angular/common';
import { Router } from '@angular/router';
import { FormBuilder, ReactiveFormsModule, Validators } from '@angular/forms';
import {
  AppShellLayoutComponent,
  ButtonComponent,
  InputComponent,
  PermissionService,
  ToastService,
} from '@greenland/his-shared';
import { EmrNavComponent } from '../shared/emr-nav.component';
import { SectionCardComponent } from '../shared/section-card.component';
import { EmptyStateComponent } from '../shared/empty-state.component';
import { RecordCorrectionRequest, RecordCorrectionService } from './record-correction.service';

/**
 * The correction review queue (spec §87). A signed record is never quietly edited, so someone has
 * to decide whether the correction is justified — and that decision is itself part of the record.
 * A rejection has to say why, and nobody can approve their own request.
 */
@Component({
  selector: 'his-emr-record-corrections-page',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [
    ReactiveFormsModule,
    DatePipe,
    AppShellLayoutComponent,
    ButtonComponent,
    InputComponent,
    EmrNavComponent,
    SectionCardComponent,
    EmptyStateComponent,
  ],
  template: `
    <gl-app-shell-layout>
      <div gl-sidebar-nav>
        <his-emr-nav />
      </div>

      <div class="record-corrections">
        <header class="record-corrections__header">
          <h1>Record Corrections</h1>
        </header>
        <p class="record-corrections__hint">
          Requests to correct something already signed into the record, oldest first. Approving one authorises the
          correction; it does not make it — the change is then made through the record's own amendment route, with this
          decision as its justification.
        </p>

        <his-emr-section heading="Awaiting a decision" [count]="loading() ? null : items().length">
          @if (loading()) {
            <p class="record-corrections__meta">Loading requests…</p>
          } @else if (items().length === 0) {
            <his-emr-empty
              message="No correction requests are waiting."
              hint="A clinician raises one from the Corrections tab on the patient's chart."
            />
          } @else {
            <ul class="record-corrections__list">
              @for (item of items(); track item.id) {
                <li class="record-corrections__item">
                  <div class="record-corrections__head">
                    <button type="button" class="record-corrections__patient" (click)="openChart(item)">
                      {{ item.patientFirstName }} {{ item.patientLastName }}
                    </button>
                    <span class="record-corrections__code">{{ item.mrn }}</span>
                    <span class="record-corrections__target">{{ item.targetEntityType }} — {{ item.targetDescription }}</span>
                  </div>

                  <dl class="record-corrections__detail">
                    <div><dt>What is wrong</dt><dd>{{ item.whatIsWrong }}</dd></div>
                    <div><dt>Proposed correction</dt><dd>{{ item.proposedCorrection }}</dd></div>
                    @if (item.reason) {
                      <div><dt>Reason</dt><dd>{{ item.reason }}</dd></div>
                    }
                  </dl>

                  <p class="record-corrections__byline">
                    Raised by {{ item.requestedByName ?? 'unknown' }} on {{ item.requestedAt | date: 'short' }}
                  </p>

                  @if (canReview()) {
                    @if (deciding() === item.id) {
                      <form class="record-corrections__form" [formGroup]="reviewForm" (ngSubmit)="submit(item, false)">
                        <gl-input label="Decision notes (required to reject)" formControlName="notes" />
                        <div class="record-corrections__actions">
                          <gl-button [loading]="acting()" (pressed)="submit(item, true)">Approve</gl-button>
                          <gl-button variant="danger" [loading]="acting()" [disabled]="!canReject()" (pressed)="submit(item, false)">
                            Reject
                          </gl-button>
                          <gl-button variant="secondary" (pressed)="deciding.set(null)">Cancel</gl-button>
                        </div>
                      </form>
                    } @else {
                      <div class="record-corrections__actions">
                        <gl-button variant="secondary" (pressed)="openDecision(item)">Review</gl-button>
                      </div>
                    }
                  }
                </li>
              }
            </ul>
          }
        </his-emr-section>
      </div>
    </gl-app-shell-layout>
  `,
})
export class RecordCorrectionsPage {
  private readonly correctionService = inject(RecordCorrectionService);
  private readonly toastService = inject(ToastService);
  private readonly permissionService = inject(PermissionService);
  private readonly router = inject(Router);
  private readonly formBuilder = inject(FormBuilder);

  protected readonly items = signal<RecordCorrectionRequest[]>([]);
  protected readonly loading = signal(true);
  protected readonly acting = signal(false);
  protected readonly deciding = signal<string | null>(null);

  protected readonly canReview = computed(() => this.permissionService.hasPermission('emr:record-corrections:review'));

  protected readonly reviewForm = this.formBuilder.nonNullable.group({
    notes: ['', Validators.maxLength(2000)],
  });

  constructor() {
    this.load();
  }

  protected canReject(): boolean {
    return this.reviewForm.getRawValue().notes.trim().length > 0;
  }

  protected openDecision(item: RecordCorrectionRequest): void {
    this.reviewForm.reset({ notes: '' });
    this.deciding.set(item.id);
  }

  protected openChart(item: RecordCorrectionRequest): void {
    this.router.navigate(['/patients', item.patientId], { queryParams: { tab: 'corrections' } });
  }

  protected submit(item: RecordCorrectionRequest, approve: boolean): void {
    const notes = this.reviewForm.getRawValue().notes.trim();

    if (!approve && notes.length === 0) {
      return;
    }

    this.acting.set(true);

    this.correctionService.review(item.id, approve, notes || null).subscribe({
      next: () => {
        this.toastService.success(approve ? 'Correction approved.' : 'Correction rejected.');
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

  private load(): void {
    this.loading.set(true);

    this.correctionService.getWorklist().subscribe({
      next: (items) => {
        this.items.set(items);
        this.loading.set(false);
      },
      error: () => {
        this.toastService.error('Failed to load correction requests.');
        this.loading.set(false);
      },
    });
  }
}
