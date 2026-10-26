import { ChangeDetectionStrategy, Component, computed, inject, input, output } from '@angular/core';
import { FormsModule } from '@angular/forms';
import { TranslatePipe, TranslateService } from '@ngx-translate/core';
import { SelectModule } from 'primeng/select';
import { PhysioChipsComponent, PhysioChoiceComponent } from './physio-controls';
import { GoalTerm, HomeExercise, IcfCategory, PHYSIO_CATALOGS, PhysioContent, PhysioGoal, PhysioPlan } from './physio-assessment.models';
import { PhysioCatalogItems } from './physio-assessment.service';
import { catalogOptions, enumOptions, numberOrNull } from './physio-form';

const ICF: IcfCategory[] = ['BodyFunction', 'Activity', 'Participation', 'Environmental', 'Personal'];

/** The summary and ICF analysis, the goals (a goal can become a care plan), the treatment plan and the home programme. */
@Component({
  selector: 'his-emr-pa-plan-step',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [TranslatePipe, FormsModule, SelectModule, PhysioChipsComponent, PhysioChoiceComponent],
  template: `
    <div class="pa-grid2">
      <section class="pa-card pa-stack">
        <label class="pa-field">
          <span class="pa-h">{{ 'emr.pa.summary' | translate }}</span>
          <textarea class="pa-textarea" rows="3" maxlength="2000" [ngModel]="plan().summary ?? ''" (ngModelChange)="patch({ summary: $event || null })"></textarea>
        </label>
        <h3 class="pa-h">{{ 'emr.pa.icf' | translate }}</h3>
        @for (category of icf; track category) {
          <div class="pa-field" [attr.data-icf]="category">
            <span class="pa-label">{{ 'emr.pa.icf' + category | translate }}</span>
            <div class="pa-chips">
              @for (entry of entries(category); track entry.index) {
                <span class="pa-chip pa-chip--on pa-chip--static">
                  {{ entry.text }}
                  <button type="button" class="pa-chip__x" (click)="removeIcf(entry.index)" [attr.aria-label]="'emr.pa.remove' | translate"><i class="pi pi-times" aria-hidden="true"></i></button>
                </span>
              }
              <input class="pa-input pa-input--grow" maxlength="300" [placeholder]="'emr.pa.addIcf' | translate" [attr.aria-label]="'emr.pa.icf' + category | translate"
                (keydown.enter)="addIcf(category, $any($event.target)); $event.preventDefault()" (blur)="addIcf(category, $any($event.target))" />
            </div>
          </div>
        }
      </section>

      <div class="pa-stack">
        <section class="pa-card">
          <h3 class="pa-h">{{ 'emr.pa.goals' | translate }}</h3>
          <p class="pa-muted">{{ 'emr.pa.goalsHint' | translate }}</p>
          @for (goal of goals(); track $index; let i = $index) {
            <div class="pa-goal" [attr.data-goal]="i">
              <input class="pa-input pa-input--grow" maxlength="300" [attr.aria-label]="'emr.pa.goal' | translate" [ngModel]="goal.text" (ngModelChange)="updateGoal(i, { text: $event })" />
              <his-emr-pa-choice [options]="terms()" [value]="goal.term" (valueChange)="updateGoal(i, { term: $event ?? goal.term })" />
              <input class="pa-input" type="date" [attr.aria-label]="'emr.pa.targetDate' | translate" [ngModel]="goal.targetDate ?? ''" (ngModelChange)="updateGoal(i, { targetDate: $event || null })" />
              @if (goal.carePlanId) {
                <button type="button" class="pa-from" (click)="openTab.emit('carePlans')">{{ 'emr.pa.carePlanLinked' | translate }}</button>
              } @else {
                <button type="button" class="pa-link" [disabled]="!goal.text.trim() || readonly()" (click)="linkGoal.emit(i)">{{ 'emr.pa.makeCarePlan' | translate }}</button>
              }
              <button type="button" class="pa-icon" (click)="removeGoal(i)" [attr.aria-label]="'emr.pa.remove' | translate"><i class="pi pi-times" aria-hidden="true"></i></button>
            </div>
          }
          <button type="button" class="pa-chip pa-gap" (click)="addGoal()">+ {{ 'emr.pa.addGoal' | translate }}</button>
        </section>

        <section class="pa-card">
          <h3 class="pa-h">{{ 'emr.pa.treatmentPlan' | translate }}</h3>
          <his-emr-pa-chips [options]="interventions()" [selected]="plan().interventionIds" [label]="'emr.pa.treatmentPlan' | translate" (selectedChange)="patch({ interventionIds: $event })" />
          <div class="pa-row pa-gap">
            <span class="pa-label">{{ 'emr.pa.frequency' | translate }}</span>
            <input class="pa-input pa-input--n" type="number" min="1" max="14" dir="ltr" [attr.aria-label]="'emr.pa.sessionsPerWeek' | translate"
              [ngModel]="plan().sessionsPerWeek ?? null" (ngModelChange)="patch({ sessionsPerWeek: number($event) })" />
            <span class="pa-muted">{{ 'emr.pa.sessionsPerWeekFor' | translate }}</span>
            <input class="pa-input pa-input--n" type="number" min="1" max="104" dir="ltr" [attr.aria-label]="'emr.pa.weeks' | translate"
              [ngModel]="plan().weeks ?? null" (ngModelChange)="patch({ weeks: number($event) })" />
            <span class="pa-muted">{{ 'emr.pa.weeks' | translate }}</span>
          </div>
        </section>

        <section class="pa-card">
          <h3 class="pa-h">{{ 'emr.pa.homeProgramme' | translate }}</h3>
          @for (row of homeRows(); track $index; let i = $index) {
            <div class="pa-goal" [attr.data-exercise]="row.code">
              <span class="pa-grow">{{ row.name }}</span>
              <label class="pa-row pa-muted">{{ 'emr.pa.sets' | translate }}
                <input class="pa-input pa-input--n" type="number" min="1" max="20" dir="ltr" [ngModel]="row.entry.sets ?? null" (ngModelChange)="updateExercise(i, { sets: number($event) })" /></label>
              <label class="pa-row pa-muted">{{ 'emr.pa.reps' | translate }}
                <input class="pa-input pa-input--n" type="number" min="1" max="200" dir="ltr" [ngModel]="row.entry.reps ?? null" (ngModelChange)="updateExercise(i, { reps: number($event) })" /></label>
              <label class="pa-row pa-muted">{{ 'emr.pa.timesPerDay' | translate }}
                <input class="pa-input pa-input--n" type="number" min="1" max="10" dir="ltr" [ngModel]="row.entry.timesPerDay ?? null" (ngModelChange)="updateExercise(i, { timesPerDay: number($event) })" /></label>
              <button type="button" class="pa-icon" (click)="removeExercise(i)" [attr.aria-label]="'emr.pa.remove' | translate"><i class="pi pi-times" aria-hidden="true"></i></button>
            </div>
          }
          <p-select class="pa-gap" [options]="exercises()" optionLabel="label" optionValue="id" [filter]="true" appendTo="body" [placeholder]="'emr.pa.addExercise' | translate"
            [ngModel]="null" (ngModelChange)="addExercise($event)" />
        </section>
      </div>
    </div>
  `,
})
export class PhysioPlanStepComponent {
  readonly content = input.required<PhysioContent>();
  readonly catalogItems = input.required<PhysioCatalogItems>();
  readonly readonly = input(false);
  readonly contentChange = output<PhysioContent>();
  readonly linkGoal = output<number>();
  readonly openTab = output<string>();

  private readonly translate = inject(TranslateService);

  protected readonly icf = ICF;
  protected readonly number = numberOrNull;
  protected readonly plan = computed<PhysioPlan>(() => this.content().plan ?? {});
  protected readonly goals = computed(() => this.plan().goals ?? []);
  protected readonly terms = computed(() => enumOptions(this.translate, 'term', ['Short', 'Long'] as const));
  protected readonly interventions = computed(() =>
    catalogOptions(this.catalogItems(), PHYSIO_CATALOGS.intervention, this.translate.currentLang() === 'ar'),
  );
  protected readonly exercises = computed(() =>
    catalogOptions(this.catalogItems(), PHYSIO_CATALOGS.homeExercise, this.translate.currentLang() === 'ar'),
  );
  protected readonly homeRows = computed(() =>
    (this.plan().homeProgramme ?? []).map((entry) => {
      const exercise = this.exercises().find((e) => e.id === entry.exerciseId);
      return { entry, name: exercise?.label ?? '', code: exercise?.code ?? '' };
    }),
  );

  protected entries(category: IcfCategory) {
    return (this.plan().icf ?? []).map((entry, index) => ({ ...entry, index })).filter((entry) => entry.category === category);
  }

  protected patch(change: Partial<PhysioPlan>): void {
    this.contentChange.emit({ ...this.content(), plan: { ...this.plan(), ...change } });
  }

  protected addIcf(category: IcfCategory, input: HTMLInputElement): void {
    const text = input.value.trim();
    if (!text) {
      return;
    }
    input.value = '';
    this.patch({ icf: [...(this.plan().icf ?? []), { category, text }] });
  }

  protected removeIcf(index: number): void {
    this.patch({ icf: (this.plan().icf ?? []).filter((_, i) => i !== index) });
  }

  protected addGoal(): void {
    const term: GoalTerm = this.goals().some((g) => g.term === 'Short') ? 'Long' : 'Short';
    this.patch({ goals: [...this.goals(), { text: '', term }] });
  }

  protected updateGoal(index: number, change: Partial<PhysioGoal>): void {
    this.patch({ goals: this.goals().map((g, i) => (i === index ? { ...g, ...change } : g)) });
  }

  protected removeGoal(index: number): void {
    this.patch({ goals: this.goals().filter((_, i) => i !== index) });
  }

  protected addExercise(id: string | null): void {
    const rows = this.plan().homeProgramme ?? [];
    if (!id || rows.some((r) => r.exerciseId === id)) {
      return;
    }
    this.patch({ homeProgramme: [...rows, { exerciseId: id, sets: 3, reps: 10, timesPerDay: 1 }] });
  }

  protected updateExercise(index: number, change: Partial<HomeExercise>): void {
    this.patch({ homeProgramme: (this.plan().homeProgramme ?? []).map((r, i) => (i === index ? { ...r, ...change } : r)) });
  }

  protected removeExercise(index: number): void {
    this.patch({ homeProgramme: (this.plan().homeProgramme ?? []).filter((_, i) => i !== index) });
  }
}
