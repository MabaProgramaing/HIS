import { ChangeDetectionStrategy, Component, computed, inject, input, output, signal } from '@angular/core';
import { FormsModule } from '@angular/forms';
import { TranslatePipe, TranslateService } from '@ngx-translate/core';
import { ChoiceOption, PhysioChipsComponent, PhysioChoiceComponent, PhysioScaleComponent } from './physio-controls';
import { BodyChartComponent } from '../body-chart/body-chart.component';
import { ChartPoint } from '../body-chart/body-chart.models';
import {
  DurationUnit,
  PHYSIO_CATALOGS,
  PainSite,
  PhysioContent,
  PhysioPain,
  PhysioReference,
  TimeOfDay,
  painLevel,
  regionAt,
  worstPain,
} from './physio-assessment.models';
import { PhysioCatalogItems } from './physio-assessment.service';
import { catalogOptions, durationUnits } from './physio-form';

const TIMES: TimeOfDay[] = ['morningNprs', 'activityNprs', 'nightNprs'];
const DEFAULT_SIZE = 0.035;

/**
 * Pain (SOCRATES): sites placed on the body chart, each with its own onset, character, intensity by time of day
 * and what makes it worse or better; radiation and associated symptoms once. "Not applicable" removes the tool.
 */
@Component({
  selector: 'his-emr-pa-pain-step',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [TranslatePipe, FormsModule, BodyChartComponent, PhysioChipsComponent, PhysioChoiceComponent, PhysioScaleComponent],
  template: `
    <div class="pa-stack">
      <div class="pa-card pa-row pa-row--between">
        <div>
          <h3 class="pa-h">{{ 'emr.pa.painTitle' | translate }}</h3>
          <p class="pa-muted">{{ 'emr.pa.painHint' | translate }}</p>
        </div>
        <label class="pa-check">
          <input type="checkbox" [checked]="pain().notApplicable" (change)="setNotApplicable($any($event.target).checked)" />
          {{ 'emr.pa.painNotApplicable' | translate }}
        </label>
      </div>

      @if (!pain().notApplicable) {
        <div class="pa-split">
          <section class="pa-card pa-split__chart">
            <his-emr-body-chart [sites]="sites()" [selected]="selected()" [readonly]="readonly()" (add)="addSite($event)" (siteSelect)="selected.set($event)" (move)="moveSite($event.index, $event.point)" />
            <div class="pa-row pa-divider">
              <span class="pa-label">{{ 'emr.pa.radiation' | translate }}</span>
              <his-emr-pa-choice [options]="yesNo()" [value]="pain().radiation" [label]="'emr.pa.radiation' | translate" (valueChange)="patch({ radiation: $event })" />
            </div>
            <div class="pa-field">
              <span class="pa-label">{{ 'emr.pa.associated' | translate }}</span>
              <his-emr-pa-chips [options]="options(catalogs.associated)" [selected]="pain().associatedSymptomIds" [label]="'emr.pa.associated' | translate" (selectedChange)="patch({ associatedSymptomIds: $event })" />
            </div>
          </section>

          <div class="pa-split__cards">
            @for (site of sites(); track $index; let i = $index) {
              <article class="pa-pain" [class.pa-pain--on]="i === selected()" [attr.data-site]="i + 1">
                <div class="pa-row pa-row--between">
                  <button type="button" class="pa-pain__head" (click)="selected.set(i)" [attr.aria-expanded]="i === selected()">
                    <span class="pa-pain__n">{{ i + 1 }}</span>
                    <strong>{{ 'emr.pa.painN' | translate: { n: i + 1 } }} — {{ regionName(site.regionCode) }}</strong>
                  </button>
                  <span class="pa-row">
                    <label class="pa-muted pa-row">
                      {{ 'emr.pa.circleSize' | translate }}
                      <input type="range" min="0.015" max="0.09" step="0.005" [ngModel]="site.size" (ngModelChange)="updateSite(i, { size: +$event })" />
                    </label>
                    <button type="button" class="pa-icon" (click)="removeSite(i)" [attr.aria-label]="'emr.pa.removePain' | translate: { n: i + 1 }">
                      <i class="pi pi-times" aria-hidden="true"></i>
                    </button>
                  </span>
                </div>

                @if (i === selected()) {
                  <div class="pa-stack pa-pain__body">
                    <div class="pa-field">
                      <span class="pa-label">{{ 'emr.pa.painOnset' | translate }}</span>
                      <div class="pa-row">
                        <input class="pa-input pa-input--n" type="number" min="0" max="1000" dir="ltr" [attr.aria-label]="'emr.pa.painOnset' | translate"
                          [ngModel]="site.onset?.value ?? null" (ngModelChange)="setOnset(i, $event, site.onset?.unit ?? 'Weeks')" />
                        <his-emr-pa-choice [options]="units()" [value]="site.onset?.unit" (valueChange)="setOnset(i, site.onset?.value ?? 1, $event)" />
                      </div>
                    </div>
                    <div class="pa-field">
                      <span class="pa-label">{{ 'emr.pa.character' | translate }}</span>
                      <his-emr-pa-chips [options]="options(catalogs.painCharacter)" [selected]="site.characterIds" [label]="'emr.pa.character' | translate" (selectedChange)="updateSite(i, { characterIds: $event })" />
                    </div>
                    <div class="pa-field">
                      <span class="pa-label">{{ 'emr.pa.intensity' | translate }}</span>
                      @for (time of times; track time) {
                        <div class="pa-time">
                          <span class="pa-time__label">{{ 'emr.pa.' + time | translate }}</span>
                          <his-emr-pa-scale [value]="site[time]" [before]="before(i, time)" [label]="'emr.pa.' + time | translate" (valueChange)="setTime(i, time, $event)" />
                          @if (site[time] !== null && site[time] !== undefined) {
                            <span [class]="'pa-band pa-band--' + level(site[time]!).tone">{{ 'emr.pa.level.' + level(site[time]!).key | translate }}</span>
                          }
                          @if (before(i, time) !== null && before(i, time) !== site[time]) {
                            <span class="pa-muted">{{ 'emr.pa.was' | translate: { value: before(i, time) } }}</span>
                          }
                        </div>
                      }
                    </div>
                    <div class="pa-grid2">
                      <div class="pa-field">
                        <span class="pa-label">{{ 'emr.pa.aggravating' | translate }}</span>
                        <his-emr-pa-chips [options]="options(catalogs.aggravating)" [selected]="site.aggravatingIds" [label]="'emr.pa.aggravating' | translate" (selectedChange)="updateSite(i, { aggravatingIds: $event })" />
                      </div>
                      <div class="pa-field">
                        <span class="pa-label">{{ 'emr.pa.easing' | translate }}</span>
                        <his-emr-pa-chips [options]="options(catalogs.easing)" [selected]="site.easingIds" [label]="'emr.pa.easing' | translate" (selectedChange)="updateSite(i, { easingIds: $event })" />
                      </div>
                    </div>
                  </div>
                }
              </article>
            } @empty {
              <p class="pa-card pa-muted">{{ 'emr.pa.noPainYet' | translate }}</p>
            }

            <section class="pa-card">
              <div class="pa-row pa-row--between">
                <h4 class="pa-h">{{ 'emr.pa.severity' | translate }}</h4>
                @if (worst() !== null) {
                  <span [class]="'pa-band pa-band--' + level(worst()!).tone" data-worst>{{ worst() }}/10 · {{ 'emr.pa.level.' + level(worst()!).key | translate }}</span>
                }
              </div>
              <div class="pa-vas" dir="ltr" aria-hidden="true">
                <div class="pa-vas__bar"></div>
                @if (worst() !== null) {
                  <div class="pa-vas__mark" [style.left.%]="worst()! * 10"></div>
                }
                <div class="pa-vas__ticks"><span>0</span><span>2</span><span>4</span><span>6</span><span>8</span><span>10</span></div>
              </div>
              <p class="pa-muted">{{ 'emr.pa.severityHint' | translate }}</p>
            </section>
          </div>
        </div>
      }
    </div>
  `,
})
export class PhysioPainStepComponent {
  readonly content = input.required<PhysioContent>();
  readonly previous = input<PhysioContent | null>(null);
  readonly catalogItems = input.required<PhysioCatalogItems>();
  readonly reference = input.required<PhysioReference>();
  readonly readonly = input(false);
  readonly contentChange = output<PhysioContent>();

  private readonly translate = inject(TranslateService);

  protected readonly catalogs = PHYSIO_CATALOGS;
  protected readonly times = TIMES;
  protected readonly selected = signal<number | null>(0);

  protected readonly pain = computed<PhysioPain>(() => this.content().pain ?? {});
  protected readonly sites = computed(() => this.pain().sites ?? []);
  protected readonly worst = computed(() => worstPain(this.pain()));
  protected readonly units = computed<ChoiceOption<DurationUnit>[]>(() => durationUnits(this.translate));
  protected readonly yesNo = computed<ChoiceOption<boolean>[]>(() => {
    this.translate.currentLang();
    return [
      { value: true, label: this.translate.instant('emr.pa.yes') },
      { value: false, label: this.translate.instant('emr.pa.no') },
    ];
  });

  protected readonly level = painLevel;

  protected options(catalog: keyof PhysioCatalogItems) {
    return catalogOptions(this.catalogItems(), catalog, this.translate.currentLang() === 'ar');
  }

  protected regionName(code: string): string {
    const region = this.reference().bodyRegions.find((r) => r.code === code);
    return region ? (this.translate.currentLang() === 'ar' ? region.nameAr : region.nameEn) : code;
  }

  /** The same site's score in the assessment this one started from (a reassessment keeps its sites in order). */
  protected before(index: number, time: TimeOfDay): number | null {
    return this.previous()?.pain?.sites?.[index]?.[time] ?? null;
  }

  protected patch(change: Partial<PhysioPain>): void {
    this.contentChange.emit({ ...this.content(), pain: { ...this.pain(), ...change } });
  }

  protected setNotApplicable(notApplicable: boolean): void {
    this.contentChange.emit({ ...this.content(), pain: notApplicable ? { notApplicable: true } : { notApplicable: false, sites: [] } });
  }

  protected addSite(point: ChartPoint): void {
    const site: PainSite = { ...point, size: DEFAULT_SIZE, regionCode: regionAt(point.view, point.x, point.y) };
    this.patch({ sites: [...this.sites(), site] });
    this.selected.set(this.sites().length);
  }

  protected moveSite(index: number, point: ChartPoint): void {
    this.updateSite(index, { x: point.x, y: point.y, regionCode: regionAt(point.view, point.x, point.y) });
  }

  protected updateSite(index: number, change: Partial<PainSite>): void {
    this.patch({ sites: this.sites().map((site, i) => (i === index ? { ...site, ...change } : site)) });
  }

  protected setTime(index: number, time: TimeOfDay, value: number | null): void {
    this.updateSite(index, { [time]: value });
  }

  protected setOnset(index: number, value: number | string | null, unit: DurationUnit | null): void {
    const n = value === null || value === '' ? NaN : Number(value);
    this.updateSite(index, { onset: Number.isFinite(n) && unit ? { value: n, unit } : null });
  }

  protected removeSite(index: number): void {
    this.patch({ sites: this.sites().filter((_, i) => i !== index) });
    this.selected.set(null);
  }
}
