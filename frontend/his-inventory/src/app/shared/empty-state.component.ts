import { ChangeDetectionStrategy, Component, input } from '@angular/core';

@Component({
  selector: 'his-inventory-empty-state',
  changeDetection: ChangeDetectionStrategy.OnPush,
  template: `
    <div class="empty-state">
      <i class="empty-state__icon pi {{ icon() }}" aria-hidden="true"></i>
      <p class="empty-state__title">{{ title() }}</p>
      @if (subtitle()) {
        <p class="empty-state__subtitle">{{ subtitle() }}</p>
      }
    </div>
  `,
  styleUrl: './empty-state.component.scss',
})
export class EmptyStateComponent {
  /** PrimeIcons name, e.g. 'pi-inbox'. */
  readonly icon = input('pi-inbox');
  readonly title = input.required<string>();
  readonly subtitle = input<string | null>(null);
}
