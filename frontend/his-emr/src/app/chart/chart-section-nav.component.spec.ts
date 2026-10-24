import { renderChartTab } from '../testing/chart-test-harness';
import { ChartTab } from './chart-navigation';
import { ChartNavGroup, ChartSectionNavComponent } from './chart-section-nav.component';

/**
 * The chart's section menu replaces two rows of tabs and the department filter that used to hide
 * areas. These specs pin what makes it usable: every area is reachable by search or by its group,
 * groups fold so the menu stays short, a department's favourites sit on top, and anything that needs
 * acting on still shows when its group is folded.
 */

const groups: ChartNavGroup[] = [
  { key: 'summary', label: 'Summary', icon: 'pi-id-card', tabs: [{ key: 'overview', label: 'Overview', englishLabel: 'Overview' }] },
  {
    key: 'clinical',
    label: 'Clinical Assessment',
    icon: 'pi-plus-circle',
    tabs: [
      { key: 'allergies', label: 'الحساسيات', englishLabel: 'Allergies' },
      { key: 'vitals', label: 'العلامات الحيوية', englishLabel: 'Vital Signs' },
    ],
  },
  {
    key: 'orders',
    label: 'Orders & Results',
    icon: 'pi-file-check',
    tabs: [
      { key: 'orders', label: 'Orders', englishLabel: 'Orders' },
      { key: 'labResults', label: 'Laboratory', englishLabel: 'Laboratory' },
    ],
  },
];

async function render(inputs: { activeTab?: ChartTab; favorites?: ChartTab[] } = {}) {
  const tab = await renderChartTab(ChartSectionNavComponent, {
    inputs: {
      groups,
      activeTab: inputs.activeTab ?? 'overview',
      favorites: inputs.favorites ?? ['vitals'],
      favoritesTitle: 'Physiotherapy favourites',
      badges: { labResults: { count: 2, attention: true }, allergies: { count: 1, attention: false } },
    },
    permissions: [],
    providers: [],
  });
  const opened: ChartTab[] = [];
  const starred: ChartTab[] = [];
  tab.fixture.componentInstance.openTab.subscribe((key) => opened.push(key));
  tab.fixture.componentInstance.toggleFavorite.subscribe((key) => starred.push(key));
  return { tab, opened, starred };
}

const links = (root: HTMLElement) =>
  Array.from(root.querySelectorAll<HTMLButtonElement>('.chart-nav__link')).map((link) => link.textContent?.replace(/\s+/g, ' ').trim());

describe('chart section menu', () => {
  it('leads with the favourites and keeps groups folded except the open one', async () => {
    const { tab } = await render({ activeTab: 'overview' });

    expect(tab.element.querySelector('.chart-nav__favorites-title')?.textContent).toContain('Physiotherapy favourites');
    expect(links(tab.element.querySelector('.chart-nav__favorites') as HTMLElement)).toEqual(['العلامات الحيوية']);

    const heads = Array.from(tab.element.querySelectorAll('.chart-nav__group-head'));
    expect(heads.map((head) => head.getAttribute('aria-expanded'))).toEqual(['true', 'false', 'false']);
  });

  it('still shows what needs attention on a folded group', async () => {
    const { tab } = await render();

    const ordersHead = tab.element.querySelectorAll('.chart-nav__group-head')[2];
    expect(ordersHead.querySelector('.chart-nav__count--attention')?.textContent?.trim()).toBe('2');
  });

  it('unfolds a group and opens a section from it', async () => {
    const { tab, opened } = await render();

    tab.element.querySelectorAll<HTMLButtonElement>('.chart-nav__group-head')[2].click();
    await tab.settle();
    Array.from(tab.element.querySelectorAll<HTMLButtonElement>('#chart-nav-orders .chart-nav__link'))
      .find((link) => link.textContent?.includes('Laboratory'))
      ?.click();

    expect(opened).toEqual(['labResults']);
  });

  it('finds a section by its English or Arabic name, however the Arabic is spelt', async () => {
    const { tab, opened } = await render();
    const search = tab.element.querySelector<HTMLInputElement>('#chart-nav-search') as HTMLInputElement;

    search.value = 'vital';
    search.dispatchEvent(new Event('input'));
    await tab.settle();
    expect(links(tab.element)).toEqual(['العلامات الحيوية · Clinical Assessment']);

    // Typed with haa for taa marbuta, as it often is.
    search.value = 'الحيويه';
    search.dispatchEvent(new Event('input'));
    await tab.settle();
    expect(links(tab.element)[0]).toContain('العلامات الحيوية');

    search.dispatchEvent(new KeyboardEvent('keydown', { key: 'Enter' }));
    await tab.settle();
    expect(opened).toEqual(['vitals']);
    expect(search.value).toBe('');
  });

  it('says so when nothing matches', async () => {
    const { tab } = await render();
    const search = tab.element.querySelector<HTMLInputElement>('#chart-nav-search') as HTMLInputElement;

    search.value = 'xyz';
    search.dispatchEvent(new Event('input'));
    await tab.settle();

    expect(tab.element.querySelector('.chart-nav__empty')?.textContent).toContain('No section by that name.');
  });

  it('stars and unstars a section', async () => {
    const { tab, starred } = await render({ activeTab: 'vitals' });

    const stars = Array.from(tab.element.querySelectorAll<HTMLButtonElement>('#chart-nav-clinical .chart-nav__star'));
    expect(stars.map((star) => star.getAttribute('aria-pressed'))).toEqual(['false', 'true']);
    expect(stars[0].getAttribute('aria-label')).toBe('Add الحساسيات to favourites');

    stars[0].click();
    expect(starred).toEqual(['allergies']);
  });
});
