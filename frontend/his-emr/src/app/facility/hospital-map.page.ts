import { ChangeDetectionStrategy, Component } from '@angular/core';
import { AppShellLayoutComponent, HospitalMapComponent } from '@greenland/his-shared';
import { EmrNavComponent } from '../shared/emr-nav.component';

/** The shared 3D hospital map inside the EMR shell; a ward room's beds link to the ward board. */
@Component({
  selector: 'his-emr-hospital-map-page',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [AppShellLayoutComponent, EmrNavComponent, HospitalMapComponent],
  template: `
    <gl-app-shell-layout>
      <div gl-sidebar-nav>
        <his-emr-nav />
      </div>
      <gl-hospital-map wardBoardLink="/ward-board" />
    </gl-app-shell-layout>
  `,
})
export class HospitalMapPage {}
