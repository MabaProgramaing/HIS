import { ChangeDetectionStrategy, Component, computed, input, output } from '@angular/core';

export type CompareTone = 'neutral' | 'success' | 'warning' | 'danger';

export interface CompareColumn {
  id: string;
  label: string;
  sublabel?: string | null;
  /** Small facts under the heading (lead time, grade…). */
  badges?: { text: string; tone?: CompareTone }[];
}

export interface CompareCell {
  /** What is written in the cell; empty means "no offer". */
  value: string;
  sublabel?: string | null;
  tone?: CompareTone;
  /** Marks the cell as the best in its row -- a star, not only a colour. */
  best?: boolean;
  /** Something worth reading before choosing (below MOQ, expired…). */
  warning?: string | null;
  disabled?: boolean;
}

export interface CompareRow {
  id: string;
  label: string;
  sublabel?: string | null;
  cells: Record<string, CompareCell | undefined>;
}

export interface CompareSelection {
  rowId: string;
  columnId: string;
}

/**
 * A side-by-side comparison matrix (HIS-068): rows are what is being compared (RFQ lines), columns
 * are who is offering (suppliers), each cell one choice. Every cell is a button with a pressed state
 * so a keyboard walks it with Tab and picks with Enter or Space; the best cell of a row carries a
 * star and the tone classes also change the text. Tokens only; RTL through logical properties.
 */
@Component({
  selector: 'gl-compare-table',
  changeDetection: ChangeDetectionStrategy.OnPush,
  template: `
    <div class="gl-compare" role="region" [attr.aria-label]="ariaLabel()">
      <table class="gl-compare__table">
        <thead>
          <tr>
            <th scope="col" class="gl-compare__corner">{{ cornerLabel() }}</th>
            @for (column of columns(); track column.id) {
              <th scope="col" class="gl-compare__column">
                <span class="gl-compare__column-label">{{ column.label }}</span>
                @if (column.sublabel) {
                  <span class="gl-compare__sub">{{ column.sublabel }}</span>
                }
                @if (column.badges?.length) {
                  <span class="gl-compare__badges">
                    @for (badge of column.badges; track badge.text) {
                      <span [class]="'gl-compare__badge gl-compare__badge--' + (badge.tone ?? 'neutral')">{{ badge.text }}</span>
                    }
                  </span>
                }
              </th>
            }
          </tr>
        </thead>
        <tbody>
          @for (row of rows(); track row.id) {
            <tr>
              <th scope="row" class="gl-compare__row-label">
                <span>{{ row.label }}</span>
                @if (row.sublabel) {
                  <span class="gl-compare__sub">{{ row.sublabel }}</span>
                }
              </th>
              @for (column of columns(); track column.id) {
                @let cell = row.cells[column.id];
                <td class="gl-compare__cell">
                  @if (cell && cell.value) {
                    <button
                      type="button"
                      [class]="'gl-compare__choice gl-compare__choice--' + (cell.tone ?? 'neutral')"
                      [class.gl-compare__choice--selected]="isSelected(row.id, column.id)"
                      [class.gl-compare__choice--best]="cell.best"
                      [attr.aria-pressed]="isSelected(row.id, column.id)"
                      [attr.aria-label]="cellLabel(row, column, cell)"
                      [disabled]="cell.disabled || !selectable()"
                      [title]="cell.warning ?? ''"
                      (click)="select(row.id, column.id)"
                    >
                      <span class="gl-compare__value">
                        @if (cell.best) {
                          <i class="pi pi-star-fill gl-compare__star" aria-hidden="true"></i>
                        }
                        {{ cell.value }}
                      </span>
                      @if (cell.sublabel) {
                        <span class="gl-compare__sub">{{ cell.sublabel }}</span>
                      }
                      @if (cell.warning) {
                        <span class="gl-compare__warning"><i class="pi pi-exclamation-triangle" aria-hidden="true"></i> {{ cell.warning }}</span>
                      }
                    </button>
                  } @else {
                    <span class="gl-compare__none" aria-hidden="true">—</span>
                  }
                </td>
              }
            </tr>
          }
        </tbody>
      </table>
    </div>
  `,
  styleUrl: './compare-table.component.scss',
})
export class CompareTableComponent {
  readonly columns = input.required<CompareColumn[]>();
  readonly rows = input.required<CompareRow[]>();
  /** The chosen column per row; rows absent from the map have no choice yet. */
  readonly selection = input<Record<string, string | undefined>>({});
  readonly selectable = input(true);
  readonly cornerLabel = input('');
  readonly ariaLabel = input('Comparison');
  readonly bestLabel = input('best');

  readonly selected = output<CompareSelection>();

  private readonly selectionMap = computed(() => this.selection());

  protected isSelected(rowId: string, columnId: string): boolean {
    return this.selectionMap()[rowId] === columnId;
  }

  protected cellLabel(row: CompareRow, column: CompareColumn, cell: CompareCell): string {
    const best = cell.best ? ` (${this.bestLabel()})` : '';
    const warning = cell.warning ? ` — ${cell.warning}` : '';
    return `${row.label} × ${column.label}: ${cell.value}${best}${warning}`;
  }

  protected select(rowId: string, columnId: string): void {
    this.selected.emit({ rowId, columnId });
  }
}
