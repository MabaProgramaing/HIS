import { ChangeDetectionStrategy, Component, computed, inject } from '@angular/core';
import { RouterLink } from '@angular/router';
import { AppShellLayoutComponent, PermissionService } from '@greenland/his-shared';
import { TranslatePipe } from '@ngx-translate/core';
import { CardModule } from 'primeng/card';
import { TagModule } from 'primeng/tag';
import { PharmacyNavComponent } from '../shared/pharmacy-nav.component';

interface SettingsEntry {
  readonly key: string;
  readonly icon: string;
  readonly routerLink: string;
  readonly permission: string | null;
}

interface SettingsGroup {
  readonly key: string;
  readonly entries: readonly SettingsEntry[];
}

/**
 * Settings → Pharmacy settings (HIS-107).
 *
 * Every policy in this module had somewhere to live and no single place to be found: the lot rules
 * behind the dispensing screen, label templates behind the label screen, antimicrobial thresholds
 * inside the stewardship worklist. A pharmacy manager asked "where do I change how long a hold
 * lasts" had to already know.
 *
 * This is that one place. It owns no settings of its own — every card routes to the page that does
 * the work, so nothing is duplicated and no policy grows a second editor that could disagree with
 * the first. Cards a user has no grant for are hidden rather than shown disabled: an empty group is
 * not worth the row.
 */
@Component({
  selector: 'his-pharmacy-settings-page',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [AppShellLayoutComponent, CardModule, PharmacyNavComponent, RouterLink, TagModule, TranslatePipe],
  template: `
    <gl-app-shell-layout>
      <div gl-sidebar-nav>
        <his-pharmacy-nav />
      </div>

      <div class="settings">
        <header class="settings__header">
          <div>
            <h1>{{ 'pharmacySettings.title' | translate }}</h1>
            <p class="settings__subtitle">{{ 'pharmacySettings.subtitle' | translate }}</p>
          </div>
        </header>

        @for (group of visibleGroups(); track group.key) {
          <section class="settings__group">
            <h2>{{ 'pharmacySettings.groups.' + group.key | translate }}</h2>

            <div class="settings__cards">
              @for (entry of group.entries; track entry.routerLink) {
                <a class="settings__card" [routerLink]="entry.routerLink">
                  <i class="pi {{ entry.icon }}" aria-hidden="true"></i>
                  <span class="settings__card-title">{{ 'pharmacySettings.entries.' + entry.key + '.title' | translate }}</span>
                  <span class="settings__card-text">{{ 'pharmacySettings.entries.' + entry.key + '.text' | translate }}</span>
                </a>
              }
            </div>
          </section>
        } @empty {
          <p class="settings__empty">{{ 'pharmacySettings.noAccess' | translate }}</p>
        }
      </div>
    </gl-app-shell-layout>
  `,
  styleUrl: './pharmacy-settings.page.scss',
})
export class PharmacySettingsPage {
  private readonly permissionService = inject(PermissionService);

  /**
   * Grouped by the question a manager is actually asking, not by which team built the page: what
   * leaves the shelf, what happens at the counter, what comes in and goes back, and who may do it.
   */
  private readonly groups: readonly SettingsGroup[] = [
    {
      key: 'dispensing',
      entries: [
        { key: 'dispensing', icon: 'pi-sliders-h', routerLink: '/settings/dispensing', permission: 'pharmacy:locations:write' },
        { key: 'labelTemplates', icon: 'pi-tag', routerLink: '/settings/label-templates', permission: 'pharmacy:labels:govern' },
        { key: 'parameterPolicies', icon: 'pi-calculator', routerLink: '/settings/parameter-policies', permission: null },
      ],
    },
    {
      key: 'counter',
      entries: [
        { key: 'counter', icon: 'pi-comments', routerLink: '/settings/counter', permission: null },
      ],
    },
    {
      key: 'stock',
      entries: [
        { key: 'receiving', icon: 'pi-inbox', routerLink: '/settings/receiving', permission: null },
      ],
    },
    {
      key: 'safety',
      entries: [
        { key: 'highAlert', icon: 'pi-exclamation-triangle', routerLink: '/settings/high-alert', permission: null },
        { key: 'decisionSupport', icon: 'pi-shield', routerLink: '/settings/decision-support', permission: null },
        { key: 'substitution', icon: 'pi-sliders-v', routerLink: '/settings/substitution', permission: null },
      ],
    },
    {
      key: 'governance',
      entries: [
        { key: 'credentials', icon: 'pi-id-card', routerLink: '/settings/credentials', permission: null },
        { key: 'governance', icon: 'pi-shield', routerLink: '/settings/governance', permission: null },
        { key: 'routing', icon: 'pi-directions', routerLink: '/settings/routing', permission: null },
      ],
    },
  ];

  protected readonly visibleGroups = computed(() =>
    this.groups
      .map((group) => ({
        key: group.key,
        entries: group.entries.filter((entry) => entry.permission === null || this.permissionService.hasPermission(entry.permission)),
      }))
      .filter((group) => group.entries.length > 0),
  );
}
