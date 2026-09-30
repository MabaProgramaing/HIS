import { ChangeDetectionStrategy, Component } from '@angular/core';
import { AppShellLayoutComponent, NotificationPreferencesComponent } from '@greenland/his-shared';
import { TranslatePipe } from '@ngx-translate/core';
import { PharmacyNavComponent } from '../shared/pharmacy-nav.component';

/** Settings → Notifications (HIS-066): the shared preferences matrix inside the pharmacy shell. */
@Component({
  selector: 'his-pharmacy-notification-settings-page',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [AppShellLayoutComponent, PharmacyNavComponent, NotificationPreferencesComponent, TranslatePipe],
  template: `
    <gl-app-shell-layout>
      <div gl-sidebar-nav>
        <his-pharmacy-nav />
      </div>

      <div class="settings">
        <header class="settings__header">
          <div>
            <h1>{{ 'notifications.settingsTitle' | translate }}</h1>
            <p class="settings__subtitle">{{ 'notifications.settingsSubtitle' | translate }}</p>
          </div>
        </header>
        <gl-notification-preferences />
      </div>
    </gl-app-shell-layout>
  `,
  styles: [
    `
      @use '../shared/pharmacy-page' as page;

      .settings {
        @include page.shell;
      }

      .settings__header {
        @include page.page-header;
      }

      .settings__subtitle {
        @include page.page-subtitle;
      }
    `,
  ],
})
export class NotificationSettingsPage {}
