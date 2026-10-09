import { TranslatePipe, TranslateService } from '@ngx-translate/core';
import { ChangeDetectionStrategy, Component, computed, inject, signal } from '@angular/core';
import { SlicePipe } from '@angular/common';
import { FormsModule } from '@angular/forms';
import { Router } from '@angular/router';
import { SelectModule } from 'primeng/select';
import { TableModule } from 'primeng/table';
import { AppShellLayoutComponent, ToastService } from '@greenland/his-shared';
import { EmrNavComponent } from '../shared/emr-nav.component';
import { SectionCardComponent } from '../shared/section-card.component';
import { StatusBadgeComponent } from '../shared/status-badge.component';
import { EmptyStateComponent } from '../shared/empty-state.component';
import { lengthOfStayDays } from '../chart/patient-chart-context.models';
import { calculateAge } from '../patients/patient.models';
import { InpatientCensusItem, Ward } from './adt.models';
import { AdtService } from './adt.service';
import { EmrEnumPipe } from '../shared/enum-label';
import { EmrWhenPipe } from '../shared/local-time';

/**
 * Screen 39 -- the inpatient census / ward board. One compact row per occupied bed answering the
 * questions asked on a round: who is in this bed, why, since when, under whom, and who needs
 * attention first. Safety counts are aggregated per patient so the board itself flags the patients
 * with critical alerts or unacknowledged critical results (spec §45).
 */
@Component({
  selector: 'his-emr-inpatient-census-page',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [EmrWhenPipe, EmrEnumPipe, TranslatePipe, 
    AppShellLayoutComponent,
    EmrNavComponent,
    FormsModule,
    SlicePipe,
    SelectModule,
    TableModule,
    SectionCardComponent,
    StatusBadgeComponent,
    EmptyStateComponent,
  ],
  template: `
    <gl-app-shell-layout>
      <div gl-sidebar-nav>
        <his-emr-nav />
      </div>

      <div class="worklist">
        <header class="worklist__header">
          <h1>{{ 'emr.s.wardBoard' | translate }}</h1>
        </header>

        <p class="worklist__hint">
          {{ 'emr.s.everyCurrentlyOccupiedBedARowOpensThatPatien' | translate }}
        </p>

        <his-emr-section [heading]="'emr.s.occupiedBeds' | translate" [count]="loading() ? null : items().length" [flush]="true">
          <p-select
            section-actions
            [ngModel]="wardFilter()"
            (ngModelChange)="onWardChange($event)"
            [options]="wardOptions()"
            optionLabel="label"
            optionValue="value"
            [placeholder]="'emr.s.allWards' | translate"
          />

          @if (loading()) {
            <p class="worklist__loading">{{ 'emr.s.loadingTheWardBoard' | translate }}</p>
          } @else if (items().length === 0) {
            <div class="worklist__empty">
              <his-emr-empty
                [message]="(wardFilter() ? 'emr.s.noOccupiedBedsInThisWard' : 'emr.s.noPatientsCurrentlyAdmitted') | translate"
              />
            </div>
          } @else {
            <p-table [value]="items()" styleClass="gl-dense" [rowHover]="true">
              <ng-template #header>
                <tr>
                  <th>{{ 'emr.s.bed' | translate }}</th>
                  <th>{{ 'emr.s.patient' | translate }}</th>
                  <th>{{ 'emr.s.mrn' | translate }}</th>
                  <th>{{ 'emr.s.ageSex' | translate }}</th>
                  <th>{{ 'emr.s.admittingDiagnosis' | translate }}</th>
                  <th>{{ 'emr.s.attending' | translate }}</th>
                  <th>{{ 'emr.s.admitted' | translate }}</th>
                  <th>{{ 'emr.s.los' | translate }}</th>
                  <th>{{ 'emr.s.expectedDischarge' | translate }}</th>
                  <th>{{ 'emr.s.flags' | translate }}</th>
                </tr>
              </ng-template>
              <ng-template #body let-item>
                <tr
                  tabindex="0"
                  class="worklist__row"
                  [class.gl-row--critical]="item.criticalAlertCount > 0 || item.unacknowledgedCriticalResultCount > 0"
                  (click)="openChart(item)"
                  (keydown.enter)="openChart(item)"
                >
                  <td class="worklist__code">{{ item.wardName }} · {{ item.roomCode }} · {{ item.bedCode }}</td>
                  <td class="worklist__strong">{{ item.patientFirstName }} {{ item.patientLastName }}</td>
                  <td class="worklist__code">{{ item.mrn }}</td>
                  <td class="gl-numeric">{{ calculateAge(item.dateOfBirth) }} / {{ item.biologicalSex | emrEnum }}</td>
                  <td>{{ item.admittingDiagnosis || '—' }}</td>
                  <td>{{ item.responsibleProviderName || '—' }}</td>
                  <td>{{ item.admittedAt | emrWhen: 'date' }}</td>
                  <td class="gl-numeric">{{ 'emr.s.stayDay' | translate: { day: lengthOfStayDays(item.admittedAt) + 1 } }}</td>
                  <td>{{ item.plannedDischargeAt ? (item.plannedDischargeAt | slice: 0 : 10) : '—' }}</td>
                  <td class="worklist__flags">
                    @if (item.criticalAlertCount > 0) {
                      <his-emr-status-badge value="Critical" />
                    }
                    @if (item.unacknowledgedCriticalResultCount > 0) {
                      <span class="gl-status gl-status--danger">
                        <span class="gl-status__glyph" aria-hidden="true">✕</span>{{ 'emr.s.resultsCountShort' | translate: { count: item.unacknowledgedCriticalResultCount } }}
                      </span>
                    }
                    @if (item.activeAllergyCount > 0) {
                      <span class="gl-status gl-status--warning">
                        <span class="gl-status__glyph" aria-hidden="true">▲</span>{{ 'emr.s.allergyCountShort' | translate: { count: item.activeAllergyCount } }}
                      </span>
                    }
                    @if (item.isVip) {
                      <span class="gl-status gl-status--warning"><span class="gl-status__glyph" aria-hidden="true">★</span>{{ 'emr.s.vip' | translate }}</span>
                    }
                  </td>
                </tr>
              </ng-template>
            </p-table>
          }
        </his-emr-section>
      </div>
    </gl-app-shell-layout>
  `,
})
export class InpatientCensusPage {
  private readonly adtService = inject(AdtService);
  private readonly toastService = inject(ToastService);
  private readonly router = inject(Router);
  private readonly translate = inject(TranslateService);

  protected readonly items = signal<InpatientCensusItem[]>([]);
  protected readonly wards = signal<Ward[]>([]);
  protected readonly loading = signal(true);
  protected readonly wardFilter = signal<string | null>(null);

  protected readonly calculateAge = calculateAge;
  protected readonly lengthOfStayDays = lengthOfStayDays;

  protected readonly wardOptions = computed(() => {
    this.translate.currentLang();
    return [
      { label: this.translate.instant('emr.s.allWards'), value: null },
      ...this.wards().map((ward) => ({ label: ward.nameEn, value: ward.id })),
    ];
  });

  constructor() {
    this.adtService.listWards().subscribe({
      next: (wards) => this.wards.set(wards),
      error: () => this.toastService.error(this.translate.instant('emr.s.failedToLoadWardList')),
    });

    this.load();
  }

  protected onWardChange(wardId: string | null): void {
    this.wardFilter.set(wardId);
    this.load();
  }

  protected openChart(item: InpatientCensusItem): void {
    this.router.navigate(['/patients', item.patientId]);
  }

  private load(): void {
    this.loading.set(true);

    this.adtService.getCensus(this.wardFilter()).subscribe({
      next: (items) => {
        this.items.set(items);
        this.loading.set(false);
      },
      error: () => {
        this.toastService.error(this.translate.instant('emr.s.failedToLoadWardBoard'));
        this.loading.set(false);
      },
    });
  }
}
