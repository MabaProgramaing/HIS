import { ChangeDetectionStrategy, Component, inject, input } from '@angular/core';
import { TranslatePipe, TranslateService } from '@ngx-translate/core';
import { MessageModule } from 'primeng/message';
import { TagModule } from 'primeng/tag';
import { PatientParameter, PatientParameters } from '../queue/queue.models';
import { ageInDays, freshnessTone } from '../queue/patient-parameters';

/**
 * The dosing parameters card (HIS-055, extracted by HIS-172).
 *
 * <p>
 * <b>A missing parameter is shown, not omitted.</b> "Not on the chart" is the answer a pharmacist needs
 * before dosing by weight — an absent row would read as a parameter nobody needed.
 * </p>
 *
 * <p>
 * The freshness tone and the age sentence come from the queue's own
 * <code>patient-parameters</code> helpers rather than from a second opinion here, so this card and the
 * order-review page that also reads them cannot disagree about when a weight is too old.
 * </p>
 */
@Component({
  selector: 'his-pharmacy-profile-parameters',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [MessageModule, TagModule, TranslatePipe],
  template: `
    <section class="parameters" aria-labelledby="profile-parameters-title">
      <h2 class="parameters__title" id="profile-parameters-title">{{ 'parameters.title' | translate }}</h2>

      <p class="parameters__muted">
        @if (parameters().biologicalSex) {
          {{ parameters().biologicalSex }}
        }
        @if (parameters().isPaediatric) {
          · <strong>{{ 'parameters.paediatric' | translate }}</strong>
        }
        @if (parameters().bodySurfaceAreaM2 !== null) {
          · {{ 'parameters.bsa' | translate }} {{ parameters().bodySurfaceAreaM2 }} m²
        }
        @if (parameters().estimatedCreatinineClearanceMlMin !== null) {
          · {{ 'parameters.crcl' | translate }} {{ parameters().estimatedCreatinineClearanceMlMin }} mL/min
        }
      </p>

      <div class="parameters__grid">
        @for (parameter of parameters().parameters; track parameter.kind) {
          <div class="parameters__item" [class.parameters__item--required]="parameter.required">
            <span class="parameters__muted">{{ 'parameters.kind.' + parameter.kind | translate }}</span>
            <strong>
              @if (parameter.value !== null) {
                {{ parameter.value }} {{ parameter.unit }}
              } @else {
                {{ 'parameters.notOnChart' | translate }}
              }
            </strong>
            <p-tag [severity]="tone(parameter)" [value]="ageLabel(parameter)" />
          </div>
        }
      </div>

      @if (parameters().verificationBlocked) {
        <p-message severity="error" [closable]="false">
          <strong>{{ 'parameters.blocked' | translate }}</strong>
          <ul class="parameters__list">
            @for (reason of parameters().blockingReasons; track reason) {
              <li>{{ reason }}</li>
            }
          </ul>
        </p-message>
      }
    </section>
  `,
  styleUrl: './profile-parameters.component.scss',
})
export class ProfileParametersComponent {
  private readonly translate = inject(TranslateService);

  readonly parameters = input.required<PatientParameters>();

  protected readonly tone = freshnessTone;

  protected ageLabel(parameter: PatientParameter): string {
    if (parameter.freshness === 'Missing') {
      return this.translate.instant('parameters.missing');
    }

    const days = ageInDays(parameter.measuredAt) ?? 0;

    return this.translate.instant(
      parameter.freshness === 'Fresh' ? 'parameters.ageFresh' : 'parameters.ageStale',
      { days },
    );
  }
}
