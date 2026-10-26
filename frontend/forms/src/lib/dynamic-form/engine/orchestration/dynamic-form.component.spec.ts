import { Component, signal } from '@angular/core';
import { ComponentFixture, TestBed } from '@angular/core/testing';
import { of } from 'rxjs';
import type { FormDefinition } from '../../../contracts/configuration';
import type { FieldOption, FieldOptionSource } from '../../../contracts/data-source';
import type { FormMode } from '../../../contracts/state';
import { buildFormGroup } from '../control-tree-factory';
import { provideDefaultFieldRegistrations } from '../../registries/field-registry';
import { DynamicFormComponent } from './dynamic-form.component';

const CUSTOMERS: FieldOption[] = [{ id: 'c1', label: 'Acme Clinic' }];

class FakeCustomerSource implements FieldOptionSource {
  search(query: string) {
    return of(CUSTOMERS.filter((c) => c.label.toLowerCase().includes(query.toLowerCase())));
  }

  resolveById(id: string) {
    return of(CUSTOMERS.find((c) => c.id === id) ?? null);
  }
}

const DEFINITION: FormDefinition = {
  id: 'customer-form',
  fields: [
    { key: 'name', fieldType: 'text', label: 'Name', required: true },
    { key: 'customerId', fieldType: 'autocomplete', label: 'Customer', props: { source: new FakeCustomerSource() } },
  ],
};

@Component({
  imports: [DynamicFormComponent],
  template: `<pf-dynamic-form [definition]="definition" [form]="form" [mode]="mode()" />`,
})
class HostComponent {
  readonly definition = DEFINITION;
  readonly form = buildFormGroup(DEFINITION);
  readonly mode = signal<FormMode>('create');
}

describe('DynamicFormComponent', () => {
  let fixture: ComponentFixture<HostComponent>;
  let host: HostComponent;

  beforeEach(async () => {
    await TestBed.configureTestingModule({ imports: [HostComponent], providers: [provideDefaultFieldRegistrations()] }).compileComponents();
    fixture = TestBed.createComponent(HostComponent);
    host = fixture.componentInstance;
    fixture.detectChanges();
  });

  function textInput(): HTMLInputElement {
    return fixture.nativeElement.querySelector('.pf-field-shell input[type="text"]');
  }

  it('renders the registered text field for a "text" fieldType and reflects typed input on the FormGroup, marking it dirty', () => {
    expect(textInput()).not.toBeNull();
    expect(host.form.dirty).toBe(false);

    textInput().value = 'Alice';
    textInput().dispatchEvent(new Event('input'));

    expect(host.form.get('name')?.value).toBe('Alice');
    expect(host.form.dirty).toBe(true);
  });

  it('reflects a programmatic FormGroup change back into the rendered field', () => {
    host.form.get('name')?.setValue('Bob');
    fixture.detectChanges();

    expect(textInput().value).toBe('Bob');
  });

  it('disables the whole control tree -- and the rendered field -- when mode is "view"', () => {
    host.mode.set('view');
    fixture.detectChanges();

    expect(host.form.get('name')?.disabled).toBe(true);
    expect(textInput().disabled).toBe(true);
  });

  it('re-enables the control tree when mode moves back to "edit"', () => {
    host.mode.set('view');
    fixture.detectChanges();
    host.mode.set('edit');
    fixture.detectChanges();

    expect(host.form.get('name')?.disabled).toBe(false);
    expect(textInput().disabled).toBe(false);
  });
});
