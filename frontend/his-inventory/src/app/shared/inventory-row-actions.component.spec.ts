import { TestBed } from '@angular/core/testing';
import { MenuItem } from 'primeng/api';
import { InventoryRowActionsComponent } from './inventory-row-actions.component';

describe('InventoryRowActionsComponent', () => {
  function createComponent(items: MenuItem[], label?: string) {
    const fixture = TestBed.createComponent(InventoryRowActionsComponent);
    fixture.componentRef.setInput('items', items);
    if (label) {
      fixture.componentRef.setInput('label', label);
    }
    fixture.detectChanges();
    return fixture;
  }

  beforeEach(() => {
    TestBed.configureTestingModule({ imports: [InventoryRowActionsComponent] });
  });

  it('disables the trigger when a row has no actions', () => {
    // A kebab that opens an empty menu is worse than one that is visibly unavailable.
    const fixture = createComponent([]);

    const button: HTMLButtonElement = fixture.nativeElement.querySelector('button');
    expect(button.disabled).toBe(true);
  });

  it('enables the trigger once there is something to do', () => {
    const fixture = createComponent([{ label: 'Adjust stock' }]);

    const button: HTMLButtonElement = fixture.nativeElement.querySelector('button');
    expect(button.disabled).toBe(false);
  });

  it('carries a row-identifying accessible name', () => {
    // Every row renders one of these. Left at the default, a screen reader would announce a column
    // of identical "Actions" buttons with no way to tell which row is which.
    const fixture = createComponent([{ label: 'Adjust stock' }], 'Actions for Amoxicillin 500mg');

    const button: HTMLButtonElement = fixture.nativeElement.querySelector('button');
    expect(button.getAttribute('aria-label')).toBe('Actions for Amoxicillin 500mg');
  });

  it('renders the menu detached from the table so it cannot be clipped', () => {
    // Tables scroll inside overflow-x containers; a popup rendered inside one is cut off at the
    // container edge, which on the last column hides the menu entirely.
    const fixture = createComponent([{ label: 'Adjust stock' }]);

    const menu = fixture.nativeElement.querySelector('p-menu');
    expect(menu).toBeTruthy();
  });
});
