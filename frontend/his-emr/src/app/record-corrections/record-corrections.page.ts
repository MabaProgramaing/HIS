import { TranslatePipe, TranslateService } from '@ngx-translate/core';
import { ChangeDetectionStrategy, Component, computed, inject, signal } from '@angular/core';
import { DatePipe } from '@angular/common';
import { Router } from '@angular/router';
import { Validators } from '@angular/forms';
import {
  AppShellLayoutComponent,
  ButtonComponent,
  PermissionService,
  ToastService,
} from '@greenland/his-shared';
import type { FieldDefinition, FormDefinition } from '@greenland/forms';
import { DynamicFormComponent, FieldRegistryService, buildFormGroup, registerDefaultFields, trackFormInstanceState } from '@greenland/forms';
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
  imports: [TranslatePipe,
    DynamicFormComponent,
    DatePipe,
    AppShellLayoutComponent,
    ButtonComponent,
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
          <h1>{{ 'emr.s.recordCorrections' | translate }}</h1>
        </header>
        <p class="record-corrections__hint">
          {{ 'emr.s.requestsToCorrectSomethingAlreadySignedIntoT' | translate }}
        </p>

        <his-emr-section [heading]="'emr.s.awaitingADecision' | translate" [count]="loading() ? null : items().length">
          @if (loading()) {
            <p class="record-corrections__meta">{{ 'emr.s.loadingRequests' | translate }}</p>
          } @else if (items().length === 0) {
            <his-emr-empty
              [message]="'emr.s.noCorrectionRequestsAreWaiting' | translate"
              [hint]="'emr.s.aClinicianRaisesOneFromTheCorrectionsTabOnTh' | translate"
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
                    <div><dt>{{ 'emr.s.whatIsWrong' | translate }}</dt><dd>{{ item.whatIsWrong }}</dd></div>
                    <div><dt>{{ 'emr.s.proposedCorrection' | translate }}</dt><dd>{{ item.proposedCorrection }}</dd></div>
                    @if (item.reason) {
                      <div><dt>{{ 'emr.s.reason' | translate }}</dt><dd>{{ item.reason }}</dd></div>
                    }
                  </dl>

                  <p class="record-corrections__byline">
                    {{
                      'emr.s.raisedByOn'
                        | translate
                          : {
                              name: item.requestedByName ?? ('emr.s.unknownLower' | translate),
                              date: (item.requestedAt | date: 'short'),
                            }
                    }}
                  </p>

                  @if (canReview()) {
                    @if (deciding() === item.id) {
                      <form class="record-corrections__form" (ngSubmit)="submit(item, false)">
                        <pf-dynamic-form [definition]="reviewFormDefinition()" [form]="reviewForm" />
                        <div class="record-corrections__actions">
                          <gl-button [loading]="acting()" (pressed)="submit(item, true)">{{ 'emr.s.approve' | translate }}</gl-button>
                          <gl-button variant="danger" [loading]="acting()" [disabled]="!canReject()" (pressed)="submit(item, false)">{{ 'emr.s.reject' | translate }}</gl-button>
                          <gl-button variant="secondary" (pressed)="deciding.set(null)">{{ 'emr.s.cancel' | translate }}</gl-button>
                        </div>
                      </form>
                    } @else {
                      <div class="record-corrections__actions">
                        <gl-button variant="secondary" (pressed)="openDecision(item)">{{ 'emr.s.review' | translate }}</gl-button>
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
  private readonly translate = inject(TranslateService);

  protected readonly items = signal<RecordCorrectionRequest[]>([]);
  protected readonly loading = signal(true);
  protected readonly acting = signal(false);
  protected readonly deciding = signal<string | null>(null);

  protected readonly canReview = computed(() => this.permissionService.hasPermission('emr:record-corrections:review'));

  private static readonly REVIEW_FORM_FIELDS: readonly FieldDefinition[] = [
    { key: 'notes', fieldType: 'text', validators: [Validators.maxLength(2000)] },
  ];

  protected readonly reviewForm = buildFormGroup({ id: 'record-correction-review', fields: RecordCorrectionsPage.REVIEW_FORM_FIELDS }, { notes: '' });
  protected readonly reviewFormState = trackFormInstanceState(this.reviewForm);

  protected readonly reviewFormDefinition = computed<FormDefinition>(() => {
    this.translate.currentLang();
    return {
      id: 'record-correction-review',
      fields: [{ ...RecordCorrectionsPage.REVIEW_FORM_FIELDS[0], label: this.translate.instant('emr.s.decisionNotesRequiredToReject') }],
    };
  });

  constructor() {
    registerDefaultFields(inject(FieldRegistryService));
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
        this.toastService.success(approve ? this.translate.instant('emr.s.correctionApproved') : this.translate.instant('emr.s.correctionRejected'));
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

  private load(): void {
    this.loading.set(true);

    this.correctionService.getWorklist().subscribe({
      next: (items) => {
        this.items.set(items);
        this.loading.set(false);
      },
      error: () => {
        this.toastService.error(this.translate.instant('emr.s.failedToLoadCorrectionRequests'));
        this.loading.set(false);
      },
    });
  }
}
