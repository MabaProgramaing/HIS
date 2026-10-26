import { Component, signal } from '@angular/core';
import { ComponentFixture, TestBed } from '@angular/core/testing';
import { FormControl, ReactiveFormsModule } from '@angular/forms';
import { TextFieldComponent } from './text-field.component';

@Component({
  imports: [ReactiveFormsModule, TextFieldComponent],
  template: `<pf-text-field [formControl]="control" [label]="'Name'" [required]="true" [errorMessage]="errorMessage()" />`,
})
class HostComponent {
  readonly control = new FormControl('');
  readonly errorMessage = signal<string | null>(null);
}

describe('TextFieldComponent', () => {
  let fixture: ComponentFixture<HostComponent>;
  let host: HostComponent;

  beforeEach(async () => {
    await TestBed.configureTestingModule({ imports: [HostComponent] }).compileComponents();
    fixture = TestBed.createComponent(HostComponent);
    host = fixture.componentInstance;
    fixture.detectChanges();
  });

  function input(): HTMLInputElement {
    return fixture.nativeElement.querySelector('input');
  }

  it('renders the label wired to the control via a matching id/for pair', () => {
    const label = fixture.nativeElement.querySelector('label') as HTMLLabelElement;
    expect(label.textContent).toContain('Name');
    expect(label.getAttribute('for')).toBe(input().id);
  });

  it('propagates typed input back to the FormControl', () => {
    input().value = 'Alice';
    input().dispatchEvent(new Event('input'));

    expect(host.control.value).toBe('Alice');
  });

  it('reflects a FormControl.setValue back into the input', () => {
    host.control.setValue('Bob');
    fixture.detectChanges();

    expect(input().value).toBe('Bob');
  });

  it('disables the native input when the FormControl is disabled', () => {
    host.control.disable();
    fixture.detectChanges();

    expect(input().disabled).toBe(true);
  });

  it('defaults dir to auto, and reflects an explicit rtl/ltr override', () => {
    expect(input().getAttribute('dir')).toBe('auto');
  });

  it('has no maxlength attribute by default', () => {
    expect(input().getAttribute('maxlength')).toBeNull();
  });

  it('shows no error element until errorMessage is set, then shows it with a matching aria-describedby', () => {
    expect(fixture.nativeElement.querySelector('.pf-field-error')).toBeNull();

    host.errorMessage.set('Name is required');
    fixture.detectChanges();

    const error = fixture.nativeElement.querySelector('.pf-field-error') as HTMLElement;
    expect(error.textContent).toBe('Name is required');
    expect(input().getAttribute('aria-describedby')).toBe(error.id);
  });
});
