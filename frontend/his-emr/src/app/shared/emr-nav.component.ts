import { ChangeDetectionStrategy, Component } from '@angular/core';
import { ModuleNavComponent, ModuleNavItem } from '@greenland/his-shared';

@Component({
  selector: 'his-emr-nav',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [ModuleNavComponent],
  template: `<gl-module-nav [items]="items" />`,
})
export class EmrNavComponent {
  protected readonly items: ModuleNavItem[] = [
    { label: 'Dashboard', icon: 'pi-chart-bar', routerLink: '/dashboard' },
    { label: 'Patients', icon: 'pi-users', routerLink: '/patients' },
    { label: 'Open Encounters', icon: 'pi-calendar-clock', routerLink: '/open-encounters' },
    { label: 'Active Alerts', icon: 'pi-bell', routerLink: '/active-alerts' },
    { label: 'Critical Labs', icon: 'pi-exclamation-triangle', routerLink: '/critical-labs' },
    { label: 'Pending Referrals', icon: 'pi-share-alt', routerLink: '/pending-referrals' },
    { label: 'Note Templates', icon: 'pi-file-edit', routerLink: '/note-templates' },
    { label: 'Reference Data', icon: 'pi-database', routerLink: '/reference-data' },
    { label: 'Wards & Beds', icon: 'pi-building', routerLink: '/adt-structure' },
  ];
}
