import { ChangeDetectionStrategy, Component } from '@angular/core';
import { NotificationPreferencesComponent } from '@greenland/his-shared';
import { TranslatePipe } from '@ngx-translate/core';
import { InventoryPageComponent } from '../shared/inventory-page.component';

/** Settings → Notifications (HIS-066): the shared preferences matrix inside the inventory shell. */
@Component({
  selector: 'his-inventory-notification-settings-page',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [InventoryPageComponent, NotificationPreferencesComponent, TranslatePipe],
  template: `
    <his-inventory-page [title]="'notifications.settingsTitle' | translate" [subtitle]="'notifications.settingsSubtitle' | translate">
      <gl-notification-preferences />
    </his-inventory-page>
  `,
})
export class NotificationSettingsPage {}
