import { TranslatePipe } from '@ngx-translate/core';
import { ChangeDetectionStrategy, Component, inject, signal } from '@angular/core';
import { SlicePipe } from '@angular/common';
import { Router } from '@angular/router';
import { AppShellLayoutComponent, ToastService } from '@greenland/his-shared';
import { TableModule } from 'primeng/table';
import { EmrNavComponent } from '../shared/emr-nav.component';
import { OpenEncounterBoardItem } from './encounter.models';
import { EncounterService } from './encounter.service';

/**
 * Cross-patient board of encounters currently in progress — who is in the house right now,
 * longest-open first. A row opens that patient's chart on the Encounters tab.
 */
@Component({
  selector: 'his-emr-encounter-board-page',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [TranslatePipe, AppShellLayoutComponent, SlicePipe, TableModule, EmrNavComponent],
  template: `
    <gl-app-shell-layout>
      <div gl-sidebar-nav>
        <his-emr-nav />
      </div>

      <div class="encounter-board">
        <header class="encounter-board__header">
          <h1>{{ 'emr.s.openEncounters' | translate }}</h1>
        </header>

        <p class="encounter-board__hint">
          {{ 'emr.s.encountersInProgressAcrossAllPatientsLongest' | translate }}
        </p>

        <p-table [value]="items()" [loading]="loading()" [rowHover]="true">
          <ng-template #header>
            <tr>
              <th>{{ 'emr.s.patient' | translate }}</th>
              <th>{{ 'emr.s.mrn' | translate }}</th>
              <th>{{ 'emr.s.type' | translate }}</th>
              <th>{{ 'emr.s.reason' | translate }}</th>
              <th>{{ 'emr.s.facility' | translate }}</th>
              <th>{{ 'emr.s.startedAt' | translate }}</th>
            </tr>
          </ng-template>
          <ng-template #body let-item>
            <tr (click)="openChart(item)" class="encounter-board__row">
              <td>{{ item.patientFirstName }} {{ item.patientLastName }}</td>
              <td class="encounter-board__mrn">{{ item.mrn }}</td>
              <td>{{ item.encounterType }}</td>
              <td>{{ item.reason }}</td>
              <td>{{ item.facility }}</td>
              <td>{{ item.startedAt | slice: 0 : 16 }}</td>
            </tr>
          </ng-template>
          <ng-template #emptymessage>
            <tr><td colspan="6" class="encounter-board__empty">No encounters in progress.</td></tr>
          </ng-template>
        </p-table>
      </div>
    </gl-app-shell-layout>
  `,
})
export class EncounterBoardPage {
  private readonly encounterService = inject(EncounterService);
  private readonly toastService = inject(ToastService);
  private readonly router = inject(Router);

  protected readonly items = signal<OpenEncounterBoardItem[]>([]);
  protected readonly loading = signal(true);

  constructor() {
    this.encounterService.getOpenBoard().subscribe({
      next: (items) => {
        this.items.set(items);
        this.loading.set(false);
      },
      error: () => {
        this.toastService.error('Failed to load the open encounters board.');
        this.loading.set(false);
      },
    });
  }

  protected openChart(item: OpenEncounterBoardItem): void {
    this.router.navigate(['/patients', item.patientId], { queryParams: { tab: 'encounters' } });
  }
}
