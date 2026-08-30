import { ChangeDetectionStrategy, Component, computed, inject, signal } from '@angular/core';
import { FormBuilder, FormsModule, ReactiveFormsModule, Validators } from '@angular/forms';
import { AppShellLayoutComponent, PermissionService, ToastService } from '@greenland/his-shared';
import { TranslatePipe, TranslateService } from '@ngx-translate/core';
import { ButtonModule } from 'primeng/button';
import { CheckboxModule } from 'primeng/checkbox';
import { DialogModule } from 'primeng/dialog';
import { MessageModule } from 'primeng/message';
import { SelectModule } from 'primeng/select';
import { TableModule } from 'primeng/table';
import { TagModule } from 'primeng/tag';
import { TextareaModule } from 'primeng/textarea';
import { PharmacyNavComponent } from '../shared/pharmacy-nav.component';
import {
  Intervention,
  InterventionOutcome,
  InterventionStatistics,
  InterventionType,
  VerificationIssueSeverity,
} from '../queue/queue.models';
import { QueueService } from '../queue/queue.service';

const OUTCOMES: InterventionOutcome[] = [
  'Accepted',
  'AcceptedWithModification',
  'Rejected',
  'NotApplicable',
  'Withdrawn',
];

const TYPES: InterventionType[] = [
  'DoseAdjustment',
  'RenalAdjustment',
  'HepaticAdjustment',
  'DrugInteraction',
  'Allergy',
  'DuplicateTherapy',
  'TherapeuticSubstitution',
  'FormularyIssue',
  'AntimicrobialStewardship',
  'RouteOptimization',
  'DurationOfTherapy',
  'MonitoringRecommendation',
  'Adherence',
  'MedicationReconciliation',
  'IvToOralSwitch',
  'Other',
];

/**
 * Clinical pharmacy interventions and their acceptance (spec §32, §46.2).
 *
 * The acceptance rate shows a dash rather than 0% when nothing has been decided yet: an empty
 * denominator is not a rejection, and the spec is explicit about not overstating intervention
 * outcomes.
 */
@Component({
  selector: 'his-pharmacy-interventions-page',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [
    AppShellLayoutComponent,
    FormsModule,
    ReactiveFormsModule,
    PharmacyNavComponent,
    ButtonModule,
    CheckboxModule,
    DialogModule,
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

      <div class="interventions">
        <header class="interventions__header">
          <div>
            <h1>{{ 'interventions.title' | translate }}</h1>
            <p class="interventions__subtitle">{{ 'interventions.subtitle' | translate }}</p>
          </div>
          <p-button icon="pi pi-refresh" [text]="true" [label]="'queue.refresh' | translate" (onClick)="load()" />
        </header>

        @if (statistics(); as stats) {
          <div class="pharmacy-kpi-grid">
            <article class="pharmacy-kpi-card">
              <div class="pharmacy-kpi-card__label">{{ 'interventions.total' | translate }}</div>
              <div class="pharmacy-kpi-card__value">{{ stats.total }}</div>
            </article>
            <article class="pharmacy-kpi-card pharmacy-kpi-card--warning">
              <div class="pharmacy-kpi-card__label">{{ 'interventions.pending' | translate }}</div>
              <div class="pharmacy-kpi-card__value">{{ stats.pending }}</div>
            </article>
            <article class="pharmacy-kpi-card pharmacy-kpi-card--success">
              <div class="pharmacy-kpi-card__label">{{ 'interventions.acceptanceRate' | translate }}</div>
              <div class="pharmacy-kpi-card__value">
                @if (stats.acceptanceRate !== null) {
                  {{ stats.acceptanceRate }}%
                } @else {
                  —
                }
              </div>
            </article>
            <article class="pharmacy-kpi-card">
              <div class="pharmacy-kpi-card__label">{{ 'interventions.decided' | translate }}</div>
              <div class="pharmacy-kpi-card__value">{{ stats.decided }}</div>
            </article>
          </div>

          @if (stats.decided === 0 && stats.total > 0) {
            <p-message severity="info" [closable]="false">{{ 'interventions.noDecisionsYet' | translate }}</p-message>
          }
        }

        <div class="interventions__filters">
          <label class="interventions__toggle" for="interventions-pending">
            <p-checkbox
              inputId="interventions-pending"
              [ngModel]="pendingOnly()"
              (ngModelChange)="togglePendingOnly()"
              [binary]="true"
            />
            {{ 'interventions.pendingOnly' | translate }}
          </label>
        </div>

        <p-table [value]="interventions()" dataKey="id" [rowHover]="true" [loading]="loading()" styleClass="pharmacy-table">
          <ng-template #header>
            <tr>
              <th>{{ 'queue.patient' | translate }}</th>
              <th>{{ 'interventions.type' | translate }}</th>
              <th>{{ 'review.severity' | translate }}</th>
              <th>{{ 'interventions.recommendation' | translate }}</th>
              <th>{{ 'interventions.pharmacist' | translate }}</th>
              <th>{{ 'interventions.outcome' | translate }}</th>
              <th>{{ 'common.actions' | translate }}</th>
            </tr>
          </ng-template>
          <ng-template #body let-intervention>
            <tr>
              <td>
                {{ intervention.patientName }}
                <div class="interventions__meta">{{ intervention.patientMrn }}</div>
              </td>
              <td>{{ 'interventions.types.' + intervention.interventionType | translate }}</td>
              <td>
                <p-tag
                  [severity]="severityTone(intervention.severity)"
                  [value]="'review.severities.' + intervention.severity | translate"
                />
              </td>
              <td>
                {{ intervention.recommendation }}
                @if (intervention.medicationName) {
                  <div class="interventions__meta">{{ intervention.medicationName }}</div>
                }
                @if (intervention.prescriberResponse) {
                  <div class="interventions__meta">↳ {{ intervention.prescriberResponse }}</div>
                }
              </td>
              <td>{{ intervention.pharmacistName }}</td>
              <td>
                <p-tag
                  [severity]="outcomeTone(intervention.outcome)"
                  [value]="'interventions.outcomes.' + intervention.outcome | translate"
                />
              </td>
              <td>
                @if (intervention.outcome === 'Pending' && canRecord()) {
                  <p-button [text]="true" [label]="'interventions.recordOutcome' | translate" (onClick)="openOutcome(intervention)" />
                }
              </td>
            </tr>
          </ng-template>
          <ng-template #emptymessage>
            <tr>
              <td colspan="7" class="interventions__empty">{{ 'interventions.empty' | translate }}</td>
            </tr>
          </ng-template>
        </p-table>

        <p-dialog
          [(visible)]="outcomeVisible"
          [modal]="true"
          [style]="{ width: '34rem' }"
          [header]="'interventions.recordOutcome' | translate"
        >
          <form [formGroup]="outcomeForm" (ngSubmit)="saveOutcome()" class="interventions__form">
            <label class="interventions__field" for="intervention-outcome">
              {{ 'interventions.outcome' | translate }} <span aria-hidden="true">*</span>
              <p-select
                inputId="intervention-outcome"
                formControlName="outcome"
                [options]="outcomeOptions()"
                optionLabel="label"
                optionValue="value"
                appendTo="body"
              />
            </label>
            <label class="interventions__field" for="intervention-response">
              {{ 'interventions.prescriberResponse' | translate }}
              @if (outcomeForm.controls.outcome.value === 'Rejected') {
                <span aria-hidden="true">*</span>
              }
              <textarea id="intervention-response" pTextarea rows="3" formControlName="prescriberResponse"></textarea>
            </label>
            <p class="interventions__hint">{{ 'interventions.rejectionHint' | translate }}</p>

            @if (outcomeError(); as message) {
              <p-message severity="error" [closable]="false">{{ message }}</p-message>
            }

            <div class="interventions__actions">
              <p-button severity="secondary" [text]="true" [label]="'common.cancel' | translate" (onClick)="outcomeVisible.set(false)" />
              <p-button type="submit" [disabled]="!canSubmitOutcome()" [label]="'common.save' | translate" />
            </div>
          </form>
        </p-dialog>
      </div>
    </gl-app-shell-layout>
  `,
  styleUrl: './interventions.page.scss',
})
export class InterventionsPage {
  private readonly queueService = inject(QueueService);
  private readonly toastService = inject(ToastService);
  private readonly translate = inject(TranslateService);
  private readonly formBuilder = inject(FormBuilder);
  private readonly permissionService = inject(PermissionService);

  protected readonly interventions = signal<Intervention[]>([]);
  protected readonly statistics = signal<InterventionStatistics | null>(null);
  protected readonly pendingOnly = signal(false);
  protected readonly loading = signal(false);
  protected readonly outcomeVisible = signal(false);
  protected readonly outcomeError = signal<string | null>(null);

  private readonly outcomeTargetId = signal<string | null>(null);

  protected readonly canRecord = computed(() => this.permissionService.hasPermission('pharmacy:interventions:record'));

  protected readonly outcomeForm = this.formBuilder.nonNullable.group({
    outcome: ['Accepted' as InterventionOutcome, Validators.required],
    prescriberResponse: [''],
  });

  protected readonly outcomeOptions = computed(() => {
    this.translate.currentLang();
    return OUTCOMES.map((value) => ({ value, label: this.translate.instant(`interventions.outcomes.${value}`) }));
  });

  protected readonly typeOptions = computed(() => {
    this.translate.currentLang();
    return TYPES.map((value) => ({ value, label: this.translate.instant(`interventions.types.${value}`) }));
  });

  constructor() {
    this.load();
  }

  protected togglePendingOnly(): void {
    this.pendingOnly.set(!this.pendingOnly());
    this.load();
  }

  protected severityTone(severity: VerificationIssueSeverity): 'danger' | 'warn' | 'info' | 'secondary' {
    switch (severity) {
      case 'Contraindicated':
        return 'danger';
      case 'Significant':
        return 'warn';
      case 'Monitor':
        return 'info';
      default:
        return 'secondary';
    }
  }

  protected outcomeTone(outcome: InterventionOutcome): 'success' | 'danger' | 'warn' | 'secondary' {
    switch (outcome) {
      case 'Accepted':
      case 'AcceptedWithModification':
        return 'success';
      case 'Rejected':
        return 'danger';
      case 'Pending':
        return 'warn';
      default:
        return 'secondary';
    }
  }

  protected openOutcome(intervention: Intervention): void {
    this.outcomeTargetId.set(intervention.id);
    this.outcomeError.set(null);
    this.outcomeForm.reset({ outcome: 'Accepted', prescriberResponse: '' });
    this.outcomeVisible.set(true);
  }

  protected canSubmitOutcome(): boolean {
    const value = this.outcomeForm.getRawValue();

    // Mirrors the server rule: a rejection has to say why, or the pharmacy learns nothing from it.
    return value.outcome !== 'Rejected' || value.prescriberResponse.trim().length > 0;
  }

  protected saveOutcome(): void {
    const id = this.outcomeTargetId();
    const value = this.outcomeForm.getRawValue();

    if (!id || !this.canSubmitOutcome()) {
      return;
    }

    this.queueService.recordInterventionOutcome(id, value.outcome, value.prescriberResponse || null).subscribe({
      next: () => {
        this.toastService.success(this.translate.instant('interventions.outcomeRecordedToast'));
        this.outcomeVisible.set(false);
        this.load();
      },
      error: (error: { message?: string }) =>
        this.outcomeError.set(error?.message || this.translate.instant('interventions.saveError')),
    });
  }

  protected load(): void {
    this.loading.set(true);

    this.queueService.interventions({ pendingOnly: this.pendingOnly() }).subscribe({
      next: (rows) => {
        this.interventions.set(rows);
        this.loading.set(false);
      },
      error: () => {
        this.toastService.error(this.translate.instant('interventions.loadError'));
        this.loading.set(false);
      },
    });

    this.queueService.interventionStatistics().subscribe({
      next: (stats) => this.statistics.set(stats),
      error: () => this.statistics.set(null),
    });
  }
}
