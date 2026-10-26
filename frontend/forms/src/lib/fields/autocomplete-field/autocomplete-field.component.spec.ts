import { Component, signal } from '@angular/core';
import { ComponentFixture, TestBed } from '@angular/core/testing';
import { FormControl, ReactiveFormsModule } from '@angular/forms';
import { By } from '@angular/platform-browser';
import { of } from 'rxjs';
import type { AutoCompleteCompleteEvent, AutoCompleteSelectEvent } from 'primeng/autocomplete';
import { AutoComplete } from 'primeng/autocomplete';
import type { FieldOption, FieldOptionSource } from '../../contracts/data-source';
import { AutocompleteFieldComponent } from './autocomplete-field.component';

const CUSTOMERS: FieldOption[] = [
  { id: 'c1', label: 'Acme Clinic' },
  { id: 'c2', label: 'Acme Hospital' },
];

class FakeCustomerSource implements FieldOptionSource {
  search(query: string) {
    return of(CUSTOMERS.filter((c) => c.label.toLowerCase().includes(query.toLowerCase())));
  }

  resolveById(id: string) {
    return of(CUSTOMERS.find((c) => c.id === id) ?? null);
  }
}

@Component({
  imports: [ReactiveFormsModule, AutocompleteFieldComponent],
  template: `<pf-autocomplete-field [formControl]="control" [label]="'Customer'" [source]="source()" />`,
})
class HostComponent {
  readonly control = new FormControl<string | null>(null);
  readonly source = signal<FieldOptionSource>(new FakeCustomerSource());
}

describe('AutocompleteFieldComponent', () => {
  let fixture: ComponentFixture<HostComponent>;
  let host: HostComponent;

  beforeEach(async () => {
    await TestBed.configureTestingModule({ imports: [HostComponent] }).compileComponents();
    fixture = TestBed.createComponent(HostComponent);
    host = fixture.componentInstance;
    fixture.detectChanges();
  });

  function autocomplete(): AutoComplete {
    return fixture.debugElement.query(By.directive(AutoComplete)).componentInstance as AutoComplete;
  }

  it('searches through the injected source on completeMethod and renders the results as suggestions', () => {
    autocomplete().completeMethod.emit({ originalEvent: new Event('input'), query: 'hospital' } as AutoCompleteCompleteEvent);
    fixture.detectChanges();

    expect(autocomplete().suggestions()).toEqual([CUSTOMERS[1]]);
  });

  it('commits the selected option id to the FormControl on a confirmed selection', () => {
    autocomplete().onSelect.emit({ originalEvent: new Event('click'), value: CUSTOMERS[0] } as AutoCompleteSelectEvent);

    expect(host.control.value).toBe('c1');
  });

  it('clears the FormControl value on onClear', () => {
    autocomplete().onSelect.emit({ originalEvent: new Event('click'), value: CUSTOMERS[0] } as AutoCompleteSelectEvent);
    autocomplete().onClear.emit();

    expect(host.control.value).toBeNull();
  });

  it('resolves a programmatically-set id back to its display option via the source', async () => {
    host.control.setValue('c2');
    fixture.detectChanges();
    await fixture.whenStable();

    expect(autocomplete().modelValue()).toEqual(CUSTOMERS[1]);
  });
});
