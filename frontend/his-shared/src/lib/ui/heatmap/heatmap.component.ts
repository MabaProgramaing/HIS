import { ChangeDetectionStrategy, Component, ElementRef, computed, inject, input, output, signal } from '@angular/core';

export interface HeatmapAxisItem {
  id: string;
  label: string;
}

/** One cell. `value` null means "no data" and renders as an empty, hatched cell rather than a zero. */
export interface HeatmapCell {
  rowId: string;
  columnId: string;
  value: number | null;
  /** What the cell says when focused or hovered; falls back to the value. */
  label?: string;
  /** A tone overrides the scale: the caller has already judged the cell (short, tight, covered). */
  tone?: HeatmapTone;
}

export type HeatmapTone = 'danger' | 'warning' | 'success' | 'neutral' | 'empty';

/**
 * A rows × columns grid of shaded cells (HIS-061): warehouses down, categories across, days of cover
 * in each. CSS grid and tokens only -- no chart library -- because a heatmap is a table with colour,
 * and a table is what a screen reader and a keyboard already know how to walk.
 *
 * Keyboard: the grid is one tab stop (a roving tabindex -- only the current cell is reachable by
 * Tab); arrows move focus between cells, Home/End jump within the row, Enter or Space selects
 * (`cellSelected`). Colour never carries the meaning alone: every cell has
 * an accessible label with its value, and the tone classes also change the text.
 */
@Component({
  selector: 'gl-heatmap',
  changeDetection: ChangeDetectionStrategy.OnPush,
  template: `
    <div
      class="gl-heatmap"
      role="grid"
      [attr.aria-label]="ariaLabel()"
      [attr.aria-rowcount]="rows().length + 1"
      [attr.aria-colcount]="columns().length + 1"
      [style.--gl-heatmap-columns]="columns().length"
    >
      <div class="gl-heatmap__row gl-heatmap__row--header" role="row">
        <div class="gl-heatmap__corner" role="columnheader">{{ cornerLabel() }}</div>
        @for (column of columns(); track column.id) {
          <div class="gl-heatmap__column-header" role="columnheader" [title]="column.label">{{ column.label }}</div>
        }
      </div>
      @for (row of rows(); track row.id; let r = $index) {
        <div class="gl-heatmap__row" role="row">
          <div class="gl-heatmap__row-header" role="rowheader" [title]="row.label">{{ row.label }}</div>
          @for (column of columns(); track column.id; let c = $index) {
            @let cell = cellAt(row.id, column.id);
            <div
              class="gl-heatmap__cell"
              [class]="'gl-heatmap__cell--' + toneOf(cell)"
              role="gridcell"
              [attr.aria-label]="cellLabel(row, column, cell)"
              [attr.aria-selected]="focusedRow() === r && focusedColumn() === c"
              [attr.tabindex]="focusedRow() === r && focusedColumn() === c ? 0 : -1"
              [attr.data-row]="r"
              [attr.data-column]="c"
              [title]="cellLabel(row, column, cell)"
              (click)="select(r, c)"
              (keydown)="onKeydown($event)"
            >
              {{ display(cell) }}
            </div>
          }
        </div>
      }
    </div>
  `,
  styles: [
    `
      :host {
        display: block;
        min-width: 0;
        overflow-x: auto;
      }

      .gl-heatmap {
        display: grid;
        gap: var(--gl-space-1);
        min-width: max-content;
        font-size: var(--gl-font-size-sm);
        color: var(--gl-color-text);
      }

      .gl-heatmap__row {
        display: grid;
        grid-template-columns: 9rem repeat(var(--gl-heatmap-columns), minmax(4.5rem, 1fr));
        gap: var(--gl-space-1);
      }

      .gl-heatmap__corner,
      .gl-heatmap__column-header,
      .gl-heatmap__row-header {
        padding: var(--gl-space-1) var(--gl-space-2);
        color: var(--gl-color-text-muted);
        font-weight: var(--gl-font-weight-medium);
        white-space: nowrap;
        overflow: hidden;
        text-overflow: ellipsis;
      }

      .gl-heatmap__column-header {
        text-align: center;
      }

      .gl-heatmap__cell {
        display: flex;
        align-items: center;
        justify-content: center;
        min-height: 2.5rem;
        border-radius: var(--gl-radius);
        border: 1px solid transparent;
        font-weight: var(--gl-font-weight-semibold);
        font-variant-numeric: tabular-nums;
        cursor: pointer;
      }

      .gl-heatmap__cell--danger {
        background: var(--gl-color-danger-bg);
        color: var(--gl-color-danger-fg);
        border-color: var(--gl-color-danger-border);
      }

      .gl-heatmap__cell--warning {
        background: var(--gl-color-warning-bg);
        color: var(--gl-color-warning-fg);
        border-color: var(--gl-color-warning-border);
      }

      .gl-heatmap__cell--success {
        background: var(--gl-color-success-bg);
        color: var(--gl-color-success-fg);
        border-color: var(--gl-color-success-border);
      }

      .gl-heatmap__cell--neutral {
        background: var(--gl-color-neutral-bg);
        color: var(--gl-color-neutral-fg);
        border-color: var(--gl-color-neutral-border);
      }

      .gl-heatmap__cell--empty {
        background: repeating-linear-gradient(
          135deg,
          var(--gl-color-surface) 0,
          var(--gl-color-surface) 4px,
          var(--gl-color-neutral-bg) 4px,
          var(--gl-color-neutral-bg) 8px
        );
        color: var(--gl-color-text-subtle);
        border-color: var(--gl-color-border);
        cursor: default;
      }

      .gl-heatmap__cell:focus-visible {
        outline: var(--gl-focus-ring-width) solid var(--gl-focus-ring-color);
        outline-offset: 1px;
      }
    `,
  ],
})
export class HeatmapComponent {
  private readonly host = inject<ElementRef<HTMLElement>>(ElementRef);

  readonly rows = input.required<HeatmapAxisItem[]>();
  readonly columns = input.required<HeatmapAxisItem[]>();
  readonly cells = input.required<HeatmapCell[]>();
  readonly cornerLabel = input<string>('');
  readonly ariaLabel = input<string>('Heatmap');
  /** Shown for a cell with no data. */
  readonly emptyText = input<string>('—');
  /** Thresholds for the default scale when a cell carries no tone: below `low` is danger, below `high` warning, else success. */
  readonly low = input<number>(7);
  readonly high = input<number>(30);

  readonly cellSelected = output<HeatmapCell>();

  protected readonly focusedRow = signal(0);
  protected readonly focusedColumn = signal(0);

  private readonly index = computed(() => {
    const map = new Map<string, HeatmapCell>();
    for (const cell of this.cells()) {
      map.set(`${cell.rowId}|${cell.columnId}`, cell);
    }
    return map;
  });

  protected cellAt(rowId: string, columnId: string): HeatmapCell | null {
    return this.index().get(`${rowId}|${columnId}`) ?? null;
  }

  protected toneOf(cell: HeatmapCell | null): HeatmapTone {
    if (!cell || cell.value === null) {
      return 'empty';
    }
    if (cell.tone) {
      return cell.tone;
    }
    if (cell.value < this.low()) {
      return 'danger';
    }
    return cell.value < this.high() ? 'warning' : 'success';
  }

  protected display(cell: HeatmapCell | null): string {
    if (!cell || cell.value === null) {
      return this.emptyText();
    }
    return cell.label ?? String(cell.value);
  }

  protected cellLabel(row: HeatmapAxisItem, column: HeatmapAxisItem, cell: HeatmapCell | null): string {
    return `${row.label} × ${column.label}: ${this.display(cell)}`;
  }

  protected select(row: number, column: number): void {
    this.focusedRow.set(row);
    this.focusedColumn.set(column);
    const cell = this.cellAt(this.rows()[row]?.id, this.columns()[column]?.id);
    if (cell && cell.value !== null) {
      this.cellSelected.emit(cell);
    }
  }

  protected onKeydown(event: KeyboardEvent): void {
    const rows = this.rows().length;
    const columns = this.columns().length;
    if (rows === 0 || columns === 0) {
      return;
    }

    let row = this.focusedRow();
    let column = this.focusedColumn();

    switch (event.key) {
      case 'ArrowRight':
        column = Math.min(columns - 1, column + 1);
        break;
      case 'ArrowLeft':
        column = Math.max(0, column - 1);
        break;
      case 'ArrowDown':
        row = Math.min(rows - 1, row + 1);
        break;
      case 'ArrowUp':
        row = Math.max(0, row - 1);
        break;
      case 'Home':
        column = 0;
        break;
      case 'End':
        column = columns - 1;
        break;
      case 'Enter':
      case ' ':
        event.preventDefault();
        this.select(row, column);
        return;
      default:
        return;
    }

    event.preventDefault();
    this.focusedRow.set(row);
    this.focusedColumn.set(column);
    this.focusCell(row, column);
  }

  /** Roving tabindex: focus follows the arrow keys so a screen reader announces the new cell. */
  private focusCell(row: number, column: number): void {
    const cell = this.host.nativeElement.querySelector<HTMLElement>(`[data-row="${row}"][data-column="${column}"]`);
    cell?.focus();
  }
}
