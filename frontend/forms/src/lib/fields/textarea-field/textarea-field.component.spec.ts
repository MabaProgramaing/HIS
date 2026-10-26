import { Component, signal } from '@angular/core';
import { ComponentFixture, TestBed } from '@angular/core/testing';
import { FormControl, ReactiveFormsModule } from '@angular/forms';
import { TextareaFieldComponent } from './textarea-field.component';

@Component({
  imports: [ReactiveFormsModule, TextareaFieldComponent],
  template: `<pf-textarea-field [formControl]="control" [label]="'Notes'" [required]="true" [errorMessage]="errorMessage()" />`,
})
class HostComponent {
  readonly control = new FormControl('');
  readonly errorMessage = signal<string | null>(null);
}

describe('TextareaFieldComponent', () => {
  let fixture: ComponentFixture<HostComponent>;
  let host: HostComponent;

  beforeEach(async () => {
    await TestBed.configureTestingModule({ imports: [HostComponent] }).compileComponents();
    fixture = TestBed.createComponent(HostComponent);
    host = fixture.componentInstance;
    fixture.detectChanges();
  });

  function textarea(): HTMLTextAreaElement {
    return fixture.nativeElement.querySelector('textarea');
  }

  it('renders the label wired to the control via a matching id/for pair', () => {
    const label = fixture.nativeElement.querySelector('label') as HTMLLabelElement;
    expect(label.textContent).toContain('Notes');
    expect(label.getAttribute('for')).toBe(textarea().id);
  });

  it('propagates typed input back to the FormControl', () => {
    textarea().value = 'Patient reports mild improvement.';
    textarea().dispatchEvent(new Event('input'));

    expect(host.control.value).toBe('Patient reports mild improvement.');
  });

  it('reflects a FormControl.setValue back into the textarea', () => {
    host.control.setValue('Updated note.');
    fixture.detectChanges();

    expect(textarea().value).toBe('Updated note.');
  });

  it('disables the native textarea when the FormControl is disabled', () => {
    host.control.disable();
    fixture.detectChanges();

    expect(textarea().disabled).toBe(true);
  });

  it('shows the error with a matching aria-describedby', () => {
    host.errorMessage.set('Notes are required');
    fixture.detectChanges();

    const error = fixture.nativeElement.querySelector('.pf-field-error') as HTMLElement;
    expect(error.textContent).toBe('Notes are required');
    expect(textarea().getAttribute('aria-describedby')).toBe(error.id);
  });
});
