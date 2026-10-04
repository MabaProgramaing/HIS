import { TestBed } from '@angular/core/testing';
import { ActivatedRouteSnapshot, Router, UrlSegment, UrlTree } from '@angular/router';
import { ScannerModeService } from './scanner-mode.service';
import { scannerModeRedirectGuard } from './scanner-mode.guard';

/**
 * Scanner mode belongs to the device in hand for as long as the tab is open, and while it is on a
 * document's desktop route lands on its scanner route -- unless the desktop was asked for by name.
 */
describe('scanner mode', () => {
  beforeEach(() => {
    sessionStorage.clear();
    TestBed.configureTestingModule({});
  });

  it('is off by default, toggles, and survives a reload of the same session', () => {
    const service = TestBed.inject(ScannerModeService);

    expect(service.enabled()).toBe(false);
    service.toggle();
    expect(service.enabled()).toBe(true);
    expect(sessionStorage.getItem('his-inventory.scanner-mode')).toBe('1');

    service.set(false);
    expect(sessionStorage.getItem('his-inventory.scanner-mode')).toBeNull();
  });

  it('keeps the wedge terminator beside the flag, for the session, defaulting to either key', () => {
    const service = TestBed.inject(ScannerModeService);

    expect(service.terminator()).toBe('both');
    service.setTerminator('tab');
    expect(service.terminator()).toBe('tab');
    expect(sessionStorage.getItem('his-inventory.scanner-terminator')).toBe('tab');

    sessionStorage.setItem('his-inventory.scanner-terminator', 'sideways');
    TestBed.resetTestingModule();
    TestBed.configureTestingModule({});
    expect(TestBed.inject(ScannerModeService).terminator()).toBe('both');
  });

  function snapshot(segments: string[], query: Record<string, string> = {}): ActivatedRouteSnapshot {
    const route = {
      url: segments.map((s) => new UrlSegment(s, {})),
      queryParamMap: { has: (key: string) => key in query },
    } as unknown as ActivatedRouteSnapshot;
    Object.defineProperty(route, 'pathFromRoot', { value: [route] });
    return route;
  }

  it('redirects a desktop document route to its scanner route only while scanner mode is on', () => {
    const service = TestBed.inject(ScannerModeService);
    const router = TestBed.inject(Router);
    const run = (query: Record<string, string> = {}) =>
      TestBed.runInInjectionContext(() => scannerModeRedirectGuard(snapshot(['pick-lists', 'abc'], query), {} as never));

    expect(run()).toBe(true);

    service.set(true);
    const redirect = run() as UrlTree;
    expect(router.serializeUrl(redirect)).toBe('/pick-lists/abc/scan');

    // The scanner page's own back arrow asks for the desktop by name.
    expect(run({ desktop: '1' })).toBe(true);
  });
});
