import { Component } from '@angular/core';
import { ComponentFixture, TestBed } from '@angular/core/testing';
import { FormControl, ReactiveFormsModule } from '@angular/forms';
import { By } from '@angular/platform-browser';
import { Checkbox } from 'primeng/checkbox';
import { CheckboxFieldComponent } from './checkbox-field.component';

@Component({
  imports: [ReactiveFormsModule, CheckboxFieldComponent],
  template: `<pf-checkbox-field [formControl]="control" [label]="'Send welcome email'" />`,
})
class HostComponent {
  readonly control = new FormControl(false);
}

describe('CheckboxFieldComponent', () => {
  let fixture: ComponentFixture<HostComponent>;
  let host: HostComponent;

  beforeEach(async () => {
    await TestBed.configureTestingModule({ imports: [HostComponent] }).compileComponents();
    fixture = TestBed.createComponent(HostComponent);
    host = fixture.componentInstance;
    fixture.detectChanges();
  });

  function checkbox(): Checkbox {
    return fixture.debugElement.query(By.directive(Checkbox)).componentInstance as Checkbox;
  }

  it('renders the label inline next to the checkbox, not above it', () => {
    const row = fixture.nativeElement.querySelector('.pf-checkbox-field__row');
    expect(row.textContent).toContain('Send welcome email');
    expect(fixture.nativeElement.querySelector('.pf-field-shell__label')).toBeNull();
  });

  it('commits true/false to the FormControl via the checked event', () => {
    checkbox().onChange.emit({ checked: true, originalEvent: new Event('change') });
    expect(host.control.value).toBe(true);

    checkbox().onChange.emit({ checked: false, originalEvent: new Event('change') });
    expect(host.control.value).toBe(false);
  });

  it('defaults to false, never null/undefined', () => {
    expect(checkbox().modelValue()).toBe(false);
  });

  it('reflects a programmatically-set value back into the control', async () => {
    host.control.setValue(true);
    fixture.detectChanges();
    await fixture.whenStable();

    expect(checkbox().modelValue()).toBe(true);
  });

  it('disables the control when the FormControl is disabled', () => {
    host.control.disable();
    fixture.detectChanges();

    expect(checkbox().disabled()).toBe(true);
  });
});
