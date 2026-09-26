import { TranslatePipe } from '@ngx-translate/core';
import { ChangeDetectionStrategy, Component, input, output } from '@angular/core';
import { TableModule } from 'primeng/table';
import { AppShellLayoutComponent } from '@greenland/his-shared';
import { EmrNavComponent } from './emr-nav.component';
import { SectionCardComponent } from './section-card.component';
import { StatusBadgeComponent } from './status-badge.component';
import { EmptyStateComponent } from './empty-state.component';

export interface WorklistColumn<T> {
  header: string;
  value: (row: T) => string;
  /** How the cell reads: a plain value, a status/severity badge, an identifier, or secondary text. */
  kind?: 'text' | 'status' | 'severity' | 'code' | 'strong' | 'muted';
}

/**
 * The shared shape of every cross-patient clinical worklist (Master EMR Spec §58): a dense table
 * of outstanding work, each row carrying patient identity, opening the chart at the tab where the
 * work is actually done. Worklists differ only in their columns and their deep-link target, so
 * they declare those and reuse this shell rather than each hand-rolling a page.
 */
@Component({
  selector: 'his-emr-worklist',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [TranslatePipe, AppShellLayoutComponent, EmrNavComponent, TableModule, SectionCardComponent, StatusBadgeComponent, EmptyStateComponent],
  template: `
    <gl-app-shell-layout>
      <div gl-sidebar-nav>
        <his-emr-nav />
      </div>

      <div class="worklist">
        <header class="worklist__header">
          <h1>{{ heading() }}</h1>
        </header>

        @if (hint()) {
          <p class="worklist__hint">{{ hint() }}</p>
        }

        <his-emr-section [heading]="'emr.s.outstanding' | translate" [count]="loading() ? null : rows().length" [flush]="true">
          @if (loading()) {
            <p class="worklist__loading">{{ 'emr.s.loading' | translate }}</p>
          } @else if (rows().length === 0) {
            <div class="worklist__empty">
              <his-emr-empty [message]="emptyMessage()" [hint]="emptyHint()" />
            </div>
          } @else {
            <p-table [value]="tableRows()" styleClass="gl-dense" [rowHover]="true">
              <ng-template #header>
                <tr>
                  @for (column of columns(); track column.header) {
                    <th>{{ column.header }}</th>
                  }
                </tr>
              </ng-template>
              <ng-template #body let-row>
                <tr
                  tabindex="0"
                  class="worklist__row"
                  [class.gl-row--critical]="rowTone()(row) === 'critical'"
                  [class.gl-row--warning]="rowTone()(row) === 'warning'"
                  (click)="rowOpen.emit(row)"
                  (keydown.enter)="rowOpen.emit(row)"
                >
                  @for (column of columns(); track column.header) {
                    <td [class]="cellClass(column)">
                      @if (column.kind === 'status') {
                        <his-emr-status-badge [value]="column.value(row)" />
                      } @else if (column.kind === 'severity') {
                        <his-emr-status-badge [value]="column.value(row)" kind="severity" />
                      } @else {
                        {{ column.value(row) }}
                      }
                    </td>
                  }
                </tr>
              </ng-template>
            </p-table>
          }
        </his-emr-section>
      </div>
    </gl-app-shell-layout>
  `,
})
export class WorklistPageComponent<T> {
  readonly heading = input.required<string>();
  readonly hint = input<string | null>(null);
  readonly rows = input<readonly T[]>([]);
  readonly columns = input<readonly WorklistColumn<T>[]>([]);
  readonly loading = input(false);
  readonly emptyMessage = input('Nothing outstanding.');
  readonly emptyHint = input<string | null>(null);
  readonly rowTone = input<(row: T) => 'critical' | 'warning' | null>(() => null);

  readonly rowOpen = output<T>();

  protected tableRows(): T[] {
    return this.rows() as T[];
  }

  protected cellClass(column: WorklistColumn<T>): string {
    switch (column.kind) {
      case 'code':
        return 'worklist__code';
      case 'strong':
        return 'worklist__strong';
      case 'muted':
        return 'worklist__muted';
      default:
        return '';
    }
  }
}
