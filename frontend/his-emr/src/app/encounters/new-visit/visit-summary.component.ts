import { ChangeDetectionStrategy, Component, input } from '@angular/core';
import { TranslatePipe } from '@ngx-translate/core';
import { InjuryDraft, lateralityKey } from './injury.models';

/** The visit as it will be opened, in display form. */
export interface VisitSummaryDetails {
  encounterType: string;
  department: string | null;
  facility: string | null;
  physician: string | null;
  reason: string | null;
  chiefComplaint: string;
  /** "No -- outpatient" or the ward/room/bed the patient will be admitted to. */
  stay: string;
}

/** The last step: what is about to be opened and recorded, read back before it is. */
@Component({
  selector: 'his-emr-visit-summary',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [TranslatePipe],
  template: `
    <dl class="summary">
      <div><dt>{{ 'emr.s.visitType' | translate }}</dt><dd>{{ details().encounterType }}</dd></div>
      <div><dt>{{ 'emr.s.department' | translate }}</dt><dd>{{ details().department ?? '—' }}</dd></div>
      <div><dt>{{ 'emr.s.facility' | translate }}</dt><dd>{{ details().facility }}</dd></div>
      <div><dt>{{ 'emr.s.attendingPhysician' | translate }}</dt><dd>{{ details().physician }}</dd></div>
      <div><dt>{{ 'emr.s.reasonForVisit' | translate }}</dt><dd>{{ details().reason }}</dd></div>
      <div><dt>{{ 'emr.s.hospitalStay' | translate }}</dt><dd>{{ details().stay }}</dd></div>
      <div class="summary__wide">
        <dt>{{ 'emr.s.chiefComplaint' | translate }}</dt>
        <dd>{{ details().chiefComplaint }}</dd>
      </div>
    </dl>

    <h3 class="summary__heading">{{ 'emr.s.injuryDetails' | translate }}</h3>
    @if (injuries().length) {
      <ul class="summary__injuries" role="list">
        @for (injury of injuries(); track $index) {
          <li>
            <strong>
              {{ injury.region.labelKey | translate }}
              @if (injury.laterality !== 'NotApplicable') {
                ({{ lateralityKey(injury.laterality) | translate }})
              }
            </strong>
            <span>{{ injury.injuryType.nameEn }}</span>
            <span>{{ 'emr.s.painLevel' | translate }}: {{ injury.painScore }}/10</span>
            <span>{{ 'emr.s.swelling' | translate }}: {{ (injury.swelling ? 'emr.s.yes' : 'emr.s.no') | translate }}</span>
            <span>{{ 'emr.s.rangeOfMotion' | translate }}: {{ injury.rangeOfMotion.nameEn }}</span>
            <p>{{ injury.description }}</p>
          </li>
        }
      </ul>
    } @else {
      <p class="summary__empty">{{ 'emr.s.noInjuriesRecorded' | translate }}</p>
    }
  `,
  styleUrl: './visit-summary.component.scss',
})
export class VisitSummaryComponent {
  readonly details = input.required<VisitSummaryDetails>();
  readonly injuries = input.required<readonly InjuryDraft[]>();

  protected readonly lateralityKey = lateralityKey;
}
