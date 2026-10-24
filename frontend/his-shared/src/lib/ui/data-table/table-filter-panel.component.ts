import { ChangeDetectionStrategy, Component, computed, inject, input, model, output } from '@angular/core';
import { ButtonModule } from 'primeng/button';
import { DrawerModule } from 'primeng/drawer';
import { TranslateService } from '@ngx-translate/core';
import { DirectionService } from '../../services/direction/direction.service';
import { translateFallback } from './table-i18n.util';

/**
 * The slide-over a table's Filters button opens. The table owns the open/close chrome and the
 * active-filter chip bar (generalised from `his-inventory-list-page`'s result-bar chips); the
 * host page projects its own filter controls as plain content and still owns how they translate
 * into a reload, same as every list page already does today.
 *
 * Direction-aware for the same reason `his-inventory-drawer` is: a panel belongs on the trailing
 * edge of the reading direction, right in English and left in Arabic.
 */
@Component({
  selector: 'gl-table-filter-panel',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [ButtonModule, DrawerModule],
  template: `
    <p-drawer
      [(visible)]="open"
      [position]="resolvedPosition()"
      [header]="header()"
      [style]="{ width: 'min(26rem, 100vw)' }"
      [modal]="true"
      styleClass="gl-table-filter-panel"
    >
      @if (activeFilterSummary().length) {
        <div class="gl-table-filter-panel__chips">
          @for (chip of activeFilterSummary(); track chip) {
            <span class="gl-table-filter-panel__chip">{{ chip }}</span>
          }
          <p-button
            type="button"
            severity="secondary"
            [text]="true"
            size="small"
            [label]="clearLabel()"
            (onClick)="clearFilters.emit()"
          />
        </div>
      }

      <div class="gl-table-filter-panel__body">
        <ng-content />
      </div>
    </p-drawer>
  `,
  styleUrl: './table-filter-panel.component.scss',
})
export class TableFilterPanelComponent {
  private readonly direction = inject(DirectionService);
  private readonly translate = inject(TranslateService);

  /** Two-way, driven by the toolbar's Filters button. */
  readonly open = model(false);

  readonly activeFilterSummary = input<readonly string[]>([]);

  readonly clearFilters = output<void>();

  protected readonly header = computed(() => {
    this.translate.currentLang();
    return translateFallback(this.translate, 'common.table.filters', 'Filters');
  });

  protected readonly clearLabel = computed(() => {
    this.translate.currentLang();
    return translateFallback(this.translate, 'common.clearFilters', 'Clear filters');
  });

  protected resolvedPosition(): 'left' | 'right' {
    const isRtl = this.direction.direction() === 'rtl';
    return isRtl ? 'left' : 'right';
  }
}
