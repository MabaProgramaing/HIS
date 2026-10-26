import { ChangeDetectionStrategy, Component, forwardRef } from '@angular/core';
import { ComponentFixture, TestBed } from '@angular/core/testing';
import { FormControl } from '@angular/forms';
import { NG_VALUE_ACCESSOR, type ControlValueAccessor } from '@angular/forms';
import type { FieldDefinition } from '../../../contracts/configuration';
import type { FieldRegistryEntry } from '../../../contracts/registry';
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
