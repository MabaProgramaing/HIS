import {
  ChangeDetectionStrategy,
  Component,
  computed,
  inject,
} from '@angular/core';
import { TranslateService } from '@ngx-translate/core';
import {
  ModuleNavComponent,
  ModuleNavItem,
  PermissionService,
} from '@greenland/his-shared';
import { translateLabel } from './i18n.util';

interface EmrNavItem extends ModuleNavItem {
  permission: string;
}

/**
 * EMR module navigation, shaped like the Figma sidebar (spec §9): Home, New Visit, Patients,
 * then Reports and Calendar as dropdowns, and Settings last. Entries the signed-in user
 * has no permission for are removed rather than shown and refused (spec §33).
 *
 * A group heading only survives permission filtering if something under it does, so a user who can
 * see none of a section never sees an empty section either -- the heading moves to the first
 * surviving item of that group.
 */
@Component({
  selector: 'his-emr-nav',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [ModuleNavComponent],
  template: `<gl-module-nav
    [items]="items()"
    [openFirstSection]="false"
    [searchable]="false"
  />`,
})
export class EmrNavComponent {
  private readonly permissionService = inject(PermissionService);
  private readonly translate = inject(TranslateService);

  // The Figma sidebar, and nothing it does not draw: five entries (Appointments and the Waiting
  // Queue are the front desk's day), then Reports and Calendar as dropdowns, then Settings for the people who configure the
  // module. The clinical worklists (critical labs, alerts, medications due, unsigned notes, consultations, referrals, discharge
  // summaries) are not repeated here: every one is a tile on Home -- with its live count -- and a
  // row in Reports, which is where a clinician meets them anyway. The design's "Profile" is the user
  // card at the foot of the sidebar: its menu opens the account page.
  private readonly allItems: EmrNavItem[] = [
    {
      label: 'Home',
      icon: 'pi-home',
      routerLink: '/dashboard',
      permission: 'emr:dashboard:read',
    },
    {
      label: 'New Visit',
      icon: 'pi-user-plus',
      routerLink: '/new-visit',
      permission: 'emr:encounters:write',
    },
    {
      label: 'Patients',
      icon: 'pi-users',
      routerLink: '/patients',
      permission: 'emr:patients:read',
    },
    {
      label: 'Appointments',
      icon: 'pi-calendar-clock',
      routerLink: '/appointments',
      permission: 'emr:appointments:read',
    },
    {
      label: 'Waiting Queue',
      icon: 'pi-list-check',
      routerLink: '/queue',
      permission: 'emr:queue:read',
    },
    {
      label: 'Nursing Tasks',
      icon: 'pi-check-square',
      routerLink: '/nursing-tasks',
      permission: 'emr:nursing-tasks:read',
    },
    {
      label: 'Insurance Claims',
      icon: 'pi-send',
      routerLink: '/insurance-claims',
      permission: 'billing:insurance-claims:manage',
    },

    {
      label: 'All Reports',
      icon: 'pi-list',
      routerLink: '/reports',
      permission: '',
      group: 'Reports',
      groupIcon: 'pi-chart-line',
    },
    {
      label: 'Ward Board',
      icon: 'pi-building',
      routerLink: '/ward-board',
      permission: 'emr:adt:read',
    },
    {
      label: 'Hospital Map',
      icon: 'pi-map',
      routerLink: '/hospital-map',
      permission: 'facility:map:read',
    },
    {
      label: 'ED Board',
      icon: 'pi-truck',
      routerLink: '/ed-board',
      permission: 'emr:triage:read',
    },
    {
      label: 'Critical Care',
      icon: 'pi-heart-fill',
      routerLink: '/icu-board',
      permission: 'emr:adt:read',
    },
    {
      label: 'Open Encounters',
      icon: 'pi-calendar-clock',
      routerLink: '/open-encounters',
      permission: 'emr:encounters:read',
    },

    {
      label: 'Follow-ups',
      icon: 'pi-calendar-plus',
      routerLink: '/calendar',
      permission: 'emr:follow-ups:read',
      group: 'Calendar',
      groupIcon: 'pi-calendar',
    },
    {
      label: 'Theatre List',
      icon: 'pi-briefcase',
      routerLink: '/theatre-list',
      permission: 'emr:surgery:read',
    },
    {
      label: 'Shift Handover',
      icon: 'pi-sync',
      routerLink: '/handover',
      permission: 'emr:handover:read',
    },

    {
      label: 'Reference Data',
      icon: 'pi-database',
      routerLink: '/reference-data',
      permission: 'emr:reference-data:read',
      group: 'Settings',
      groupIcon: 'pi-cog',
    },
    {
      label: 'Note Templates',
      icon: 'pi-book',
      routerLink: '/note-templates',
      permission: 'emr:clinical-note-templates:read',
    },
    {
      label: 'Order Sets',
      icon: 'pi-list-check',
      routerLink: '/order-sets',
      permission: 'emr:order-sets:manage',
    },
    {
      label: 'Decision Support',
      icon: 'pi-shield',
      routerLink: '/decision-support',
      permission: 'emr:decision-support:read',
    },
    {
      label: 'Wards & Beds',
      icon: 'pi-th-large',
      routerLink: '/adt-structure',
      permission: 'emr:adt:manage',
    },
    {
      label: 'Clinic Schedules',
      icon: 'pi-clock',
      routerLink: '/clinic-schedules',
      permission: 'emr:clinic-schedules:manage',
    },
    {
      label: 'Service Prices',
      icon: 'pi-tags',
      routerLink: '/service-prices',
      permission: 'billing:services:manage',
    },
    {
      label: 'Outcome Instruments',
      icon: 'pi-chart-bar',
      routerLink: '/outcome-instruments',
      permission: 'emr:outcome-measures:manage',
    },
    {
      label: 'Nursing Task Escalation',
      icon: 'pi-stopwatch',
      routerLink: '/nursing-task-settings',
      permission: 'emr:nursing-tasks:supervise',
    },
    {
      label: 'Insurance Payers',
      icon: 'pi-shield',
      routerLink: '/insurance-payers',
      permission: 'billing:insurance:manage',
    },
    {
      label: 'Appointment Reminders',
      icon: 'pi-bell',
      routerLink: '/appointment-reminders',
      permission: 'emr:appointment-reminders:manage',
    },
    {
      label: 'Growth References',
      icon: 'pi-chart-line',
      routerLink: '/growth-references',
      permission: 'emr:reference-data:read',
    },
    {
      label: 'Early Warning Bands',
      icon: 'pi-gauge',
      routerLink: '/early-warning-bands',
      permission: 'emr:reference-data:read',
    },
    {
      label: 'PACS Viewer',
      icon: 'pi-images',
      routerLink: '/pacs-settings',
      permission: 'emr:reference-data:read',
    },
    {
      label: 'Record Corrections',
      icon: 'pi-pencil',
      routerLink: '/record-corrections',
      permission: 'emr:record-corrections:read',
    },
    {
      label: 'Patient Merges',
      icon: 'pi-users',
      routerLink: '/patient-merges',
      permission: 'emr:patient-merge:read',
    },
  ];

  protected readonly items = computed<ModuleNavItem[]>(() => {
    this.translate.currentLang();

    // An empty permission is an item every EMR user may see: the reports hub, which lists only what
    // the caller may open (it filters its catalogue per permission).
    return carryGroupHeadings(
      this.allItems,
      (item) =>
        !item.permission ||
        this.permissionService.hasPermission(item.permission),
    ).map((item) => ({
      ...item,
      label: translateLabel(this.translate, 'emr.nav', item.label),
      group: item.group
        ? translateLabel(this.translate, 'emr.navGroup', item.group)
        : item.group,
    }));
  });
}

/**
 * Filters a grouped nav, moving a heading down to the first item that survives so a group whose
 * opening item was filtered out does not silently lose its heading.
 */
function carryGroupHeadings<T extends ModuleNavItem>(
  items: T[],
  keep: (item: T) => boolean,
): ModuleNavItem[] {
  const result: ModuleNavItem[] = [];
  let pending: { group: string; groupIcon?: string } | undefined;

  for (const item of items) {
    if (item.group) {
      pending = { group: item.group, groupIcon: item.groupIcon };
    }

    if (!keep(item)) {
      continue;
    }

    result.push(
      pending
        ? { ...item, ...pending }
        : { ...item, group: undefined, groupIcon: undefined },
    );
    pending = undefined;
  }

  return result;
}
