import {
  ChangeDetectionStrategy,
  Component,
  computed,
  inject,
  input,
  output,
} from '@angular/core';
import { TranslatePipe, TranslateService } from '@ngx-translate/core';
import { CarePlan } from '../../care-plans/care-plan.models';
import { FollowUp } from '../../follow-ups/follow-up.service';
import { formatDay, formatWeekday } from './profile-format';

/** The latest thing written about how the patient is doing, and when. */
export interface ProgressSnippet {
  text: string;
  at: string | null;
}

/**
 * Profile card: what is being done for the patient and what comes next -- the active care plans'
 * interventions, the next follow-up, and the latest progress note -- each with its add action
 * (Figma "Treatment Plan & Follow-up").
 */
@Component({
  selector: 'his-emr-treatment-card',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [TranslatePipe],
  template: `
    <section class="pf-card">
      <header class="pf-card__head">
        <span class="pf-badge" aria-hidden="true"
          ><i class="pi pi-user-edit"></i
        ></span>
        <h2 class="pf-card__title pf-card__title--lg">
          {{ 'emr.s.treatmentPlanFollowUp' | translate }}
        </h2>
        <span class="pf-card__end">
          <button
            type="button"
            class="pf-link pf-link--lg"
            (click)="openTab.emit('carePlans')"
          >
            {{ 'emr.s.viewDetails' | translate }}
            <i class="pi pi-arrow-right" aria-hidden="true"></i>
          </button>
        </span>
      </header>

      <div class="trt">
        <article class="trt__tile pf-tile">
          <span class="pf-badge pf-badge--solid trt__icon" aria-hidden="true"
            ><i class="pi pi-clipboard"></i
          ></span>
          <div class="trt__body">
            <h3>{{ 'emr.s.currentTreatment' | translate }}</h3>
            @if (interventions().length > 0) {
              <ul>
                @for (item of interventions(); track $index) {
                  <li>{{ item }}</li>
                }
              </ul>
            } @else {
              <p>{{ 'emr.s.noActiveTreatmentPlan' | translate }}</p>
            }
            <button
              type="button"
              class="pf-outline pf-outline--sm pf-outline--fill"
              (click)="openTab.emit('carePlans')"
            >
              <i class="pi pi-plus" aria-hidden="true"></i
              >{{ 'emr.s.addTreatmentPlan' | translate }}
            </button>
          </div>
        </article>

        <article class="trt__tile pf-tile">
          <span class="pf-badge pf-badge--solid trt__icon" aria-hidden="true"
            ><i class="pi pi-calendar-clock"></i
          ></span>
          <div class="trt__body">
            <h3>{{ 'emr.s.nextFollowUp' | translate }}</h3>
            @if (nextFollowUp(); as f) {
              <p>{{ formatWeekday(f.recommendedDate, lang()) }}</p>
              <p>{{ formatDay(f.recommendedDate, lang()) }}</p>
              <p>{{ f.specialty }}</p>
            } @else {
              <p>{{ 'emr.s.noFollowUpPlanned' | translate }}</p>
            }
            <button
              type="button"
              class="pf-outline pf-outline--sm pf-outline--fill"
              (click)="openTab.emit('followUps')"
            >
              <i class="pi pi-plus" aria-hidden="true"></i
              >{{ 'emr.s.schedule' | translate }}
            </button>
          </div>
        </article>

        <article class="trt__tile pf-tile">
          <span class="pf-badge pf-badge--solid trt__icon" aria-hidden="true"
            ><i class="pi pi-chart-line"></i
          ></span>
          <div class="trt__body">
            <h3>{{ 'emr.s.progressNotes' | translate }}</h3>
            @if (progress(); as note) {
              <p class="trt__note">{{ note.text }}</p>
              @if (note.at) {
                <p class="trt__date">{{ formatDay(note.at, lang()) }}</p>
              }
            } @else {
              <p>{{ 'emr.s.noProgressRecorded' | translate }}</p>
            }
            <button
              type="button"
              class="pf-outline pf-outline--sm pf-outline--fill"
              (click)="openTab.emit('clinicalNotes')"
            >
              <i class="pi pi-plus" aria-hidden="true"></i
              >{{ 'emr.s.addNotes' | translate }}
            </button>
          </div>
        </article>
      </div>
    </section>
  `,
  styles: `
    .trt {
      display: grid;
      grid-template-columns: repeat(auto-fit, minmax(190px, 1fr));
      gap: 14px;
    }

    .trt__tile {
      display: flex;
      gap: 10px;
      min-height: 180px;
      padding: 19px 14px 13px;
    }

    .trt__icon {
      width: 32px;
      height: 32px;
      font-size: 15px;
    }

    .trt__body {
      display: flex;
      flex: 1;
      flex-direction: column;
      min-width: 0;

      h3 {
        margin: 2px 0 8px;
        color: var(--gl-color-primary);
        font-size: 14px;
        font-weight: 600;
        line-height: 22px;
      }

      p,
      li {
        margin: 0;
        color: var(--gl-color-text-muted);
        font-size: 12px;
        font-weight: 500;
        line-height: 22px;
      }

      ul {
        margin: 0;
        padding-inline-start: 18px;
      }

      .pf-outline {
        margin-top: auto;
        align-self: stretch;
      }
    }

    .trt__note {
      display: -webkit-box;
      overflow: hidden;
      -webkit-box-orient: vertical;
      -webkit-line-clamp: 3;
    }

    .trt__date {
      margin-bottom: var(--gl-space-2) !important;
      font-size: 11px !important;
    }
  `,
})
export class TreatmentCardComponent {
  readonly carePlans = input<readonly CarePlan[]>([]);
  readonly nextFollowUp = input<FollowUp | null>(null);
  readonly progress = input<ProgressSnippet | null>(null);
  readonly openTab = output<string>();

  private readonly translate = inject(TranslateService);

  protected readonly formatDay = formatDay;
  protected readonly formatWeekday = formatWeekday;
  protected readonly lang = computed(() => this.translate.currentLang());

  protected readonly interventions = computed(() =>
    this.carePlans()
      .map((plan) => plan.intervention)
      .slice(0, 4),
  );
}
