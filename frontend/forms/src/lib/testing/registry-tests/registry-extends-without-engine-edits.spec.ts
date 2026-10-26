import { ChangeDetectionStrategy, Component, forwardRef, input } from '@angular/core';
import { ComponentFixture, TestBed } from '@angular/core/testing';
import { NG_VALUE_ACCESSOR, type ControlValueAccessor } from '@angular/forms';
import type { FormDefinition } from '../../contracts/configuration';
import { buildFormGroup } from '../../dynamic-form/engine/control-tree-factory';
import { DynamicFormComponent } from '../../dynamic-form/engine/orchestration';
import { FieldRegistryService } from '../../dynamic-form/registries/field-registry';

/** A brand-new field type, defined entirely OUTSIDE this library -- exactly what an application's own feature module would write. */
@Component({
  selector: 'pf-test-rating-field',
  changeDetection: ChangeDetectionStrategy.OnPush,
  template: `<input type="number" [attr.data-testid]="'rating'" [value]="value" (input)="onInput($event)" />`,
  providers: [{ provide: NG_VALUE_ACCESSOR, useExisting: forwardRef(() => RatingFieldComponent), multi: true }],
})
class RatingFieldComponent implements ControlValueAccessor {
  readonly label = input<string>('');
  protected value: number | null = null;
  // eslint-disable-next-line @typescript-eslint/no-empty-function
  private onChange: (value: number) => void = () => {};

  writeValue(value: number): void {
    this.value = value;
  }

  registerOnChange(fn: (value: number) => void): void {
    this.onChange = fn;
  }

  // eslint-disable-next-line @typescript-eslint/no-empty-function
  registerOnTouched(): void {}

  protected onInput(event: Event): void {
    const value = Number((event.target as HTMLInputElement).value);
    this.value = value;
    this.onChange(value);
  }
}

const DEFINITION: FormDefinition = { id: 'review', fields: [{ key: 'stars', fieldType: 'rating', label: 'Rating' }] };

/**
 * Architecture: "Registry extension does not require engine modification" -- the Phase 6 gate.
 * `RatingFieldComponent` is unknown to this library; `DynamicFormComponent`'s own source is never
 * touched. Registering it is the ENTIRE integration step.
 */
describe('FieldRegistryService allows extending with a brand-new field type', () => {
  @Component({
    imports: [DynamicFormComponent],
    template: `<pf-dynamic-form [definition]="definition" [form]="form" />`,
  })
  class HostComponent {
    readonly definition = DEFINITION;
    readonly form = buildFormGroup(DEFINITION);
  }

  let fixture: ComponentFixture<HostComponent>;

  beforeEach(async () => {
    await TestBed.configureTestingModule({ imports: [HostComponent] }).compileComponents();

    TestBed.inject(FieldRegistryService).register('rating', {
      component: RatingFieldComponent,
      toInputs: (definition) => ({ label: definition.label ?? '' }),
    });

    fixture = TestBed.createComponent(HostComponent);
    fixture.detectChanges();
  });

  it('renders the custom field and bridges its value to the FormGroup', () => {
    const input = fixture.nativeElement.querySelector('[data-testid="rating"]') as HTMLInputElement;
    expect(input).not.toBeNull();

    input.value = '5';
    input.dispatchEvent(new Event('input'));

    expect(fixture.componentInstance.form.get('stars')?.value).toBe(5);
  });
});
