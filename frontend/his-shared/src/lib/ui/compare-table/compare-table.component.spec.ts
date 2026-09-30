import { Component, signal } from '@angular/core';
import { ComponentFixture, TestBed } from '@angular/core/testing';
import { CompareSelection, CompareTableComponent } from './compare-table.component';

@Component({
  imports: [CompareTableComponent],
  template: `
    <gl-compare-table
      [columns]="[{ id: 'x', label: 'Supplier X', badges: [{ text: 'A', tone: 'success' }] }, { id: 'y', label: 'Supplier Y' }]"
      [rows]="[
        { id: 'l1', label: 'Item A', cells: { x: { value: '10', best: true, warning: 'below MOQ 200' }, y: { value: '15' } } },
        { id: 'l2', label: 'Item B', cells: { x: { value: '30', disabled: true }, y: { value: '' } } }
      ]"
      [selection]="selection()"
      cornerLabel="Line"
      bestLabel="best"
      (selected)="picked.push($event)"
    />
  `,
})
class HostComponent {
  readonly selection = signal<Record<string, string | undefined>>({ l1: 'x' });
  readonly picked: CompareSelection[] = [];
}

/** The comparison matrix (HIS-068): one button per offer, pressed when picked, starred when best, its warning written out, nothing where nothing was offered. */
describe('CompareTableComponent', () => {
  let fixture: ComponentFixture<HostComponent>;

  beforeEach(async () => {
    await TestBed.configureTestingModule({ imports: [HostComponent] }).compileComponents();
    fixture = TestBed.createComponent(HostComponent);
    await fixture.whenStable();
  });

  it('draws the offers as pressable choices with best, warning and pressed state, and nothing for a missing offer', () => {
    const choices: HTMLButtonElement[] = Array.from(fixture.nativeElement.querySelectorAll('.gl-compare__choice'));
    expect(choices).toHaveLength(3);
    expect(choices[0].getAttribute('aria-pressed')).toBe('true');
    expect(choices[0].className).toContain('gl-compare__choice--best');
    expect(choices[0].getAttribute('aria-label')).toBe('Item A × Supplier X: 10 (best) — below MOQ 200');
    expect(choices[1].getAttribute('aria-pressed')).toBe('false');
    expect(choices[2].disabled).toBe(true);
    expect(fixture.nativeElement.querySelectorAll('.gl-compare__none')).toHaveLength(1);
    expect(fixture.nativeElement.querySelector('.gl-compare__badge--success')?.textContent?.trim()).toBe('A');
  });

  it('emits the row and column of a click', () => {
    const choices: HTMLButtonElement[] = Array.from(fixture.nativeElement.querySelectorAll('.gl-compare__choice'));
    choices[1].click();
    expect(fixture.componentInstance.picked).toEqual([{ rowId: 'l1', columnId: 'y' }]);
  });
});
