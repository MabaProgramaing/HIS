import { ChangeDetectionStrategy, Component, computed, inject, input, output } from '@angular/core';
import { FormsModule } from '@angular/forms';
import { TranslatePipe, TranslateService } from '@ngx-translate/core';
import { SelectModule } from 'primeng/select';
import { PhysioChipsComponent, PhysioChoiceComponent, PhysioScaleComponent } from './physio-controls';
import {
  BodySide,
  MmtEntry,
  PHYSIO_CATALOGS,
  PhysioContent,
  PhysioObjective,
  PhysioReference,
  ReflexEntry,
  RomEntry,
  SpecialTestEntry,
  testGroupFor,
} from './physio-assessment.models';
import { PhysioCatalogItems } from './physio-assessment.service';
import { PhysioChartFacts } from './physio-history-step.component';
import { catalogOptions, enumOptions, numberOrNull, yesNoOptions } from './physio-form';

const SIDES: BodySide[] = ['Right', 'Left'];
const REFLEX_LABELS: Record<number, string> = { 0: '0', 1: '+1', 2: '+2', 3: '+3', 4: '+4' };

/**
 * The objective examination: observation, palpation, range of motion against its normal, Oxford strength,
 * reflexes, sensation, special tests (suggested from where it hurts), gait and limb length. Vital signs,
 * balance (Berg) and tone (Ashworth) are read from their own records.
 */
@Component({
  selector: 'his-emr-pa-objective-step',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [TranslatePipe, FormsModule, SelectModule, PhysioChipsComponent, PhysioChoiceComponent, PhysioScaleComponent],
  template: `
    <div class="pa-stack">
      <div class="pa-grid3">
        <section class="pa-card">
          <h3 class="pa-h">{{ 'emr.pa.observation' | translate }}</h3>
          <span class="pa-label">{{ 'emr.pa.posture' | translate }}</span>
          <his-emr-pa-chips [options]="options(catalogs.posture)" [selected]="objective().postureFindingIds" [label]="'emr.pa.posture' | translate" (selectedChange)="patch({ postureFindingIds: $event })" />
          <span class="pa-label pa-gap">{{ 'emr.pa.skin' | translate }}</span>
          <his-emr-pa-chips [options]="options(catalogs.skin)" [selected]="objective().skinFindingIds" [label]="'emr.pa.skin' | translate" (selectedChange)="patch({ skinFindingIds: $event })" />
        </section>

        <section class="pa-card">
          <h3 class="pa-h">{{ 'emr.pa.palpation' | translate }}</h3>
          <div class="pa-yn"><span>{{ 'emr.pa.temperature' | translate }}</span>
            <his-emr-pa-choice [options]="temperature()" [value]="objective().temperature" (valueChange)="patch({ temperature: $event })" /></div>
          <div class="pa-yn"><span>{{ 'emr.pa.tenderness' | translate }}</span>
            <his-emr-pa-choice [options]="yesNo()" [value]="objective().tenderness" (valueChange)="patch({ tenderness: $event })" /></div>
          <div class="pa-yn"><span>{{ 'emr.pa.spasm' | translate }}</span>
            <his-emr-pa-choice [options]="yesNo()" [value]="objective().spasm" (valueChange)="patch({ spasm: $event })" /></div>
          <div class="pa-yn"><span>{{ 'emr.pa.swelling' | translate }}</span>
            <his-emr-pa-choice [options]="swelling()" [value]="objective().swelling" (valueChange)="patch({ swelling: $event })" /></div>
          <div class="pa-yn"><span>{{ 'emr.pa.crepitus' | translate }}</span>
            <his-emr-pa-choice [options]="yesNo()" [value]="objective().crepitus" (valueChange)="patch({ crepitus: $event })" /></div>
          <div class="pa-yn"><span>{{ 'emr.pa.scar' | translate }}</span>
            <his-emr-pa-choice [options]="scar()" [value]="objective().scar" (valueChange)="patch({ scar: $event })" /></div>
          <div class="pa-yn"><span>{{ 'emr.pa.adhesion' | translate }}</span>
            <his-emr-pa-choice [options]="yesNo()" [value]="objective().adhesion" (valueChange)="patch({ adhesion: $event })" /></div>
        </section>

        <section class="pa-card">
          <h3 class="pa-h">{{ 'emr.pa.otherRecords' | translate }} <span class="pa-from">{{ 'emr.pa.notRepeated' | translate }}</span></h3>
          <div class="pa-yn"><span>{{ 'emr.pa.vitals' | translate }}</span><strong dir="ltr">{{ facts().vitals ?? '—' }}</strong>
            <button type="button" class="pa-link" (click)="openTab.emit('vitals')">{{ 'emr.pa.record' | translate }}</button></div>
          <div class="pa-yn"><span>{{ 'emr.pa.balance' | translate }}</span><strong dir="ltr">{{ facts().balance ?? '—' }}</strong>
            <button type="button" class="pa-link" (click)="openTab.emit('outcomeMeasures')">{{ 'emr.pa.record' | translate }}</button></div>
          <div class="pa-yn"><span>{{ 'emr.pa.tone' | translate }}</span>
            <span>@for (grade of facts().tone; track grade) { <span class="pa-tone">{{ grade }}</span> } @empty { — }</span>
            <button type="button" class="pa-link" (click)="openTab.emit('outcomeMeasures')">{{ 'emr.pa.record' | translate }}</button></div>
          <div class="pa-yn"><span>{{ 'emr.pa.imaging' | translate }}</span><span></span>
            <button type="button" class="pa-link" (click)="openTab.emit('imaging')">{{ 'emr.pa.open' | translate }}</button></div>
        </section>
      </div>

      <div class="pa-stack">
        <section class="pa-card">
          <div class="pa-row pa-row--between">
            <h3 class="pa-h">{{ 'emr.pa.rom' | translate }}</h3>
            <span class="pa-muted">{{ 'emr.pa.romHint' | translate }}</span>
          </div>
          <div class="pa-table-wrap">
            <table class="pa-table">
              <thead><tr>
                <th scope="col">{{ 'emr.pa.movement' | translate }}</th><th scope="col">{{ 'emr.pa.side' | translate }}</th>
                <th scope="col">{{ 'emr.pa.active' | translate }}</th><th scope="col">{{ 'emr.pa.passive' | translate }}</th>
                <th scope="col">{{ 'emr.pa.normal' | translate }}</th><th scope="col">{{ 'emr.pa.endFeel' | translate }}</th><th scope="col"></th>
              </tr></thead>
              <tbody>
                @for (row of romRows(); track $index; let i = $index) {
                  <tr [attr.data-rom]="row.entry.movementCode + (row.entry.side ? '-' + row.entry.side : '')">
                    <td>{{ row.name }}</td>
                    <td>{{ row.entry.side ? ('emr.pa.side' + row.entry.side | translate) : '—' }}</td>
                    <td><input class="pa-input pa-input--n" type="number" min="-30" max="360" dir="ltr" [attr.aria-label]="'emr.pa.active' | translate"
                      [ngModel]="row.entry.active" (ngModelChange)="updateRom(i, { active: number($event) })" />
                      @if (row.before !== null && row.before !== row.entry.active) { <small class="pa-muted">{{ 'emr.pa.was' | translate: { value: row.before } }}</small> }</td>
                    <td><input class="pa-input pa-input--n" type="number" min="-30" max="360" dir="ltr" [attr.aria-label]="'emr.pa.passive' | translate"
                      [ngModel]="row.entry.passive" (ngModelChange)="updateRom(i, { passive: number($event) })" /></td>
                    <td dir="ltr">{{ row.normal > 0 ? '0–' + row.normal : row.normal }}° @if (row.percent !== null) { <small class="pa-muted">({{ row.percent }}%)</small> }</td>
                    <td><p-select [options]="endFeels()" optionLabel="label" optionValue="value" [showClear]="true" appendTo="body" [placeholder]="'—'"
                      [ngModel]="row.entry.endFeel" (ngModelChange)="updateRom(i, { endFeel: $event ?? null })" /></td>
                    <td><button type="button" class="pa-icon" (click)="removeRom(i)" [attr.aria-label]="'emr.pa.remove' | translate"><i class="pi pi-times" aria-hidden="true"></i></button></td>
                  </tr>
                }
              </tbody>
            </table>
          </div>
          <div class="pa-row pa-gap">
            <p-select [options]="movements()" optionLabel="label" optionValue="value" [filter]="true" appendTo="body" [placeholder]="'emr.pa.addMovement' | translate"
              [ngModel]="null" (ngModelChange)="addRom($event)" />
          </div>
        </section>

        <section class="pa-card">
          <div class="pa-row pa-row--between">
            <h3 class="pa-h">{{ 'emr.pa.mmt' | translate }}</h3>
            <span class="pa-muted">{{ 'emr.pa.mmtHint' | translate }}</span>
          </div>
          <div class="pa-table-wrap">
            <table class="pa-table">
              <thead><tr><th scope="col">{{ 'emr.pa.muscle' | translate }}</th><th scope="col">{{ 'emr.pa.side' | translate }}</th><th scope="col">{{ 'emr.pa.grade' | translate }}</th><th scope="col"></th></tr></thead>
              <tbody>
                @for (row of mmtRows(); track $index; let i = $index) {
                  <tr [attr.data-mmt]="row.entry.muscleCode + (row.entry.side ? '-' + row.entry.side : '')">
                    <td>{{ row.name }}</td>
                    <td>{{ row.entry.side ? ('emr.pa.side' + row.entry.side | translate) : '—' }}</td>
                    <td><his-emr-pa-scale [from]="0" [to]="5" [value]="row.entry.grade" [before]="row.before" [label]="row.name" (valueChange)="updateMmt(i, $event)" /></td>
                    <td><button type="button" class="pa-icon" (click)="removeMmt(i)" [attr.aria-label]="'emr.pa.remove' | translate"><i class="pi pi-times" aria-hidden="true"></i></button></td>
                  </tr>
                }
              </tbody>
            </table>
          </div>
          <div class="pa-row pa-gap">
            <p-select [options]="muscles()" optionLabel="label" optionValue="value" [filter]="true" appendTo="body" [placeholder]="'emr.pa.addMuscle' | translate"
              [ngModel]="null" (ngModelChange)="addMmt($event)" />
          </div>
        </section>
      </div>

      <div class="pa-grid3">
        <section class="pa-card">
          <h3 class="pa-h">{{ 'emr.pa.reflexes' | translate }}</h3>
          <table class="pa-table">
            <thead><tr><th scope="col"></th>@for (side of sides; track side) { <th scope="col">{{ 'emr.pa.side' + side | translate }}</th> }</tr></thead>
            <tbody>
              @for (reflex of reflexRows(); track reflex.code) {
                <tr [attr.data-reflex]="reflex.code">
                  <td>{{ reflex.name }}</td>
                  @for (side of sides; track side) {
                    <td><his-emr-pa-scale [from]="0" [to]="reflex.max" [labels]="reflex.labels" [value]="reflexGrade(reflex.code, side)" [label]="reflex.name"
                      (valueChange)="setReflex(reflex.code, side, $event)" /></td>
                  }
                </tr>
              }
            </tbody>
          </table>
        </section>

        <section class="pa-card">
          <h3 class="pa-h">{{ 'emr.pa.sensation' | translate }}</h3>
          <div class="pa-yn"><span>{{ 'emr.pa.superficial' | translate }}</span>
            <his-emr-pa-choice [options]="sensation()" [value]="objective().superficialSensation" (valueChange)="patch({ superficialSensation: $event })" /></div>
          <div class="pa-yn"><span>{{ 'emr.pa.deep' | translate }}</span>
            <his-emr-pa-choice [options]="sensation()" [value]="objective().deepSensation" (valueChange)="patch({ deepSensation: $event })" /></div>
          <div class="pa-yn"><span>{{ 'emr.pa.combined' | translate }}</span>
            <his-emr-pa-choice [options]="sensation()" [value]="objective().combinedSensation" (valueChange)="patch({ combinedSensation: $event })" /></div>
        </section>

        <section class="pa-card">
          <h3 class="pa-h">{{ 'emr.pa.specialTests' | translate }}</h3>
          @if (suggested().length > 0) {
            <p class="pa-muted">{{ 'emr.pa.suggestedTests' | translate }}</p>
            <div class="pa-chips">
              @for (test of suggested(); track test.id) {
                <button type="button" class="pa-chip" [attr.data-code]="test.code" (click)="addTest(test.id)">+ {{ test.label }}</button>
              }
            </div>
          }
          @for (row of testRows(); track $index; let i = $index) {
            <div class="pa-yn" [attr.data-test]="row.code">
              <span>{{ row.name }}</span>
              <his-emr-pa-choice [options]="sideOptions()" [value]="row.entry.side" (valueChange)="updateTest(i, { side: $event })" />
              <his-emr-pa-choice [options]="testResults()" [value]="row.entry.result" (valueChange)="updateTest(i, { result: $event ?? row.entry.result })" />
              <button type="button" class="pa-icon" (click)="removeTest(i)" [attr.aria-label]="'emr.pa.remove' | translate"><i class="pi pi-times" aria-hidden="true"></i></button>
            </div>
          }
          <div class="pa-gap">
            <p-select [options]="allTests()" optionLabel="label" optionValue="id" [filter]="true" appendTo="body" [placeholder]="'emr.pa.addTest' | translate"
              [ngModel]="null" (ngModelChange)="addTest($event)" />
          </div>
        </section>
      </div>

      <section class="pa-card">
        <h3 class="pa-h">{{ 'emr.pa.gaitLength' | translate }}</h3>
        <div class="pa-grid4">
          <div class="pa-field">
            <span class="pa-label">{{ 'emr.pa.gait' | translate }}</span>
            <p-select [options]="gaits()" optionLabel="label" optionValue="value" [showClear]="true" appendTo="body" [placeholder]="'emr.s.select' | translate"
              [ngModel]="objective().gait ?? null" (ngModelChange)="patch({ gait: $event ?? null })" />
          </div>
          <div class="pa-field">
            <span class="pa-label">{{ 'emr.pa.stepStride' | translate }}</span>
            <span class="pa-row">
              <input class="pa-input pa-input--n" type="number" min="0" max="300" dir="ltr" [attr.aria-label]="'emr.pa.stepLength' | translate" [ngModel]="objective().stepLengthCm ?? null" (ngModelChange)="patch({ stepLengthCm: number($event) })" />
              <input class="pa-input pa-input--n" type="number" min="0" max="400" dir="ltr" [attr.aria-label]="'emr.pa.strideLength' | translate" [ngModel]="objective().strideLengthCm ?? null" (ngModelChange)="patch({ strideLengthCm: number($event) })" />
            </span>
          </div>
          <div class="pa-field">
            <span class="pa-label">{{ 'emr.pa.trueLength' | translate }}</span>
            <span class="pa-row">
              <input class="pa-input pa-input--n" type="number" step="0.5" dir="ltr" [attr.aria-label]="'emr.pa.trueLength' | translate" [ngModel]="objective().trueLengthRightCm ?? null" (ngModelChange)="patch({ trueLengthRightCm: number($event) })" />
              <input class="pa-input pa-input--n" type="number" step="0.5" dir="ltr" [attr.aria-label]="'emr.pa.trueLength' | translate" [ngModel]="objective().trueLengthLeftCm ?? null" (ngModelChange)="patch({ trueLengthLeftCm: number($event) })" />
            </span>
          </div>
          <div class="pa-field">
            <span class="pa-label">{{ 'emr.pa.apparentLength' | translate }}</span>
            <span class="pa-row">
              <input class="pa-input pa-input--n" type="number" step="0.5" dir="ltr" [attr.aria-label]="'emr.pa.apparentLength' | translate" [ngModel]="objective().apparentLengthRightCm ?? null" (ngModelChange)="patch({ apparentLengthRightCm: number($event) })" />
              <input class="pa-input pa-input--n" type="number" step="0.5" dir="ltr" [attr.aria-label]="'emr.pa.apparentLength' | translate" [ngModel]="objective().apparentLengthLeftCm ?? null" (ngModelChange)="patch({ apparentLengthLeftCm: number($event) })" />
            </span>
          </div>
        </div>
        <label class="pa-field pa-gap">
          <span class="pa-label">{{ 'emr.pa.objectiveNotes' | translate }}</span>
          <textarea class="pa-textarea" rows="2" maxlength="2000" [ngModel]="objective().notes ?? ''" (ngModelChange)="patch({ notes: $event || null })"></textarea>
        </label>
      </section>
    </div>
  `,
})
export class PhysioObjectiveStepComponent {
  readonly content = input.required<PhysioContent>();
  readonly previous = input<PhysioContent | null>(null);
  readonly catalogItems = input.required<PhysioCatalogItems>();
  readonly reference = input.required<PhysioReference>();
  readonly facts = input.required<PhysioChartFacts>();
  readonly contentChange = output<PhysioContent>();
  readonly openTab = output<string>();

  private readonly translate = inject(TranslateService);
  private readonly arabic = computed(() => this.translate.currentLang() === 'ar');

  protected readonly catalogs = PHYSIO_CATALOGS;
  protected readonly sides = SIDES;
  protected readonly number = numberOrNull;
  protected readonly objective = computed<PhysioObjective>(() => this.content().objective ?? {});

  protected readonly yesNo = computed(() => yesNoOptions(this.translate));
  protected readonly temperature = computed(() => enumOptions(this.translate, 'temp', ['Normal', 'Warm', 'Cold'] as const));
  protected readonly swelling = computed(() => enumOptions(this.translate, 'swelling', ['None', 'Pitting', 'NonPitting'] as const));
  protected readonly scar = computed(() => enumOptions(this.translate, 'scar', ['None', 'Adherent', 'NonAdherent'] as const));
  protected readonly sensation = computed(() => enumOptions(this.translate, 'sensation', ['Intact', 'Impaired', 'Absent'] as const));
  protected readonly testResults = computed(() => enumOptions(this.translate, 'test', ['Positive', 'Negative'] as const));
  protected readonly sideOptions = computed(() => enumOptions(this.translate, 'side', SIDES));
  protected readonly endFeels = computed(() =>
    enumOptions(this.translate, 'endFeel', ['Normal', 'Empty', 'Hard', 'Firm', 'Soft', 'Springy', 'Spasm'] as const),
  );
  protected readonly gaits = computed(() =>
    enumOptions(this.translate, 'gait', ['Normal', 'Antalgic', 'Trendelenburg', 'Hemiplegic', 'Ataxic', 'Steppage', 'Scissoring', 'Parkinsonian'] as const),
  );

  private name(item: { nameEn: string; nameAr: string | null }): string {
    return (this.arabic() && item.nameAr) || item.nameEn;
  }

  private sided(code: string, bilateral: boolean, name: string) {
    this.translate.currentLang();
    return bilateral
      ? SIDES.map((side) => ({ value: `${code}|${side}`, label: `${name} — ${this.translate.instant('emr.pa.side' + side)}` }))
      : [{ value: `${code}|`, label: name }];
  }

  protected readonly movements = computed(() =>
    this.reference().romMovements.flatMap((m) => this.sided(m.code, m.bilateral, this.name(m))),
  );
  protected readonly muscles = computed(() => this.reference().mmtMuscles.flatMap((m) => this.sided(m.code, m.bilateral, this.name(m))));

  protected readonly romRows = computed(() => {
    const before = this.previous()?.objective?.rom ?? [];
    return (this.objective().rom ?? []).map((entry) => {
      const movement = this.reference().romMovements.find((m) => m.code === entry.movementCode);
      const previous = before.find((b) => b.movementCode === entry.movementCode && b.side === entry.side);
      return {
        entry,
        name: movement ? this.name(movement) : entry.movementCode,
        normal: movement?.normalDegrees ?? 0,
        percent: movement && movement.normalDegrees > 0 && entry.active !== null ? Math.round((entry.active / movement.normalDegrees) * 100) : null,
        before: previous?.active ?? null,
      };
    });
  });

  protected readonly mmtRows = computed(() => {
    const before = this.previous()?.objective?.mmt ?? [];
    return (this.objective().mmt ?? []).map((entry) => {
      const muscle = this.reference().mmtMuscles.find((m) => m.code === entry.muscleCode);
      return {
        entry,
        name: muscle ? this.name(muscle) : entry.muscleCode,
        before: before.find((b) => b.muscleCode === entry.muscleCode && b.side === entry.side)?.grade ?? null,
      };
    });
  });

  protected readonly reflexRows = computed(() =>
    this.reference().reflexes.map((reflex) => ({
      code: reflex.code,
      name: this.name(reflex),
      max: reflex.kind === 'DeepTendon' ? 4 : 1,
      labels: reflex.kind === 'DeepTendon' ? REFLEX_LABELS : { 0: '−', 1: '+' },
    })),
  );

  private readonly testItems = computed(() => catalogOptions(this.catalogItems(), PHYSIO_CATALOGS.specialTest, this.arabic()));
  protected readonly allTests = this.testItems;

  /** Tests for the regions that hurt, not yet done. */
  protected readonly suggested = computed(() => {
    const groups = new Set(
      (this.content().pain?.sites ?? []).map((site) => testGroupFor(site.regionCode)).filter((g): g is string => g !== null),
    );
    const done = new Set((this.objective().specialTests ?? []).map((t) => t.testId));
    return this.testItems().filter((test) => groups.has(test.code.split('-')[0]) && !done.has(test.id));
  });

  protected readonly testRows = computed(() =>
    (this.objective().specialTests ?? []).map((entry) => {
      const test = this.testItems().find((t) => t.id === entry.testId);
      return { entry, name: test?.label ?? '', code: test?.code ?? '' };
    }),
  );

  protected options(catalog: keyof PhysioCatalogItems) {
    return catalogOptions(this.catalogItems(), catalog, this.arabic());
  }

  protected patch(change: Partial<PhysioObjective>): void {
    this.contentChange.emit({ ...this.content(), objective: { ...this.objective(), ...change } });
  }

  private splitKey(key: string | null): { code: string; side: BodySide | null } | null {
    if (!key) {
      return null;
    }
    const [code, side] = key.split('|');
    return { code, side: (side || null) as BodySide | null };
  }

  protected addRom(key: string | null): void {
    const picked = this.splitKey(key);
    const rows = this.objective().rom ?? [];
    if (!picked || rows.some((r) => r.movementCode === picked.code && r.side === picked.side)) {
      return;
    }
    this.patch({ rom: [...rows, { movementCode: picked.code, side: picked.side, active: null, passive: null, endFeel: null }] });
  }

  protected updateRom(index: number, change: Partial<RomEntry>): void {
    this.patch({ rom: (this.objective().rom ?? []).map((r, i) => (i === index ? { ...r, ...change } : r)) });
  }

  protected removeRom(index: number): void {
    this.patch({ rom: (this.objective().rom ?? []).filter((_, i) => i !== index) });
  }

  protected addMmt(key: string | null): void {
    const picked = this.splitKey(key);
    const rows = this.objective().mmt ?? [];
    if (!picked || rows.some((r) => r.muscleCode === picked.code && r.side === picked.side)) {
      return;
    }
    this.patch({ mmt: [...rows, { muscleCode: picked.code, side: picked.side, grade: 5 }] });
  }

  protected updateMmt(index: number, grade: number | null): void {
    if (grade === null) {
      return;
    }
    this.patch({ mmt: (this.objective().mmt ?? []).map((r, i): MmtEntry => (i === index ? { ...r, grade } : r)) });
  }

  protected removeMmt(index: number): void {
    this.patch({ mmt: (this.objective().mmt ?? []).filter((_, i) => i !== index) });
  }

  protected reflexGrade(code: string, side: BodySide): number | null {
    return (this.objective().reflexes ?? []).find((r) => r.reflexCode === code && r.side === side)?.grade ?? null;
  }

  protected setReflex(code: string, side: BodySide, grade: number | null): void {
    const others = (this.objective().reflexes ?? []).filter((r) => !(r.reflexCode === code && r.side === side));
    const next: ReflexEntry[] = grade === null ? others : [...others, { reflexCode: code, side, grade }];
    this.patch({ reflexes: next });
  }

  protected addTest(id: string | null): void {
    const rows = this.objective().specialTests ?? [];
    if (!id || rows.some((t) => t.testId === id)) {
      return;
    }
    this.patch({ specialTests: [...rows, { testId: id, side: null, result: 'Negative' }] });
  }

  protected updateTest(index: number, change: Partial<SpecialTestEntry>): void {
    this.patch({ specialTests: (this.objective().specialTests ?? []).map((t, i) => (i === index ? { ...t, ...change } : t)) });
  }

  protected removeTest(index: number): void {
    this.patch({ specialTests: (this.objective().specialTests ?? []).filter((_, i) => i !== index) });
  }
}
