import { ChangeDetectionStrategy, Component, type ComponentRef, DestroyRef, type Type, ViewContainerRef, effect, inject, input, viewChild } from '@angular/core';
import type { ControlValueAccessor, FormControl } from '@angular/forms';
import type { Subscription } from 'rxjs';
import type { FieldDefinition } from '../../../contracts/configuration';
import type { FieldRegistryEntry } from '../../../contracts/registry';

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
      this.wireControlValueAccessor(this.componentRef.instance, control);
    } else if (this.boundControl !== control) {
      this.wireControlValueAccessor(this.componentRef.instance, control);
    }

    for (const [key, value] of Object.entries(entry.toInputs(definition))) {
      this.componentRef.setInput(key, value);
    }
  }

  private wireControlValueAccessor(accessor: ControlValueAccessor, control: FormControl): void {
    this.unsubscribeAll();
    this.boundControl = control;

    accessor.writeValue(control.value);
    accessor.registerOnChange((value: unknown) => {
      // Order matters: markAsDirty() before setValue() so dirty is already true by the time
      // setValue's own valueChanges fires (what FormInstanceState's dirty signal listens to).
      control.markAsDirty();
      control.setValue(value);
    });
    accessor.registerOnTouched(() => control.markAsTouched());
    accessor.setDisabledState?.(control.disabled);

    this.subscriptions.push(
      control.valueChanges.subscribe((value) => accessor.writeValue(value)),
      control.statusChanges.subscribe(() => accessor.setDisabledState?.(control.disabled)),
    );
  }

  private unsubscribeAll(): void {
    this.subscriptions.forEach((subscription) => subscription.unsubscribe());
    this.subscriptions = [];
  }
}
