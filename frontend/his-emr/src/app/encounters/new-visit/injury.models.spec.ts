import { regionAt } from '../../body-chart/body-chart.models';
import { BODY_REGIONS, defaultInjuryPoint, injuryRegionAt } from './injury.models';

describe('intake injury regions on the body chart', () => {
  const at = (view: 'Anterior' | 'Posterior' | 'LateralRight' | 'LateralLeft', x: number, y: number) => {
    const found = injuryRegionAt({ view, x, y });
    return found && `${found.region.key}:${found.laterality}`;
  };

  it('names the visit region and side of a point on any view', () => {
    expect(at('Anterior', 0.39, 0.73)).toBe('leg:Right');
    expect(at('Anterior', 0.61, 0.73)).toBe('leg:Left');
    expect(at('Posterior', 0.61, 0.73)).toBe('leg:Right');
    expect(at('Posterior', 0.5, 0.43)).toBe('back:NotApplicable');
    expect(at('Anterior', 0.1, 0.3)).toBe('arm:Right');
    expect(at('Anterior', 0.5, 0.05)).toBe('head:NotApplicable');
    expect(at('LateralLeft', 0.5, 0.25)).toBe('shoulder:Left');
    expect(at('LateralRight', 0.5, 0.4)).toBe('abdomen:NotApplicable');
  });

  it('draws a region picked from the list where the chart itself would name it', () => {
    for (const region of BODY_REGIONS) {
      const sides = region.lateral ? (['Right', 'Left'] as const) : (['NotApplicable'] as const);
      for (const side of sides) {
        const point = defaultInjuryPoint(region, side);
        expect([region.key, side, regionAt(point.view, point.x, point.y)]).toEqual([
          region.key,
          side,
          expect.stringMatching(side === 'Left' ? /-L$/ : side === 'Right' ? /-R$/ : /^[A-Z-]+$/),
        ]);
        expect(injuryRegionAt(point)).toEqual({ region, laterality: side });
      }
    }
  });
});
