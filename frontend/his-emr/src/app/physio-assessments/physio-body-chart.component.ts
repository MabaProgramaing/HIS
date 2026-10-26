import { ChangeDetectionStrategy, Component, computed, input, output } from '@angular/core';
import { TranslatePipe } from '@ngx-translate/core';
import { BODY_VIEWS, BodyChartView, PainSite } from './physio-assessment.models';

export interface ChartPoint {
  view: BodyChartView;
  x: number;
  y: number;
}

/**
 * The body chart: the hospital form's four views (front, right side, left side, back), traced to vector so they
 * stay sharp at any size. Clicking a view places a pain site there; each site is a numbered circle, sized as a
 * fraction of the drawing's height so a circle covers the same area on every view. From the keyboard, Enter on a
 * view places a site at its centre and the arrow keys move the selected site.
 */
@Component({
  selector: 'his-emr-pa-body-chart',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [TranslatePipe],
  template: `
    <div class="pa-chart">
      @for (view of views(); track view.view) {
        <figure class="pa-chart__view" [style.flex-grow]="view.width">
          <svg
            class="pa-chart__svg"
            [class.pa-chart__svg--readonly]="readonly()"
            [attr.viewBox]="'0 0 ' + view.width + ' ' + view.height"
            role="img"
            [attr.aria-label]="('emr.pa.view' + view.view) | translate"
            [attr.data-view]="view.view"
            [attr.tabindex]="readonly() ? null : 0"
            (click)="place($event, view)"
            (keydown)="key($event, view)"
          >
            <image [attr.href]="view.asset" x="0" y="0" [attr.width]="view.width" [attr.height]="view.height" />
            @for (mark of view.marks; track mark.index) {
              <g class="pa-chart__mark" [class.pa-chart__mark--on]="mark.index === selected()" (click)="choose($event, mark.index)">
                <circle [attr.cx]="mark.cx" [attr.cy]="mark.cy" [attr.r]="mark.r" />
                <text [attr.x]="mark.cx" [attr.y]="mark.cy" [attr.font-size]="mark.r" text-anchor="middle" dominant-baseline="central">
                  {{ mark.index + 1 }}
                </text>
              </g>
            }
          </svg>
          <figcaption>{{ ('emr.pa.view' + view.view) | translate }}</figcaption>
        </figure>
      }
    </div>
  `,
  styles: `
    .pa-chart { display: flex; gap: 10px; align-items: flex-end; }
    .pa-chart__view { margin: 0; flex: 1 1 0; min-width: 0; text-align: center; }
    .pa-chart__view figcaption { margin-top: 4px; font-size: 12px; color: var(--gl-color-text-muted); }
    .pa-chart__svg { display: block; width: 100%; height: auto; cursor: crosshair; }
    .pa-chart__svg--readonly { cursor: default; }
    .pa-chart__mark { cursor: pointer; }
    .pa-chart__mark circle { fill: rgb(234 88 12 / 0.2); stroke: #c2410c; stroke-width: 1.2; }
    .pa-chart__mark--on circle { fill: rgb(234 88 12 / 0.38); stroke-width: 2; }
    .pa-chart__mark text { fill: #7c2d12; font-weight: 700; pointer-events: none; }
  `,
})
export class PhysioBodyChartComponent {
  readonly sites = input<PainSite[]>([]);
  readonly selected = input<number | null>(null);
  readonly readonly = input(false);

  readonly add = output<ChartPoint>();
  readonly siteSelect = output<number>();
  readonly move = output<{ index: number; point: ChartPoint }>();

  protected readonly views = computed(() => {
    const sites = this.sites();
    return BODY_VIEWS.map((view) => ({
      ...view,
      marks: sites
        .map((site, index) => ({ site, index }))
        .filter(({ site }) => site.view === view.view)
        .map(({ site, index }) => ({
          index,
          cx: site.x * view.width,
          cy: site.y * view.height,
          r: site.size * view.height,
        })),
    }));
  });

  protected place(event: MouseEvent, view: { view: BodyChartView }): void {
    if (this.readonly()) {
      return;
    }
    const rect = (event.currentTarget as SVGElement).getBoundingClientRect();
    if (rect.width === 0 || rect.height === 0) {
      return;
    }
    const round = (v: number) => Math.min(1, Math.max(0, Math.round(v * 1000) / 1000));
    this.add.emit({ view: view.view, x: round((event.clientX - rect.left) / rect.width), y: round((event.clientY - rect.top) / rect.height) });
  }

  protected choose(event: MouseEvent, index: number): void {
    event.stopPropagation();
    this.siteSelect.emit(index);
  }

  private static readonly STEPS: Record<string, [number, number]> = {
    ArrowUp: [0, -0.01], ArrowDown: [0, 0.01], ArrowLeft: [-0.01, 0], ArrowRight: [0.01, 0],
  };

  protected key(event: KeyboardEvent, view: { view: BodyChartView }): void {
    if (this.readonly()) {
      return;
    }
    if (event.key === 'Enter' || event.key === ' ') {
      event.preventDefault();
      this.add.emit({ view: view.view, x: 0.5, y: 0.45 });
      return;
    }
    const step = PhysioBodyChartComponent.STEPS[event.key];
    const index = this.selected();
    const site = index === null ? undefined : this.sites()[index];
    if (!step || index === null || !site || site.view !== view.view) {
      return;
    }
    event.preventDefault();
    const clamp = (v: number) => Math.min(1, Math.max(0, Math.round(v * 1000) / 1000));
    this.move.emit({ index, point: { view: site.view, x: clamp(site.x + step[0]), y: clamp(site.y + step[1]) } });
  }
}
