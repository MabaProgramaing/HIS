import { ChangeDetectionStrategy, Component, inject, signal } from '@angular/core';
import { SlicePipe } from '@angular/common';
import { Router } from '@angular/router';
import { AppShellLayoutComponent, ToastService } from '@greenland/his-shared';
import { TableModule } from 'primeng/table';
import { EmrNavComponent } from '../shared/emr-nav.component';
import { PendingReferralWorklistItem } from './referral.models';
import { ReferralService } from './referral.service';

/**
 * Cross-patient worklist of referrals awaiting a decision, oldest first. A row opens that
 * patient's chart on the Referrals tab, where accept/decline lives.
 */
@Component({
  selector: 'his-emr-pending-referrals-page',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [AppShellLayoutComponent, SlicePipe, TableModule, EmrNavComponent],
  template: `
    <gl-app-shell-layout>
      <div gl-sidebar-nav>
        <his-emr-nav />
      </div>

      <div class="pending-referrals">
        <header class="pending-referrals__header">
          <h1>Pending Referrals</h1>
        </header>

        <p class="pending-referrals__hint">
          Referrals still waiting for a decision, oldest first. Open a row to accept or decline it on the patient's
          Referrals tab.
        </p>

        <p-table [value]="items()" [loading]="loading()" [rowHover]="true">
          <ng-template #header>
            <tr>
              <th>Patient</th>
              <th>MRN</th>
              <th>Specialty</th>
              <th>Reason</th>
              <th>Urgency</th>
              <th>Direction</th>
              <th>Referred At</th>
            </tr>
          </ng-template>
          <ng-template #body let-item>
            <tr (click)="openChart(item)" class="pending-referrals__row">
              <td>{{ item.patientFirstName }} {{ item.patientLastName }}</td>
              <td class="pending-referrals__mrn">{{ item.mrn }}</td>
              <td>{{ item.specialty }}</td>
              <td>{{ item.reason }}</td>
              <td>{{ item.urgency }}</td>
              <td>{{ item.direction }}</td>
              <td>{{ item.referredAt | slice: 0 : 16 }}</td>
            </tr>
          </ng-template>
          <ng-template #emptymessage>
            <tr><td colspan="7" class="pending-referrals__empty">No pending referrals. All clear.</td></tr>
          </ng-template>
        </p-table>
      </div>
    </gl-app-shell-layout>
  `,
})
export class PendingReferralsPage {
  private readonly referralService = inject(ReferralService);
  private readonly toastService = inject(ToastService);
  private readonly router = inject(Router);

  protected readonly items = signal<PendingReferralWorklistItem[]>([]);
  protected readonly loading = signal(true);

  constructor() {
    this.referralService.getPendingWorklist().subscribe({
      next: (items) => {
        this.items.set(items);
        this.loading.set(false);
      },
      error: () => {
        this.toastService.error('Failed to load the pending referrals worklist.');
        this.loading.set(false);
      },
    });
  }

  protected openChart(item: PendingReferralWorklistItem): void {
    this.router.navigate(['/patients', item.patientId], { queryParams: { tab: 'referrals' } });
  }
}
