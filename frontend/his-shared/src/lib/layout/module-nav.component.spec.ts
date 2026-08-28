import { Component } from '@angular/core';
import { ComponentFixture, TestBed } from '@angular/core/testing';
import { provideRouter, Router } from '@angular/router';
import { ModuleNavComponent, ModuleNavItem } from './module-nav.component';

@Component({ template: '' })
class BlankPage {}

const ITEMS: ModuleNavItem[] = [
  { label: 'Dashboard', icon: 'pi-home', routerLink: '/dashboard', group: 'Overview' },
  { label: 'Search', icon: 'pi-search', routerLink: '/search' },
  { label: 'Orders', icon: 'pi-list', routerLink: '/orders', group: 'Clinical' },
  { label: 'Labs', icon: 'pi-flask', routerLink: '/labs' },
  { label: 'Settings', icon: 'pi-cog', routerLink: '/settings', group: 'Admin' },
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
          ['/dashboard', '/search', '/orders', '/labs', '/settings', '/security'].map((path) => ({
            path: path.slice(1),
            component: BlankPage,
          })),
        ),
      ],
    }).compileComponents();

    fixture = TestBed.createComponent(ModuleNavComponent);
    fixture.componentRef.setInput('items', items);
    fixture.detectChanges();
  }

  function headings(): HTMLButtonElement[] {
    return Array.from(fixture.nativeElement.querySelectorAll('.gl-module-nav__group-title'));
  }

  function linkLabels(): string[] {
    return Array.from(fixture.nativeElement.querySelectorAll<HTMLElement>('.gl-module-nav__label')).map((element) =>
      element.textContent?.trim() ?? '',
    );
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

  it('renders a menu with no groups as a plain list', async () => {
    await render([
      { label: 'Home', icon: 'pi-home', routerLink: '/', exact: true },
      { label: 'Security', icon: 'pi-lock', routerLink: '/security' },
    ]);

    expect(headings()).toEqual([]);
    expect(linkLabels()).toEqual(['Home', 'Security']);
  });
});
