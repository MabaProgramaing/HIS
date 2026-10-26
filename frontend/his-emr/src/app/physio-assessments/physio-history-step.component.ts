import { ChangeDetectionStrategy, Component, computed, inject, input, output } from '@angular/core';
import { FormsModule } from '@angular/forms';
import { TranslatePipe, TranslateService } from '@ngx-translate/core';
import { SelectModule } from 'primeng/select';
import { PhysioChoiceComponent } from './physio-controls';
import { PHYSIO_CATALOGS, PhysioContent, PhysioHistory, YesNoNote } from './physio-assessment.models';
import { PhysioCatalogItems } from './physio-assessment.service';
import { catalogOptions, enumOptions, numberOrNull, yesNoOptions } from './physio-form';

/** What the chart already holds about the patient, shown beside the history instead of being typed again. */
export interface PhysioChartFacts {
  medications: string[];
  allergies: string[];
  vitals: string | null;
  balance: string | null;
  tone: string[];
}

type NoteKey = 'cardiac' | 'previousInjuries' | 'surgeries' | 'hereditary';
type FlagKey = 'tuberculosis' | 'asthma' | 'consanguinity' | 'familySupport';

/** Past, family, personal and social history; medications and allergies come from their own sections. */
@Component({
  selector: 'his-emr-pa-history-step',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [TranslatePipe, FormsModule, SelectModule, PhysioChoiceComponent],
  template: `
    <div class="pa-grid2">
      <section class="pa-card">
        <h3 class="pa-h">{{ 'emr.pa.pastHistory' | translate }}</h3>
        @for (flag of pastFlags; track flag) {
          <div class="pa-yn">
            <span>{{ 'emr.pa.' + flag | translate }}</span>
            <his-emr-pa-choice [options]="yesNo()" [value]="history()[flag]" [label]="'emr.pa.' + flag | translate" (valueChange)="setFlag(flag, $event)" />
          </div>
        }
        <div class="pa-yn">
          <span>{{ 'emr.pa.bloodPressure' | translate }}</span>
          <his-emr-pa-choice [options]="bloodPressure()" [value]="history().bloodPressure" (valueChange)="patch({ bloodPressure: $event })" />
        </div>
        <div class="pa-yn">
          <span>{{ 'emr.pa.diabetes' | translate }}</span>
          <his-emr-pa-choice [options]="diabetes()" [value]="history().diabetes" (valueChange)="patch({ diabetes: $event })" />
        </div>
        @for (key of pastNotes; track key) {
          <div class="pa-yn">
            <span>{{ 'emr.pa.' + key | translate }}</span>
            <his-emr-pa-choice [options]="yesNo()" [value]="history()[key]?.answer" [label]="'emr.pa.' + key | translate" (valueChange)="setAnswer(key, $event)" />
            @if (history()[key]?.answer === true) {
              <input class="pa-input pa-yn__note" maxlength="300" [placeholder]="'emr.pa.explain' | translate" [attr.aria-label]="'emr.pa.explain' | translate"
                [ngModel]="history()[key]?.note ?? ''" (ngModelChange)="setNote(key, $event)" />
            }
          </div>
        }
      </section>

      <div class="pa-stack">
        <section class="pa-card">
          <h3 class="pa-h">{{ 'emr.pa.medicalHistory' | translate }} <span class="pa-from">{{ 'emr.pa.fromChart' | translate }}</span></h3>
          <p class="pa-muted">{{ 'emr.pa.medicalHistoryHint' | translate }}</p>
          <ul class="pa-list">
            @for (medication of facts().medications; track medication) {
              <li>{{ medication }}</li>
            } @empty {
              <li class="pa-muted">{{ 'emr.pa.noMedications' | translate }}</li>
            }
            @for (allergy of facts().allergies; track allergy) {
              <li class="pa-danger">{{ 'emr.pa.allergy' | translate: { allergen: allergy } }}</li>
            }
          </ul>
          <button type="button" class="pa-link" (click)="openTab.emit('medications')">{{ 'emr.pa.openMedications' | translate }}</button>
        </section>

        <section class="pa-card">
          <h3 class="pa-h">{{ 'emr.pa.familyPersonal' | translate }}</h3>
          <div class="pa-yn">
            <span>{{ 'emr.pa.hereditary' | translate }}</span>
            <his-emr-pa-choice [options]="yesNo()" [value]="history().hereditary?.answer" (valueChange)="setAnswer('hereditary', $event)" />
            @if (history().hereditary?.answer === true) {
              <input class="pa-input pa-yn__note" maxlength="300" [placeholder]="'emr.pa.explain' | translate" [attr.aria-label]="'emr.pa.explain' | translate"
                [ngModel]="history().hereditary?.note ?? ''" (ngModelChange)="setNote('hereditary', $event)" />
            }
          </div>
          <div class="pa-yn">
            <span>{{ 'emr.pa.consanguinity' | translate }}</span>
            <his-emr-pa-choice [options]="yesNo()" [value]="history().consanguinity" (valueChange)="setFlag('consanguinity', $event)" />
          </div>
          <div class="pa-yn">
            <span>{{ 'emr.pa.smoking' | translate }}</span>
            <span class="pa-row">
              <input class="pa-input pa-input--n" type="number" min="0" max="200" dir="ltr" [attr.aria-label]="'emr.pa.cigarettesPerDay' | translate"
                [ngModel]="history().cigarettesPerDay ?? null" (ngModelChange)="patch({ cigarettesPerDay: number($event) })" />
              <span class="pa-muted">{{ 'emr.pa.perDaySince' | translate }}</span>
              <input class="pa-input" type="month" [attr.aria-label]="'emr.pa.since' | translate"
                [ngModel]="month(history().smokingSince)" (ngModelChange)="patch({ smokingSince: firstOfMonth($event) })" />
            </span>
          </div>
          <div class="pa-yn">
            <span>{{ 'emr.pa.alcohol' | translate }}</span>
            <span class="pa-row">
              <his-emr-pa-choice [options]="alcohol()" [value]="history().alcohol" (valueChange)="patch({ alcohol: $event })" />
              @if (history().alcohol === 'Regular' || history().alcohol === 'Occasional') {
                <input class="pa-input" type="month" [attr.aria-label]="'emr.pa.since' | translate"
                  [ngModel]="month(history().alcoholSince)" (ngModelChange)="patch({ alcoholSince: firstOfMonth($event) })" />
              }
            </span>
          </div>
        </section>

        <section class="pa-card">
          <h3 class="pa-h">{{ 'emr.pa.socialHistory' | translate }}</h3>
          <div class="pa-grid2">
            <div class="pa-field">
              <label class="pa-label" for="pa-occupation">{{ 'emr.pa.occupation' | translate }}</label>
              <p-select inputId="pa-occupation" [options]="occupations()" optionLabel="label" optionValue="id" [filter]="true" [showClear]="true" appendTo="body"
                [placeholder]="'emr.s.select' | translate" [ngModel]="history().occupationId ?? null" (ngModelChange)="patch({ occupationId: $event ?? null })" />
            </div>
            <label class="pa-field">
              <span class="pa-label">{{ 'emr.pa.hobbies' | translate }}</span>
              <input class="pa-input" maxlength="300" [ngModel]="history().hobbies ?? ''" (ngModelChange)="patch({ hobbies: $event || null })" />
            </label>
            <label class="pa-field">
              <span class="pa-label">{{ 'emr.pa.homeFloor' | translate }}</span>
              <input class="pa-input" type="number" min="0" max="100" dir="ltr" [ngModel]="history().homeFloor ?? null" (ngModelChange)="patch({ homeFloor: number($event) })" />
            </label>
            <label class="pa-field">
              <span class="pa-label">{{ 'emr.pa.homeStairs' | translate }}</span>
              <input class="pa-input" type="number" min="0" max="1000" dir="ltr" [ngModel]="history().homeStairs ?? null" (ngModelChange)="patch({ homeStairs: number($event) })" />
            </label>
            <div class="pa-field">
              <span class="pa-label">{{ 'emr.pa.maritalStatus' | translate }}</span>
              <his-emr-pa-choice [options]="marital()" [value]="history().maritalStatus" (valueChange)="patch({ maritalStatus: $event })" />
            </div>
            <div class="pa-field">
              <span class="pa-label">{{ 'emr.pa.children' | translate }}</span>
              <span class="pa-row">
                <input class="pa-input pa-input--n" type="number" min="0" max="30" dir="ltr" [attr.aria-label]="'emr.pa.sons' | translate" [placeholder]="'emr.pa.sons' | translate"
                  [ngModel]="history().sons ?? null" (ngModelChange)="patch({ sons: number($event) })" />
                <input class="pa-input pa-input--n" type="number" min="0" max="30" dir="ltr" [attr.aria-label]="'emr.pa.daughters' | translate" [placeholder]="'emr.pa.daughters' | translate"
                  [ngModel]="history().daughters ?? null" (ngModelChange)="patch({ daughters: number($event) })" />
              </span>
            </div>
            <div class="pa-field">
              <span class="pa-label">{{ 'emr.pa.familySupport' | translate }}</span>
              <his-emr-pa-choice [options]="support()" [value]="history().familySupport" (valueChange)="setFlag('familySupport', $event)" />
            </div>
            <div class="pa-field">
              <span class="pa-label">{{ 'emr.pa.socioeconomic' | translate }}</span>
              <his-emr-pa-choice [options]="economic()" [value]="history().socioeconomic" (valueChange)="patch({ socioeconomic: $event })" />
            </div>
          </div>
          <label class="pa-field">
            <span class="pa-label">{{ 'emr.pa.functionalHistory' | translate }}</span>
            <textarea class="pa-textarea" rows="2" maxlength="2000" [ngModel]="history().functionalHistory ?? ''" (ngModelChange)="patch({ functionalHistory: $event || null })"></textarea>
          </label>
        </section>
      </div>
    </div>
  `,
})
export class PhysioHistoryStepComponent {
  readonly content = input.required<PhysioContent>();
  readonly catalogItems = input.required<PhysioCatalogItems>();
  readonly facts = input.required<PhysioChartFacts>();
  readonly contentChange = output<PhysioContent>();
  readonly openTab = output<string>();

  private readonly translate = inject(TranslateService);

  protected readonly pastFlags: FlagKey[] = ['tuberculosis', 'asthma'];
  protected readonly pastNotes: NoteKey[] = ['cardiac', 'previousInjuries', 'surgeries'];
  protected readonly number = numberOrNull;

  protected readonly history = computed<PhysioHistory>(() => this.content().history ?? {});
  protected readonly yesNo = computed(() => yesNoOptions(this.translate));
  protected readonly bloodPressure = computed(() => enumOptions(this.translate, 'bp', ['High', 'Low', 'Normal'] as const));
  protected readonly diabetes = computed(() => enumOptions(this.translate, 'dm', ['Type1', 'Type2', 'None'] as const));
  protected readonly alcohol = computed(() => enumOptions(this.translate, 'alcohol', ['None', 'Regular', 'Occasional'] as const));
  protected readonly marital = computed(() => enumOptions(this.translate, 'marital', ['Single', 'Married', 'Divorced', 'Widowed'] as const));
  protected readonly economic = computed(() => enumOptions(this.translate, 'economic', ['Poor', 'Fair', 'Good', 'Excellent'] as const));
  protected readonly support = computed(() => {
    this.translate.currentLang();
    return [
      { value: true, label: this.translate.instant('emr.pa.supported') },
      { value: false, label: this.translate.instant('emr.pa.notSupported') },
    ];
  });
  protected readonly occupations = computed(() =>
    catalogOptions(this.catalogItems(), PHYSIO_CATALOGS.occupation, this.translate.currentLang() === 'ar'),
  );

  protected patch(change: Partial<PhysioHistory>): void {
    this.contentChange.emit({ ...this.content(), history: { ...this.history(), ...change } });
  }

  protected setFlag(key: FlagKey, value: boolean | null): void {
    this.patch({ [key]: value });
  }

  /** An explanation is kept only behind a Yes. */
  protected setAnswer(key: NoteKey, answer: boolean | null): void {
    const current: YesNoNote | null | undefined = this.history()[key];
    this.patch({ [key]: answer === null ? null : { answer, note: answer ? (current?.note ?? null) : null } });
  }

  protected setNote(key: NoteKey, note: string): void {
    this.patch({ [key]: { answer: true, note: note || null } });
  }

  protected month(date: string | null | undefined): string {
    return date ? date.slice(0, 7) : '';
  }

  protected firstOfMonth(month: string): string | null {
    return /^\d{4}-\d{2}$/.test(month) ? `${month}-01` : null;
  }
}
