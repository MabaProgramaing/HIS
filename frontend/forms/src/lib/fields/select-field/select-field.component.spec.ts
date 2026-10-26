import { Component, signal } from '@angular/core';
import { ComponentFixture, TestBed } from '@angular/core/testing';
import { FormControl, ReactiveFormsModule } from '@angular/forms';
import { By } from '@angular/platform-browser';
import { Select } from 'primeng/select';
import type { FieldOption } from '../../contracts/data-source';
import { SelectFieldComponent } from './select-field.component';

const STATUSES: FieldOption[] = [
  { id: 'active', label: 'Active' },
  { id: 'inactive', label: 'Inactive' },
];

@Component({
  imports: [ReactiveFormsModule, SelectFieldComponent],
  template: `<pf-select-field [formControl]="control" [label]="'Status'" [options]="options()" />`,
})
class HostComponent {
  readonly control = new FormControl<string | null>(null);
  readonly options = signal<readonly FieldOption[]>(STATUSES);
}

describe('SelectFieldComponent', () => {
  let fixture: ComponentFixture<HostComponent>;
  let host: HostComponent;

  beforeEach(async () => {
    await TestBed.configureTestingModule({ imports: [HostComponent] }).compileComponents();
    fixture = TestBed.createComponent(HostComponent);
    host = fixture.componentInstance;
    fixture.detectChanges();
  });

  function select(): Select {
    return fixture.debugElement.query(By.directive(Select)).componentInstance as Select;
  }

  it('renders the injected options', () => {
    expect(select().options()).toEqual(STATUSES);
  });

  it('commits the selected option id to the FormControl', () => {
    select().onChange.emit({ originalEvent: new Event('change'), value: 'active' });

    expect(host.control.value).toBe('active');
  });

  it('clears the FormControl value on onClear (a separate PrimeNG event from onChange)', () => {
    select().onChange.emit({ originalEvent: new Event('change'), value: 'active' });
    select().onClear.emit(new Event('click'));

    expect(host.control.value).toBeNull();
  });

  it('reflects a programmatically-set value back into the control', async () => {
    host.control.setValue('inactive');
    fixture.detectChanges();
    await fixture.whenStable();

    expect(select().modelValue()).toBe('inactive');
  });

  it('defaults to null, never an empty string', () => {
    expect(select().modelValue()).toBeNull();
  });

  it('disables the control when the FormControl is disabled', () => {
    host.control.disable();
    fixture.detectChanges();

    expect(select().disabled()).toBe(true);
  });
});
