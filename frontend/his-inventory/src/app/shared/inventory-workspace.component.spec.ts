import { Component, signal } from '@angular/core';
import { TestBed } from '@angular/core/testing';
import { Router, provideRouter } from '@angular/router';
import { PermissionService } from '@greenland/his-shared';
import { provideTranslateService } from '@ngx-translate/core';
import {
  InventoryWorkspaceComponent,
  InventoryWorkspaceTabDirective,
  WorkspaceTab,
  parseWorkspaceTab,
} from './inventory-workspace.component';

@Component({
  imports: [InventoryWorkspaceComponent, InventoryWorkspaceTabDirective],
  template: `
    <his-inventory-workspace [tabs]="tabs" [(activeTab)]="active">
      <div workspace-header>HEADER</div>
      <ng-template hisInventoryWorkspaceTab="profile"><p id="body-profile">PROFILE</p></ng-template>
      <ng-template hisInventoryWorkspaceTab="lots"><p id="body-lots">LOTS</p></ng-template>
      <ng-template hisInventoryWorkspaceTab="costs"><p id="body-costs">COSTS</p></ng-template>
    </his-inventory-workspace>
  `,
})
class HostPage {
  readonly tabs: readonly WorkspaceTab[] = [
    { key: 'profile', labelKey: 'tabs.profile' },
    { key: 'lots', labelKey: 'tabs.lots' },
    { key: 'costs', labelKey: 'tabs.costs', permission: 'inventory:cost:view' },
  ];

  readonly active = signal('profile');
}

/**
 * The shell exists because 41 files reached for `p-tabs` directly and answered three questions
 * differently -- is a tab addressable, what does a deep link to a tab you may not see do, and does
 * leaving a tab throw its data away. Those three answers are what this pins.
 */
describe('InventoryWorkspaceComponent', () => {
  let permissions: Set<string>;
  let navigate: jest.Mock;

  function createHost(active = 'profile') {
    TestBed.configureTestingModule({
      imports: [HostPage],
      providers: [
        provideRouter([]),
        provideTranslateService({ lang: 'en', fallbackLang: 'en' }),
        { provide: PermissionService, useValue: { hasPermission: (code: string) => permissions.has(code) } },
      ],
    });

    navigate = jest.fn().mockResolvedValue(true);
    jest.spyOn(TestBed.inject(Router), 'navigate').mockImplementation(navigate);

    const fixture = TestBed.createComponent(HostPage);
    fixture.componentInstance.active.set(active);
    fixture.detectChanges();
    return fixture;
  }

  function tabLabels(fixture: ReturnType<typeof createHost>): string[] {
    return Array.from(fixture.nativeElement.querySelectorAll('p-tab') as NodeListOf<HTMLElement>).map((tab) =>
      (tab.textContent ?? '').trim(),
    );
  }

  function renderedBodies(fixture: ReturnType<typeof createHost>): string[] {
    return Array.from(fixture.nativeElement.querySelectorAll('[id^="body-"]') as NodeListOf<HTMLElement>).map(
      (body) => body.id,
    );
  }

  beforeEach(() => {
    permissions = new Set<string>();
  });

  afterEach(() => {
    TestBed.resetTestingModule();
    jest.restoreAllMocks();
  });

  describe('a tab the user may not see does not exist', () => {
    it('leaves a permission-gated tab out of the strip', () => {
      // The reason this is not cosmetic: merging routes into one workspace drops the per-route
      // guards those pages carried, so without this the merge would widen read access.
      const fixture = createHost();

      expect(tabLabels(fixture)).toEqual(['tabs.profile', 'tabs.lots']);
    });

    it('shows it once the user holds the permission', () => {
      permissions.add('inventory:cost:view');
      const fixture = createHost();

      expect(tabLabels(fixture)).toEqual(['tabs.profile', 'tabs.lots', 'tabs.costs']);
    });

    it('falls back to the first permitted tab when a deep link names a forbidden one', () => {
      // A stale bookmark must land on a real tab, not an empty panel.
      const fixture = createHost('costs');

      expect(renderedBodies(fixture)).toEqual(['body-profile']);
    });

    it('falls back when a deep link names a tab that does not exist at all', () => {
      const fixture = createHost('nonsense');

      expect(renderedBodies(fixture)).toEqual(['body-profile']);
    });
  });

  describe('a visited tab stays rendered', () => {
    it('keeps an opened tab in the DOM after moving away from it', () => {
      // The EMR patient chart's `@switch` destroys the outgoing tab, so every revisit refetches.
      // There is no client cache in this codebase to absorb that, so the memo lives in the shell.
      const fixture = createHost();
      expect(renderedBodies(fixture)).toEqual(['body-profile']);

      fixture.componentInstance.active.set('lots');
      fixture.detectChanges();
      expect(renderedBodies(fixture)).toEqual(['body-profile', 'body-lots']);

      fixture.componentInstance.active.set('profile');
      fixture.detectChanges();
      expect(renderedBodies(fixture)).toEqual(['body-profile', 'body-lots']);
    });

    it('never renders a tab that was never opened', () => {
      permissions.add('inventory:cost:view');
      const fixture = createHost();

      expect(renderedBodies(fixture)).not.toContain('body-costs');
    });
  });

  describe('tabs are addressable', () => {
    it('does not write the tab it was given on the first render', () => {
      // That value came out of the URL; writing it straight back would add a history entry and a
      // `?tab=` the page never asked for on every single load.
      createHost();

      expect(navigate).not.toHaveBeenCalled();
    });

    it('writes the tab to the query string when it changes', () => {
      const fixture = createHost();

      fixture.componentInstance.active.set('lots');
      fixture.detectChanges();

      expect(navigate).toHaveBeenCalledWith(
        [],
        expect.objectContaining({
          queryParams: { tab: 'lots' },
          queryParamsHandling: 'merge',
          replaceUrl: true,
        }),
      );
    });
  });

  describe('selectTab', () => {
    it('switches to a permitted tab', () => {
      const fixture = createHost();
      const workspace = fixture.debugElement.children[0].componentInstance as InventoryWorkspaceComponent;

      workspace.selectTab('lots');
      fixture.detectChanges();

      expect(fixture.componentInstance.active()).toBe('lots');
    });

    it('refuses a forbidden tab rather than blanking the panel', () => {
      const fixture = createHost();
      const workspace = fixture.debugElement.children[0].componentInstance as InventoryWorkspaceComponent;

      workspace.selectTab('costs');
      fixture.detectChanges();

      expect(fixture.componentInstance.active()).toBe('profile');
    });
  });
});

describe('parseWorkspaceTab', () => {
  const keys = ['overview', 'lots'] as const;

  it('keeps a recognised key', () => {
    expect(parseWorkspaceTab('lots', keys, 'overview')).toBe('lots');
  });

  it('falls back for an unknown key', () => {
    expect(parseWorkspaceTab('shenanigans', keys, 'overview')).toBe('overview');
  });

  it('falls back for a missing key', () => {
    expect(parseWorkspaceTab(null, keys, 'overview')).toBe('overview');
    expect(parseWorkspaceTab(undefined, keys, 'overview')).toBe('overview');
  });
});
