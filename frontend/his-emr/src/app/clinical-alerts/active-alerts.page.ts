import { TranslatePipe, TranslateService } from '@ngx-translate/core';
import { ChangeDetectionStrategy, Component, inject, signal } from '@angular/core';
import { Router } from '@angular/router';
import { AppShellLayoutComponent, ToastService } from '@greenland/his-shared';
import { TableModule } from 'primeng/table';
import { TagModule } from 'primeng/tag';
import { EmrNavComponent } from '../shared/emr-nav.component';
import { ActiveAlertWorklistItem } from './clinical-alert.models';
import { ClinicalAlertService } from './clinical-alert.service';
import { EmrEnumPipe } from '../shared/enum-label';
import { EmrWhenPipe } from '../shared/local-time';

/**
 * Cross-patient worklist of active decision-support alerts, most severe first. A row opens that
 * patient's chart on the Alerts tab, where acknowledge/override live.
 */
@Component({
  selector: 'his-emr-active-alerts-page',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [EmrWhenPipe, EmrEnumPipe, TranslatePipe, AppShellLayoutComponent, TableModule, TagModule, EmrNavComponent],
  template: `
    <gl-app-shell-layout>
      <div gl-sidebar-nav>
        <his-emr-nav />
      </div>

      <div class="active-alerts">
        <header class="active-alerts__header">
          <h1>{{ 'emr.s.activeAlerts2' | translate }}</h1>
        </header>

        <p class="active-alerts__hint">
          {{ 'emr.s.decisionSupportAlertsAwaitingAResponseAcross' | translate }}
        </p>

        <p-table [value]="items()" [loading]="loading()" [rowHover]="true">
          <ng-template #header>
            <tr>
              <th>{{ 'emr.s.patient' | translate }}</th>
              <th>{{ 'emr.s.mrn' | translate }}</th>
              <th>{{ 'emr.s.severity' | translate }}</th>
              <th>{{ 'emr.s.type' | translate }}</th>
              <th>{{ 'emr.s.message' | translate }}</th>
              <th>{{ 'emr.s.raisedAt' | translate }}</th>
            </tr>
          </ng-template>
          <ng-template #body let-item>
            <tr (click)="openChart(item)" class="active-alerts__row">
              <td>{{ item.patientFirstName }} {{ item.patientLastName }}</td>
              <td class="active-alerts__mrn">{{ item.mrn }}</td>
              <td>
                <p-tag
                  [severity]="item.severity === 'Critical' ? 'danger' : item.severity === 'Warning' ? 'warn' : 'info'"
                  [value]="item.severity | emrEnum"
                />
              </td>
              <td>{{ item.alertType | emrEnum }}</td>
              <td>{{ item.message }}</td>
              <td>{{ item.createdAt | emrWhen }}</td>
            </tr>
          </ng-template>
          <ng-template #emptymessage>
            <tr><td colspan="6" class="active-alerts__empty">{{ 'emr.s.noActiveAlertsAllClear' | translate }}</td></tr>
          </ng-template>
        </p-table>
      </div>
    </gl-app-shell-layout>
  `,
})
export class ActiveAlertsPage {
  private readonly alertService = inject(ClinicalAlertService);
  private readonly toastService = inject(ToastService);
  private readonly translate = inject(TranslateService);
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
        this.toastService.error(this.translate.instant('emr.s.failedToLoadActiveAlertsWorklist'));
        this.loading.set(false);
      },
    });
  }

  protected openChart(item: ActiveAlertWorklistItem): void {
    this.router.navigate(['/patients', item.patientId], { queryParams: { tab: 'alerts' } });
  }
}
