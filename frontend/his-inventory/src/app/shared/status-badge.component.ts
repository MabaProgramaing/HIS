import { ChangeDetectionStrategy, Component, input } from '@angular/core';

@Component({
  selector: 'his-inventory-status-badge',
  changeDetection: ChangeDetectionStrategy.OnPush,
  template: `
    <span class="status-badge" [class.status-badge--active]="isActive()" [class.status-badge--inactive]="!isActive()">
      {{ isActive() ? 'Active' : 'Inactive' }}
    </span>
  `,
  styleUrl: './status-badge.component.scss',
})
export class StatusBadgeComponent {
  readonly isActive = input.required<boolean>();
}
