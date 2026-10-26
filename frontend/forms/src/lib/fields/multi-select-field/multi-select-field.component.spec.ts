import { Component, signal } from '@angular/core';
import { ComponentFixture, TestBed } from '@angular/core/testing';
import { FormControl, ReactiveFormsModule } from '@angular/forms';
import { By } from '@angular/platform-browser';
import type { MultiSelectChangeEvent } from 'primeng/multiselect';
import { MultiSelect } from 'primeng/multiselect';
import type { FieldOption } from '../../contracts/data-source';
import { MultiSelectFieldComponent } from './multi-select-field.component';

const ROLES: FieldOption[] = [
  { id: 'admin', label: 'Administrator' },
  { id: 'nurse', label: 'Nurse' },
  { id: 'pharmacist', label: 'Pharmacist' },
];

@Component({
  imports: [ReactiveFormsModule, MultiSelectFieldComponent],
  template: `<pf-multi-select-field [formControl]="control" [label]="'Roles'" [options]="options()" />`,
})
class HostComponent {
  readonly control = new FormControl<readonly string[]>([]);
  readonly options = signal<readonly FieldOption[]>(ROLES);
}

describe('MultiSelectFieldComponent', () => {
  let fixture: ComponentFixture<HostComponent>;
  let host: HostComponent;

  beforeEach(async () => {
    await TestBed.configureTestingModule({ imports: [HostComponent] }).compileComponents();
    fixture = TestBed.createComponent(HostComponent);
    host = fixture.componentInstance;
    fixture.detectChanges();
  });

  function multiSelect(): MultiSelect {
    return fixture.debugElement.query(By.directive(MultiSelect)).componentInstance as MultiSelect;
  }

  it('renders the injected options', () => {
    expect(multiSelect().options()).toEqual(ROLES);
  });

  it('commits the selected ids to the FormControl on change', () => {
    multiSelect().onChange.emit({ originalEvent: new Event('change'), value: ['admin', 'nurse'] } as MultiSelectChangeEvent);

    expect(host.control.value).toEqual(['admin', 'nurse']);
  });

  it('reflects a programmatically-set id list back into the control', async () => {
    host.control.setValue(['pharmacist']);
    fixture.detectChanges();
    await fixture.whenStable();

    expect(multiSelect().modelValue()).toEqual(['pharmacist']);
  });

  it('defaults to an empty selection, never null/undefined', () => {
    expect(multiSelect().modelValue()).toEqual([]);
  });

  it('disables the control when the FormControl is disabled', () => {
    host.control.disable();
    fixture.detectChanges();

    expect(multiSelect().disabled()).toBe(true);
  });
});
