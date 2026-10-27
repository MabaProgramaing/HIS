import { renderChartTab } from '../../testing/chart-test-harness';
import { BodyRegionPick, InjuryBodyMapComponent } from './injury-body-map.component';

/** The intake map marks injuries on the same body chart as the physiotherapy assessment, the same way. */
describe('InjuryBodyMapComponent', () => {
  const everything = new Set(['head', 'neck', 'shoulder', 'arm', 'chest', 'abdomen', 'spine', 'hip', 'leg']);

  async function render(available: Set<string> = everything) {
    const tab = await renderChartTab(InjuryBodyMapComponent, { inputs: { available }, permissions: [], providers: [] });
    const picks: BodyRegionPick[] = [];
    tab.fixture.componentInstance.picked.subscribe((pick) => picks.push(pick));
    return { tab, picks };
  }

  function clickView(element: HTMLElement, view: string, x: number, y: number) {
    const svg = element.querySelector(`svg[data-view="${view}"]`) as SVGSVGElement;
    svg.getBoundingClientRect = () => ({ left: 0, top: 0, width: 180, height: 400, right: 180, bottom: 400, x: 0, y: 0, toJSON: () => ({}) });
    svg.dispatchEvent(new MouseEvent('click', { clientX: x * 180, clientY: y * 400, bubbles: true }));
  }

  it('shows the four views of the traced drawing', async () => {
    const { tab } = await render();
    const views = Array.from(tab.element.querySelectorAll('svg[data-view]')).map((svg) => svg.getAttribute('data-view'));
    expect(views).toEqual(['Anterior', 'LateralRight', 'LateralLeft', 'Posterior']);
    expect(tab.element.querySelector('image')?.getAttribute('href')).toBe('body-chart/body-anterior.svg');
  });

  it('turns a click into the region, the side and the spot', async () => {
    const { tab, picks } = await render();
    clickView(tab.element, 'Posterior', 0.61, 0.73);
    expect(picks).toEqual([
      expect.objectContaining({ region: expect.objectContaining({ key: 'leg' }), laterality: 'Right', point: { view: 'Posterior', x: 0.61, y: 0.73 } }),
    ]);
  });

  it('ignores a spot whose structure is not in the master', async () => {
    const { tab, picks } = await render(new Set(['head']));
    clickView(tab.element, 'Anterior', 0.39, 0.73);
    expect(picks).toHaveLength(0);
  });

  it('draws one numbered circle per injury', async () => {
    const { tab } = await render();
    tab.fixture.componentRef.setInput('marks', [
      { view: 'Anterior', x: 0.39, y: 0.73, size: 0.035 },
      { view: 'Posterior', x: 0.5, y: 0.38, size: 0.035 },
    ]);
    await tab.settle();
    const numbers = Array.from(tab.element.querySelectorAll('.pa-chart__mark text')).map((t) => t.textContent?.trim());
    expect(numbers).toEqual(['1', '2']);
  });
});
