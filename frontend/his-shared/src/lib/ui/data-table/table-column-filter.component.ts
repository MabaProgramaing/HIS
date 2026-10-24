import { ChangeDetectionStrategy, Component, computed, inject, input, output, signal } from '@angular/core';
import { FormsModule } from '@angular/forms';
import { ButtonModule } from 'primeng/button';
import { InputTextModule } from 'primeng/inputtext';
import { Popover, PopoverModule } from 'primeng/popover';
import { TranslateService } from '@ngx-translate/core';
import { translateFallback } from './table-i18n.util';

/**
 * The small filter icon a `filterable` column shows in its header -- opens a popover with a single
 * text box, applied on Enter or the Apply button. Deliberately not PrimeNG's own `pColumnFilter`
 * infrastructure (match-mode operators, filter rules, the whole apparatus): every column here is a
 * plain "contains" narrowing on top of whatever `search`/the status filter already send, and the
 * host decides what the typed value means against its own backend (see `DataTableColumn.filterable`).
 */
@Component({
  selector: 'gl-table-column-filter',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [ButtonModule, FormsModule, InputTextModule, PopoverModule],
  template: `
    <p-button
      type="button"
      [text]="true"
      size="small"
      [icon]="value() ? 'pi pi-filter-fill' : 'pi pi-filter'"
      styleClass="gl-table-column-filter__btn"
      [attr.aria-label]="filterLabel()"
      [title]="filterLabel()"
      (onClick)="onToggle($event, popover)"
    />
    <p-popover #popover>
      <div class="gl-table-column-filter__panel">
        <input
          pInputText
          [ngModel]="draft()"
          (ngModelChange)="draft.set($event)"
          [ngModelOptions]="{ standalone: true }"
          (keydown.enter)="apply(); popover.hide()"
          [placeholder]="filterLabel()"
        />
        <div class="gl-table-column-filter__actions">
          <p-button type="button" size="small" [text]="true" [label]="clearLabel()" (onClick)="clearFilter(); popover.hide()" />
          <p-button type="button" size="small" [label]="applyLabel()" (onClick)="apply(); popover.hide()" />
        </div>
      </div>
    </p-popover>
  `,
  styleUrl: './table-column-filter.component.scss',
})
export class TableColumnFilterComponent {
  readonly value = input('');
  readonly valueChange = output<string>();

  protected readonly draft = signal('');

  private readonly translate = inject(TranslateService);

  protected readonly filterLabel = computed(() => {
    this.translate.currentLang();
    return translateFallback(this.translate, 'common.table.filterColumn', 'Filter');
  });

  protected readonly applyLabel = computed(() => {
    this.translate.currentLang();
    return translateFallback(this.translate, 'common.apply', 'Apply');
  });

  protected readonly clearLabel = computed(() => {
    this.translate.currentLang();
    return translateFallback(this.translate, 'common.clear', 'Clear');
  });

  protected onToggle(event: Event, popover: Popover): void {
    this.draft.set(this.value());
    popover.toggle(event);
  }

  protected apply(): void {
    this.valueChange.emit(this.draft());
  }

  protected clearFilter(): void {
    this.draft.set('');
    this.valueChange.emit('');
  }
}
