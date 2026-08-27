import nx from '@nx/eslint-plugin';
import baseConfig from '../eslint.config.mjs';

export default [
  ...nx.configs['flat/angular'],
  ...nx.configs['flat/angular-template'],
  ...baseConfig,
  {
    files: ['**/*.ts'],
    rules: {
      '@angular-eslint/directive-selector': [
        'error',
        {
          type: 'attribute',
          prefix: 'hisBilling',
          style: 'camelCase',
        },
      ],
      '@angular-eslint/component-selector': [
        'error',
        {
          type: 'element',
          prefix: 'his-billing',
          style: 'kebab-case',
        },
      ],
    },
  },
  {
    files: ['**/*.html'],
    rules: {
      // Billing forms wrap their control inside the label element; teach the rule the PrimeNG
      // components used here so wrapped custom controls count as associated.
      '@angular-eslint/template/label-has-associated-control': [
        'error',
        {
          controlComponents: ['p-select', 'p-checkbox', 'p-inputnumber', 'p-autocomplete', 'p-datepicker', 'p-textarea'],
        },
      ],
    },
  },
];
