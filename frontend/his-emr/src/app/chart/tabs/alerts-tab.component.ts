import { ChangeDetectionStrategy, Component, Input, OnInit, inject, signal } from '@angular/core';
import { TableModule } from 'primeng/table';
import { ButtonComponent, ToastService } from '@greenland/his-shared';
import { ClinicalAlert } from '../../clinical-alerts/clinical-alert.models';
import { FormBuilder, ReactiveFormsModule } from '@angular/forms';
import { InputComponent } from '@greenland/his-shared';
import { ClinicalAlertService } from '../../clinical-alerts/clinical-alert.service';
import { ClinicalLookupComponent } from '../../clinical-reference/clinical-lookup.component';
import { ClinicalLookupItem, ClinicalLookupSource } from '../../clinical-reference/clinical-reference.service';

@Component({
  selector: 'his-emr-alerts-tab',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [ButtonComponent, TableModule, ReactiveFormsModule, InputComponent, ClinicalLookupComponent],
  template: `
    <div class="alerts-tab">
      <section>
        <h2>Clinical Alerts</h2>
        <p class="alerts-tab__hint">
          System-generated decision-support alerts (spec §61/§62) -- no one can create an alert directly, only the
          rule checks below react to clinical events. Naive text/duplicate matching only, not a substitute for
          pharmacist or clinician review.
        </p>
        @if (loading()) {
          <p>Loading...</p>
        } @else if (alerts().length === 0) {
          <p class="alerts-tab__empty">No alerts recorded.</p>
        } @else {
          <p-table [value]="alerts()">
            <ng-template #header>
              <tr><th>Severity</th><th>Type</th><th>Message</th><th>Status</th><th>Actions</th></tr>
            </ng-template>
            <ng-template #body let-alert>
              <tr>
                <td>{{ alert.severity }}</td>
                <td>{{ alert.alertType }}</td>
                <td>
                  {{ alert.message }}
                  @if (alert.recommendation) {
                    <br /><em>{{ alert.recommendation }}</em>
                  }
                  @if (alert.status === 'Overridden' && alert.overrideReason) {
                    <br /><small>Override reason: {{ alert.overrideReason }}</small>
                  }
                </td>
                <td>{{ alert.status }}</td>
                <td>
                  @if (alert.status === 'Active') {
                    <gl-button variant="secondary" (pressed)="acknowledge(alert)">Acknowledge</gl-button>
                    <gl-button variant="danger" (pressed)="openOverrideForm(alert)">Override</gl-button>
                  }
                </td>
              </tr>
            </ng-template>
          </p-table>
          @if (hasMore()) {
            <gl-button variant="secondary" [loading]="loading()" (pressed)="loadMore()">Load more</gl-button>
          }
        }
      </section>

      @if (overridingAlert(); as alert) {
        <section class="alerts-tab__inline-form">
          <h3>Override Alert</h3>
          <form [formGroup]="overrideForm" (ngSubmit)="submitOverride(alert.id)">
            <his-emr-clinical-lookup [source]="overrideReasonSource" label="Override Reason" [required]="true"
              [item]="overrideReasonItem()" (itemChange)="overrideReasonItem.set($event)" />
            @if (!overrideReasonItem()) {
              <gl-input label="Reason (other — free text)" formControlName="reason" />
            }
            <gl-button [loading]="overriding()" [disabled]="!canOverride()" (pressed)="submitOverride(alert.id)">Submit</gl-button>
            <gl-button variant="secondary" (pressed)="overridingAlert.set(null)">Close</gl-button>
          </form>
        </section>
      }
    </div>
  `,
})
export class AlertsTabComponent implements OnInit {
  @Input({ required: true }) patientId!: string;

  private readonly alertService = inject(ClinicalAlertService);
  private readonly toastService = inject(ToastService);
  private readonly formBuilder = inject(FormBuilder);

  protected readonly overrideReasonSource: ClinicalLookupSource = { kind: 'catalog', catalog: 'reason-alert-override' };
  protected readonly overrideReasonItem = signal<ClinicalLookupItem | null>(null);
  protected readonly overridingAlert = signal<ClinicalAlert | null>(null);
  protected readonly overriding = signal(false);

  protected readonly overrideForm = this.formBuilder.nonNullable.group({
    reason: [''],
  });

  protected readonly alerts = signal<ClinicalAlert[]>([]);
  protected readonly loading = signal(false);
  protected readonly hasMore = signal(false);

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
      error: () => this.toastService.error('Failed to acknowledge alert.'),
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
        this.toastService.success('Alert overridden.');
        this.overriding.set(false);
        this.overridingAlert.set(null);
        this.load(true);
      },
      error: () => {
        this.toastService.error('Failed to override alert.');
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
