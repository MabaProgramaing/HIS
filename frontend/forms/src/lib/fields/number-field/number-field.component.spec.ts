import { Component } from '@angular/core';
import { ComponentFixture, TestBed } from '@angular/core/testing';
import { FormControl, ReactiveFormsModule } from '@angular/forms';
import { By } from '@angular/platform-browser';
import { InputNumber } from 'primeng/inputnumber';
import { NumberFieldComponent } from './number-field.component';

@Component({
  imports: [ReactiveFormsModule, NumberFieldComponent],
  template: `<pf-number-field [formControl]="control" [label]="'Quantity'" />`,
})
class HostComponent {
  readonly control = new FormControl<number | null>(null);
}

describe('NumberFieldComponent', () => {
  let fixture: ComponentFixture<HostComponent>;
  let host: HostComponent;

  beforeEach(async () => {
    await TestBed.configureTestingModule({ imports: [HostComponent] }).compileComponents();
    fixture = TestBed.createComponent(HostComponent);
    host = fixture.componentInstance;
    fixture.detectChanges();
  });

  function inputNumber(): InputNumber {
    return fixture.debugElement.query(By.directive(InputNumber)).componentInstance as InputNumber;
  }

  it('commits the typed numeric value to the FormControl', () => {
    inputNumber().onInput.emit({ originalEvent: new Event('input'), value: 42, formattedValue: '42' });

    expect(host.control.value).toBe(42);
  });

  it('clears the FormControl value on onClear', () => {
    inputNumber().onInput.emit({ originalEvent: new Event('input'), value: 42, formattedValue: '42' });
    inputNumber().onClear.emit();

    expect(host.control.value).toBeNull();
  });

  it('reflects a programmatically-set value back into the control', async () => {
    host.control.setValue(7);
    fixture.detectChanges();
    await fixture.whenStable();

    expect(inputNumber().modelValue()).toBe(7);
  });

  it('defaults to null, never zero or NaN', () => {
    expect(inputNumber().modelValue()).toBeNull();
  });

  it('disables the control when the FormControl is disabled', () => {
    host.control.disable();
    fixture.detectChanges();

    expect(inputNumber().disabled()).toBe(true);
  });
});
