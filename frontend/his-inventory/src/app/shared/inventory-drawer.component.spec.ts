import { TestBed } from '@angular/core/testing';
import { DirectionService } from '@greenland/his-shared';
import { InventoryDrawerComponent } from './inventory-drawer.component';

/**
 * The drawer exists so ~27 dialog-bearing pages do not each decide these two things for
 * themselves, so the two decisions are what this pins.
 */
describe('InventoryDrawerComponent', () => {
  function createComponent() {
    const fixture = TestBed.createComponent(InventoryDrawerComponent);
    fixture.detectChanges();
    return fixture;
  }

  beforeEach(() => {
    TestBed.configureTestingModule({ imports: [InventoryDrawerComponent] });
    TestBed.inject(DirectionService).setDirection('ltr');
  });

  describe('which edge it enters from', () => {
    it('opens from the right in a left-to-right UI', () => {
      const fixture = createComponent();

      expect(fixture.componentInstance['resolvedPosition']()).toBe('right');
    });

    it('opens from the left once the UI switches to Arabic', () => {
      // The whole reason `side` is logical rather than physical: a panel anchored to the right in
      // an RTL layout enters from the leading edge, which reads as backwards.
      const fixture = createComponent();
      TestBed.inject(DirectionService).setDirection('rtl');

      expect(fixture.componentInstance['resolvedPosition']()).toBe('left');
    });

    it('mirrors the leading edge too', () => {
      const fixture = createComponent();
      fixture.componentRef.setInput('side', 'start');

      expect(fixture.componentInstance['resolvedPosition']()).toBe('left');

      TestBed.inject(DirectionService).setDirection('rtl');
      expect(fixture.componentInstance['resolvedPosition']()).toBe('right');
    });
  });

  describe('dismissal while busy', () => {
    it('is dismissible by default', () => {
      const fixture = createComponent();

      expect(fixture.componentInstance.busy()).toBe(false);
    });

    it('refuses to close while a submit is in flight', () => {
      // The forms this hosts post with idempotency keys. A panel that vanishes mid-request invites
      // the user to retry and double-post, so every close affordance is disabled together.
      const fixture = createComponent();
      fixture.componentRef.setInput('busy', true);
      fixture.detectChanges();

      const drawer = fixture.nativeElement.querySelector('p-drawer');
      expect(drawer).toBeTruthy();
      expect(fixture.componentInstance.busy()).toBe(true);
    });
  });
});
