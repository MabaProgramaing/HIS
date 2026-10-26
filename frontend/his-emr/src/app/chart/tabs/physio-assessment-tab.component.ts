import { ChangeDetectionStrategy, Component, DestroyRef, Input, OnInit, computed, inject, output, signal } from '@angular/core';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { FormsModule } from '@angular/forms';
import { TranslatePipe, TranslateService } from '@ngx-translate/core';
import { ButtonComponent, PermissionService, ToastService } from '@greenland/his-shared';
import { Observable, Subject, catchError, concatMap, debounceTime, forkJoin, of, map } from 'rxjs';
import { ClinicalLookupComponent } from '../../clinical-reference/clinical-lookup.component';
import { ClinicalLookupItem, ClinicalLookupSource } from '../../clinical-reference/clinical-reference.service';
import { EmptyStateComponent } from '../../shared/empty-state.component';
import { EmrWhenPipe } from '../../shared/local-time';
import { AllergyService } from '../../allergies/allergy.service';
import { MedicationOrderService } from '../../medication-orders/medication-order.service';
import { VitalSignsService } from '../../vital-signs/vital-signs.service';
import { OutcomeMeasureService } from '../../outcome-measures/outcome-measure.service';
import { gradesOf } from '../../outcome-measures/outcome-measure.models';
import { CarePlanService } from '../../care-plans/care-plan.service';
import { PhysioAssessmentService, PhysioCatalogItems } from '../../physio-assessments/physio-assessment.service';
import {
  DurationUnit,
  PhysioAssessment,
  PhysioContent,
  PhysioReference,
  PhysioSubjective,
  painLevel,
  worstPain,
} from '../../physio-assessments/physio-assessment.models';
import { PhysioChoiceComponent } from '../../physio-assessments/physio-controls';
import { PhysioPainStepComponent } from '../../physio-assessments/physio-pain-step.component';
import { PhysioChartFacts, PhysioHistoryStepComponent } from '../../physio-assessments/physio-history-step.component';
import { PhysioObjectiveStepComponent } from '../../physio-assessments/physio-objective-step.component';
import { PhysioPlanStepComponent } from '../../physio-assessments/physio-plan-step.component';
import { durationUnits, enumOptions, numberOrNull } from '../../physio-assessments/physio-form';

type Step = 'subjective' | 'pain' | 'history' | 'objective' | 'plan';
const STEPS: Step[] = ['subjective', 'pain', 'history', 'objective', 'plan'];
const SAVE_DELAY_MS = 1200;

/**
 * The physiotherapy assessment: an initial assessment, then reassessments that each start from the last signed
 * one so every change reads against the value before it. Written in five steps -- the complaint, pain on the
 * body chart, history, the objective examination, and the analysis and plan -- saved as the therapist goes and
 * signed off once. A signed assessment is read-only; a wrong one is marked entered in error with a reason.
 */
@Component({
  selector: 'his-emr-physio-assessment-tab',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [
    TranslatePipe, FormsModule, ButtonComponent, ClinicalLookupComponent, EmptyStateComponent, EmrWhenPipe, PhysioChoiceComponent,
    PhysioPainStepComponent, PhysioHistoryStepComponent, PhysioObjectiveStepComponent, PhysioPlanStepComponent,
  ],
  template: `
    <div class="pa">
      @if (loading()) {
        <p class="pa-muted">{{ 'emr.s.loading' | translate }}</p>
      } @else {
        <div class="pa-row pa-row--between">
          <div class="pa-row" role="group" [attr.aria-label]="'emr.pa.assessments' | translate">
            @for (assessment of assessments(); track assessment.id) {
              <button type="button" class="pa-seg" [class.pa-seg--on]="assessment.id === selectedId()" [attr.data-assessment]="assessment.id" (click)="select(assessment.id)">
                {{ ('emr.pa.kind' + assessment.kind) | translate }} · {{ assessment.assessedAt | emrWhen: 'date' }}
                @if (assessment.enteredInErrorAt) {
                  <span class="pa-badge pa-badge--danger">{{ 'emr.pa.withdrawn' | translate }}</span>
                } @else if (assessment.status === 'Draft') {
                  <span class="pa-badge">{{ 'emr.pa.draft' | translate }}</span>
                }
              </button>
            }
          </div>
          @if (canWrite() && !draft()) {
            <gl-button [loading]="busy()" (pressed)="start()">{{ (hasFinal() ? 'emr.pa.reassess' : 'emr.pa.startAssessment') | translate }}</gl-button>
          }
        </div>

        @if (!selected()) {
          <his-emr-empty [message]="'emr.pa.none' | translate" [hint]="'emr.pa.noneHint' | translate" />
        } @else {
          @let current = selected()!;
          @if (current.kind === 'Reassessment' && previous()) {
            <p class="pa-note">{{ 'emr.pa.reassessmentNote' | translate: { date: (previous()!.assessedAt | emrWhen: 'date') } }}</p>
          }
          @if (current.enteredInErrorAt) {
            <p class="pa-note pa-note--danger">{{ 'emr.pa.enteredInError' | translate }}: {{ current.enteredInErrorReason }}</p>
          }

          <div class="pa-summary pa-card">
            <span>{{ summary() }}</span>
            <span class="pa-muted">{{ current.assessedByName ?? '' }}</span>
          </div>

          <nav class="pa-steps" [attr.aria-label]="'emr.pa.parts' | translate">
            @for (step of steps; track step; let i = $index) {
              <button type="button" class="pa-step" [class.pa-step--on]="step === activeStep()" [attr.aria-current]="step === activeStep() ? 'step' : null" (click)="activeStep.set(step)">
                {{ i + 1 }}. {{ 'emr.pa.step.' + step | translate }}
              </button>
            }
          </nav>

          <fieldset class="pa-fieldset" [disabled]="readonly()">
            @switch (activeStep()) {
              @case ('subjective') {
                <section class="pa-card pa-stack">
                  <label class="pa-field">
                    <span class="pa-label">{{ 'emr.pa.chiefComplaint' | translate }} <span class="pa-req">*</span></span>
                    <textarea class="pa-textarea" rows="2" maxlength="2000" data-field="chiefComplaint" [ngModel]="subjective().chiefComplaint ?? ''" (ngModelChange)="patchSubjective({ chiefComplaint: $event || null })"></textarea>
                  </label>
                  <div class="pa-field">
                    <span class="pa-label">{{ 'emr.pa.onset' | translate }}</span>
                    <div class="pa-row">
                      <input class="pa-input pa-input--n" type="number" min="0" max="1000" dir="ltr" [attr.aria-label]="'emr.pa.onset' | translate"
                        [ngModel]="subjective().onset?.value ?? null" (ngModelChange)="setOnset($event, subjective().onset?.unit ?? 'Months')" />
                      <his-emr-pa-choice [options]="units()" [value]="subjective().onset?.unit" (valueChange)="setOnset(subjective().onset?.value ?? 1, $event)" />
                    </div>
                  </div>
                  <div class="pa-field">
                    <span class="pa-label">{{ 'emr.pa.mode' | translate }}</span>
                    <his-emr-pa-choice [options]="modes()" [value]="subjective().mode" (valueChange)="patchSubjective({ mode: $event })" />
                  </div>
                  <label class="pa-field">
                    <span class="pa-label">{{ 'emr.pa.mechanism' | translate }}</span>
                    <textarea class="pa-textarea" rows="2" maxlength="2000" [ngModel]="subjective().mechanism ?? ''" (ngModelChange)="patchSubjective({ mechanism: $event || null })"></textarea>
                  </label>
                  <div class="pa-field">
                    <span class="pa-label">{{ 'emr.pa.condition' | translate }}</span>
                    <his-emr-pa-choice [options]="conditions()" [value]="subjective().condition" (valueChange)="patchSubjective({ condition: $event })" />
                  </div>
                </section>
              }
              @case ('pain') {
                <his-emr-pa-pain-step [content]="content()" [previous]="previousContent()" [catalogItems]="catalogs()!" [reference]="reference()!" [readonly]="readonly()" (contentChange)="edit($event)" />
              }
              @case ('history') {
                <his-emr-pa-history-step [content]="content()" [catalogItems]="catalogs()!" [facts]="facts()" (contentChange)="edit($event)" (openTab)="openTab.emit($event)" />
              }
              @case ('objective') {
                <his-emr-pa-objective-step [content]="content()" [previous]="previousContent()" [catalogItems]="catalogs()!" [reference]="reference()!" [facts]="facts()"
                  (contentChange)="edit($event)" (openTab)="openTab.emit($event)" />
              }
              @case ('plan') {
                <his-emr-pa-plan-step [content]="content()" [catalogItems]="catalogs()!" [readonly]="readonly()" (contentChange)="edit($event)" (linkGoal)="linkGoal($event)" (openTab)="openTab.emit($event)" />
              }
            }
          </fieldset>

          <div class="pa-row pa-row--end pa-footer">
            @if (current.status === 'Draft') {
              <span class="pa-muted" aria-live="polite">{{ saveState() | translate }}</span>
              @if (canWrite()) {
                <gl-button variant="secondary" [disabled]="busy()" (pressed)="discard(current)">{{ 'emr.pa.discard' | translate }}</gl-button>
                <gl-button [loading]="busy()" (pressed)="finalize(current)">{{ 'emr.pa.sign' | translate }}</gl-button>
              }
            } @else if (canWrite() && !current.enteredInErrorAt) {
              @if (withdrawing()) {
                <his-emr-clinical-lookup class="pa-grow" [source]="eieReasonSource" [label]="'emr.s.correctionReason' | translate"
                  [placeholder]="'emr.s.typeToSearch' | translate" [required]="true" (itemChange)="eieReason.set($event)" />
                <gl-button variant="secondary" (pressed)="withdrawing.set(false)">{{ 'emr.s.cancel' | translate }}</gl-button>
                <gl-button [disabled]="!eieReason() || busy()" (pressed)="withdraw(current)">{{ 'emr.pa.markEnteredInError' | translate }}</gl-button>
              } @else {
                <gl-button variant="secondary" (pressed)="withdrawing.set(true)">{{ 'emr.pa.markEnteredInError' | translate }}</gl-button>
              }
            }
          </div>
        }
      }
    </div>
  `,
})
export class PhysioAssessmentTabComponent implements OnInit {
  @Input({ required: true }) patientId!: string;
  readonly openTab = output<string>();

  private readonly service = inject(PhysioAssessmentService);
  private readonly permissions = inject(PermissionService);
  private readonly toast = inject(ToastService);
  private readonly translate = inject(TranslateService);
  private readonly destroyRef = inject(DestroyRef);
  private readonly vitalsService = inject(VitalSignsService);
  private readonly allergyService = inject(AllergyService);
  private readonly medicationService = inject(MedicationOrderService);
  private readonly outcomeService = inject(OutcomeMeasureService);
  private readonly carePlanService = inject(CarePlanService);

  protected readonly steps = STEPS;
  protected readonly eieReasonSource: ClinicalLookupSource = { kind: 'catalog', catalog: 'reason-entered-in-error' };

  protected readonly loading = signal(true);
  protected readonly busy = signal(false);
  protected readonly assessments = signal<PhysioAssessment[]>([]);
  protected readonly reference = signal<PhysioReference | null>(null);
  protected readonly catalogs = signal<PhysioCatalogItems | null>(null);
  protected readonly facts = signal<PhysioChartFacts>({ medications: [], allergies: [], vitals: null, balance: null, tone: [] });
  protected readonly selectedId = signal<string | null>(null);
  protected readonly activeStep = signal<Step>('subjective');
  /** The draft being written; saved a moment after each change. */
  protected readonly content = signal<PhysioContent>({});
  protected readonly saveState = signal('emr.pa.saved');
  protected readonly withdrawing = signal(false);
  protected readonly eieReason = signal<ClinicalLookupItem | null>(null);

  private readonly saves = new Subject<{ id: string; content: PhysioContent }>();

  protected readonly canWrite = computed(() => this.permissions.hasPermission('emr:physio-assessments:write'));
  protected readonly selected = computed(() => this.assessments().find((a) => a.id === this.selectedId()) ?? null);
  protected readonly draft = computed(() => this.assessments().find((a) => a.status === 'Draft') ?? null);
  protected readonly hasFinal = computed(() => this.assessments().some((a) => a.status === 'Final' && !a.enteredInErrorAt));
  protected readonly readonly = computed(() => !this.canWrite() || this.selected()?.status !== 'Draft');
  protected readonly previous = computed(() => this.assessments().find((a) => a.id === this.selected()?.previousAssessmentId) ?? null);
  protected readonly previousContent = computed(() => this.previous()?.content ?? null);
  protected readonly subjective = computed<PhysioSubjective>(() => this.content().subjective ?? {});

  protected readonly units = computed(() => durationUnits(this.translate));
  protected readonly modes = computed(() => enumOptions(this.translate, 'mode', ['Sudden', 'Gradual', 'Traumatic'] as const));
  protected readonly conditions = computed(() => enumOptions(this.translate, 'condition', ['Improving', 'Stationary', 'Deteriorating'] as const));

  /** One sentence from what is recorded: where it hurts, since when, how it is going, how bad it gets. */
  protected readonly summary = computed(() => {
    this.translate.currentLang();
    const content = this.content();
    const parts: string[] = [];
    const site = content.pain?.sites?.[0];
    const region = site && this.reference()?.bodyRegions.find((r) => r.code === site.regionCode);
    if (content.pain?.notApplicable) {
      parts.push(this.translate.instant('emr.pa.summaryNoPain'));
    } else if (region) {
      parts.push(this.translate.instant('emr.pa.summaryPain', { site: this.translate.currentLang() === 'ar' ? region.nameAr : region.nameEn }));
    }
    const onset = content.subjective?.onset;
    if (onset) {
      parts.push(this.translate.instant('emr.pa.summarySince', { value: onset.value, unit: this.translate.instant(`emr.pa.unit${onset.unit}`) }));
    }
    if (content.subjective?.condition) {
      parts.push(this.translate.instant(`emr.pa.condition${content.subjective.condition}`));
    }
    const worst = worstPain(content.pain);
    if (worst !== null) {
      parts.push(this.translate.instant('emr.pa.summaryWorst', { score: worst, level: this.translate.instant(`emr.pa.level.${painLevel(worst).key}`) }));
    }
    return parts.length > 0 ? parts.join(' · ') : this.translate.instant('emr.pa.summaryEmpty');
  });

  ngOnInit(): void {
    this.saves
      .pipe(
        debounceTime(SAVE_DELAY_MS),
        concatMap(({ id, content }) => this.service.save(id, content).pipe(map(() => true), catchError((error: { message?: string }) => {
          this.toast.error(error?.message || this.translate.instant('emr.s.actionFailed'));
          return of(false);
        }))),
        takeUntilDestroyed(this.destroyRef),
      )
      .subscribe((ok) => this.saveState.set(ok ? 'emr.pa.saved' : 'emr.pa.notSaved'));

    forkJoin({
      reference: this.service.reference(),
      catalogs: this.service.catalogItems(),
      assessments: this.service.forPatient(this.patientId),
    })
      .pipe(takeUntilDestroyed(this.destroyRef))
      .subscribe({
        next: ({ reference, catalogs, assessments }) => {
          this.reference.set(reference);
          this.catalogs.set(catalogs);
          this.show(assessments);
          this.loading.set(false);
        },
        error: () => this.loading.set(false),
      });

    this.loadFacts();
  }

  protected select(id: string): void {
    this.selectedId.set(id);
    this.content.set(this.selected()?.content ?? {});
    this.withdrawing.set(false);
  }

  /** A change from any step: kept at once on screen, saved shortly after. */
  protected edit(content: PhysioContent): void {
    const current = this.selected();
    if (!current || this.readonly()) {
      return;
    }
    this.content.set(content);
    this.saveState.set('emr.pa.saving');
    this.saves.next({ id: current.id, content });
  }

  protected patchSubjective(change: Partial<PhysioSubjective>): void {
    this.edit({ ...this.content(), subjective: { ...this.subjective(), ...change } });
  }

  protected setOnset(value: unknown, unit: DurationUnit | null): void {
    const n = numberOrNull(value);
    this.patchSubjective({ onset: n !== null && unit ? { value: n, unit } : null });
  }

  protected start(): void {
    this.run(this.service.start(this.patientId), (id) => {
      this.activeStep.set('subjective');
      this.reload(id);
    });
  }

  protected finalize(assessment: PhysioAssessment): void {
    // The last change goes in before the signature.
    this.run(
      this.service.save(assessment.id, this.content()).pipe(concatMap(() => this.service.finalize(assessment.id))),
      () => {
        this.toast.success(this.translate.instant('emr.pa.signed'));
        this.reload(assessment.id);
      },
    );
  }

  protected discard(assessment: PhysioAssessment): void {
    this.run(this.service.discard(assessment.id), () => this.reload(null));
  }

  protected withdraw(assessment: PhysioAssessment): void {
    const reason = this.eieReason();
    if (!reason) {
      return;
    }
    this.run(this.service.markEnteredInError(assessment.id, reason.id), () => {
      this.withdrawing.set(false);
      this.reload(assessment.id);
    });
  }

  /** Creates a care plan from a goal and links it, so the goal is followed where care plans are. */
  protected linkGoal(index: number): void {
    const goal = this.content().plan?.goals?.[index];
    const catalogs = this.catalogs();
    if (!goal || !catalogs) {
      return;
    }
    const arabic = this.translate.currentLang() === 'ar';
    const interventions = (this.content().plan?.interventionIds ?? [])
      .map((id) => catalogs['physio-intervention'].find((i) => i.id === id))
      .filter((i): i is NonNullable<typeof i> => i !== undefined)
      .map((i) => (arabic && i.nameAr) || i.nameEn);
    this.run(
      this.carePlanService.create({
        patientId: this.patientId,
        problemDescription: (this.content().plan?.summary || this.content().subjective?.chiefComplaint || this.translate.instant('emr.pa.title')).slice(0, 500),
        goal: goal.text,
        intervention: interventions.join('، ') || this.translate.instant('emr.pa.title'),
        encounterId: this.selected()?.encounterId ?? null,
        target: null,
        responsiblePersonId: null,
        responsibleTeam: null,
        responsibleTeamItemId: null,
        plannedDate: null,
        reviewDate: goal.targetDate ?? null,
      }),
      ({ id }) => {
        const goals = (this.content().plan?.goals ?? []).map((g, i) => (i === index ? { ...g, carePlanId: id } : g));
        this.edit({ ...this.content(), plan: { ...this.content().plan, goals } });
        this.toast.success(this.translate.instant('emr.pa.carePlanCreated'));
      },
    );
  }

  private run<T>(request: Observable<T>, done: (value: T) => void): void {
    this.busy.set(true);
    request.pipe(takeUntilDestroyed(this.destroyRef)).subscribe({
      next: (value) => {
        this.busy.set(false);
        done(value);
      },
      error: (error: { message?: string }) => {
        this.busy.set(false);
        this.toast.error(error?.message || this.translate.instant('emr.s.actionFailed'));
      },
    });
  }

  private reload(selectId: string | null): void {
    this.service
      .forPatient(this.patientId)
      .pipe(takeUntilDestroyed(this.destroyRef))
      .subscribe((assessments) => this.show(assessments, selectId));
  }

  /** Lists the assessments and opens one: the one asked for, else the draft, else the latest. */
  private show(assessments: PhysioAssessment[], selectId: string | null = null): void {
    this.assessments.set(assessments);
    const pick = assessments.find((a) => a.id === selectId) ?? assessments.find((a) => a.status === 'Draft') ?? assessments[0] ?? null;
    if (pick) {
      this.select(pick.id);
    } else {
      this.selectedId.set(null);
      this.content.set({});
    }
  }

  /** What the chart already records, shown beside the form rather than typed into it. */
  private loadFacts(): void {
    const can = (code: string) => this.permissions.hasPermission(code);
    const arabic = () => this.translate.currentLang() === 'ar';
    forkJoin({
      vitals: can('emr:vitals:read') ? this.vitalsService.getLatestForPatient(this.patientId).pipe(catchError(() => of(null))) : of(null),
      allergies: can('emr:allergies:read') ? this.allergyService.listForPatient(this.patientId, 'Active').pipe(catchError(() => of([]))) : of([]),
      medications: can('emr:medications:read')
        ? this.medicationService.listForPatient(this.patientId, null, 50, 'Active').pipe(map((page) => [...page.items]), catchError(() => of([])))
        : of([]),
      outcomes: can('emr:outcome-measures:read')
        ? forkJoin({ instruments: this.outcomeService.instruments(), measures: this.outcomeService.forPatient(this.patientId) }).pipe(catchError(() => of(null)))
        : of(null),
    })
      .pipe(takeUntilDestroyed(this.destroyRef))
      .subscribe(({ vitals, allergies, medications, outcomes }) => {
        const berg = outcomes?.measures.find((m) => m.instrumentCode === 'BERG' && !m.enteredInErrorAt);
        const mas = outcomes?.measures.find((m) => m.instrumentCode === 'MAS' && !m.enteredInErrorAt);
        const masDefinition = outcomes?.instruments.find((i) => i.definition.code === 'MAS')?.definition;
        this.facts.set({
          vitals: vitals
            ? [
                vitals.systolicBloodPressure !== null ? `${vitals.systolicBloodPressure}/${vitals.diastolicBloodPressure}` : null,
                vitals.heartRate !== null ? `${vitals.heartRate} bpm` : null,
                vitals.oxygenSaturation !== null ? `SpO₂ ${vitals.oxygenSaturation}%` : null,
              ].filter(Boolean).join(' · ')
            : null,
          allergies: allergies.map((a) => a.allergen),
          medications: medications.map((m) => `${m.medicationName} ${m.dose}`),
          balance: berg && berg.total !== null ? `Berg ${berg.total} / 56` : null,
          tone: mas && masDefinition ? gradesOf(masDefinition, mas, arabic()).map((g) => `${g.name}: ${g.grade}`) : [],
        });
      });
  }
}
