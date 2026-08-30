import { definePreset } from '@primeuix/themes';
import Aura from '@primeuix/themes/aura';

/**
 * PrimeNG's Aura preset with its primary palette replaced by GreenLand's actual brand teal (the
 * same Tailwind teal scale --gl-color-primary/-hover already come from) -- so every PrimeNG
 * component matches the hand-rolled gl-* components it's replacing instead of PrimeNG's default
 * blue. Also carries a handful of component-level refinements (rounding, shadows, tab/dialog
 * chrome) applied once here so every screen using p-tabs/p-dialog/p-button/p-table picks them up
 * automatically, instead of each page re-styling PrimeNG defaults on its own.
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
    borderRadius: {
      none: '0',
      xs: '0.25rem',
      sm: '0.375rem',
      md: '0.5rem',
      lg: '0.75rem',
      xl: '1rem',
    },
  },
  components: {
    button: {
      root: {
        borderRadius: '0.5rem',
        paddingX: '1rem',
        paddingY: '0.55rem',
        raisedShadow: '0 2px 4px rgb(15 40 37 / 0.08), 0 1px 2px rgb(15 40 37 / 0.06)',
      },
    },
    tabs: {
      tablist: {
        borderWidth: '0 0 1px 0',
      },
      tab: {
        padding: '0.85rem 1.25rem',
        fontWeight: '600',
      },
      activeBar: {
        height: '2.5px',
      },
    },
    dialog: {
      root: {
        borderRadius: '1rem',
        shadow: '0 8px 16px rgb(15 40 37 / 0.06), 0 24px 48px rgb(15 40 37 / 0.18)',
      },
      header: {
        padding: '1.25rem 1.5rem',
      },
      content: {
        padding: '0 1.5rem 1.5rem',
      },
      footer: {
        padding: '1rem 1.5rem 1.5rem',
      },
    },
    datatable: {
      headerCell: {
        padding: '0.75rem 1rem',
      },
      bodyCell: {
        padding: '0.7rem 1rem',
      },
    },
    tag: {
      root: {
        borderRadius: '999px',
        fontWeight: '600',
      },
    },
    inputtext: {
      root: {
        borderRadius: '0.5rem',
        paddingX: '0.75rem',
        paddingY: '0.55rem',
      },
    },
    select: {
      root: {
        borderRadius: '0.5rem',
      },
    },
  },
});
