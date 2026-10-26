import { type EnvironmentProviders, inject, makeEnvironmentProviders, provideEnvironmentInitializer } from '@angular/core';
import type { FieldDefinition } from '../../../contracts/configuration';
import { AutocompleteFieldComponent } from '../../../fields/autocomplete-field';
import { CheckboxFieldComponent } from '../../../fields/checkbox-field';
import { DateFieldComponent } from '../../../fields/date-field';
import { MultiSelectFieldComponent } from '../../../fields/multi-select-field';
import { NumberFieldComponent } from '../../../fields/number-field';
import { SelectFieldComponent } from '../../../fields/select-field';
import { TextFieldComponent } from '../../../fields/text-field';
import { TextareaFieldComponent } from '../../../fields/textarea-field';
import { FieldRegistryService } from './field-registry.service';

function toCommonInputs(definition: FieldDefinition): Record<string, unknown> {
  return {
    label: definition.label ?? '',
    required: definition.required ?? false,
    placeholder: definition.placeholder ?? '',
    ...definition.props,
  };
}

/**
 * The imperative form of the registration -- call directly (typically `registerDefaultFields(inject(FieldRegistryService))`
 * from a lazily-loaded consumer's own constructor) when you want this library's fields' own
 * import, and that of the PrimeNG modules they pull in, to land in THAT consumer's lazy chunk
 * rather than in whatever eagerly-loaded place calls `provideDefaultFieldRegistrations()` below.
 * Idempotent -- re-registering the same type keys from more than one lazy consumer is harmless.
 */
export function registerDefaultFields(registry: FieldRegistryService): void {
  registry.register('text', { component: TextFieldComponent, toInputs: toCommonInputs });
  registry.register('autocomplete', { component: AutocompleteFieldComponent, toInputs: toCommonInputs });
  registry.register('multi-select', { component: MultiSelectFieldComponent, toInputs: toCommonInputs });
  registry.register('select', { component: SelectFieldComponent, toInputs: toCommonInputs });
  registry.register('number', { component: NumberFieldComponent, toInputs: toCommonInputs });
  registry.register('textarea', { component: TextareaFieldComponent, toInputs: toCommonInputs });
  registry.register('checkbox', { component: CheckboxFieldComponent, toInputs: toCommonInputs });
  registry.register('date', { component: DateFieldComponent, toInputs: toCommonInputs });
}

/**
 * Registers this library's own fields under their canonical type keys ('text', 'autocomplete',
 * 'multi-select', 'select', 'number', 'textarea', 'checkbox', 'date') from an EAGERLY-loaded
 * injection context (e.g. root `ApplicationConfig.providers`) -- an application registers
 * additional types, or overrides these, the same way:
 * `inject(FieldRegistryService).register(...)`, typically from its own `provideEnvironmentInitializer`.
 * A consumer that's itself lazy-loaded (a routed page, say) should prefer calling
 * `registerDefaultFields()` directly from its own constructor instead, so this library's fields
 * land in that consumer's own lazy chunk rather than in main.
 */
export function provideDefaultFieldRegistrations(): EnvironmentProviders {
  return makeEnvironmentProviders([provideEnvironmentInitializer(() => registerDefaultFields(inject(FieldRegistryService)))]);
}
