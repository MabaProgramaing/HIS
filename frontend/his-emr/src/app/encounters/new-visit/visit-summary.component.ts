import { ChangeDetectionStrategy, Component, input } from '@angular/core';
import { TranslatePipe } from '@ngx-translate/core';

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

  `,
  styleUrl: './visit-summary.component.scss',
})
export class VisitSummaryComponent {
  readonly details = input.required<VisitSummaryDetails>();
}
