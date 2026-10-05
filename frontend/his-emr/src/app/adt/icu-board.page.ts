import { TranslatePipe, TranslateService } from '@ngx-translate/core';
import { ChangeDetectionStrategy, Component, computed, inject, signal } from '@angular/core';
import { DatePipe, DecimalPipe } from '@angular/common';
import { Router } from '@angular/router';
import { FormsModule } from '@angular/forms';
import { SelectModule } from 'primeng/select';
import { ApiClient, AppShellLayoutComponent, ToastService } from '@greenland/his-shared';
import { EmrNavComponent } from '../shared/emr-nav.component';
import { SectionCardComponent } from '../shared/section-card.component';
import { EmptyStateComponent } from '../shared/empty-state.component';
import { Ward } from './adt.models';
import { AdtService } from './adt.service';

interface IcuVitals {
  recordedAt: string;
  temperatureCelsius: number | null;
  systolicBloodPressure: number | null;
  diastolicBloodPressure: number | null;
  heartRate: number | null;
  respiratoryRate: number | null;
  oxygenSaturation: number | null;
  consciousnessScore: string | null;
}

interface IcuScore {
  assessmentType: string;
  score: number | null;
  interpretation: string | null;
  assessedAt: string;
}

interface IcuBoardItem {
  admissionId: string;
  patientId: string;
  patientFirstName: string;
  patientLastName: string;
  mrn: string;
  dateOfBirth: string;
  wardName: string;
  careLevel: string;
  roomCode: string;
  bedCode: string;
  admittedAt: string;
  admittingDiagnosis: string | null;
  responsibleProviderId: string;
  responsibleProviderName: string | null;
  latestVitals: IcuVitals | null;
  minutesSinceVitals: number | null;
  earlyWarningScore: number | null;
  fluidIntakeTodayMl: number;
  fluidOutputTodayMl: number;
  devicesInPlace: string[];
  latestScores: IcuScore[];
  activeInfusionCount: number;
  unacknowledgedCriticalResultCount: number;
  activeAlertCount: number;
}

/**
 * The critical-care board (spec §45). One card per ICU/HDU bed, carrying what an intensivist
 * rounds on: the latest observation set and HOW STALE it is -- staleness is the ICU's most
 * important number, so the board sorts by it and the stalest patient leads. Everything shown is
 * data the ward already records; the board adds density, not capture.
 */
@Component({
  selector: 'his-emr-icu-board-page',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [TranslatePipe, 
    DatePipe,
    DecimalPipe,
    FormsModule,
    SelectModule,
    AppShellLayoutComponent,
    EmrNavComponent,
    SectionCardComponent,
    EmptyStateComponent,
  ],
  template: `
    <gl-app-shell-layout>
      <div gl-sidebar-nav>
        <his-emr-nav />
      </div>

      <div class="icu-board">
        <header class="icu-board__header">
          <h1>{{ 'emr.s.criticalCare' | translate }}</h1>
        </header>
        <p class="icu-board__hint">
          {{ 'emr.s.everyOccupiedIcuAndHduBedStalestObservations' | translate }}
        </p>

        <his-emr-section [heading]="'emr.s.beds' | translate" [count]="loading() ? null : items().length" [flush]="true">
          <label section-actions class="icu-board__filter" for="icu-ward">
            <p-select
              inputId="icu-ward"
              [options]="wardOptions()"
              optionLabel="label"
              optionValue="value"
              [placeholder]="'emr.s.allCriticalCareWards' | translate"
              [showClear]="true"
              [ngModel]="wardId()"
              [ngModelOptions]="{ standalone: true }"
              (ngModelChange)="setWard($event)"
            />
          </label>

          @if (loading()) {
            <p class="icu-board__meta">{{ 'emr.s.loadingTheBoard' | translate }}</p>
          } @else if (items().length === 0) {
            <div class="icu-board__empty">
              <his-emr-empty
                [message]="'emr.s.noOccupiedCriticalCareBeds' | translate"
                [hint]="'emr.s.aWardJoinsThisBoardWhenItsCareLevelIsIntensi' | translate"
              />
            </div>
          } @else {
            <div class="icu-board__grid">
              @for (item of items(); track item.admissionId) {
                <article
                  class="icu-board__card"
                  [class.icu-board__card--stale]="(item.minutesSinceVitals ?? 999) > 60"
                  [class.icu-board__card--critical]="item.unacknowledgedCriticalResultCount > 0"
                >
                  <header class="icu-board__card-head">
                    <button type="button" class="icu-board__patient" (click)="openChart(item)">
                      {{ item.patientFirstName }} {{ item.patientLastName }}
                    </button>
                    <span class="icu-board__bed">{{ item.wardName }} · {{ item.roomCode }}/{{ item.bedCode }}</span>
                  </header>

                  <p class="icu-board__line">
                    <span class="icu-board__code">{{ item.mrn }}</span>
                    · {{ item.admittingDiagnosis ?? ('emr.s.noAdmittingDiagnosis' | translate) }}
                    · {{ item.responsibleProviderName ?? '—' }}
                  </p>

                  @if (item.latestVitals; as vitals) {
                    <div class="icu-board__vitals">
                      <span [class.icu-board__stale]="(item.minutesSinceVitals ?? 0) > 60">
                        {{ staleness(item.minutesSinceVitals) }}
                      </span>
                      @if (item.earlyWarningScore !== null) {
                        <span class="icu-board__ews">{{ 'emr.s.ewsScore' | translate: { score: item.earlyWarningScore } }}</span>
                      }
                      <span>{{ 'emr.s.hr' | translate }} {{ vitals.heartRate ?? '—' }}</span>
                      <span>{{ 'emr.s.bp' | translate }} {{ vitals.systolicBloodPressure ?? '—' }}/{{ vitals.diastolicBloodPressure ?? '—' }}</span>
                      <span>{{ 'emr.s.rr' | translate }} {{ vitals.respiratoryRate ?? '—' }}</span>
                      <span>SpO₂ {{ vitals.oxygenSaturation ?? '—' }}%</span>
                      <span>{{ 'emr.s.temperatureShort' | translate }} {{ vitals.temperatureCelsius ?? '—' }}°</span>
                      @if (vitals.consciousnessScore) {
                        <span>{{ vitals.consciousnessScore }}</span>
                      }
                    </div>
                  } @else {
                    <p class="icu-board__stale">{{ 'emr.s.noObservationsRecorded' | translate }}</p>
                  }

                  <p class="icu-board__line">
                    {{ 'emr.s.balanceToday' | translate }}
                    <strong>{{ item.fluidIntakeTodayMl - item.fluidOutputTodayMl | number: '1.0-0' }} mL</strong>
                    {{ 'emr.s.fluidInOut' | translate: { intake: (item.fluidIntakeTodayMl | number: '1.0-0'), output: (item.fluidOutputTodayMl | number: '1.0-0') } }}
                    · {{ 'emr.s.ivInfusionsCount' | translate: { count: item.activeInfusionCount } }}
                  </p>

                  @if (item.devicesInPlace.length > 0) {
                    <p class="icu-board__line">{{ 'emr.s.devicesList' | translate: { devices: item.devicesInPlace.join(', ') } }}</p>
                  }

                  @if (item.latestScores.length > 0) {
                    <p class="icu-board__line">
                      @for (score of item.latestScores; track score.assessmentType; let last = $last) {
                        {{ score.assessmentType }}: {{ score.score ?? score.interpretation ?? '—'
                        }}<small> ({{ score.assessedAt | date: 'HH:mm' }})</small>{{ last ? '' : ' · ' }}
                      }
                    </p>
                  }

                  @if (item.unacknowledgedCriticalResultCount > 0 || item.activeAlertCount > 0) {
                    <p class="icu-board__flags">
                      @if (item.unacknowledgedCriticalResultCount > 0) {
                        {{ 'emr.s.unacknowledgedCriticalResultsCount' | translate: { count: item.unacknowledgedCriticalResultCount } }}
                      }
                      @if (item.activeAlertCount > 0) {
                        {{ 'emr.s.activeAlertsCount' | translate: { count: item.activeAlertCount } }}
                      }
                    </p>
                  }
                </article>
              }
            </div>
          }
        </his-emr-section>
      </div>
    </gl-app-shell-layout>
  `,
})
export class IcuBoardPage {
  private readonly apiClient = inject(ApiClient);
  private readonly adtService = inject(AdtService);
  private readonly toastService = inject(ToastService);
  private readonly router = inject(Router);
  private readonly translate = inject(TranslateService);

  protected readonly items = signal<IcuBoardItem[]>([]);
  protected readonly wards = signal<Ward[]>([]);
  protected readonly loading = signal(true);
  protected readonly wardId = signal<string | null>(null);

  protected readonly wardOptions = computed(() =>
    this.wards()
      .filter((ward) => ward.careLevel !== 'General')
      .map((ward) => ({ label: `${ward.nameEn} (${ward.careLevel})`, value: ward.id })),
  );

  constructor() {
    this.adtService.listWards().subscribe({
      next: (wards) => this.wards.set(wards),
      error: () => this.wards.set([]),
    });

    this.load();
  }

  protected setWard(wardId: string | null): void {
    this.wardId.set(wardId);
    this.load();
  }

  protected staleness(minutes: number | null): string {
    if (minutes === null) {
      return this.translate.instant('emr.s.vitalsNeverRecorded');
    }

    if (minutes < 60) {
      return this.translate.instant('emr.s.minutesAgo', { minutes });
    }

    return this.translate.instant('emr.s.hoursMinutesAgo', { hours: Math.floor(minutes / 60), minutes: minutes % 60 });
  }

  protected openChart(item: IcuBoardItem): void {
    this.router.navigate(['/patients', item.patientId], { queryParams: { tab: 'vitals' } });
  }

  private load(): void {
    this.loading.set(true);

    this.apiClient.get<IcuBoardItem[]>('/emr/adt/icu-board', { wardId: this.wardId() ?? undefined }).subscribe({
      next: (items) => {
        this.items.set(items);
        this.loading.set(false);
      },
      error: () => {
        this.toastService.error(this.translate.instant('emr.s.failedToLoadCriticalCareBoard'));
        this.loading.set(false);
      },
    });
  }
}
