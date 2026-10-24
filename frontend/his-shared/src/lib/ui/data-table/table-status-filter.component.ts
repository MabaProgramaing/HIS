import { ChangeDetectionStrategy, Component, computed, inject, input, output } from '@angular/core';
import { FormsModule } from '@angular/forms';
import { SelectButtonModule } from 'primeng/selectbutton';
import { TranslateService } from '@ngx-translate/core';
import { translateFallback } from './table-i18n.util';
import type { RecordStatusFilter } from './data-table.models';

/** The Existing / Deleted / All segmented control for a table's soft-delete visibility. */
@Component({
  selector: 'gl-table-status-filter',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [FormsModule, SelectButtonModule],
  template: `
    <p-selectbutton
      [options]="options()"
      optionLabel="label"
      optionValue="value"
      [allowEmpty]="false"
      [ngModel]="value()"
      (ngModelChange)="valueChange.emit($event)"
      [ngModelOptions]="{ standalone: true }"
      styleClass="gl-table-status-filter"
    />
  `,
  styleUrl: './table-status-filter.component.scss',
})
export class TableStatusFilterComponent {
  readonly value = input.required<RecordStatusFilter>();
  readonly valueChange = output<RecordStatusFilter>();

  private readonly translate = inject(TranslateService);

  protected readonly options = computed(() => {
    this.translate.currentLang();
    return [
      { value: 'ActiveOnly' as const, label: translateFallback(this.translate, 'common.table.existing', 'Existing') },
      { value: 'DeletedOnly' as const, label: translateFallback(this.translate, 'common.table.deleted', 'Deleted') },
      { value: 'All' as const, label: translateFallback(this.translate, 'common.table.all', 'All') },
    ];
  });
}
