import { Component, signal, viewChild } from '@angular/core';
import { ComponentFixture, TestBed } from '@angular/core/testing';
import { ScanInputDirective } from './scan-input.directive';

@Component({
  imports: [ScanInputDirective],
  template: `
    <input #scan="glScanInput" glScanInput [wedgePrefix]="prefix()" [wedgeSuffix]="suffix()" (scanned)="codes.push($event)" />
    <button type="button" id="action">Confirm</button>
    <input id="quantity" type="number" />
  `,
})
class HostComponent {
  readonly scan = viewChild.required<ScanInputDirective>('scan');
  readonly codes: string[] = [];
  readonly prefix = signal('');
  readonly suffix = signal('');
}

/**
 * What a keyboard-wedge scanner actually does: types the code, decorates it, presses Enter,
 * sometimes twice. The directive hands the page one clean code per scan and keeps the field
 * ready for the next.
 */
describe('ScanInputDirective', () => {
  let fixture: ComponentFixture<HostComponent>;
  let host: HostComponent;
  let field: HTMLInputElement;

  beforeEach(async () => {
    await TestBed.configureTestingModule({ imports: [HostComponent] }).compileComponents();
    fixture = TestBed.createComponent(HostComponent);
    host = fixture.componentInstance;
    fixture.detectChanges();
    field = fixture.nativeElement.querySelector('input[glScanInput]');
  });

  function scan(value: string): void {
    field.value = value;
    field.dispatchEvent(new KeyboardEvent('keydown', { key: 'Enter', bubbles: true, cancelable: true }));
  }

  it('emits the code on Enter, trimmed, and clears the field', () => {
    scan('  01095011010209171719050810ABC123\t');

    expect(host.codes).toEqual(['01095011010209171719050810ABC123']);
    expect(field.value).toBe('');
  });

  it('strips the wedge prefix and suffix it was told about', () => {
    host.prefix.set(']');
    host.suffix.set('~');
    fixture.detectChanges();

    scan(']LOT-42~');

    expect(host.codes).toEqual(['LOT-42']);
  });

  it('ignores an empty Enter and a double-fired repeat', () => {
    scan('');
    scan('ABC');
    scan('ABC');

    expect(host.codes).toEqual(['ABC']);
  });

  it('is marked up so a handheld keyboard leaves the code alone', () => {
    expect(field.getAttribute('autocomplete')).toBe('off');
    expect(field.getAttribute('autocapitalize')).toBe('off');
    expect(field.getAttribute('enterkeyhint')).toBe('done');
  });

  const settle = () => new Promise<void>((resolve) => setTimeout(resolve, 5));

  it('takes focus back after a button steals it, but not from another field', async () => {
    const button = fixture.nativeElement.querySelector('#action') as HTMLButtonElement;
    const quantity = fixture.nativeElement.querySelector('#quantity') as HTMLInputElement;

    field.focus();
    button.focus();
    field.dispatchEvent(new FocusEvent('blur', { relatedTarget: button }));
    await settle();
    expect(document.activeElement).toBe(field);

    quantity.focus();
    field.dispatchEvent(new FocusEvent('blur', { relatedTarget: quantity }));
    await settle();
    expect(document.activeElement).toBe(quantity);

    host.scan().focus();
    expect(document.activeElement).toBe(field);
  });
});
