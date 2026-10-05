import { TranslatePipe } from '@ngx-translate/core';
import { ChangeDetectionStrategy, Component, Input, OnInit, computed, inject, signal } from '@angular/core';
import { SlicePipe } from '@angular/common';
import { TableModule } from 'primeng/table';
import { FormBuilder, ReactiveFormsModule } from '@angular/forms';
import { ButtonComponent, InputComponent, PermissionService, ToastService } from '@greenland/his-shared';
import { ClinicalAlert } from '../../clinical-alerts/clinical-alert.models';
import { ClinicalAlertService } from '../../clinical-alerts/clinical-alert.service';
import { ClinicalLookupComponent } from '../../clinical-reference/clinical-lookup.component';
import { ClinicalLookupItem, ClinicalLookupSource } from '../../clinical-reference/clinical-reference.service';
import { SectionCardComponent } from '../../shared/section-card.component';
import { StatusBadgeComponent } from '../../shared/status-badge.component';
import { EmptyStateComponent } from '../../shared/empty-state.component';
import { EmrEnumPipe } from '../../shared/enum-label';

/**
 * Screen 51 -- this patient's clinical alerts. Critical alerts are separated from informational
 * ones, because listing them together is exactly how a critical alert stops being noticed
 * (spec §57, §72). Alerts are system-generated; a clinician can only acknowledge one or override
 * it with a recorded reason.
 */
@Component({
  selector: 'his-emr-alerts-tab',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [EmrEnumPipe, TranslatePipe, 
    ButtonComponent,
    TableModule,
    SlicePipe,
    ReactiveFormsModule,
    InputComponent,
    ClinicalLookupComponent,
    SectionCardComponent,
    StatusBadgeComponent,
    EmptyStateComponent,
  ],
  template: `
    <div class="alerts-tab">
      @if (activeCritical().length > 0) {
        <his-emr-section [heading]="'emr.s.criticalAlerts' | translate" [count]="activeCritical().length">
          <p-table [value]="activeCritical()" styleClass="gl-dense">
            <ng-template #header>
              <tr>
                <th>{{ 'emr.s.alert' | translate }}</th>
                <th>{{ 'emr.s.type' | translate }}</th>
                <th>{{ 'emr.s.raised' | translate }}</th>
                <th class="alerts-tab__actions-col">{{ 'emr.s.actions' | translate }}</th>
              </tr>
            </ng-template>
            <ng-template #body let-alert>
              <tr class="gl-row--critical">
                <td>
                  <span class="alerts-tab__name">{{ alert.message }}</span>
                  @if (alert.recommendation) {
                    <span class="alerts-tab__meta">{{ alert.recommendation }}</span>
                  }
                </td>
                <td>{{ alert.alertType | emrEnum }}</td>
                <td>{{ alert.createdAt | slice: 0 : 16 }}</td>
                <td class="alerts-tab__actions-col">
                  @if (canWrite()) {
                    <gl-button variant="secondary" (pressed)="acknowledge(alert)">{{ 'emr.s.acknowledge' | translate }}</gl-button>
                    <gl-button variant="danger" (pressed)="openOverrideForm(alert)">{{ 'emr.s.override' | translate }}</gl-button>
                  }
                </td>
              </tr>
            </ng-template>
          </p-table>
        </his-emr-section>
      }

      <his-emr-section [heading]="'emr.s.activeAlerts' | translate" [count]="loading() ? null : activeOther().length">
        <p class="alerts-tab__hint">
          {{ 'emr.s.alertsAreRaisedByDecisionSupportRuleChecksRe' | translate }}
        </p>

        @if (loading() && alerts().length === 0) {
          <p class="alerts-tab__meta">{{ 'emr.s.loadingAlerts' | translate }}</p>
        } @else if (activeOther().length === 0) {
          <his-emr-empty [message]="'emr.s.noActiveInformationalOrWarningAlerts' | translate" />
        } @else {
          <p-table [value]="activeOther()" styleClass="gl-dense">
            <ng-template #header>
              <tr>
                <th>{{ 'emr.s.severity' | translate }}</th>
                <th>{{ 'emr.s.alert' | translate }}</th>
                <th>{{ 'emr.s.type' | translate }}</th>
                <th>{{ 'emr.s.raised' | translate }}</th>
                <th class="alerts-tab__actions-col">{{ 'emr.s.actions' | translate }}</th>
              </tr>
            </ng-template>
            <ng-template #body let-alert>
              <tr [class.gl-row--warning]="alert.severity === 'Warning'">
                <td><his-emr-status-badge [value]="alert.severity" kind="severity" /></td>
                <td>
                  <span class="alerts-tab__name">{{ alert.message }}</span>
                  @if (alert.recommendation) {
                    <span class="alerts-tab__meta">{{ alert.recommendation }}</span>
                  }
                </td>
                <td>{{ alert.alertType | emrEnum }}</td>
                <td>{{ alert.createdAt | slice: 0 : 16 }}</td>
                <td class="alerts-tab__actions-col">
                  @if (canWrite()) {
                    <gl-button variant="secondary" (pressed)="acknowledge(alert)">{{ 'emr.s.acknowledge' | translate }}</gl-button>
                    <gl-button variant="danger" (pressed)="openOverrideForm(alert)">{{ 'emr.s.override' | translate }}</gl-button>
                  }
                </td>
              </tr>
            </ng-template>
          </p-table>
        }
      </his-emr-section>

      <his-emr-section [heading]="'emr.s.resolvedAlerts' | translate" [count]="resolved().length">
        <gl-button section-actions variant="secondary" (pressed)="showResolved.set(!showResolved())">
          {{ showResolved() ? ('emr.s.hide' | translate) : ('emr.s.show' | translate) }}
        </gl-button>
        @if (showResolved()) {
          @if (resolved().length === 0) {
            <his-emr-empty [message]="'emr.s.noAcknowledgedOrOverriddenAlerts' | translate" />
          } @else {
            <p-table [value]="resolved()" styleClass="gl-dense">
              <ng-template #header>
                <tr>
                  <th>{{ 'emr.s.severity' | translate }}</th>
                  <th>{{ 'emr.s.alert' | translate }}</th>
                  <th>{{ 'emr.s.status' | translate }}</th>
                  <th>{{ 'emr.s.reason' | translate }}</th>
                  <th>{{ 'emr.s.raised' | translate }}</th>
                </tr>
              </ng-template>
              <ng-template #body let-alert>
                <tr class="gl-row--inactive">
                  <td><his-emr-status-badge [value]="alert.severity" kind="severity" /></td>
                  <td>{{ alert.message }}</td>
                  <td><his-emr-status-badge [value]="alert.status" /></td>
                  <td>{{ alert.overrideReason || '—' }}</td>
                  <td>{{ alert.createdAt | slice: 0 : 16 }}</td>
                </tr>
              </ng-template>
            </p-table>
          }
          @if (hasMore()) {
            <gl-button variant="secondary" [loading]="loading()" (pressed)="loadMore()">{{ 'emr.s.loadOlderAlerts' | translate }}</gl-button>
          }
        }
      </his-emr-section>

      @if (overridingAlert(); as alert) {
        <his-emr-section [heading]="'emr.s.overrideAlert' | translate" [subtitle]="alert.message">
          <form class="alerts-tab__inline-form" [formGroup]="overrideForm" (ngSubmit)="submitOverride(alert.id)">
            <his-emr-clinical-lookup
              [source]="overrideReasonSource"
              [label]="'emr.s.overrideReason' | translate"
              [required]="true"
              [item]="overrideReasonItem()"
              (itemChange)="overrideReasonItem.set($event)"
            />
            @if (!overrideReasonItem()) {
              <gl-input [label]="'emr.s.reasonOtherFreeText' | translate" formControlName="reason" />
            }
            <gl-button variant="danger" [loading]="overriding()" [disabled]="!canOverride()" (pressed)="submitOverride(alert.id)">{{ 'emr.s.override' | translate }}</gl-button>
            <gl-button variant="secondary" (pressed)="overridingAlert.set(null)">{{ 'emr.s.cancel' | translate }}</gl-button>
          </form>
        </his-emr-section>
      }
    </div>
  `,
})
export class AlertsTabComponent implements OnInit {
  @Input({ required: true }) patientId!: string;

  private readonly alertService = inject(ClinicalAlertService);
  private readonly toastService = inject(ToastService);
  private readonly permissionService = inject(PermissionService);
  private readonly formBuilder = inject(FormBuilder);

  protected readonly overrideReasonSource: ClinicalLookupSource = { kind: 'catalog', catalog: 'reason-alert-override' };
  protected readonly overrideReasonItem = signal<ClinicalLookupItem | null>(null);
  protected readonly overridingAlert = signal<ClinicalAlert | null>(null);
  protected readonly overriding = signal(false);
  protected readonly showResolved = signal(false);

  protected readonly canWrite = computed(() => this.permissionService.hasPermission('emr:alerts:write'));

  protected readonly overrideForm = this.formBuilder.nonNullable.group({
    reason: [''],
  });

  protected readonly alerts = signal<ClinicalAlert[]>([]);
  protected readonly loading = signal(false);
  protected readonly hasMore = signal(false);

  protected readonly activeCritical = computed(() =>
    this.alerts().filter((alert) => alert.status === 'Active' && alert.severity === 'Critical'),
  );

  protected readonly activeOther = computed(() =>
    this.alerts().filter((alert) => alert.status === 'Active' && alert.severity !== 'Critical'),
  );

  protected readonly resolved = computed(() => this.alerts().filter((alert) => alert.status !== 'Active'));

  private nextCursor: string | null = null;

  ngOnInit(): void {
    this.load(true);
  }

  protected loadMore(): void {
    this.load(false);
  }

  protected acknowledge(alert: ClinicalAlert): void {
    this.alertService.acknowledge(alert.id).subscribe({
      next: () => {
        this.toastService.success('Alert acknowledged.');
        this.load(true);
      },
      error: () => this.toastService.error('Failed to acknowledge the alert. No change was saved.'),
    });
  }

  protected openOverrideForm(alert: ClinicalAlert): void {
    this.overrideForm.reset({ reason: '' });
    this.overrideReasonItem.set(null);
    this.overridingAlert.set(alert);
  }

  protected canOverride(): boolean {
    return this.overrideReasonItem() !== null || this.overrideForm.getRawValue().reason.trim().length > 0;
  }

  protected submitOverride(id: string): void {
    if (!this.canOverride()) {
      return;
    }

    this.overriding.set(true);

    const item = this.overrideReasonItem();
    const reason = item?.nameEn ?? this.overrideForm.getRawValue().reason;

    this.alertService.override(id, reason, item?.id ?? null).subscribe({
      next: () => {
        this.toastService.success('Alert overridden. The reason is on the record.');
        this.overriding.set(false);
        this.overridingAlert.set(null);
        this.load(true);
      },
      error: () => {
        this.toastService.error('Failed to override the alert. No change was saved.');
        this.overriding.set(false);
      },
    });
  }

  private load(reset: boolean): void {
    if (reset) {
      this.nextCursor = null;
      this.alerts.set([]);
    }

    this.loading.set(true);

    this.alertService.listForPatient(this.patientId, this.nextCursor).subscribe({
      next: (page) => {
        this.alerts.update((current) => [...current, ...page.items]);
        this.nextCursor = page.nextCursor;
        this.hasMore.set(page.hasMore);
        this.loading.set(false);
      },
      error: () => {
        this.toastService.error('Failed to load alerts.');
        this.loading.set(false);
      },
    });
  }
}
