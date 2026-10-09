import { TranslatePipe, TranslateService } from '@ngx-translate/core';
import { ChangeDetectionStrategy, Component, inject, signal } from '@angular/core';
import { Router } from '@angular/router';
import { AppShellLayoutComponent, ToastService } from '@greenland/his-shared';
import { TableModule } from 'primeng/table';
import { EmrNavComponent } from '../shared/emr-nav.component';
import { PendingReferralWorklistItem } from './referral.models';
import { ReferralService } from './referral.service';
import { EmrEnumPipe } from '../shared/enum-label';
import { EmrWhenPipe } from '../shared/local-time';

/**
 * Cross-patient worklist of referrals awaiting a decision, oldest first. A row opens that
 * patient's chart on the Referrals tab, where accept/decline lives.
 */
@Component({
  selector: 'his-emr-pending-referrals-page',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [EmrWhenPipe, EmrEnumPipe, TranslatePipe, AppShellLayoutComponent, TableModule, EmrNavComponent],
  template: `
    <gl-app-shell-layout>
      <div gl-sidebar-nav>
        <his-emr-nav />
      </div>

      <div class="pending-referrals">
        <header class="pending-referrals__header">
          <h1>{{ 'emr.s.pendingReferrals' | translate }}</h1>
        </header>

        <p class="pending-referrals__hint">
          {{ 'emr.s.referralsStillWaitingForADecisionOldestFirst' | translate }}
        </p>

        <p-table [value]="items()" [loading]="loading()" [rowHover]="true">
          <ng-template #header>
            <tr>
              <th>{{ 'emr.s.patient' | translate }}</th>
              <th>{{ 'emr.s.mrn' | translate }}</th>
              <th>{{ 'emr.s.specialty' | translate }}</th>
              <th>{{ 'emr.s.reason' | translate }}</th>
              <th>{{ 'emr.s.urgency' | translate }}</th>
              <th>{{ 'emr.s.direction' | translate }}</th>
              <th>{{ 'emr.s.referredAt' | translate }}</th>
            </tr>
          </ng-template>
          <ng-template #body let-item>
            <tr (click)="openChart(item)" class="pending-referrals__row">
              <td>{{ item.patientFirstName }} {{ item.patientLastName }}</td>
              <td class="pending-referrals__mrn">{{ item.mrn }}</td>
              <td>{{ item.specialty }}</td>
              <td>{{ item.reason }}</td>
              <td>{{ item.urgency | emrEnum }}</td>
              <td>{{ item.direction | emrEnum }}</td>
              <td>{{ item.referredAt | emrWhen }}</td>
            </tr>
          </ng-template>
          <ng-template #emptymessage>
            <tr><td colspan="7" class="pending-referrals__empty">{{ 'emr.s.noPendingReferralsAllClear' | translate }}</td></tr>
          </ng-template>
        </p-table>
      </div>
    </gl-app-shell-layout>
  `,
})
export class PendingReferralsPage {
  private readonly referralService = inject(ReferralService);
  private readonly toastService = inject(ToastService);
  private readonly translate = inject(TranslateService);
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
        this.toastService.error(this.translate.instant('emr.s.failedToLoadPendingReferralsWorklist'));
        this.loading.set(false);
      },
    });
  }

  protected openChart(item: PendingReferralWorklistItem): void {
    this.router.navigate(['/patients', item.patientId], { queryParams: { tab: 'referrals' } });
  }
}
