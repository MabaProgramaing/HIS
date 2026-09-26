import { Component } from '@angular/core';
import { TestBed } from '@angular/core/testing';
import { ClickableRowDirective } from './clickable-row.directive';

@Component({
  imports: [ClickableRowDirective],
  template: `
    <table>
      <tbody>
        <tr hisInventoryClickableRow (rowActivate)="activations = activations + 1">
          <td>Amoxicillin 500mg</td>
          <td><button type="button">Adjust</button></td>
          <td><input type="checkbox" /></td>
        </tr>
      </tbody>
    </table>
  `,
})
class HostComponent {
  activations = 0;
}

describe('ClickableRowDirective', () => {
  function setup() {
    const fixture = TestBed.createComponent(HostComponent);
    fixture.detectChanges();
    const row: HTMLTableRowElement = fixture.nativeElement.querySelector('tr');
    return { fixture, row };
  }

  beforeEach(() => {
    TestBed.configureTestingModule({ imports: [HostComponent] });
  });

  it('puts the row in the tab order and announces it as actionable', () => {
    // Without these a row that responds to a click is simply unreachable by keyboard.
    const { row } = setup();

    expect(row.getAttribute('tabindex')).toBe('0');
    expect(row.getAttribute('role')).toBe('button');
  });

  it('activates on Enter', () => {
    const { fixture, row } = setup();

    row.dispatchEvent(new KeyboardEvent('keydown', { key: 'Enter', bubbles: true }));
    fixture.detectChanges();

    expect(fixture.componentInstance.activations).toBe(1);
  });

  it('activates on Space and stops the page scrolling', () => {
    const { fixture, row } = setup();
    const event = new KeyboardEvent('keydown', { key: ' ', bubbles: true, cancelable: true });

    row.dispatchEvent(event);
    fixture.detectChanges();

    expect(fixture.componentInstance.activations).toBe(1);
    expect(event.defaultPrevented).toBe(true);
  });

  it('ignores other keys', () => {
    const { fixture, row } = setup();

    row.dispatchEvent(new KeyboardEvent('keydown', { key: 'a', bubbles: true }));
    fixture.detectChanges();

    expect(fixture.componentInstance.activations).toBe(0);
  });

  it('leaves Enter alone when the focus is on a button inside the row', () => {
    // The whole reason this is a directive: pressing Enter on the row's own Adjust button must run
    // that button, not open the record as well.
    const { fixture, row } = setup();
    const button = row.querySelector('button') as HTMLButtonElement;

    button.dispatchEvent(new KeyboardEvent('keydown', { key: 'Enter', bubbles: true }));
    fixture.detectChanges();

    expect(fixture.componentInstance.activations).toBe(0);
  });

  it('leaves Space alone when the focus is on a checkbox inside the row', () => {
    const { fixture, row } = setup();
    const checkbox = row.querySelector('input') as HTMLInputElement;

    checkbox.dispatchEvent(new KeyboardEvent('keydown', { key: ' ', bubbles: true }));
    fixture.detectChanges();

    expect(fixture.componentInstance.activations).toBe(0);
  });
});
