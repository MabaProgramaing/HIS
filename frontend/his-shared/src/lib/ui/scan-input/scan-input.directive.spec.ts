import { Component, signal, viewChild } from '@angular/core';
import { ComponentFixture, TestBed } from '@angular/core/testing';
import { ScanFocusService, WEDGE_MAX_GAP_MS } from './scan-focus.service';
import { ScanInputDirective, ScanTerminator } from './scan-input.directive';

@Component({
  imports: [ScanInputDirective],
  template: `
    <input #scan="glScanInput" glScanInput [wedgePrefix]="prefix()" [wedgeSuffix]="suffix()" [terminator]="terminator()" (scanned)="codes.push($event)" />
    <button type="button" id="action">Confirm</button>
    <input id="quantity" type="number" />
  `,
})
class HostComponent {
  readonly scan = viewChild.required<ScanInputDirective>('scan');
  readonly codes: string[] = [];
  readonly prefix = signal('');
  readonly suffix = signal('');
  readonly terminator = signal<ScanTerminator>('both');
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

  // ---- HIS-050: terminators and dialogs ----------------------------------------------------

  function key(target: HTMLElement, keyName: string): KeyboardEvent {
    const event = new KeyboardEvent('keydown', { key: keyName, bubbles: true, cancelable: true });
    target.dispatchEvent(event);
    return event;
  }

  it('takes a Tab-terminated wedge as a scan, leaves an empty Tab to move focus, and ignores Tab in enter mode', () => {
    field.value = 'LOT-7\t';
    expect(key(field, 'Tab').defaultPrevented).toBe(true);
    expect(host.codes).toEqual(['LOT-7']);
    expect(field.value).toBe('');

    // Nothing typed: a person tabbing out of the field.
    expect(key(field, 'Tab').defaultPrevented).toBe(false);

    host.terminator.set('enter');
    fixture.detectChanges();
    field.value = 'LOT-8';
    expect(key(field, 'Tab').defaultPrevented).toBe(false);
    expect(host.codes).toEqual(['LOT-7']);
    key(field, 'Enter');
    expect(host.codes).toEqual(['LOT-7', 'LOT-8']);
  });

  it('in timeout mode takes the code once the keys stop, and not before', () => {
    jest.useFakeTimers();
    try {
      host.terminator.set('timeout');
      fixture.detectChanges();

      for (const partial of ['0', '01', '010', '0109']) {
        field.value = partial;
        field.dispatchEvent(new Event('input', { bubbles: true }));
        jest.advanceTimersByTime(20);
      }
      expect(host.codes).toEqual([]);

      jest.advanceTimersByTime(50);
      expect(host.codes).toEqual(['0109']);
      expect(field.value).toBe('');
    } finally {
      jest.useRealTimers();
    }
  });

  function openDialog(withScanField = false): HTMLElement {
    const dialog = document.createElement('div');
    dialog.setAttribute('role', 'dialog');
    dialog.innerHTML = `<input id="reason" />` + (withScanField ? `<input id="dialog-scan" glscaninput />` : '');
    document.body.appendChild(dialog);
    return dialog;
  }

  const flushObserver = () => new Promise<void>((resolve) => setTimeout(resolve, 0));

  it('pauses refocus while a dialog is open and restores it when the dialog closes', async () => {
    const focusService = TestBed.inject(ScanFocusService);
    field.focus();

    const dialog = openDialog();
    await flushObserver();
    expect(focusService.dialogOpen()).toBe(true);

    const reason = dialog.querySelector('#reason') as HTMLInputElement;
    // The dialog moves focus to its close button (not editable) -- the field must not take it back.
    const closeButton = document.createElement('button');
    dialog.appendChild(closeButton);
    closeButton.focus();
    field.dispatchEvent(new FocusEvent('blur', { relatedTarget: closeButton }));
    await settle();
    expect(document.activeElement).toBe(closeButton);
    reason.focus();
    expect(document.activeElement).toBe(reason);

    dialog.remove();
    await flushObserver();
    await settle();
    expect(focusService.dialogOpen()).toBe(false);
    expect(document.activeElement).toBe(field);
  });

  it('strikes a wedge burst out of an unrelated dialog input and beeps, or routes it to the dialog\'s own scan field', async () => {
    const flushMicrotasks = () => Promise.resolve().then(() => Promise.resolve());
    const focusService = TestBed.inject(ScanFocusService);
    const beep = jest.spyOn(focusService, 'beep').mockImplementation(() => undefined);
    jest.useFakeTimers();
    try {
      const dialog = openDialog();
      await flushMicrotasks();
      expect(focusService.dialogOpen()).toBe(true);
      const reason = dialog.querySelector('#reason') as HTMLInputElement;
      reason.focus();

      // A wedge: keys a few milliseconds apart, then Enter.
      reason.value = 'late ';
      for (const char of 'LOT-99') {
        key(reason, char);
        reason.value += char;
        jest.advanceTimersByTime(5);
      }
      const enter = key(reason, 'Enter');
      expect(enter.defaultPrevented).toBe(true);
      expect(reason.value).toBe('late ');
      expect(beep).toHaveBeenCalledTimes(1);

      // A person typing at human speed is left alone.
      for (const char of 'slow') {
        key(reason, char);
        reason.value += char;
        jest.advanceTimersByTime(WEDGE_MAX_GAP_MS + 20);
      }
      expect(key(reason, 'Enter').defaultPrevented).toBe(false);
      expect(reason.value).toBe('late slow');
      dialog.remove();
      await flushMicrotasks();

      // With a scan field inside the dialog, the burst goes there instead.
      const scanDialog = openDialog(true);
      await flushMicrotasks();
      const dialogScan = scanDialog.querySelector('#dialog-scan') as HTMLInputElement;
      const routed: string[] = [];
      focusService.register({ element: dialogScan, focus: () => dialogScan.focus(), accept: (code) => routed.push(code) });
      const other = scanDialog.querySelector('#reason') as HTMLInputElement;
      other.focus();
      for (const char of 'GTIN1') {
        key(other, char);
        other.value += char;
        jest.advanceTimersByTime(2);
      }
      key(other, 'Tab');
      expect(routed).toEqual(['GTIN1']);
      expect(other.value).toBe('');
      expect(document.activeElement).toBe(dialogScan);
      expect(beep).toHaveBeenCalledTimes(1);
      scanDialog.remove();
      await flushMicrotasks();
    } finally {
      jest.useRealTimers();
    }
  });
});
