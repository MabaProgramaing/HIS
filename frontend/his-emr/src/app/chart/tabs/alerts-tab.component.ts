import { ChangeDetectionStrategy, Component, Input, OnInit, inject, signal } from '@angular/core';
import { TableModule } from 'primeng/table';
import { ButtonComponent, ToastService } from '@greenland/his-shared';
import { ClinicalAlert } from '../../clinical-alerts/clinical-alert.models';
import { ClinicalAlertService } from '../../clinical-alerts/clinical-alert.service';

@Component({
  selector: 'his-emr-alerts-tab',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [ButtonComponent, TableModule],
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
                    <gl-button variant="danger" (pressed)="override(alert)">Override</gl-button>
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
    </div>
  `,
})
export class AlertsTabComponent implements OnInit {
  @Input({ required: true }) patientId!: string;

  private readonly alertService = inject(ClinicalAlertService);
  private readonly toastService = inject(ToastService);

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

  protected override(alert: ClinicalAlert): void {
    const reason = prompt('Override reason:');

    if (!reason) {
      return;
    }

    this.alertService.override(alert.id, reason).subscribe({
      next: () => {
        this.toastService.success('Alert overridden.');
        this.load(true);
      },
      error: () => this.toastService.error('Failed to override alert.'),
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
