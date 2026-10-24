import { ChangeDetectionStrategy, Component, computed, inject, input, output } from '@angular/core';
import { ButtonModule } from 'primeng/button';
import { MenuModule } from 'primeng/menu';
import type { MenuItem } from 'primeng/api';
import { TranslateService } from '@ngx-translate/core';
import { translateFallback } from './table-i18n.util';
import type { RecordStatusFilter } from './data-table.models';

/** The table's soft-delete visibility control: one icon button, opens a menu of Existing/Deleted/All with the current choice checked. */
@Component({
  selector: 'gl-table-status-filter',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [ButtonModule, MenuModule],
  template: `
    <p-button
      type="button"
      [text]="true"
      severity="secondary"
      icon="pi pi-trash"
      [attr.aria-label]="buttonLabel()"
      [title]="buttonLabel()"
      (onClick)="menu.toggle($event)"
    />
    <p-menu #menu [popup]="true" [model]="items()" />
  `,
})
export class TableStatusFilterComponent {
  readonly value = input.required<RecordStatusFilter>();
  readonly valueChange = output<RecordStatusFilter>();

  private readonly translate = inject(TranslateService);

  protected readonly buttonLabel = computed(() => {
    this.translate.currentLang();
    return translateFallback(this.translate, 'common.table.statusFilter', 'Existing / deleted');
  });

  protected readonly items = computed<MenuItem[]>(() => {
    this.translate.currentLang();
    const current = this.value();

    const option = (value: RecordStatusFilter, key: string, fallback: string): MenuItem => ({
      label: translateFallback(this.translate, key, fallback),
      icon: current === value ? 'pi pi-check' : undefined,
      command: () => this.valueChange.emit(value),
    });

    return [
      option('ActiveOnly', 'common.table.existing', 'Existing'),
      option('DeletedOnly', 'common.table.deleted', 'Deleted'),
      option('All', 'common.table.all', 'All'),
    ];
  });
}
