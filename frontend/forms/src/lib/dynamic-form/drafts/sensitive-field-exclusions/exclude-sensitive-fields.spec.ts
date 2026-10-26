import type { ArrayFieldDefinition } from '../../../contracts/collection';
import type { FormDefinition } from '../../../contracts/configuration';
import { excludeSensitiveFields } from './exclude-sensitive-fields';

describe('excludeSensitiveFields', () => {
  it('strips a field marked sensitive, keeps the rest', () => {
    const definition: FormDefinition = {
      id: 'account',
      fields: [
        { key: 'username', fieldType: 'text' },
        { key: 'password', fieldType: 'text', sensitive: true },
      ],
    };

    const result = excludeSensitiveFields({ username: 'alice', password: 'secret' }, definition);

    expect(result).toEqual({ username: 'alice' });
  });

  it('recurses into array-field rows, stripping a sensitive field inside each one', () => {
    const definition: FormDefinition = {
      id: 'team',
      fields: [
        {
          kind: 'array',
          key: 'members',
          itemDefinition: {
            id: 'member',
            fields: [
              { key: 'name', fieldType: 'text' },
              { key: 'ssn', fieldType: 'text', sensitive: true },
            ],
          },
        } as ArrayFieldDefinition,
      ],
    };

    const result = excludeSensitiveFields({ members: [{ name: 'Alice', ssn: '123' }, { name: 'Bob', ssn: '456' }] }, definition);

    expect(result).toEqual({ members: [{ name: 'Alice' }, { name: 'Bob' }] });
  });

  it('leaves the value untouched when nothing is sensitive', () => {
    const definition: FormDefinition = { id: 'contact', fields: [{ key: 'name', fieldType: 'text' }] };
    expect(excludeSensitiveFields({ name: 'Alice' }, definition)).toEqual({ name: 'Alice' });
  });
});
