import { TestBed } from '@angular/core/testing';
import { TextFieldComponent } from '../../../fields/text-field';
import { FieldRegistryService } from './field-registry.service';

describe('FieldRegistryService', () => {
  let registry: FieldRegistryService;

  beforeEach(() => {
    registry = TestBed.inject(FieldRegistryService);
  });

  it('resolves an entry after it is registered', () => {
    const toInputs = () => ({ label: 'x' });
    registry.register('text', { component: TextFieldComponent, toInputs });

    expect(registry.has('text')).toBe(true);
    expect(registry.resolve('text')).toEqual({ component: TextFieldComponent, toInputs });
  });

  it('throws a clear error for an unregistered field type', () => {
    expect(() => registry.resolve('does-not-exist')).toThrow(/No field registered for type "does-not-exist"/);
  });

  it('reports false for an unregistered type without throwing', () => {
    expect(registry.has('still-missing')).toBe(false);
  });
});
