import { ChangeDetectionStrategy, Component, computed, input } from '@angular/core';
import { TranslatePipe } from '@ngx-translate/core';
import { ButtonModule } from 'primeng/button';
import { MenuModule } from 'primeng/menu';
import { RecordActions } from './record-actions';

/**
 * Renders a record's actions in the three tiers `RecordActions` describes, so that every detail
 * screen in the module spends its header the same way.
 *
 * The overflow menu is only rendered when it has entries, and the whole component renders nothing
 * at all for a record that is finished -- a closed order should look closed, not like a screen whose
 * buttons happen to do nothing.
 */
@Component({
  selector: 'his-inventory-record-actions',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [ButtonModule, MenuModule, TranslatePipe],
  template: `
    @if (actions().secondary; as secondary) {
      <p-button
        severity="secondary"
        [outlined]="true"
        [icon]="secondary.icon ?? ''"
        [loading]="secondary.busy ?? false"
        [label]="secondary.labelKey | translate"
        (onClick)="secondary.run()"
      />
    }

    @if (actions().primary; as primary) {
      <p-button
        [icon]="primary.icon ?? ''"
        [loading]="primary.busy ?? false"
        [label]="primary.labelKey | translate"
        (onClick)="primary.run()"
      />
    }

    @if (overflow().length) {
      <p-button
        severity="secondary"
        [text]="true"
        icon="pi pi-ellipsis-v"
        [ariaLabel]="'common.moreActions' | translate"
        (onClick)="menu.toggle($event)"
      />
      <!-- Appended to the body so the menu is not clipped by the header's own overflow, the same
           way inventory-row-actions already does it for table rows. -->
      <p-menu #menu [model]="overflow()" [popup]="true" appendTo="body" />
    }
  `,
  styles: `
    :host {
      display: inline-flex;
      align-items: center;
      gap: var(--gl-space-2);
    }
  `,
})
export class RecordActionsComponent {
  readonly actions = input.required<RecordActions>();

  protected readonly overflow = computed(() => [...this.actions().overflow]);
}
