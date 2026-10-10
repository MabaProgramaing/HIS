import {
  AfterViewInit,
  ChangeDetectionStrategy,
  Component,
  ElementRef,
  OnChanges,
  OnDestroy,
  ViewChild,
  input,
} from '@angular/core';
import { Chart, type ChartConfiguration, type ChartDataset, type ChartType, registerables } from 'chart.js';

Chart.register(...registerables);

export interface SimpleChartDatum {
  label: string;
  value: number;
}

/** One plotted measure. Two or more of these get a legend; one does not need it. */
export interface ChartSeries {
  label: string;
  /** A validated categorical slot -- see --gl-chart-series-1/2 in tokens.scss. */
  color: string;
  data: readonly number[];
}

/** The chrome colours, read from tokens so the chart follows the theme instead of sitting outside it. */
interface ChartChrome {
  surface: string;
  grid: string;
  text: string;
}

function readChrome(): ChartChrome {
  const styles = getComputedStyle(document.documentElement);
  const read = (name: string, fallback: string) => styles.getPropertyValue(name).trim() || fallback;

  return {
    surface: read('--gl-color-bg', '#ffffff'),
    grid: read('--gl-color-border', '#e5e7eb'),
    text: read('--gl-color-text-muted', '#6b7280'),
  };
}

/** The area wash under a line: the series hue at ~10%, never a saturated block. */
function wash(color: string): string {
  const hex = color.trim();
  if (!/^#([0-9a-f]{6})$/i.test(hex)) {
    return hex;
  }
  const r = parseInt(hex.slice(1, 3), 16);
  const g = parseInt(hex.slice(3, 5), 16);
  const b = parseInt(hex.slice(5, 7), 16);
  return `rgba(${r}, ${g}, ${b}, 0.1)`;
}

const groupThousands = (value: number) => value.toLocaleString();

/**
 * Draws the value on the cap of each column, in ink rather than in the series colour, and only when
 * it fits: a label wider than its own bar is skipped rather than clipped or left to overlap its
 * neighbour. Inline so the component needs no plugin dependency for one short routine.
 */
const valueLabelsPlugin = (color: string) => ({
  id: 'glValueLabels',
  afterDatasetsDraw(chart: Chart) {
    const { ctx } = chart;
    ctx.save();
    ctx.font = '600 11px system-ui, sans-serif';
    ctx.fillStyle = color;
    ctx.textAlign = 'center';
    ctx.textBaseline = 'bottom';

    for (const meta of chart.getSortedVisibleDatasetMetas()) {
      const values = chart.data.datasets[meta.index]?.data ?? [];

      meta.data.forEach((element, index) => {
        const value = Number(values[index] ?? 0);
        if (!value) {
          return;
        }

        const text = groupThousands(value);
        const bar = element as unknown as { x: number; y: number; width?: number };

        // Leave 4px of air either side; anything tighter reads as a collision, so the value stays
        // in the tooltip instead of being clipped onto its neighbour.
        if (bar.width !== undefined && ctx.measureText(text).width > bar.width - 8) {
          return;
        }

        ctx.fillText(text, bar.x, bar.y - 4);
      });
    }

    ctx.restore();
  },
});

/**
 * A chart.js wrapper for bar and line charts, styled once so every dashboard in the suite reads the
 * same way.
 *
 * <p>
 * It used to take a single <code>{label, value}[]</code> and nothing else, which had two
 * consequences worth naming. The first was analytical: a chart comparing two measures had to be
 * drawn as <i>two charts side by side</i> -- inventory's "stock movement by warehouse" was an
 * inbound chart beside an outbound chart, so the one question a reader actually has, in against out
 * for this warehouse, could not be answered by looking. <code>series</code> fixes that. The second
 * was cosmetic but worse at scale: everything below was chart.js defaults -- fat square bars, a grid
 * on both axes, no padding, a curve through the data points, and chrome colours that ignored the
 * theme entirely.
 * </p>
 *
 * <p>
 * The single-series inputs still work exactly as they did, because billing, EMR and inventory have
 * eight call sites between them and all of them wanted the styling rather than a new API.
 * <code>series</code> simply wins when it is set.
 * </p>
 *
 * <p>
 * <b>Known gap:</b> a canvas is opaque to a screen reader, so <code>ariaLabel</code> is the whole
 * accessible story here. The values are reachable by sighted users through the axis, the hover
 * tooltip and the direct labels, but a table-view twin is still owed.
 * </p>
 */
@Component({
  selector: 'gl-simple-chart',
  changeDetection: ChangeDetectionStrategy.OnPush,
  template: `<canvas #canvas [attr.aria-label]="ariaLabel()" role="img"></canvas>`,
  styles: [
    `
      :host {
        display: block;
        position: relative;
        width: 100%;
        height: 100%;
      }
    `,
  ],
})
export class SimpleChartComponent implements AfterViewInit, OnChanges, OnDestroy {
  @ViewChild('canvas', { static: true }) private readonly canvasRef!: ElementRef<HTMLCanvasElement>;

  readonly type = input<ChartType>('bar');

  /** Single-series shape, kept for every existing caller. Ignored when `series` is set. */
  readonly data = input<readonly SimpleChartDatum[]>([]);
  readonly label = input<string>('Value');
  readonly color = input<string>('#0072B2');

  /** Multi-series shape. `categories` supplies the shared x labels. */
  readonly series = input<readonly ChartSeries[] | null>(null);
  readonly categories = input<readonly string[]>([]);

  readonly ariaLabel = input<string>('Chart');

  /** Put the value on the cap of every column. Only sane for a handful of bars. */
  readonly showValueLabels = input(false);

  private chart: Chart | null = null;

  ngAfterViewInit(): void {
    this.render();
  }

  /**
   * Any input, not just the data. The previous version returned early unless `data` had changed, so
   * a theme flip -- which changes only the colours -- repainted nothing and left the chart in the
   * other theme's palette.
   */
  ngOnChanges(): void {
    if (this.chart) {
      this.render();
    }
  }

  ngOnDestroy(): void {
    this.chart?.destroy();
  }

  private resolvedSeries(): { categories: readonly string[]; series: readonly ChartSeries[] } {
    const multi = this.series();

    if (multi && multi.length > 0) {
      return { categories: this.categories(), series: multi };
    }

    const single = this.data();
    return {
      categories: single.map((d) => d.label),
      series: [{ label: this.label(), color: this.color(), data: single.map((d) => d.value) }],
    };
  }

  private render(): void {
    this.chart?.destroy();

    const chrome = readChrome();
    const { categories, series } = this.resolvedSeries();
    const isLine = this.type() === 'line';

    // Quantities issued, receipts, counts: whole things. Left to pick its own ticks the axis offered
    // 0.5 and 1.5 of them, which is not a quantity anybody can issue.
    const wholeNumbersOnly = series.every((s) => s.data.every((value) => Number.isInteger(value)));

    const datasets: ChartDataset[] = series.map((s) => {
      if (isLine) {
        return {
          label: s.label,
          data: [...s.data],
          borderColor: s.color,
          // A wash, not a block -- and only under a single series, where it cannot hide another.
          backgroundColor: series.length === 1 ? wash(s.color) : 'transparent',
          fill: series.length === 1,
          borderWidth: 2,
          borderJoinStyle: 'round',
          borderCapStyle: 'round',
          // Straight segments: a curve through monthly totals invents values between the months.
          tension: 0,
          pointRadius: 4,
          pointHoverRadius: 6,
          pointBackgroundColor: s.color,
          // The 2px surface ring, so a marker stays legible where it crosses the line.
          pointBorderColor: chrome.surface,
          pointBorderWidth: 2,
        } as ChartDataset;
      }

      return {
        label: s.label,
        data: [...s.data],
        backgroundColor: s.color,
        // Capped rather than filling the slot, so the band's leftover reads as air.
        maxBarThickness: 24,
        // Pull the members of a group together. Left at the chart.js default the two bars for one
        // warehouse sat a bar's width apart, so the outbound bar read as belonging to the category
        // next door -- which defeats the only comparison a grouped chart exists to make.
        categoryPercentage: series.length > 1 ? 0.4 : 0.6,
        barPercentage: series.length > 1 ? 0.95 : 1,
        borderRadius: 4,
        // Rounded at the data end, square where it meets the baseline.
        borderSkipped: 'bottom',
        // The surface gap between touching bars -- surface colour, not a stroke of ink.
        borderColor: chrome.surface,
        borderWidth: { top: 0, bottom: 0, left: 1, right: 1 },
      } as ChartDataset;
    });

    const config: ChartConfiguration = {
      type: this.type(),
      data: { labels: [...categories], datasets },
      plugins: this.showValueLabels() && !isLine ? [valueLabelsPlugin(chrome.text)] : [],
      options: {
        responsive: true,
        maintainAspectRatio: false,
        // Breathing room; the top gap leaves space for a value label on a full-height column.
        layout: { padding: { top: this.showValueLabels() ? 20 : 8, right: 8, bottom: 0, left: 0 } },
        interaction: { mode: isLine ? 'index' : 'nearest', intersect: !isLine },
        plugins: {
          // A legend is the dependable identity channel for two or more series; one series is
          // already named by the card's own title, so a box with a single swatch is just clutter.
          legend: {
            display: series.length > 1,
            position: 'bottom',
            align: 'start',
            labels: {
              usePointStyle: true,
              pointStyle: 'circle',
              boxWidth: 8,
              boxHeight: 8,
              padding: 16,
              // Text wears text tokens; the dot beside it carries the identity.
              color: chrome.text,
              font: { size: 12 },
            },
          },
          tooltip: {
            backgroundColor: chrome.surface,
            titleColor: chrome.text,
            bodyColor: chrome.text,
            borderColor: chrome.grid,
            borderWidth: 1,
            padding: 10,
            cornerRadius: 6,
            displayColors: series.length > 1,
            usePointStyle: true,
            callbacks: {
              label: (context) => {
                const value = groupThousands(context.parsed.y ?? 0);
                return series.length > 1 ? ` ${context.dataset.label}: ${value}` : ` ${value}`;
              },
            },
          },
        },
        scales: {
          x: {
            // No vertical grid: the categories are named on the axis, they do not need ruling off.
            grid: { display: false },
            border: { color: chrome.grid },
            ticks: { color: chrome.text, font: { size: 11 }, autoSkip: true, maxRotation: 0 },
          },
          y: {
            beginAtZero: true,
            // One hairline step off the surface, solid, recessive -- it carries the values that are
            // not directly labelled.
            grid: { color: chrome.grid, lineWidth: 1, drawTicks: false },
            border: { display: false },
            ticks: {
              color: chrome.text,
              font: { size: 11 },
              padding: 8,
              maxTicksLimit: 5,
              precision: wholeNumbersOnly ? 0 : undefined,
              callback: (value) => groupThousands(Number(value)),
            },
          },
        },
      },
    };

    this.chart = new Chart(this.canvasRef.nativeElement, config);
  }
}
