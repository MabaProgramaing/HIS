import { setupZonelessTestEnv } from 'jest-preset-angular/setup-env/zoneless';

setupZonelessTestEnv({
  errorOnUnknownElements: true,
  errorOnUnknownProperties: true,
});

/**
 * jsdom ships no `ResizeObserver`, and several PrimeNG components construct one on init --
 * `p-tablist` measures itself to decide whether to show its scroll navigators. Without this, any
 * spec that renders tabs dies with `ReferenceError: ResizeObserver is not defined` before it can
 * assert anything, which looks like a component fault rather than a missing browser API.
 *
 * A no-op is the right stub: nothing here asserts on layout, and jsdom reports every element as
 * zero-sized anyway, so a real implementation would measure nothing useful.
 */
if (!('ResizeObserver' in globalThis)) {
  (globalThis as { ResizeObserver?: unknown }).ResizeObserver = class {
    observe(): void {
      /* no layout in jsdom to observe */
    }
    unobserve(): void {
      /* no-op */
    }
    disconnect(): void {
      /* no-op */
    }
  };
}
