import { ChangeDetectionStrategy, Component, input } from '@angular/core';
import { TagModule } from 'primeng/tag';

@Component({
  selector: 'his-inventory-status-badge',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [TagModule],
  template: `
    <p-tag [severity]="isActive() ? 'success' : 'secondary'" [value]="isActive() ? 'Active' : 'Inactive'" [rounded]="true" />
  `,
})
export class StatusBadgeComponent {
  readonly isActive = input.required<boolean>();
}
