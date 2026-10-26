import { ChangeDetectionStrategy, Component, type ComponentRef, DestroyRef, type Type, ViewContainerRef, effect, inject, input, reflectComponentType, viewChild } from '@angular/core';
import type { ControlValueAccessor, FormControl } from '@angular/forms';
import type { Subscription } from 'rxjs';
import type { FieldDefinition } from '../../../contracts/configuration';
import type { FieldRegistryEntry } from '../../../contracts/registry';
import { resolveFieldErrorMessage } from '../../validation/error-mapping';

const declaredInputCache = new WeakMap<Type<unknown>, ReadonlySet<string>>();

/**
 * Not every registered field declares every input `toInputs()`/`errorMessage` might try to set --
 * `errorMessage` is this library's own `field-core` convention (`BaseFieldComponent`), and
 * `placeholder` is each field's OWN optional extra (e.g. `CheckboxFieldComponent` has neither a
 * meaningful placeholder nor that input at all). `ComponentRef.setInput()` THROWS (`NG0303`) for
 * any key the target component doesn't declare, so EVERY key from EITHER source must be checked
 * here first -- a third-party field, or one of this library's own fields missing an optional
 * input, must never crash the engine just for lacking a convention it never needed.
 */
function declaredInputs(componentType: Type<unknown>): ReadonlySet<string> {
  const cached = declaredInputCache.get(componentType);

  if (cached !== undefined) {
    return cached;
  }

  const inputs = new Set(reflectComponentType(componentType)?.inputs.map((metadata) => metadata.propName) ?? []);
  declaredInputCache.set(componentType, inputs);
  return inputs;
}

/**
 * Creates ONE field's resolved component imperatively (`ViewContainerRef.createComponent`)
 * instead of through `*ngComponentOutlet`'s own `inputs` binding, specifically so this host can
 * bridge the created component's `ControlValueAccessor` to the engine's `FormControl` by hand.
 * `ngComponentOutletInputs` only sets `@Input()`s -- it does not also attach Angular's
 * `[formControl]` directive machinery to a dynamically-created component, so without this bridge a
 * dynamically-rendered field would render but never read from or write back to the form.
 */
@Component({
  selector: 'pf-dynamic-field-host',
  changeDetection: ChangeDetectionStrategy.OnPush,
  template: `<ng-container #anchor />`,
})
export class DynamicFieldHostComponent {
  private readonly anchor = viewChild.required('anchor', { read: ViewContainerRef });
  private readonly destroyRef = inject(DestroyRef);

  readonly entry = input.required<FieldRegistryEntry>();
  readonly definition = input.required<FieldDefinition>();
  readonly control = input.required<FormControl>();

  private componentRef: ComponentRef<ControlValueAccessor> | null = null;
  private boundControl: FormControl | null = null;
  private subscriptions: Subscription[] = [];

  constructor() {
    effect(() => this.render(this.entry(), this.definition(), this.control()));
    this.destroyRef.onDestroy(() => {
      this.unsubscribeAll();
      this.componentRef?.destroy();
    });
  }

  private render(entry: FieldRegistryEntry, definition: FieldDefinition, control: FormControl): void {
    if (!this.componentRef || this.componentRef.componentType !== entry.component) {
      this.componentRef?.destroy();
      this.componentRef = this.anchor().createComponent(entry.component as Type<ControlValueAccessor>);
      this.wireControlValueAccessor(this.componentRef, control, definition);
    } else if (this.boundControl !== control) {
      this.wireControlValueAccessor(this.componentRef, control, definition);
    }

    const supported = declaredInputs(entry.component);

    for (const [key, value] of Object.entries(entry.toInputs(definition))) {
      if (supported.has(key)) {
        this.componentRef.setInput(key, value);
      }
    }

    this.syncErrorMessage(this.componentRef, control, definition);
  }

  private wireControlValueAccessor(componentRef: ComponentRef<ControlValueAccessor>, control: FormControl, definition: FieldDefinition): void {
    this.unsubscribeAll();
    this.boundControl = control;

    const accessor = componentRef.instance;

    accessor.writeValue(control.value);
    accessor.registerOnChange((value: unknown) => {
      // Order matters: markAsDirty() before setValue() so dirty is already true by the time
      // setValue's own valueChanges fires (what FormInstanceState's dirty signal listens to).
      control.markAsDirty();
      control.setValue(value);
    });
    accessor.registerOnTouched(() => {
      control.markAsTouched();
      this.syncErrorMessage(componentRef, control, definition);
    });
    accessor.setDisabledState?.(control.disabled);

    this.subscriptions.push(
      control.valueChanges.subscribe((value) => {
        accessor.writeValue(value);
        this.syncErrorMessage(componentRef, control, definition);
      }),
      control.statusChanges.subscribe(() => {
        accessor.setDisabledState?.(control.disabled);
        this.syncErrorMessage(componentRef, control, definition);
      }),
      // `markAsTouched()`/`markAllAsTouched()` called from OUTSIDE this field (e.g.
      // `isFormSubmittable`'s "mark everything touched on a submit attempt") emits neither
      // `valueChanges` nor `statusChanges` -- only `control.events` (a `TouchedChangeEvent`).
      // Without this, a field that was never individually blurred shows no error on first submit.
      control.events.subscribe(() => this.syncErrorMessage(componentRef, control, definition)),
    );
  }

  private syncErrorMessage(componentRef: ComponentRef<ControlValueAccessor>, control: FormControl, definition: FieldDefinition): void {
    if (declaredInputs(componentRef.componentType).has('errorMessage')) {
      componentRef.setInput('errorMessage', resolveFieldErrorMessage(control, definition));
    }
  }

  private unsubscribeAll(): void {
    this.subscriptions.forEach((subscription) => subscription.unsubscribe());
    this.subscriptions = [];
  }
}
