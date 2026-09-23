import { ComponentFixture, TestBed } from '@angular/core/testing';
import { Router, provideRouter } from '@angular/router';
import { TranslateService } from '@ngx-translate/core';
import { of } from 'rxjs';
import { ApiClient } from '../../http/api-client.service';
import { PermissionService } from '../../services/permission/permission.service';
import { CommandPaletteComponent, commandMatches } from './command-palette.component';
import { PaletteSearchResult, provideCommandPalette } from './command-palette.models';
import { CommandPaletteService } from './command-palette.service';

const RESULT: PaletteSearchResult = {
  query: 'po-2026',
  module: 'inventory',
  groups: [
    {
      type: 'purchase-order',
      hits: [
        { type: 'purchase-order', id: 'po1', title: 'PO-2026-0102', subtitle: 'Approved · Acme', route: '/inventory/purchase-orders/po1', score: 100 },
        { type: 'purchase-order', id: 'po2', title: 'PO-2026-0103', subtitle: 'Draft · Acme', route: '/inventory/purchase-orders/po2', score: 60 },
      ],
    },
    {
      type: 'pharmacy-order',
      hits: [{ type: 'pharmacy-order', id: 'rx1', title: 'Test Patient — Amoxicillin', subtitle: 'MRN-1', route: '/pharmacy/queue/rx1', score: 30 }],
    },
  ],
};

/**
 * The palette (HIS-063): Ctrl+K opens it and Escape closes it, typed text filters commands and,
 * after a pause, asks the app's search; the arrow keys move one active row that Enter opens -- a
 * router link inside this app, a plain navigation into another module -- and what was opened is
 * remembered as recent. One tab stop: the input keeps focus and aria-activedescendant says which row.
 */
describe('CommandPaletteComponent', () => {
  let fixture: ComponentFixture<CommandPaletteComponent>;
  let service: CommandPaletteService;
  const search = jest.fn();
  const granted = new Set(['inventory:purchase-orders:write']);

  afterEach(() => jest.useRealTimers());

  beforeEach(async () => {
    localStorage.clear();
    search.mockReset();
    search.mockReturnValue(of(RESULT));

    await TestBed.configureTestingModule({
      imports: [CommandPaletteComponent],
      providers: [
        provideRouter([]),
        provideCommandPalette({
          module: 'inventory',
          basePath: '/inventory',
          search,
          commands: [
            { id: 'new-purchase-order', label: 'New purchase order', icon: 'pi-shopping-cart', route: '/purchase-orders/new', keywords: ['po'], permission: 'inventory:purchase-orders:write' },
            { id: 'new-item', label: 'New item', route: '/items/new', permission: 'inventory:items:write' },
            { id: 'go-dashboard', label: 'Go to dashboard', route: '/dashboard' },
          ],
        }),
        { provide: ApiClient, useValue: { get: jest.fn() } },
        { provide: PermissionService, useValue: { hasPermission: (code: string) => granted.has(code) } },
        { provide: TranslateService, useValue: { instant: (key: string) => key, currentLang: () => 'en' } },
      ],
    }).compileComponents();

    fixture = TestBed.createComponent(CommandPaletteComponent);
    service = TestBed.inject(CommandPaletteService);
    await fixture.whenStable();
  });

  function keydown(key: string, init: KeyboardEventInit = {}): void {
    document.dispatchEvent(new KeyboardEvent('keydown', { key, bubbles: true, cancelable: true, ...init }));
  }

  function input(): HTMLInputElement {
    return fixture.nativeElement.querySelector('input.gl-palette__input');
  }

  function rows(): HTMLElement[] {
    return Array.from(fixture.nativeElement.querySelectorAll('[role="option"]'));
  }

  it('opens on Ctrl+K with the commands the caller may run, and closes on Escape', async () => {
    expect(fixture.nativeElement.querySelector('[role="dialog"]')).toBeNull();

    keydown('k', { ctrlKey: true });
    fixture.detectChanges();
    await fixture.whenStable();

    expect(fixture.nativeElement.querySelector('[role="dialog"]')).not.toBeNull();
    expect(rows().map((r) => r.textContent?.trim())).toEqual(['New purchase order', 'Go to dashboard']); // no items:write
    expect(input().getAttribute('aria-activedescendant')).toBe('gl-palette-command-new-purchase-order');

    keydown('Escape');
    fixture.detectChanges();
    expect(fixture.nativeElement.querySelector('[role="dialog"]')).toBeNull();
  });

  it('matches commands on label, id and keywords', () => {
    const command = { id: 'new-purchase-order', label: 'New purchase order', keywords: ['po'] };
    expect(commandMatches(command, 'New purchase order', 'PURCH')).toBe(true);
    expect(commandMatches(command, 'New purchase order', 'po')).toBe(true);
    expect(commandMatches(command, 'New purchase order', 'item')).toBe(false);
    expect(commandMatches(command, 'New purchase order', '')).toBe(true);
  });

  it('asks the search after a pause, walks the rows with the arrows and opens the active one in-app on Enter', () => {
    jest.useFakeTimers();
    const navigate = jest.spyOn(TestBed.inject(Router), 'navigateByUrl').mockResolvedValue(true);
    service.open();
    fixture.detectChanges();

    const el = input();
    el.value = 'po-2026';
    el.dispatchEvent(new Event('input'));
    fixture.detectChanges();
    expect(search).not.toHaveBeenCalled(); // debounced

    jest.advanceTimersByTime(250);
    fixture.detectChanges();
    expect(search).toHaveBeenCalledWith('po-2026');

    // No command has "po-2026" in it; the two result groups follow in the server's order.
    const ids = rows().map((r) => r.id);
    expect(ids).toEqual([
      'gl-palette-hit-purchase-order-po1',
      'gl-palette-hit-purchase-order-po2',
      'gl-palette-hit-pharmacy-order-rx1',
    ]);

    el.dispatchEvent(new KeyboardEvent('keydown', { key: 'ArrowDown' }));
    fixture.detectChanges();
    expect(el.getAttribute('aria-activedescendant')).toBe('gl-palette-hit-purchase-order-po2');
    expect(rows()[1].getAttribute('aria-selected')).toBe('true');

    el.dispatchEvent(new KeyboardEvent('keydown', { key: 'Enter' }));
    fixture.detectChanges();

    expect(navigate).toHaveBeenCalledWith('/purchase-orders/po2');
    expect(service.isOpen()).toBe(false);
    expect(service.recent()[0]).toMatchObject({ type: 'purchase-order', id: 'po2', title: 'PO-2026-0103' });
    expect(JSON.parse(localStorage.getItem('gl.palette.recent.inventory') ?? '[]')).toHaveLength(1);
  });

  it('opens a hit from another module as a plain navigation, and shows recents on an empty query', () => {
    jest.useFakeTimers();
    const leave = jest.spyOn(service as unknown as { leaveApp: (r: string) => void }, 'leaveApp').mockImplementation(() => undefined);
    {
      service.open();
      fixture.detectChanges();
      const el = input();
      el.value = 'po-2026';
      el.dispatchEvent(new Event('input'));
      jest.advanceTimersByTime(250);
      fixture.detectChanges();

      el.dispatchEvent(new KeyboardEvent('keydown', { key: 'End' }));
      el.dispatchEvent(new KeyboardEvent('keydown', { key: 'Enter' }));
      fixture.detectChanges();

      expect(leave).toHaveBeenCalledWith('/pharmacy/queue/rx1');
    }

    service.open();
    fixture.detectChanges();
    expect(rows().map((r) => r.id)).toContain('gl-palette-hit-pharmacy-order-rx1'.replace('hit', 'recent'));
  });

  it('runs a command with an action and closes', () => {
    const action = jest.fn();
    service.runCommand({ id: 'x', label: 'X', action });
    expect(action).toHaveBeenCalled();
    expect(service.isOpen()).toBe(false);
  });
});
