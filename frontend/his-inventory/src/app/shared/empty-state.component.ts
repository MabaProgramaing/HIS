import { ChangeDetectionStrategy, Component, input } from '@angular/core';

@Component({
  selector: 'his-inventory-empty-state',
  changeDetection: ChangeDetectionStrategy.OnPush,
  template: `
    <div class="empty-state">
      <span class="empty-state__icon" aria-hidden="true">{{ icon() }}</span>
      <p class="empty-state__title">{{ title() }}</p>
      @if (subtitle()) {
        <p class="empty-state__subtitle">{{ subtitle() }}</p>
      }
    </div>
  `,
  styleUrl: './empty-state.component.scss',
})
export class EmptyStateComponent {
  readonly icon = input('📭');
  readonly title = input.required<string>();
  readonly subtitle = input<string | null>(null);
}
