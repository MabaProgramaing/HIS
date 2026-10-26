import { type EnvironmentProviders, inject, makeEnvironmentProviders, provideEnvironmentInitializer } from '@angular/core';
import type { FieldDefinition } from '../../../contracts/configuration';
import { AutocompleteFieldComponent } from '../../../fields/autocomplete-field';
import { TextFieldComponent } from '../../../fields/text-field';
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
 * Registers this library's own Phase 1 fields under their canonical type keys ('text',
 * 'autocomplete') -- an application registers additional types, or overrides these, the same way:
 * `inject(FieldRegistryService).register(...)`, typically from its own `provideEnvironmentInitializer`.
 */
export function provideDefaultFieldRegistrations(): EnvironmentProviders {
  return makeEnvironmentProviders([
    provideEnvironmentInitializer(() => {
      const registry = inject(FieldRegistryService);

      registry.register('text', { component: TextFieldComponent, toInputs: toCommonInputs });
      registry.register('autocomplete', { component: AutocompleteFieldComponent, toInputs: toCommonInputs });
    }),
  ]);
}
