import { Component, signal } from '@angular/core';
import { ComponentFixture, TestBed } from '@angular/core/testing';
import { of } from 'rxjs';
import type { FormDefinition } from '../../../contracts/configuration';
import type { FieldOption, FieldOptionSource } from '../../../contracts/data-source';
import type { FieldRule, FieldValueReaction } from '../../../contracts/rule';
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

  it('shows the resolved error message on the rendered field once touched', () => {
    textInput().dispatchEvent(new Event('blur'));
    fixture.detectChanges();

    expect(fixture.nativeElement.querySelector('.pf-field-error').textContent).toContain('Name is required');
  });
});

const RULE_DEFINITION: FormDefinition = {
  id: 'rule-form',
  fields: [
    { key: 'country', fieldType: 'text', label: 'Country' },
    { key: 'state', fieldType: 'text', label: 'State', errorMessages: { required: 'State is required for US addresses.' } },
    { key: 'firstName', fieldType: 'text', label: 'First name' },
    { key: 'lastName', fieldType: 'text', label: 'Last name' },
    { key: 'fullName', fieldType: 'text', label: 'Full name' },
  ],
};

const STATE_RULES: FieldRule[] = [
  { targetKey: 'state', dependsOn: ['country'], effect: 'visible', evaluate: (v) => v['country'] === 'US' },
  { targetKey: 'state', dependsOn: ['country'], effect: 'required', evaluate: (v) => v['country'] === 'US' },
];

const FULL_NAME_REACTION: FieldValueReaction = {
  targetKey: 'fullName',
  dependsOn: ['firstName', 'lastName'],
  computeValue: (v) => [v['firstName'], v['lastName']].filter(Boolean).join(' '),
};

@Component({
  imports: [DynamicFormComponent],
  template: `<pf-dynamic-form [definition]="definition" [form]="form" [rules]="rules" [valueReactions]="reactions" />`,
})
class RuleHostComponent {
  readonly definition = RULE_DEFINITION;
  readonly form = buildFormGroup(RULE_DEFINITION);
  readonly rules = STATE_RULES;
  readonly reactions = [FULL_NAME_REACTION];
}

describe('DynamicFormComponent with rules and value reactions', () => {
  let fixture: ComponentFixture<RuleHostComponent>;
  let host: RuleHostComponent;

  beforeEach(async () => {
    await TestBed.configureTestingModule({ imports: [RuleHostComponent], providers: [provideDefaultFieldRegistrations()] }).compileComponents();
    fixture = TestBed.createComponent(RuleHostComponent);
    host = fixture.componentInstance;
    fixture.detectChanges();
  });

  function fieldCount(): number {
    return fixture.nativeElement.querySelectorAll('.pf-dynamic-form-grid__cell').length;
  }

  it('hides a field whose visibility rule evaluates false, without rendering it at all', () => {
    expect(fieldCount()).toBe(4); // country, firstName, lastName, fullName -- state starts hidden (country is empty)
  });

  it('shows a previously-hidden field once its dependency makes it visible, and disables it again (without losing its value) once hidden again', () => {
    host.form.get('state')?.setValue('TX'); // set while hidden -- must be retained, not silently dropped
    host.form.get('country')?.setValue('US');
    fixture.detectChanges();

    expect(fieldCount()).toBe(5);
    expect(host.form.get('state')?.disabled).toBe(false);

    host.form.get('country')?.setValue('CA');
    fixture.detectChanges();

    expect(fieldCount()).toBe(4);
    expect(host.form.get('state')?.disabled).toBe(true);
    expect(host.form.get('state')?.value).toBe('TX'); // retained even though hidden+disabled again
  });

  it("a hidden field's required validator never blocks the group's overall validity", () => {
    host.form.get('country')?.setValue('CA'); // state stays hidden; if it were still required+enabled this would be invalid
    expect(host.form.valid).toBe(true);
  });

  it('recomputes fullName from firstName/lastName via the value reaction, without marking it dirty (a system write, not a user edit)', () => {
    host.form.get('firstName')?.setValue('Ada');
    host.form.get('lastName')?.setValue('Lovelace');

    expect(host.form.get('fullName')?.value).toBe('Ada Lovelace');
    expect(host.form.get('fullName')?.dirty).toBe(false);
  });
});
