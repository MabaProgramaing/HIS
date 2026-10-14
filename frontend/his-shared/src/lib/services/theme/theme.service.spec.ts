import { TestBed } from '@angular/core/testing';
import { DensityService } from './density.service';
import { ThemeService } from './theme.service';

/**
 * Theme and density (HIS-070): `system` resolves through prefers-color-scheme and follows it when
 * it changes, the shell's toggle walks system → light → dark → system, and both services write the
 * attribute the tokens are keyed on.
 */
describe('ThemeService', () => {
  let listeners: ((event: { matches: boolean }) => void)[];
  let systemDark: boolean;

  beforeEach(() => {
    localStorage.clear();
    listeners = [];
    systemDark = true;
    Object.defineProperty(window, 'matchMedia', {
      configurable: true,
      writable: true,
      value: jest.fn().mockImplementation((query: string) => ({
        matches: query.includes('dark') && systemDark,
        media: query,
        addEventListener: (_type: string, listener: (event: { matches: boolean }) => void) => listeners.push(listener),
        removeEventListener: jest.fn(),
      })),
    });
    TestBed.configureTestingModule({});
  });

  afterEach(() => {
    delete (window as unknown as { matchMedia?: unknown }).matchMedia;
  });

  it('starts on system, resolves it through the OS setting and follows a change', () => {
    const service = TestBed.inject(ThemeService);
    TestBed.flushEffects();

    expect(service.preference()).toBe('system');
    expect(service.theme()).toBe('dark');
    expect(document.documentElement.getAttribute('data-theme')).toBe('dark');
    expect(document.documentElement.style.colorScheme).toBe('dark');

    listeners.forEach((listener) => listener({ matches: false }));
    TestBed.flushEffects();
    expect(service.theme()).toBe('light');
    expect(document.documentElement.getAttribute('data-theme')).toBe('light');
  });

  it('cycles system → light → dark → system and remembers the preference', () => {
    const service = TestBed.inject(ThemeService);
    service.toggle();
    expect(service.preference()).toBe('light');
    expect(service.theme()).toBe('light');
    service.toggle();
    expect(service.preference()).toBe('dark');
    service.toggle();
    expect(service.preference()).toBe('system');
    service.setTheme('dark');
    TestBed.flushEffects();
    expect(localStorage.getItem('gl-theme')).toBe('dark');
  });

  it('reads a stored fixed theme back, ignoring the OS', () => {
    localStorage.setItem('gl-theme', 'light');
    const service = TestBed.inject(ThemeService);
    expect(service.preference()).toBe('light');
    expect(service.theme()).toBe('light');
  });
});

describe('DensityService', () => {
  beforeEach(() => {
    localStorage.clear();
    TestBed.configureTestingModule({});
  });

  it('is compact by default, toggles to comfortable and writes data-density', () => {
    const service = TestBed.inject(DensityService);
    TestBed.flushEffects();
    expect(service.density()).toBe('compact');
    expect(document.documentElement.getAttribute('data-density')).toBe('compact');

    service.toggle();
    TestBed.flushEffects();
    expect(document.documentElement.getAttribute('data-density')).toBe('comfortable');
    expect(localStorage.getItem('gl-density')).toBe('comfortable');
  });

  // The default changed from comfortable to compact; anyone who had already chosen the looser
  // layout must not be quietly re-tightened on their next visit.
  it('keeps a stored comfortable choice rather than applying the new compact default', () => {
    localStorage.setItem('gl-density', 'comfortable');
    const service = TestBed.inject(DensityService);
    TestBed.flushEffects();
    expect(service.density()).toBe('comfortable');
    expect(document.documentElement.getAttribute('data-density')).toBe('comfortable');
  });
});
