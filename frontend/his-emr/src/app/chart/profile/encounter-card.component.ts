import {
  ChangeDetectionStrategy,
  Component,
  computed,
  inject,
  input,
  output,
} from '@angular/core';
import { TranslatePipe, TranslateService } from '@ngx-translate/core';
import { FollowUp } from '../../follow-ups/follow-up.service';
import { PatientChartEncounter } from '../patient-chart-context.models';
import { formatDay } from './profile-format';
import { EmrEnumPipe } from '../../shared/enum-label';

/**
 * Profile card: the encounter the patient is in now -- visit type, department, facility and the
 * attending -- with the next planned follow-up as a strip underneath (Figma "Current Encounter").
 */
@Component({
  selector: 'his-emr-encounter-card',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [EmrEnumPipe, TranslatePipe],
  template: `
    <section class="pf-card">
      <header class="pf-card__head">
        <span class="pf-badge" aria-hidden="true"
          ><i class="pi pi-calendar"></i
        ></span>
        <h2 class="pf-card__title">
          {{ 'emr.s.currentEncounter' | translate }}
        </h2>
        @if (encounter(); as e) {
          <span
            class="pf-pill"
            [class]="
              e.status === 'InProgress' ? 'pf-pill--success' : 'pf-pill--info'
            "
          >
            @if (e.status === 'InProgress') {
              <i class="pi pi-sync" aria-hidden="true"></i
              >{{ 'emr.s.ongoing' | translate }}
            } @else {
              {{ e.status | emrEnum }}
            }
          </span>
        }
        <span class="pf-card__end">
          <button
            type="button"
            class="pf-outline"
            (click)="openTab.emit('encounters')"
          >
            {{
              (encounter() ? 'emr.s.openEncounter' : 'emr.s.viewEncounters')
                | translate
            }}
          </button>
        </span>
      </header>

      @if (encounter(); as e) {
        <dl class="enc-facts">
          <div>
            <dt>{{ 'emr.s.visitType' | translate }}</dt>
            <dd>{{ e.encounterType | emrEnum }}</dd>
          </div>
          <div>
            <dt>{{ 'emr.s.department' | translate }}</dt>
            <dd>{{ department() || '—' }}</dd>
          </div>
          <div>
            <dt>{{ 'emr.s.facility' | translate }}</dt>
            <dd>{{ e.facility }}</dd>
          </div>
          <div>
            <dt>{{ 'emr.s.attendingPhysician' | translate }}</dt>
            <dd class="enc-facts__doctor">{{ e.providerName || '—' }}</dd>
          </div>
        </dl>
      } @else {
        <p class="pf-empty">
          {{ 'emr.s.noOpenEncounter2' | translate }} ·
          {{ 'emr.s.historicalChartView' | translate }}
        </p>
      }

      <button
        type="button"
        class="enc-next"
        (click)="openTab.emit('followUps')"
      >
        <span class="pf-badge pf-badge--solid" aria-hidden="true"
          ><i class="pi pi-calendar-clock"></i
        ></span>
        <span class="enc-next__text">
          <strong>{{ 'emr.s.nextFollowUp' | translate }}</strong>
          @if (nextFollowUp(); as f) {
            <span
              >{{ formatDay(f.recommendedDate, lang()) }} ·
              {{ f.specialty }}</span
            >
          } @else {
            <span>{{ 'emr.s.noFollowUpPlanned' | translate }}</span>
          }
        </span>
        <i class="pi pi-chevron-right enc-next__chevron" aria-hidden="true"></i>
      </button>
    </section>
  `,
  styles: `
    .enc-facts {
      display: grid;
      grid-template-columns: repeat(auto-fit, minmax(130px, 1fr));
      gap: var(--gl-space-3) var(--gl-space-5);
      margin: 0;

      dt {
        color: var(--gl-color-text-muted);
        font-size: 14px;
        font-weight: 500;
        line-height: 22px;
      }

      dd {
        margin: 5px 0 0;
        font-size: 12px;
        font-weight: 600;
        line-height: 22px;
      }
    }

    .enc-facts__doctor {
      color: var(--gl-color-primary);
    }

    .enc-next {
      display: flex;
      align-items: center;
      gap: 20px;
      width: 100%;
      padding: 16px 24px;
      border: 0;
      border-radius: 5px;
      background: var(--gl-color-canvas);
      font: inherit;
      text-align: start;
      cursor: pointer;

      &:hover {
        background: var(--gl-color-accent-lighter);
      }
    }

    .enc-next__text {
      display: flex;
      flex-direction: column;
      font-size: 12px;
      line-height: 22px;

      strong {
        color: var(--gl-color-primary);
        font-weight: 700;
      }

      span {
        color: var(--gl-color-primary);
        font-weight: 600;
      }
    }

    .enc-next__chevron {
      margin-inline-start: auto;
      color: var(--gl-color-accent-strong);

      :host-context([dir='rtl']) & {
        transform: scaleX(-1);
      }
    }
  `,
})
export class EncounterCardComponent {
  readonly encounter = input<PatientChartEncounter | null>(null);
  readonly nextFollowUp = input<FollowUp | null>(null);
  readonly openTab = output<string>();

  private readonly translate = inject(TranslateService);

  protected readonly formatDay = formatDay;
  protected readonly lang = computed(() => this.translate.currentLang());

  protected readonly department = computed(() => {
    const e = this.encounter();

    if (!e) {
      return '';
    }

    return (
      (this.lang() === 'ar' ? e.departmentNameAr : e.departmentNameEn) ??
      e.departmentNameEn ??
      e.department ??
      ''
    );
  });
}
