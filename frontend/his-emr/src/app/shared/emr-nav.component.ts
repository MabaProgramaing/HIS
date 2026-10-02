import { ChangeDetectionStrategy, Component, computed, inject } from '@angular/core';
import { TranslateService } from '@ngx-translate/core';
import { ApiConfigService, ModuleNavComponent, ModuleNavItem, PermissionService } from '@greenland/his-shared';
import { translateLabel } from './i18n.util';

interface EmrNavItem extends ModuleNavItem {
  permission: string;
}

/**
 * EMR module navigation, grouped the way the spec structures the module (spec §9): find a patient,
 * work the clinical worklists, run the theatre and the handover round, then administration. Entries
 * the signed-in user has no permission for are removed rather than shown and refused (spec §33).
 *
 * A group heading only survives permission filtering if something under it does, so a user who can
 * see none of a section never sees an empty section either -- the heading moves to the first
 * surviving item of that group.
 */
@Component({
  selector: 'his-emr-nav',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [ModuleNavComponent],
  template: `<gl-module-nav [items]="items()" />`,
})
export class EmrNavComponent {
  private readonly permissionService = inject(PermissionService);
  private readonly translate = inject(TranslateService);

  private readonly apiConfig = inject(ApiConfigService);

  // The first section is the Figma sidebar, in its order: Home, Profile, New Visitor, Patients,
  // Reports, Calendar. Profile is the account page, which lives in the shell (another app on the same
  // origin), so it is a plain link rather than a route. Everything after it is the EMR's own depth --
  // boards, worklists, administration -- which the design does not draw but the hospital uses.
  private readonly allItems: EmrNavItem[] = [
    { label: 'Home', icon: 'pi-home', routerLink: '/dashboard', permission: 'emr:dashboard:read', group: 'Overview' },
    {
      label: 'Profile',
      icon: 'pi-user',
      routerLink: '/profile',
      href: `${this.apiConfig.shellUrl.replace(/\/$/, '')}/security`,
      permission: '',
    },
    { label: 'New Visit', icon: 'pi-user-plus', routerLink: '/new-visit', permission: 'emr:encounters:write' },
    { label: 'Patients', icon: 'pi-users', routerLink: '/patients', permission: 'emr:patients:read' },
    { label: 'Reports', icon: 'pi-chart-line', routerLink: '/reports', permission: '' },
    { label: 'Calendar', icon: 'pi-calendar', routerLink: '/calendar', permission: 'emr:follow-ups:read' },

    { label: 'Ward Board', icon: 'pi-building', routerLink: '/ward-board', permission: 'emr:adt:read', group: 'Boards' },
    { label: 'ED Board', icon: 'pi-truck', routerLink: '/ed-board', permission: 'emr:triage:read' },
    { label: 'Critical Care', icon: 'pi-heart-fill', routerLink: '/icu-board', permission: 'emr:adt:read' },
    { label: 'Open Encounters', icon: 'pi-calendar-clock', routerLink: '/open-encounters', permission: 'emr:encounters:read' },

    {
      label: 'Critical Labs',
      icon: 'pi-exclamation-triangle',
      routerLink: '/critical-labs',
      permission: 'emr:lab-results:read',
      group: 'Clinical Worklists',
    },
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

    { label: 'Theatre List', icon: 'pi-briefcase', routerLink: '/theatre-list', permission: 'emr:surgery:read', group: 'Theatre & Ward Round' },
    { label: 'Shift Handover', icon: 'pi-sync', routerLink: '/handover', permission: 'emr:handover:read' },

    {
      label: 'Record Corrections',
      icon: 'pi-pencil',
      routerLink: '/record-corrections',
      permission: 'emr:record-corrections:read',
      group: 'Governance',
    },
    { label: 'Patient Merges', icon: 'pi-users', routerLink: '/patient-merges', permission: 'emr:patient-merge:read' },

    {
      label: 'Note Templates',
      icon: 'pi-book',
      routerLink: '/note-templates',
      permission: 'emr:clinical-note-templates:read',
      group: 'Administration',
    },
    { label: 'Order Sets', icon: 'pi-list-check', routerLink: '/order-sets', permission: 'emr:order-sets:manage' },
    { label: 'Decision Support', icon: 'pi-shield', routerLink: '/decision-support', permission: 'emr:decision-support:read' },
    { label: 'Reference Data', icon: 'pi-database', routerLink: '/reference-data', permission: 'emr:reference-data:read' },
    { label: 'Growth References', icon: 'pi-chart-line', routerLink: '/growth-references', permission: 'emr:reference-data:read' },
    { label: 'Early Warning Bands', icon: 'pi-gauge', routerLink: '/early-warning-bands', permission: 'emr:reference-data:read' },
    { label: 'PACS Viewer', icon: 'pi-images', routerLink: '/pacs-settings', permission: 'emr:reference-data:read' },
    { label: 'Wards & Beds', icon: 'pi-th-large', routerLink: '/adt-structure', permission: 'emr:adt:manage' },
  ];

  protected readonly items = computed<ModuleNavItem[]>(() => {
    this.translate.currentLang();

    // An empty permission is an item every EMR user may see: Profile is the user's own account, and
    // Reports lists only what the caller may open (the hub filters its catalogue per permission).
    return carryGroupHeadings(
      this.allItems,
      (item) => !item.permission || this.permissionService.hasPermission(item.permission),
    ).map(
      (item) => ({
        ...item,
        label: translateLabel(this.translate, 'emr.nav', item.label),
        group: item.group ? translateLabel(this.translate, 'emr.navGroup', item.group) : item.group,
      }),
    );
  });
}

/**
 * Filters a grouped nav, moving a heading down to the first item that survives so a group whose
 * opening item was filtered out does not silently lose its heading.
 */
function carryGroupHeadings<T extends ModuleNavItem>(items: T[], keep: (item: T) => boolean): ModuleNavItem[] {
  const result: ModuleNavItem[] = [];
  let pendingGroup: string | undefined;

  for (const item of items) {
    if (item.group) {
      pendingGroup = item.group;
    }

    if (!keep(item)) {
      continue;
    }

    result.push(pendingGroup ? { ...item, group: pendingGroup } : { ...item, group: undefined });
    pendingGroup = undefined;
  }

  return result;
}
