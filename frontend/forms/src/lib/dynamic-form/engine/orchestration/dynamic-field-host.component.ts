import { ChangeDetectionStrategy, Component, type ComponentRef, DestroyRef, type Type, ViewContainerRef, effect, inject, input, reflectComponentType, viewChild } from '@angular/core';
import type { ControlValueAccessor, FormControl } from '@angular/forms';
import type { Subscription } from 'rxjs';
import type { FieldDefinition } from '../../../contracts/configuration';
import type { FieldRegistryEntry } from '../../../contracts/registry';
import { resolveFieldErrorMessage } from '../../validation/error-mapping';

const errorMessageSupportCache = new WeakMap<Type<unknown>, boolean>();

/** `errorMessage` is this library's OWN field-core convention (`BaseFieldComponent`), not part of `ControlValueAccessor` -- a third-party registered field is never required to have it (architecture: registry extension needs no engine changes, and must not need every field-core convention either). */
function supportsErrorMessageInput(componentType: Type<unknown>): boolean {
  const cached = errorMessageSupportCache.get(componentType);

  if (cached !== undefined) {
    return cached;
  }

  const supported = !!reflectComponentType(componentType)?.inputs.some((metadata) => metadata.propName === 'errorMessage');
  errorMessageSupportCache.set(componentType, supported);
  return supported;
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

    for (const [key, value] of Object.entries(entry.toInputs(definition))) {
      this.componentRef.setInput(key, value);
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
    if (supportsErrorMessageInput(componentRef.componentType)) {
      componentRef.setInput('errorMessage', resolveFieldErrorMessage(control, definition));
    }
  }

  private unsubscribeAll(): void {
    this.subscriptions.forEach((subscription) => subscription.unsubscribe());
    this.subscriptions = [];
  }
}
