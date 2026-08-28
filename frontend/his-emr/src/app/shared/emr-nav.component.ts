import { ChangeDetectionStrategy, Component, computed, inject } from '@angular/core';
import { ModuleNavComponent, ModuleNavItem, PermissionService } from '@greenland/his-shared';

interface EmrNavItem extends ModuleNavItem {
  permission: string;
}

/**
 * EMR module navigation, grouped the way the spec structures the module (spec §9): find a patient,
 * work the clinical worklists, run the wards, then administration. Entries the signed-in user has
 * no permission for are removed rather than shown and refused (spec §33).
 */
@Component({
  selector: 'his-emr-nav',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [ModuleNavComponent],
  template: `<gl-module-nav [items]="items()" />`,
})
export class EmrNavComponent {
  private readonly permissionService = inject(PermissionService);

  private readonly allItems: EmrNavItem[] = [
    { label: 'Dashboard', icon: 'pi-chart-bar', routerLink: '/dashboard', permission: 'emr:dashboard:read' },
    { label: 'Patient Search', icon: 'pi-users', routerLink: '/patients', permission: 'emr:patients:read' },
    { label: 'Ward Board', icon: 'pi-building', routerLink: '/ward-board', permission: 'emr:adt:read' },
    { label: 'ED Board', icon: 'pi-truck', routerLink: '/ed-board', permission: 'emr:triage:read' },
    { label: 'Shift Handover', icon: 'pi-sync', routerLink: '/handover', permission: 'emr:handover:read' },
    { label: 'Open Encounters', icon: 'pi-calendar-clock', routerLink: '/open-encounters', permission: 'emr:encounters:read' },
    { label: 'Critical Labs', icon: 'pi-exclamation-triangle', routerLink: '/critical-labs', permission: 'emr:lab-results:read' },
    { label: 'Active Alerts', icon: 'pi-bell', routerLink: '/active-alerts', permission: 'emr:alerts:read' },
    { label: 'Medications Due', icon: 'pi-clock', routerLink: '/medications-due', permission: 'emr:mar:read' },
    { label: 'Unsigned Notes', icon: 'pi-file-edit', routerLink: '/unsigned-notes', permission: 'emr:clinical-notes:read' },
    { label: 'Consultations', icon: 'pi-comments', routerLink: '/pending-consultations', permission: 'emr:consultations:read' },
    { label: 'Referrals', icon: 'pi-share-alt', routerLink: '/pending-referrals', permission: 'emr:referrals:read' },
    {
      label: 'Discharge Summaries',
      icon: 'pi-sign-out',
      routerLink: '/draft-discharge-summaries',
      permission: 'emr:discharge:read',
    },
    { label: 'Theatre List', icon: 'pi-briefcase', routerLink: '/theatre-list', permission: 'emr:surgery:read' },
    { label: 'Record Corrections', icon: 'pi-pencil', routerLink: '/record-corrections', permission: 'emr:record-corrections:read' },
    { label: 'Note Templates', icon: 'pi-book', routerLink: '/note-templates', permission: 'emr:clinical-note-templates:read' },
    { label: 'Order Sets', icon: 'pi-list-check', routerLink: '/order-sets', permission: 'emr:order-sets:manage' },
    { label: 'Reference Data', icon: 'pi-database', routerLink: '/reference-data', permission: 'emr:reference-data:read' },
    { label: 'Decision Support', icon: 'pi-shield', routerLink: '/decision-support', permission: 'emr:decision-support:read' },
    { label: 'Wards & Beds', icon: 'pi-th-large', routerLink: '/adt-structure', permission: 'emr:adt:manage' },
  ];

  protected readonly items = computed<ModuleNavItem[]>(() =>
    this.allItems.filter((item) => this.permissionService.hasPermission(item.permission)),
  );
}
