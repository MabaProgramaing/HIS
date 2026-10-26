import { ChangeDetectionStrategy, Component, forwardRef } from '@angular/core';
import { ComponentFixture, TestBed } from '@angular/core/testing';
import { FormControl, Validators } from '@angular/forms';
import { NG_VALUE_ACCESSOR, type ControlValueAccessor } from '@angular/forms';
import type { FieldDefinition } from '../../../contracts/configuration';
import type { FieldRegistryEntry } from '../../../contracts/registry';
import { CheckboxFieldComponent } from '../../../fields/checkbox-field';
import { TextFieldComponent } from '../../../fields/text-field';
import { DynamicFieldHostComponent } from './dynamic-field-host.component';

/** A minimal, bare-bones CVA field with NO `errorMessage` input -- exactly a third-party field that only implements what `ControlValueAccessor` requires, nothing from this library's own field-core conventions. */
@Component({
  selector: 'pf-test-bare-cva-field',
  changeDetection: ChangeDetectionStrategy.OnPush,
  template: `<input [attr.data-testid]="'bare'" />`,
  providers: [{ provide: NG_VALUE_ACCESSOR, useExisting: forwardRef(() => BareFieldComponent), multi: true }],
})
class BareFieldComponent implements ControlValueAccessor {
  // eslint-disable-next-line @typescript-eslint/no-empty-function
  writeValue(): void {}
  // eslint-disable-next-line @typescript-eslint/no-empty-function
  registerOnChange(): void {}
  // eslint-disable-next-line @typescript-eslint/no-empty-function
  registerOnTouched(): void {}
}

const DEFINITION: FieldDefinition = { key: 'x', fieldType: 'bare', required: true };
const ENTRY: FieldRegistryEntry = { component: BareFieldComponent, toInputs: () => ({}) };

@Component({
  imports: [DynamicFieldHostComponent],
  template: `<pf-dynamic-field-host [entry]="entry" [definition]="definition" [control]="control" />`,
})
class HostComponent {
  readonly entry = ENTRY;
  readonly definition = DEFINITION;
  readonly control = new FormControl(null, () => ({ required: true }));
}

/**
 * Regression test for a real bug: the host used to call `componentRef.setInput('errorMessage', ...)`
 * unconditionally, which THROWS (NG0303) for any registered field that doesn't declare that input
 * -- `errorMessage` is this library's own field-core convention, not part of `ControlValueAccessor`,
 * so a third-party field is never required to have it. Caught by the Phase 6 registry-extension
 * test, not by any earlier phase's own (always field-core-based) fields.
 */
describe('DynamicFieldHostComponent with a field that has no errorMessage input', () => {
  it('renders without throwing for a field lacking the field-core error-display convention', async () => {
    await TestBed.configureTestingModule({ imports: [HostComponent] }).compileComponents();
    const fixture: ComponentFixture<HostComponent> = TestBed.createComponent(HostComponent);

    expect(() => fixture.detectChanges()).not.toThrow();
    expect(fixture.nativeElement.querySelector('[data-testid="bare"]')).not.toBeNull();
  });
});

const TEXT_DEFINITION: FieldDefinition = { key: 'username', fieldType: 'text', label: 'Username', required: true };
const TEXT_ENTRY: FieldRegistryEntry = { component: TextFieldComponent, toInputs: (d) => ({ label: d.label, required: d.required }) };

@Component({
  imports: [DynamicFieldHostComponent],
  template: `<pf-dynamic-field-host [entry]="entry" [definition]="definition" [control]="control" />`,
})
class TouchedHostComponent {
  readonly entry = TEXT_ENTRY;
  readonly definition = TEXT_DEFINITION;
  readonly control = new FormControl('', Validators.required);
}

/**
 * Regression test for a real bug found while wiring the first real consuming page (the admin
 * "create user" form): `isFormSubmittable` calls `form.markAllAsTouched()` on a submit attempt --
 * but `markAsTouched()` emits neither `valueChanges` nor `statusChanges`, only a `TouchedChangeEvent`
 * on `control.events`. A field that was never individually blurred showed NO error on the very
 * first "Create" click against an empty required field, even though the form was correctly
 * invalid and submission was correctly blocked -- the UI just never said why.
 */
describe('DynamicFieldHostComponent reacts to an externally-triggered markAllAsTouched()', () => {
  it('shows the field error after the control is touched from OUTSIDE the field itself', () => {
    TestBed.configureTestingModule({ imports: [TouchedHostComponent] });
    const fixture: ComponentFixture<TouchedHostComponent> = TestBed.createComponent(TouchedHostComponent);
    fixture.detectChanges();

    expect(fixture.nativeElement.querySelector('.pf-field-error')).toBeNull();

    fixture.componentInstance.control.markAllAsTouched();
    fixture.detectChanges();

    const error = fixture.nativeElement.querySelector('.pf-field-error') as HTMLElement;
    expect(error).not.toBeNull();
    expect(error.textContent).toBe('Username is required.');
  });
});

const CHECKBOX_DEFINITION: FieldDefinition = { key: 'isCompound', fieldType: 'checkbox', label: 'Compound', props: { placeholder: 'ignored' } };
const CHECKBOX_ENTRY: FieldRegistryEntry = {
  component: CheckboxFieldComponent,
  toInputs: (d) => ({ label: d.label ?? '', required: d.required ?? false, placeholder: '', ...d.props }),
};

@Component({
  imports: [DynamicFieldHostComponent],
  template: `<pf-dynamic-field-host [entry]="entry" [definition]="definition" [control]="control" />`,
})
class CheckboxHostComponent {
  readonly entry = CHECKBOX_ENTRY;
  readonly definition = CHECKBOX_DEFINITION;
  readonly control = new FormControl(false);
}

/**
 * Regression test for a real bug found live in a browser while converting the first his-billing
 * screen: `toCommonInputs()` (the default registrations' `toInputs`) always includes `placeholder`
 * -- correct for most fields, but `CheckboxFieldComponent` has no `placeholder` input at all (a
 * checkbox has nothing to put a placeholder in). The host used to call `componentRef.setInput(key, ...)`
 * for EVERY key `toInputs()` returned with no check, which THREW (`NG0303`) the instant a checkbox
 * field was rendered on a real page, breaking the whole form. The `errorMessage`-only guard from an
 * earlier fix didn't cover this because the crashing key here is `placeholder`, not `errorMessage` --
 * the fix had to generalize to check EVERY key, not special-case one.
 */
describe('DynamicFieldHostComponent with a field missing one of toInputs()\' common keys', () => {
  it('renders without throwing when toInputs() returns a key (placeholder) the field does not declare', () => {
    TestBed.configureTestingModule({ imports: [CheckboxHostComponent] });
    const fixture: ComponentFixture<CheckboxHostComponent> = TestBed.createComponent(CheckboxHostComponent);

    expect(() => fixture.detectChanges()).not.toThrow();
    expect(fixture.nativeElement.querySelector('p-checkbox')).not.toBeNull();
  });
});
