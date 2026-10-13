import { definePreset } from '@primeuix/themes';
import Aura from '@primeuix/themes/aura';

/**
 * PrimeNG's Aura preset with its primary palette replaced by the Al-Rahma brand blue (the same
 * scale --gl-color-primary/-accent come from: 400 is the design's sky #76C0EC, 500 the AA-safe
 * primary #2F6F9F that carries white text, see tokens.scss) -- so every PrimeNG
 * component matches the hand-rolled gl-* components it's replacing instead of PrimeNG's default
 * blue. Also carries a handful of component-level refinements (rounding, shadows, tab/dialog
 * chrome) applied once here so every screen using p-tabs/p-dialog/p-button/p-table picks them up
 * automatically, instead of each page re-styling PrimeNG defaults on its own.
 *
 * Dark mode (HIS-070): PrimeNG switches on the same `[data-theme="dark"]` attribute tokens.scss
 * keys on, and each scheme's surface scale is the token palette (bg / surface / border / text) so
 * a p-dialog and a gl-card sit on the same grey. Density: the cell and control paddings below read
 * the density tokens, so `[data-density="compact"]` tightens PrimeNG with everything else.
 */
export const GreenLandPreset = definePreset(Aura, {
  semantic: {
    primary: {
      50: '#f2f9fd',
      100: '#e4f2fb',
      200: '#c4e3f6',
      300: '#9dd0f1',
      400: '#76c0ec',
      500: '#2f6f9f',
      600: '#285f89',
      700: '#214f72',
      800: '#1b405c',
      900: '#153247',
      950: '#0d2030',
    },
    // The Figma field, for every PrimeNG form control at once (inputtext, select, autocomplete,
    // datepicker, multiselect, textarea, inputnumber, password...). Values are the --gl-field-*
    // tokens, so dark mode and compact density come from tokens.scss; height and type size, which
    // Aura has no token for, are in ui/styles/fields.scss.
    formField: {
      paddingX: 'var(--gl-field-padding-x)',
      paddingY: 'var(--gl-control-padding-y)',
      borderRadius: 'var(--gl-field-radius)',
    },
    colorScheme: {
      light: {
        formField: {
          background: 'var(--gl-field-bg)',
          borderColor: 'var(--gl-field-border)',
          hoverBorderColor: 'var(--gl-field-border-hover)',
          color: 'var(--gl-color-text)',
          placeholderColor: 'var(--gl-field-placeholder)',
          floatLabelColor: 'var(--gl-field-placeholder)',
          floatLabelActiveColor: 'var(--gl-field-placeholder)',
          iconColor: 'var(--gl-color-text-muted)',
          shadow: 'none',
        },
        surface: {
          0: '#ffffff',
          50: '#f7f9fc',
          100: '#eef3f9',
          200: '#e3e8ef',
          300: '#cfd6df',
          400: '#8b95a3',
          500: '#636b78',
          600: '#5b6472',
          700: '#3d4757',
          800: '#2a3443',
          900: '#1f2937',
          950: '#111827',
        },
      },
      dark: {
        formField: {
          background: 'var(--gl-field-bg)',
          borderColor: 'var(--gl-field-border)',
          hoverBorderColor: 'var(--gl-field-border-hover)',
          color: 'var(--gl-color-text)',
          placeholderColor: 'var(--gl-field-placeholder)',
          floatLabelColor: 'var(--gl-field-placeholder)',
          floatLabelActiveColor: 'var(--gl-field-placeholder)',
          iconColor: 'var(--gl-color-text-muted)',
          shadow: 'none',
        },
        surface: {
          0: '#ffffff',
          50: '#eef3fa',
          100: '#a8b6cb',
          200: '#93a3bb',
          300: '#2f4468',
          400: '#243552',
          500: '#1c2c47',
          600: '#16233a',
          700: '#16233a',
          800: '#101a2b',
          900: '#101a2b',
          950: '#0b1320',
        },
      },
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
        paddingY: 'var(--gl-control-padding-y)',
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
      // Aura's default is '0.875rem 1.125rem 1.125rem 1.125rem', which nothing in this suite ever
      // overrode -- so every tabbed page in every module carried 18px of horizontal padding that
      // nobody wrote and that no density setting could reach. A tab panel sits inside a page that
      // already owns its own inset, so the inline axis is the page's business and this is zero.
      // The block-start gap is what separates the panel from the tablist's rule, and it reads the
      // density token so compact actually tightens it.
      //
      // Inline padding stays symmetric: PrimeNG preset tokens are physical, not logical, so an
      // asymmetric value here would land on the wrong side in Arabic.
      tabpanel: {
        padding: 'var(--gl-card-padding) 0 0',
      },
      activeBar: {
        height: '2.5px',
      },
    },
    // Likewise unthemed until now: p-card used Aura's flat 1.25rem, which ignored the density mode
    // the shell offers. Reading the token puts it on the same 1.5rem/1rem footing as every custom
    // card drawn through the layout mixin.
    card: {
      body: {
        padding: 'var(--gl-card-padding)',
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
        padding: 'var(--gl-table-cell-padding-y) var(--gl-table-cell-padding-x)',
      },
      bodyCell: {
        padding: 'var(--gl-table-cell-padding-y) var(--gl-table-cell-padding-x)',
      },
    },
    tag: {
      root: {
        borderRadius: '999px',
        fontWeight: '600',
      },
    },
    // inputtext / select take their shape from semantic.formField above, like every other field;
    // a component-level radius here would put the 8px corner back on just these two.
  },
});
