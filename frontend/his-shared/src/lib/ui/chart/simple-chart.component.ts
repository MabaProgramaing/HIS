import { AfterViewInit, ChangeDetectionStrategy, Component, ElementRef, OnChanges, OnDestroy, SimpleChanges, ViewChild, input } from '@angular/core';
import { Chart, type ChartConfiguration, type ChartType, registerables } from 'chart.js';

Chart.register(...registerables);

export interface SimpleChartDatum {
  label: string;
  value: number;
}

/**
 * A minimal, reusable wrapper around chart.js for basic bar/line charts of {label, value} pairs.
 * chart.js has no Angular dependency and is trivially wrapped, which is why this exists instead of
 * an Angular-specific charting library -- see docs/frontend/his-inventory/doc.md's Phase 20 entry
 * for the full comparison against ngx-charts/ng2-charts. Deliberately not a generic charting
 * abstraction layer: it exposes exactly the one shape (label/value pairs) needed for the Phase 20
 * proof-of-concept and the Phase 21 dashboard widgets that will follow.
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
      }
    `,
  ],
})
export class SimpleChartComponent implements AfterViewInit, OnChanges, OnDestroy {
  @ViewChild('canvas', { static: true }) private readonly canvasRef!: ElementRef<HTMLCanvasElement>;

  readonly type = input<ChartType>('bar');
  readonly data = input.required<SimpleChartDatum[]>();
  readonly label = input<string>('Value');
  readonly ariaLabel = input<string>('Chart');
  readonly color = input<string>('#3b82f6');

  private chart: Chart | null = null;

  ngAfterViewInit(): void {
    this.render();
  }

  ngOnChanges(changes: SimpleChanges): void {
    if (!changes['data'] || changes['data'].firstChange) {
      return;
    }
    this.render();
  }

  ngOnDestroy(): void {
    this.chart?.destroy();
  }

  private render(): void {
    this.chart?.destroy();

    const config: ChartConfiguration = {
      type: this.type(),
      data: {
        labels: this.data().map((d) => d.label),
        datasets: [
          {
            label: this.label(),
            data: this.data().map((d) => d.value),
            backgroundColor: this.color(),
            borderColor: this.color(),
            tension: 0.3,
          },
        ],
      },
      options: {
        responsive: true,
        maintainAspectRatio: false,
        plugins: {
          legend: { display: false },
        },
        scales: {
          y: { beginAtZero: true },
        },
      },
    };

    this.chart = new Chart(this.canvasRef.nativeElement, config);
  }
}
