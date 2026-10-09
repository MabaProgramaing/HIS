import { TranslatePipe, TranslateService } from '@ngx-translate/core';
import { ChangeDetectionStrategy, Component, inject, signal } from '@angular/core';
import { Router } from '@angular/router';
import { AppShellLayoutComponent, ToastService } from '@greenland/his-shared';
import { TableModule } from 'primeng/table';
import { EmrNavComponent } from '../shared/emr-nav.component';
import { CriticalLabWorklistItem } from './laboratory-result.models';
import { LaboratoryResultService } from './laboratory-result.service';
import { EmrWhenPipe } from '../shared/local-time';

/**
 * Cross-patient safety worklist: critical results awaiting acknowledgement, oldest first.
 * A row opens that patient's chart on the Lab Results tab, where acknowledgement lives.
 */
@Component({
  selector: 'his-emr-critical-labs-page',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [EmrWhenPipe, TranslatePipe, AppShellLayoutComponent, TableModule, EmrNavComponent],
  template: `
    <gl-app-shell-layout>
      <div gl-sidebar-nav>
        <his-emr-nav />
      </div>

      <div class="critical-labs">
        <header class="critical-labs__header">
          <h1>{{ 'emr.s.criticalLabsWorklist' | translate }}</h1>
        </header>

        <p class="critical-labs__hint">
          {{ 'emr.s.criticalResultsNoOneHasAcknowledgedYetOldest' | translate }}
        </p>

        <p-table [value]="items()" [loading]="loading()" [rowHover]="true">
          <ng-template #header>
            <tr>
              <th>{{ 'emr.s.patient' | translate }}</th>
              <th>{{ 'emr.s.mrn' | translate }}</th>
              <th>{{ 'emr.s.test' | translate }}</th>
              <th>{{ 'emr.s.result' | translate }}</th>
              <th>{{ 'emr.s.resultedAt' | translate }}</th>
            </tr>
          </ng-template>
          <ng-template #body let-item>
            <tr (click)="openChart(item)" class="critical-labs__row">
              <td>{{ item.patientFirstName }} {{ item.patientLastName }}</td>
              <td class="critical-labs__mrn">{{ item.mrn }}</td>
              <td>{{ item.testName }}</td>
              <td>{{ item.numericResult ?? item.textResult ?? '—' }}{{ item.numericResult !== null && item.unit ? ' ' + item.unit : '' }}</td>
              <td>{{ item.resultedAt ? (item.resultedAt | emrWhen) : '—' }}</td>
            </tr>
          </ng-template>
          <ng-template #emptymessage>
            <tr><td colspan="5" class="critical-labs__empty">{{ 'emr.s.noUnacknowledgedCriticalResultsAllClear' | translate }}</td></tr>
          </ng-template>
        </p-table>
      </div>
    </gl-app-shell-layout>
  `,
})
export class CriticalLabsPage {
  private readonly labService = inject(LaboratoryResultService);
  private readonly toastService = inject(ToastService);
  private readonly router = inject(Router);
  private readonly translate = inject(TranslateService);

  protected readonly items = signal<CriticalLabWorklistItem[]>([]);
  protected readonly loading = signal(true);

  constructor() {
    this.labService.getCriticalWorklist().subscribe({
      next: (items) => {
        this.items.set(items);
        this.loading.set(false);
      },
      error: () => {
        this.toastService.error(this.translate.instant('emr.s.failedToLoadTheCriticalLabsWorklist'));
        this.loading.set(false);
      },
    });
  }

  protected openChart(item: CriticalLabWorklistItem): void {
    this.router.navigate(['/patients', item.patientId], { queryParams: { tab: 'labResults' } });
  }
}
