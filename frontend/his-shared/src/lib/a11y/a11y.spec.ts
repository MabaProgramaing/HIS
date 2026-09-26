import { Component, signal } from '@angular/core';
import { TestBed } from '@angular/core/testing';
import { LiveAnnouncer } from '@angular/cdk/a11y';
import { AnnouncerService } from './announcer.service';
import { GlAutofocusDirective } from './autofocus.directive';
import { GlLiveRegionComponent } from './live-region.component';

/**
 * The shared accessibility primitives (HIS-130), generalised from the one live region that existed
 * in either library: the handheld scan frame's accept/reject echo.
 */
describe('AnnouncerService', () => {
  const cdk = { announce: jest.fn().mockResolvedValue(undefined), clear: jest.fn() };

  function create(): AnnouncerService {
    jest.clearAllMocks();
    TestBed.configureTestingModule({ providers: [{ provide: LiveAnnouncer, useValue: cdk }] });
    return TestBed.inject(AnnouncerService);
  }

  it('reads a message politely by default', () => {
    create().announce('Three orders moved to ready');
    expect(cdk.announce).toHaveBeenCalledWith('Three orders moved to ready', 'polite');
  });

  it('interrupts only when asked to', () => {
    create().announce('Controlled count does not balance', 'assertive');
    expect(cdk.announce).toHaveBeenCalledWith('Controlled count does not balance', 'assertive');
  });

  it('drops an empty message instead of silently clearing the region', () => {
    // The CDK would blank the region and announce nothing, which reads as a working call at the
    // call site and does the opposite of what the caller meant.
    const announcer = create();
    announcer.announce('');
    announcer.announce('   ');
    expect(cdk.announce).not.toHaveBeenCalled();
  });

  it('trims, so a padded translation does not announce leading space', () => {
    create().announce('  Order verified  ');
    expect(cdk.announce).toHaveBeenCalledWith('Order verified', 'polite');
  });

  it('clears on request, so a stale sentence is not read after the screen moved on', () => {
    create().clear();
    expect(cdk.clear).toHaveBeenCalled();
  });
});

describe('GlLiveRegionComponent', () => {
  @Component({
    imports: [GlLiveRegionComponent],
    template: `<gl-live-region [message]="message()" [politeness]="politeness()" [visuallyHidden]="hidden()" />`,
  })
  class Host {
    readonly message = signal<string | null>('');
    readonly politeness = signal<'polite' | 'assertive'>('polite');
    readonly hidden = signal(true);
  }

  function render() {
    TestBed.configureTestingModule({ imports: [Host] });
    const fixture = TestBed.createComponent(Host);
    fixture.detectChanges();
    return fixture;
  }

  it('exists before it has anything to say, so the first update is announced', () => {
    const fixture = render();

    // A region created and filled in one pass reads as initial content, not as a change. This is
    // the mistake the component exists to make impossible.
    const region: HTMLElement = fixture.nativeElement.querySelector('[aria-live]');
    expect(region).not.toBeNull();
    expect(region.textContent?.trim()).toBe('');

    fixture.componentInstance.message.set('Two cards moved to ready');
    fixture.detectChanges();
    expect(region.textContent?.trim()).toBe('Two cards moved to ready');
  });

  it('is a status when polite and an alert when assertive', () => {
    const fixture = render();
    const region: HTMLElement = fixture.nativeElement.querySelector('[aria-live]');

    expect(region.getAttribute('role')).toBe('status');
    expect(region.getAttribute('aria-live')).toBe('polite');
    expect(region.getAttribute('aria-atomic')).toBe('true');

    fixture.componentInstance.politeness.set('assertive');
    fixture.detectChanges();
    expect(region.getAttribute('role')).toBe('alert');
    expect(region.getAttribute('aria-live')).toBe('assertive');
  });

  it('hides with a class, never by leaving the DOM', () => {
    const fixture = render();
    const region: HTMLElement = fixture.nativeElement.querySelector('[aria-live]');

    // display:none and removal both take it out of the accessibility tree, and then it announces
    // nothing at all.
    expect(region.classList.contains('gl-live-region--hidden')).toBe(true);

    fixture.componentInstance.hidden.set(false);
    fixture.detectChanges();
    expect(region.classList.contains('gl-live-region--hidden')).toBe(false);
    expect(fixture.nativeElement.querySelector('[aria-live]')).not.toBeNull();
  });
});

describe('GlAutofocusDirective', () => {
  @Component({
    imports: [GlAutofocusDirective],
    template: `
      <button type="button" id="opener">Open</button>
      <input id="target" [glAutofocus]="enabled()" />
    `,
  })
  class Host {
    readonly enabled = signal(true);
  }

  async function render(enabled: boolean) {
    TestBed.configureTestingModule({ imports: [Host] });
    const fixture = TestBed.createComponent(Host);
    fixture.componentInstance.enabled.set(enabled);
    fixture.detectChanges();
    // The directive focuses in a microtask so an opening overlay settles first.
    await Promise.resolve();
    return fixture;
  }

  it('moves focus onto the control that just appeared', async () => {
    const fixture = await render(true);
    expect(document.activeElement).toBe(fixture.nativeElement.querySelector('#target'));
  });

  it('leaves focus alone when switched off', async () => {
    const fixture = await render(false);
    expect(document.activeElement).not.toBe(fixture.nativeElement.querySelector('#target'));
  });

  it('does not steal focus back after the user has moved on', async () => {
    const fixture = await render(true);
    const opener: HTMLElement = fixture.nativeElement.querySelector('#opener');

    opener.focus();
    fixture.detectChanges();
    await Promise.resolve();

    // Re-focusing on later change detection would yank the caret out of whatever they moved to,
    // which is worse than never focusing.
    expect(document.activeElement).toBe(opener);
  });
});
