import { TranslatePipe } from '@ngx-translate/core';
import { ChangeDetectionStrategy, Component, computed, inject, signal } from '@angular/core';
import { SlicePipe } from '@angular/common';
import { Router } from '@angular/router';
import { AppShellLayoutComponent, ToastService } from '@greenland/his-shared';
import { TableModule } from 'primeng/table';
import { EmrNavComponent } from '../shared/emr-nav.component';
import { ClinicalLookupComponent } from '../clinical-reference/clinical-lookup.component';
import { ClinicalLookupItem, ClinicalLookupSource } from '../clinical-reference/clinical-reference.service';
import { OpenEncounterBoardItem } from './encounter.models';
import { EncounterService } from './encounter.service';
import { EmrEnumPipe } from '../shared/enum-label';

/**
 * Cross-patient board of encounters currently in progress — who is in the house right now,
 * longest-open first. A row opens that patient's chart on the Encounters tab.
 */
@Component({
  selector: 'his-emr-encounter-board-page',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [EmrEnumPipe, TranslatePipe, AppShellLayoutComponent, SlicePipe, TableModule, EmrNavComponent, ClinicalLookupComponent],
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

        <div class="encounter-board__filters">
          <his-emr-clinical-lookup
            [source]="departmentSource"
            [label]="'emr.s.department' | translate"
            [item]="department()"
            (itemChange)="onDepartmentChange($event)"
          />
          <label class="encounter-board__toggle" for="encounter-board-group">
            <input
              id="encounter-board-group"
              type="checkbox"
              [checked]="groupByDepartment()"
              (change)="toggleGrouping($event)"
            />
            {{ 'emr.s.groupByDepartment' | translate }}
          </label>
        </div>

        @if (groupByDepartment()) {
          @for (group of grouped(); track group.key) {
            <section class="encounter-board__group">
              <h2 class="encounter-board__group-heading">
                {{ group.label }}
                <span class="encounter-board__group-count">{{ group.items.length }}</span>
              </h2>

              <p-table [value]="group.items" [rowHover]="true">
                <ng-template #header>
                  <tr>
                    <th>{{ 'emr.s.patient' | translate }}</th>
                    <th>{{ 'emr.s.mrn' | translate }}</th>
                    <th>{{ 'emr.s.type' | translate }}</th>
                    <th>{{ 'emr.s.reason' | translate }}</th>
                    <th>{{ 'emr.s.startedAt' | translate }}</th>
                  </tr>
                </ng-template>
                <ng-template #body let-item>
                  <tr (click)="openChart(item)" class="encounter-board__row">
                    <td>{{ item.patientFirstName }} {{ item.patientLastName }}</td>
                    <td class="encounter-board__mrn">{{ item.mrn }}</td>
                    <td>{{ item.encounterType | emrEnum }}</td>
                    <td>{{ item.reason }}</td>
                    <td>{{ item.startedAt | slice: 0 : 16 }}</td>
                  </tr>
                </ng-template>
              </p-table>
            </section>
          } @empty {
            <p class="encounter-board__empty">{{ 'emr.s.noEncountersInProgress' | translate }}</p>
          }
        } @else {
        <p-table [value]="items()" [loading]="loading()" [rowHover]="true">
          <ng-template #header>
            <tr>
              <th>{{ 'emr.s.patient' | translate }}</th>
              <th>{{ 'emr.s.mrn' | translate }}</th>
              <th>{{ 'emr.s.type' | translate }}</th>
              <th>{{ 'emr.s.reason' | translate }}</th>
              <th>{{ 'emr.s.department' | translate }}</th>
              <th>{{ 'emr.s.startedAt' | translate }}</th>
            </tr>
          </ng-template>
          <ng-template #body let-item>
            <tr (click)="openChart(item)" class="encounter-board__row">
              <td>{{ item.patientFirstName }} {{ item.patientLastName }}</td>
              <td class="encounter-board__mrn">{{ item.mrn }}</td>
              <td>{{ item.encounterType | emrEnum }}</td>
              <td>{{ item.reason }}</td>
              <td>{{ item.departmentName || '—' }}</td>
              <td>{{ item.startedAt | slice: 0 : 16 }}</td>
            </tr>
          </ng-template>
          <ng-template #emptymessage>
            <tr>
              <td colspan="6" class="encounter-board__empty">
                {{ 'emr.s.noEncountersInProgress' | translate }}
              </td>
            </tr>
          </ng-template>
        </p-table>
        }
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
  protected readonly department = signal<ClinicalLookupItem | null>(null);
  protected readonly groupByDepartment = signal(true);

  protected readonly departmentSource: ClinicalLookupSource = { kind: 'catalog', catalog: 'department' };

  /**
   * The board a doctor actually wants: their department's patients together, not scattered through
   * the whole hospital by arrival time. Encounters with no department land in one clearly-named
   * group rather than being hidden -- an unassigned visit is exactly the one somebody has to claim.
   */
  protected readonly grouped = computed(() => {
    const groups = new Map<string, { key: string; label: string; items: OpenEncounterBoardItem[] }>();

    for (const item of this.items()) {
      const key = item.departmentItemId ?? 'unassigned';
      const label = item.departmentName ?? 'No department';

      const group = groups.get(key) ?? { key, label, items: [] };
      group.items.push(item);
      groups.set(key, group);
    }

    return [...groups.values()].sort((a, b) =>
      a.key === 'unassigned' ? 1 : b.key === 'unassigned' ? -1 : a.label.localeCompare(b.label),
    );
  });

  constructor() {
    this.load();
  }

  protected onDepartmentChange(item: ClinicalLookupItem | null): void {
    this.department.set(item);
    this.load();
  }

  protected toggleGrouping(event: Event): void {
    this.groupByDepartment.set((event.target as HTMLInputElement).checked);
  }

  private load(): void {
    this.loading.set(true);

    this.encounterService.getOpenBoard(this.department()?.id ?? null).subscribe({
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
