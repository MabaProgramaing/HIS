import { ChangeDetectionStrategy, Component, inject, signal } from '@angular/core';
import { SlicePipe } from '@angular/common';
import { Router } from '@angular/router';
import { AppShellLayoutComponent, ToastService } from '@greenland/his-shared';
import { TableModule } from 'primeng/table';
import { TagModule } from 'primeng/tag';
import { EmrNavComponent } from '../shared/emr-nav.component';
import { ActiveAlertWorklistItem } from './clinical-alert.models';
import { ClinicalAlertService } from './clinical-alert.service';

/**
 * Cross-patient worklist of active decision-support alerts, most severe first. A row opens that
 * patient's chart on the Alerts tab, where acknowledge/override live.
 */
@Component({
  selector: 'his-emr-active-alerts-page',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [AppShellLayoutComponent, SlicePipe, TableModule, TagModule, EmrNavComponent],
  template: `
    <gl-app-shell-layout>
      <div gl-sidebar-nav>
        <his-emr-nav />
      </div>

      <div class="active-alerts">
        <header class="active-alerts__header">
          <h1>Active Alerts</h1>
        </header>

        <p class="active-alerts__hint">
          Decision-support alerts awaiting a response across all patients, most severe first. Open a row to acknowledge
          or override it on the patient's Alerts tab.
        </p>

        <p-table [value]="items()" [loading]="loading()" [rowHover]="true">
          <ng-template #header>
            <tr>
              <th>Patient</th>
              <th>MRN</th>
              <th>Severity</th>
              <th>Type</th>
              <th>Message</th>
              <th>Raised At</th>
            </tr>
          </ng-template>
          <ng-template #body let-item>
            <tr (click)="openChart(item)" class="active-alerts__row">
              <td>{{ item.patientFirstName }} {{ item.patientLastName }}</td>
              <td class="active-alerts__mrn">{{ item.mrn }}</td>
              <td>
                <p-tag
                  [severity]="item.severity === 'Critical' ? 'danger' : item.severity === 'Warning' ? 'warn' : 'info'"
                  [value]="item.severity"
                />
              </td>
              <td>{{ item.alertType }}</td>
              <td>{{ item.message }}</td>
              <td>{{ item.createdAt | slice: 0 : 16 }}</td>
            </tr>
          </ng-template>
          <ng-template #emptymessage>
            <tr><td colspan="6" class="active-alerts__empty">No active alerts. All clear.</td></tr>
          </ng-template>
        </p-table>
      </div>
    </gl-app-shell-layout>
  `,
})
export class ActiveAlertsPage {
  private readonly alertService = inject(ClinicalAlertService);
  private readonly toastService = inject(ToastService);
  private readonly router = inject(Router);

  protected readonly items = signal<ActiveAlertWorklistItem[]>([]);
  protected readonly loading = signal(true);

  constructor() {
    this.alertService.getActiveWorklist().subscribe({
      next: (items) => {
        this.items.set(items);
        this.loading.set(false);
      },
      error: () => {
        this.toastService.error('Failed to load the active alerts worklist.');
        this.loading.set(false);
      },
    });
  }

  protected openChart(item: ActiveAlertWorklistItem): void {
    this.router.navigate(['/patients', item.patientId], { queryParams: { tab: 'alerts' } });
  }
}
