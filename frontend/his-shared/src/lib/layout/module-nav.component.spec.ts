import { Component } from '@angular/core';
import { ComponentFixture, TestBed } from '@angular/core/testing';
import { provideRouter, Router } from '@angular/router';
import { ModuleNavComponent, ModuleNavItem } from './module-nav.component';
import { PageTabsHost } from './page-tabs';

@Component({ template: '' })
class BlankPage {}

const ITEMS: ModuleNavItem[] = [
  {
    label: 'Dashboard',
    icon: 'pi-home',
    routerLink: '/dashboard',
    group: 'Overview',
  },
  { label: 'Search', icon: 'pi-search', routerLink: '/search' },
  {
    label: 'Orders',
    icon: 'pi-list',
    routerLink: '/orders',
    group: 'Clinical',
  },
  { label: 'Labs', icon: 'pi-flask', routerLink: '/labs' },
  {
    label: 'Settings',
    icon: 'pi-cog',
    routerLink: '/settings',
    group: 'Admin',
  },
];

/** The search box only appears once a menu is long enough to need one. */
const LONG_ITEMS: ModuleNavItem[] = [
  {
    label: 'Dashboard',
    icon: 'pi-home',
    routerLink: '/dashboard',
    group: 'Overview',
  },
  { label: 'Patient Search', icon: 'pi-users', routerLink: '/search' },
  { label: 'Ward Board', icon: 'pi-building', routerLink: '/ward-board' },
  {
    label: 'Orders',
    icon: 'pi-list',
    routerLink: '/orders',
    group: 'Clinical',
  },
  { label: 'Laboratory', icon: 'pi-flask', routerLink: '/labs' },
  { label: 'Radiology', icon: 'pi-image', routerLink: '/imaging' },
  {
    label: 'Reference Data',
    icon: 'pi-database',
    routerLink: '/reference',
    group: 'Admin',
  },
  { label: 'Wards & Beds', icon: 'pi-th-large', routerLink: '/settings' },
  { label: 'العلاوات', icon: 'pi-wallet', routerLink: '/allowances' },
];

/**
 * The sidebar carries up to a hundred links, so what matters is that closing a section really hides
 * it, that the first section is open before anyone touches anything, and that the section holding
 * the current page is never the one that is hidden.
 */
describe('ModuleNavComponent', () => {
  let fixture: ComponentFixture<ModuleNavComponent>;

  async function render(items: ModuleNavItem[] = ITEMS): Promise<void> {
    await TestBed.configureTestingModule({
      imports: [ModuleNavComponent],
      providers: [
        provideRouter(
          [
            '/dashboard',
            '/search',
            '/orders',
            '/labs',
            '/settings',
            '/security',
            '/ward-board',
            '/imaging',
            '/reference',
            '/allowances',
            '/payroll-runs',
            '/payroll-runs/:id',
            '/payslips',
          ].map((path) => ({
            path: path.slice(1),
            component: BlankPage,
          })),
        ),
        PageTabsHost,
      ],
    }).compileComponents();

    fixture = TestBed.createComponent(ModuleNavComponent);
    fixture.componentRef.setInput('items', items);
    fixture.detectChanges();
  }

  function headings(): HTMLButtonElement[] {
    return Array.from(
      fixture.nativeElement.querySelectorAll('.gl-module-nav__group-title'),
    );
  }

  function linkLabels(): string[] {
    return Array.from(
      fixture.nativeElement.querySelectorAll<HTMLElement>(
        '.gl-module-nav__label',
      ),
    ).map((element) => element.textContent?.trim() ?? '');
  }

  it('renders one heading per group', async () => {
    await render();

    expect(headings().map((heading) => heading.textContent?.trim())).toEqual([
      'Overview',
      'Clinical2',
      'Admin1',
    ]);
  });

  it('opens the first section and closes the rest', async () => {
    await render();

    expect(linkLabels()).toEqual(['Dashboard', 'Search']);
    expect(headings()[0].getAttribute('aria-expanded')).toBe('true');
    expect(headings()[1].getAttribute('aria-expanded')).toBe('false');
  });

  it('opens a closed section when its heading is clicked', async () => {
    await render();

    headings()[1].click();
    fixture.detectChanges();

    expect(linkLabels()).toEqual(['Dashboard', 'Search', 'Orders', 'Labs']);
  });

  it('closes the first section when its heading is clicked', async () => {
    await render();

    headings()[0].click();
    fixture.detectChanges();

    expect(linkLabels()).toEqual([]);
  });

  it('also opens the section holding the current page', async () => {
    await render();

    await TestBed.inject(Router).navigateByUrl('/settings');
    fixture.detectChanges();

    // The first section stays open; the one the user is standing in opens as well.
    expect(linkLabels()).toEqual(['Dashboard', 'Search', 'Settings']);
  });

  function searchBox(): HTMLInputElement | null {
    return fixture.nativeElement.querySelector('.gl-module-nav__search-input');
  }

  async function type(text: string): Promise<void> {
    const box = searchBox();

    if (!box) {
      throw new Error('The menu has no search box.');
    }

    box.value = text;
    box.dispatchEvent(new Event('input'));
    fixture.detectChanges();
  }

  it('hides the search box on a menu short enough to read at a glance', async () => {
    await render();

    expect(searchBox()).toBeNull();
  });

  it('shows the search box once the menu is long', async () => {
    await render(LONG_ITEMS);

    expect(searchBox()).not.toBeNull();
  });

  it('searches across closed sections, not just the open one', async () => {
    await render(LONG_ITEMS);

    // 'Reference Data' lives in Admin, which is closed before the search.
    await type('refer');

    expect(linkLabels()).toEqual(['Reference Data']);
  });

  it('matching a section name brings up everything under it', async () => {
    await render(LONG_ITEMS);

    await type('clinical');

    expect(linkLabels()).toEqual(['Orders', 'Laboratory', 'Radiology']);
  });

  it('ignores case and matches part of a label', async () => {
    await render(LONG_ITEMS);

    await type('WARD');

    expect(linkLabels()).toEqual(['Ward Board', 'Wards & Beds']);
  });

  it('folds Arabic spelling variants so a typed alef still matches', async () => {
    await render(LONG_ITEMS);

    // The label is written with an alef; the user types the hamza form.
    await type('العلأوات');

    expect(linkLabels()).toEqual(['العلاوات']);
  });

  it('says so when nothing matches', async () => {
    await render(LONG_ITEMS);

    await type('zzz');

    expect(linkLabels()).toEqual([]);
    expect(
      fixture.nativeElement.querySelector('.gl-module-nav__no-results'),
    ).not.toBeNull();
  });

  it('restores the collapsed menu when the search is cleared', async () => {
    await render(LONG_ITEMS);

    await type('refer');
    await type('');

    expect(linkLabels()).toEqual(['Dashboard', 'Patient Search', 'Ward Board']);
  });

  it('opens the first match on Enter', async () => {
    await render(LONG_ITEMS);
    const router = TestBed.inject(Router);

    await type('lab');
    searchBox()?.dispatchEvent(new KeyboardEvent('keydown', { key: 'Enter' }));
    await fixture.whenStable();
    fixture.detectChanges();

    expect(router.url).toBe('/labs');
    expect(searchBox()?.value).toBe('');
  });

  const PAYROLL: ModuleNavItem = {
    label: 'Payroll',
    icon: 'pi-money-bill',
    routerLink: '/payroll-runs',
    tabs: [
      { label: 'Payroll Runs', icon: 'pi-play', routerLink: '/payroll-runs' },
      { label: 'Payslips', icon: 'pi-receipt', routerLink: '/payslips' },
    ],
  };

  function activeLabels(): string[] {
    return Array.from(fixture.nativeElement.querySelectorAll<HTMLElement>('.gl-module-nav__link--active')).map(
      (element) => element.textContent?.trim() ?? '',
    );
  }

  async function visit(url: string): Promise<void> {
    await TestBed.inject(Router).navigateByUrl(url);
    fixture.detectChanges();
  }

  it('lights a family link on whichever of its pages is open', async () => {
    await render([...ITEMS, PAYROLL]);

    await visit('/payslips');

    expect(activeLabels()).toEqual(['Payroll']);
  });

  it('hands the open page its tabs, and none to a page outside the family', async () => {
    await render([...ITEMS, PAYROLL]);
    const host = TestBed.inject(PageTabsHost);

    await visit('/payslips');
    expect(host.tabs().map((tab) => tab.label)).toEqual(['Payroll Runs', 'Payslips']);

    await visit('/labs');
    expect(host.tabs()).toEqual([]);
  });

  it('keeps the tabs off a record opened from one of the pages', async () => {
    await render([...ITEMS, PAYROLL]);

    await visit('/payroll-runs/7');

    expect(TestBed.inject(PageTabsHost).tabs()).toEqual([]);
    expect(activeLabels()).toEqual(['Payroll']);
  });

  it('finds a page inside a family by its own name', async () => {
    await render([...LONG_ITEMS, PAYROLL]);

    await type('payslip');

    expect(linkLabels()).toEqual(['Payslips']);
  });

  it('renders a menu with no groups as a plain list', async () => {
    await render([
      { label: 'Home', icon: 'pi-home', routerLink: '/', exact: true },
      { label: 'Security', icon: 'pi-lock', routerLink: '/security' },
    ]);

    expect(headings()).toEqual([]);
    expect(linkLabels()).toEqual(['Home', 'Security']);
  });
  describe('dropdown sections (groupIcon)', () => {
    const DROPDOWN_ITEMS: ModuleNavItem[] = [
      { label: 'Home', icon: 'pi-home', routerLink: '/dashboard' },
      {
        label: 'All Reports',
        icon: 'pi-list',
        routerLink: '/orders',
        group: 'Reports',
        groupIcon: 'pi-chart-line',
      },
      { label: 'Ward Board', icon: 'pi-building', routerLink: '/ward-board' },
      {
        label: 'Follow-ups',
        icon: 'pi-calendar-plus',
        routerLink: '/labs',
        group: 'Calendar',
        groupIcon: 'pi-calendar',
      },
    ];

    function dropdowns(): HTMLButtonElement[] {
      return Array.from(
        fixture.nativeElement.querySelectorAll('.gl-module-nav__dropdown'),
      );
    }

    it('draws an iconed section as a menu entry, not a small-caps heading', async () => {
      await render(DROPDOWN_ITEMS);

      expect(headings()).toEqual([]);
      expect(dropdowns().map((button) => button.textContent?.trim())).toEqual([
        'Reports',
        'Calendar',
      ]);
      expect(dropdowns()[0].querySelector('.pi-chart-line')).not.toBeNull();
    });

    it('starts every dropdown closed when the first section is not to open by default', async () => {
      await render(DROPDOWN_ITEMS);
      fixture.componentRef.setInput('openFirstSection', false);
      fixture.detectChanges();

      expect(
        dropdowns().map((button) => button.getAttribute('aria-expanded')),
      ).toEqual(['false', 'false']);
      expect(linkLabels()).toEqual(['Home', 'Reports', 'Calendar']);
    });

    it('opens a dropdown on click and shows its links', async () => {
      await render(DROPDOWN_ITEMS);
      fixture.componentRef.setInput('openFirstSection', false);
      fixture.detectChanges();

      dropdowns()[0].click();
      fixture.detectChanges();

      expect(dropdowns()[0].getAttribute('aria-expanded')).toBe('true');
      expect(linkLabels()).toEqual([
        'Home',
        'Reports',
        'All Reports',
        'Ward Board',
        'Calendar',
      ]);
    });

    it('opens the dropdown holding the current page', async () => {
      await render(DROPDOWN_ITEMS);
      fixture.componentRef.setInput('openFirstSection', false);
      await TestBed.inject(Router).navigateByUrl('/ward-board');
      fixture.detectChanges();

      expect(
        dropdowns().map((button) => button.getAttribute('aria-expanded')),
      ).toEqual(['true', 'false']);
    });
  });

  it('never shows the search box when searchable is false, however long the menu', async () => {
    await render(LONG_ITEMS);
    fixture.componentRef.setInput('searchable', false);
    fixture.detectChanges();

    expect(
      fixture.nativeElement.querySelector('.gl-module-nav__search-input'),
    ).toBeNull();
  });
});
