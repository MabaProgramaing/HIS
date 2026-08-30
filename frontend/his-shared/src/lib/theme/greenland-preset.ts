import { definePreset } from '@primeuix/themes';
import Aura from '@primeuix/themes/aura';

/**
 * PrimeNG's Aura preset with its primary palette replaced by GreenLand's actual brand teal (the
 * same Tailwind teal scale --gl-color-primary/-hover already come from) -- so every PrimeNG
 * component matches the hand-rolled gl-* components it's replacing instead of PrimeNG's default
 * blue.
 */
export const GreenLandPreset = definePreset(Aura, {
  semantic: {
    primary: {
      50: '#f0fdfa',
      100: '#ccfbf1',
      200: '#99f6e4',
      300: '#5eead4',
      400: '#2dd4bf',
      500: '#14b8a6',
      600: '#0d9488',
      700: '#0f766e',
      800: '#115e59',
      900: '#134e4a',
      950: '#042f2e',
    },
  },
});
