import { Component } from '@angular/core';
import { ComponentFixture, TestBed } from '@angular/core/testing';
import { FormControl, ReactiveFormsModule } from '@angular/forms';
import { By } from '@angular/platform-browser';
import { DatePicker } from 'primeng/datepicker';
import { DateFieldComponent } from './date-field.component';

@Component({
  imports: [ReactiveFormsModule, DateFieldComponent],
  template: `<pf-date-field [formControl]="control" [label]="'Date of birth'" />`,
})
class HostComponent {
  readonly control = new FormControl<string | null>(null);
}

describe('DateFieldComponent', () => {
  let fixture: ComponentFixture<HostComponent>;
  let host: HostComponent;

  beforeEach(async () => {
    await TestBed.configureTestingModule({ imports: [HostComponent] }).compileComponents();
    fixture = TestBed.createComponent(HostComponent);
    host = fixture.componentInstance;
    fixture.detectChanges();
  });

  function datePicker(): DatePicker {
    return fixture.debugElement.query(By.directive(DatePicker)).componentInstance as DatePicker;
  }

  it('commits the selected date STRING (not a Date object) to the FormControl', () => {
    (datePicker() as unknown as { onModelChange: (v: unknown) => void }).onModelChange('2026-03-05');

    expect(host.control.value).toBe('2026-03-05');
  });

  it('clears the FormControl value on onClear', () => {
    (datePicker() as unknown as { onModelChange: (v: unknown) => void }).onModelChange('2026-03-05');
    datePicker().onClear.emit();

    expect(host.control.value).toBeNull();
  });

  it('resolves a programmatically-set value back into the picker', async () => {
    host.control.setValue('2026-03-05');
    fixture.detectChanges();
    await fixture.whenStable();

    expect(datePicker().modelValue()).toBe('2026-03-05');
  });

  it('defaults to an empty/falsy model value (PrimeNG datepicker convention, not this field\'s own null default)', () => {
    expect(datePicker().modelValue()).toBeFalsy();
  });

  it('disables the control when the FormControl is disabled', () => {
    host.control.disable();
    fixture.detectChanges();

    expect(datePicker().disabled()).toBe(true);
  });
});
