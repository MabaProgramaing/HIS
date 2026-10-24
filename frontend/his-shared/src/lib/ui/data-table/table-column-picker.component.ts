import { ChangeDetectionStrategy, Component, computed, inject, input, output } from '@angular/core';
import { FormsModule } from '@angular/forms';
import { ButtonModule } from 'primeng/button';
import { CheckboxModule } from 'primeng/checkbox';
import { PopoverModule } from 'primeng/popover';
import { TranslateService } from '@ngx-translate/core';
import { translateFallback } from './table-i18n.util';
import type { DataTableColumn } from './data-table.models';

/**
 * The "Columns" toolbar button -- opens a checklist of every column that isn't `alwaysVisible` and
 * reports the resulting visible-key set back to the table, which persists it (see
 * `gl-data-table`'s `tableId` input).
 */
@Component({
  selector: 'gl-table-column-picker',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [ButtonModule, CheckboxModule, FormsModule, PopoverModule],
  template: `
    <p-button
      type="button"
      [text]="true"
      severity="secondary"
      icon="pi pi-table"
      [attr.aria-label]="label()"
      [title]="label()"
      (onClick)="popover.toggle($event)"
    />
    <p-popover #popover>
      <div class="gl-table-column-picker__list">
        @for (column of toggleableColumns(); track column.key) {
          <label class="gl-table-column-picker__item" [for]="'gl-table-column-picker-' + column.key">
            <p-checkbox
              [inputId]="'gl-table-column-picker-' + column.key"
              [binary]="true"
              [ngModel]="isVisible(column.key)"
              (ngModelChange)="toggle(column.key, $event)"
              [ngModelOptions]="{ standalone: true }"
            />
            {{ column.header }}
          </label>
        }
      </div>
    </p-popover>
  `,
  styleUrl: './table-column-picker.component.scss',
})
export class TableColumnPickerComponent<T> {
  readonly columns = input.required<readonly DataTableColumn<T>[]>();
  readonly visibleKeys = input.required<ReadonlySet<string>>();
  readonly visibleKeysChange = output<ReadonlySet<string>>();

  private readonly translate = inject(TranslateService);

  protected readonly toggleableColumns = computed(() => this.columns().filter((column) => !column.alwaysVisible));

  protected readonly label = computed(() => {
    this.translate.currentLang();
    return translateFallback(this.translate, 'common.table.columns', 'Columns');
  });

  protected isVisible(key: string): boolean {
    return this.visibleKeys().has(key);
  }

  protected toggle(key: string, visible: boolean): void {
    const next = new Set(this.visibleKeys());

    if (visible) {
      next.add(key);
    } else {
      next.delete(key);
    }

    this.visibleKeysChange.emit(next);
  }
}
