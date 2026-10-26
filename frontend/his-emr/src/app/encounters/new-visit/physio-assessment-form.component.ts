import { ChangeDetectionStrategy, Component, model } from '@angular/core';
import { FormsModule } from '@angular/forms';
import { TranslatePipe } from '@ngx-translate/core';
import { PainSiteDiagramComponent } from './pain-site-diagram.component';
import {
  PaChecksComponent,
  PaChoiceComponent,
  PaDurationComponent,
  PaMonthYearComponent,
  PaNumberComponent,
  PaTextComponent,
  PaYesNoExplainComponent,
} from './physio-fields.component';
import {
  ALCOHOL_PATTERNS,
  ALLERGY_ANSWERS,
  BLOOD_PRESSURE,
  BodyView,
  CONDITIONS,
  DIABETES,
  END_FEEL,
  FAMILY_SUPPORT,
  MARITAL_STATUSES,
  MODES_OF_ONSET,
  newPainSite,
  PAIN_CHARACTERS,
  PAIN_TIMES,
  PainSite,
  PhysioAssessment,
  PHYSIO_IMAGES,
  POSTURE,
  SCAR,
  SEVERITY_NPRS,
  SKIN,
  SOCIOECONOMIC,
  SWELLING,
  SYMMETRY,
  TIME_NPRS,
  vasLevel,
  YES_NO,
} from './physio-assessment.models';

/**
 * The physiotherapy assessment, in the source form's order: 1 Subjective Examination (with the visit's chief
 * complaint, projected in by the page), 2-7 the histories, 8 Objective Examination (8.1-8.17), 9 Summary,
 * 10 ICF, 11 Goals, 12 Treatment plan, 13 Home programme.
 */
@Component({
  selector: 'his-emr-physio-assessment-form',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [
    FormsModule,
    TranslatePipe,
    PainSiteDiagramComponent,
    PaChecksComponent,
    PaChoiceComponent,
    PaDurationComponent,
    PaMonthYearComponent,
    PaNumberComponent,
    PaTextComponent,
    PaYesNoExplainComponent,
  ],
  templateUrl: './physio-assessment-form.component.html',
  styleUrl: './physio-assessment-form.component.scss',
})
export class PhysioAssessmentFormComponent {
  readonly assessment = model.required<PhysioAssessment>();

  protected readonly yesNo = YES_NO;
  protected readonly modesOfOnset = MODES_OF_ONSET;
  protected readonly conditions = CONDITIONS;
  protected readonly characters = PAIN_CHARACTERS;
  protected readonly painTimes = PAIN_TIMES;
  protected readonly timeNprs = TIME_NPRS;
  protected readonly severityNprs = SEVERITY_NPRS;
  protected readonly bloodPressure = BLOOD_PRESSURE;
  protected readonly diabetes = DIABETES;
  protected readonly alcoholPatterns = ALCOHOL_PATTERNS;
  protected readonly allergyAnswers = ALLERGY_ANSWERS;
  protected readonly maritalStatuses = MARITAL_STATUSES;
  protected readonly familySupport = FAMILY_SUPPORT;
  protected readonly socioeconomic = SOCIOECONOMIC;
  protected readonly posture = POSTURE;
  protected readonly symmetry = SYMMETRY;
  protected readonly skin = SKIN;
  protected readonly scar = SCAR;
  protected readonly swelling = SWELLING;
  protected readonly endFeel = END_FEEL;
  protected readonly vasScale = PHYSIO_IMAGES.vasScale;
  protected readonly vasLevel = vasLevel;
  protected readonly createSite = (view: BodyView, x: number, y: number): PainSite => newPainSite(view, x, y);

  /**
   * The assessment is one mutable document the page owns: the fields bind straight into it, and the page reads it
   * whole when the visit is started.
   */
  protected setTime(site: PainSite, key: (typeof PAIN_TIMES)[number]['key'], raw: string): void {
    site[key] = raw === '' ? null : Number(raw);
  }

  protected toNumber(raw: string): number | null {
    return raw === '' ? null : Number(raw);
  }
}
