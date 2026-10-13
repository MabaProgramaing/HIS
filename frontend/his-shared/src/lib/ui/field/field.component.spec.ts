import { Component, signal } from '@angular/core';
import { TestBed } from '@angular/core/testing';
import { FieldComponent } from './field.component';

/**
 * The field's whole job is the chrome around a projected control, so the tests are about what that
 * chrome does: the label renders above the control, the required marker shares the label's line,
 * and an error takes the hint's place instead of stacking beneath it and changing the field's
 * height.
 */
// Signals rather than plain fields: change detection is zoneless here, so mutating a plain
// property would never mark the host view dirty and the child's inputs would keep their first
// values through every detectChanges().
@Component({
  imports: [FieldComponent],
  template: `
    <gl-field [label]="label()" [hint]="hint()" [error]="error()" [required]="required()" [controlId]="controlId()">
      <input id="probe" />
    </gl-field>
  `,
})
class HostComponent {
  readonly label = signal('Generic name');
  readonly hint = signal<string | null>(null);
  readonly error = signal<string | null>(null);
  readonly required = signal(false);
  readonly controlId = signal('');
}

function create() {
  const fixture = TestBed.createComponent(HostComponent);
  fixture.detectChanges();
  return fixture;
}

describe('FieldComponent', () => {
  it('renders the label above the projected control', () => {
    const fixture = create();
    const wrapper = fixture.nativeElement.querySelector('.gl-field');
    const children = Array.from(wrapper.children) as HTMLElement[];

    expect(children[0].textContent?.trim()).toBe('Generic name');
    expect(children[0].tagName).toBe('LABEL');
    // The control follows the label rather than preceding it: this is the "label directly above"
    // contract, and it is the thing that regressed on the Item 360 edit mode.
    expect(children[1].id).toBe('probe');
  });

  it('leaves the label out entirely when there is none, rather than rendering an empty one', () => {
    const fixture = create();
    fixture.componentInstance.label.set('');
    fixture.detectChanges();

    expect(fixture.nativeElement.querySelector('.gl-field__label')).toBeNull();
  });

  it('marks a required field inside the label, so the asterisk stays on the label line', () => {
    const fixture = create();
    fixture.componentInstance.required.set(true);
    fixture.detectChanges();

    const marker = fixture.nativeElement.querySelector('.gl-field__required');
    expect(marker).not.toBeNull();
    expect(marker.getAttribute('aria-hidden')).toBe('true');
    expect(marker.closest('.gl-field__label')).not.toBeNull();
  });

  it('shows the hint under the control', () => {
    const fixture = create();
    fixture.componentInstance.hint.set('Shown on labels and reports');
    fixture.detectChanges();

    expect(fixture.nativeElement.querySelector('.gl-field__hint').textContent).toContain('Shown on labels and reports');
    expect(fixture.nativeElement.querySelector('.gl-field__error')).toBeNull();
  });

  // The reason this matters: stacking an error under a hint makes the field taller the instant it
  // goes invalid, which shoves every field below it down the page mid-typing.
  it('replaces the hint with the error rather than showing both', () => {
    const fixture = create();
    fixture.componentInstance.hint.set('Shown on labels and reports');
    fixture.componentInstance.error.set('A name is required');
    fixture.detectChanges();

    expect(fixture.nativeElement.querySelector('.gl-field__error').textContent).toContain('A name is required');
    expect(fixture.nativeElement.querySelector('.gl-field__hint')).toBeNull();
  });

  it('associates the label with the control when it is given the control id', () => {
    const fixture = create();
    fixture.componentInstance.controlId.set('probe');
    fixture.detectChanges();

    expect(fixture.nativeElement.querySelector('.gl-field__label').getAttribute('for')).toBe('probe');
  });

  // A `for=""` would point at nothing and is worse than no attribute at all.
  it('omits the for attribute when no control id is given', () => {
    const fixture = create();
    expect(fixture.nativeElement.querySelector('.gl-field__label').hasAttribute('for')).toBe(false);
  });
});
