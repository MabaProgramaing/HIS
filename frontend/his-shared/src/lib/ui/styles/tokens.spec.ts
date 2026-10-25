import { readFileSync } from 'node:fs';
import { join } from 'node:path';

/**
 * Every text/background pairing the tokens promise, in both themes, at WCAG AA's 4.5:1 or better
 * (HIS-070). The spec reads tokens.scss itself, so a hex changed by hand is measured on the next
 * test run rather than on a ward monitor -- and the same list is what the dark palette is held to,
 * so "dark mode" cannot mean "the light colours on a dark background".
 */
const TOKENS_PATH = join(__dirname, 'tokens.scss');

/** [foreground, background]: pairs that render as text on that surface somewhere in the apps. */
const TEXT_PAIRS: readonly [string, string][] = [
  ['gl-color-text', 'gl-color-bg'],
  ['gl-color-text', 'gl-color-canvas'],
  ['gl-color-text', 'gl-color-surface'],
  ['gl-color-text', 'gl-color-surface-hover'],
  ['gl-color-text-muted', 'gl-color-bg'],
  ['gl-color-text-muted', 'gl-color-canvas'],
  ['gl-color-text-muted', 'gl-color-surface'],
  ['gl-color-text-muted', 'gl-color-surface-hover'],
  ['gl-color-text-subtle', 'gl-color-bg'],
  ['gl-color-text-subtle', 'gl-color-canvas'],
  ['gl-color-text-subtle', 'gl-color-surface'],
  ['gl-color-text-subtle', 'gl-color-surface-hover'],
  // The brand teal as link and label text, and on its own tints.
  ['gl-color-primary', 'gl-color-bg'],
  ['gl-color-primary', 'gl-color-surface'],
  ['gl-color-primary', 'gl-color-primary-light'],
  ['gl-color-primary', 'gl-color-primary-lighter'],
  ['gl-color-text-on-primary', 'gl-color-primary'],
  ['gl-color-text-on-primary', 'gl-color-primary-hover'],
  ['gl-color-text-on-primary', 'gl-color-primary-active'],
  // Status colours as plain text (validation, required markers, KPI deltas) and on their tints.
  ['gl-color-danger', 'gl-color-bg'],
  ['gl-color-warning', 'gl-color-bg'],
  ['gl-color-success', 'gl-color-bg'],
  ['gl-color-info', 'gl-color-bg'],
  ['gl-color-danger', 'gl-color-danger-light'],
  ['gl-color-warning', 'gl-color-warning-light'],
  ['gl-color-success', 'gl-color-success-light'],
  ['gl-color-info', 'gl-color-info-light'],
  // Status triads: chip text on chip tint.
  ['gl-color-success-fg', 'gl-color-success-bg'],
  ['gl-color-warning-fg', 'gl-color-warning-bg'],
  ['gl-color-danger-fg', 'gl-color-danger-bg'],
  ['gl-color-info-fg', 'gl-color-info-bg'],
  ['gl-color-neutral-fg', 'gl-color-neutral-bg'],
  // The fixed sidebar chrome.
  ['gl-color-chrome-text', 'gl-color-chrome-bg'],
  ['gl-color-chrome-text', 'gl-color-chrome-active'],
  ['gl-color-chrome-text', 'gl-color-chrome-hover'],
  ['gl-color-chrome-text-muted', 'gl-color-chrome-bg'],
];

const MINIMUM_RATIO = 4.5;

describe('design tokens: contrast', () => {
  const source = readFileSync(TOKENS_PATH, 'utf8');
  const light = readHexTokens(blockOf(source, /:root\s*\{([\s\S]*?)\n\}/));
  const dark = { ...light, ...readHexTokens(blockOf(source, /\[data-theme='dark'\]\s*\{([\s\S]*?)\n\}/)) };

  it('names every colour the pairs refer to, in both themes', () => {
    const missing = TEXT_PAIRS.flatMap(([fg, bg]) => [fg, bg]).filter((name) => !(name in light));
    expect(missing).toEqual([]);
  });

  it.each([
    ['light', light],
    ['dark', dark],
  ])('keeps every text pairing at 4.5:1 or better in the %s theme', (_theme, tokens) => {
    const failing = TEXT_PAIRS.map(([fg, bg]) => ({ fg, bg, ratio: contrastRatio(tokens[fg], tokens[bg]) }))
      .filter((pair) => pair.ratio < MINIMUM_RATIO)
      .map((pair) => `${pair.fg} on ${pair.bg}: ${pair.ratio.toFixed(2)}`);
    expect(failing).toEqual([]);
  });

  it('gives dark mode its own primary, so the brand teal is not read against a near-black surface', () => {
    expect(dark['gl-color-primary']).not.toBe(light['gl-color-primary']);
    expect(dark['gl-color-text-on-primary']).not.toBe(light['gl-color-text-on-primary']);
  });

  it('declares the density and print tokens the apps rely on', () => {
    for (const name of [
      'gl-table-cell-padding-y',
      'gl-card-padding',
      'gl-control-padding-y',
      'gl-stack-gap',
      'gl-section-gap',
      'gl-page-gap',
      'gl-print-ink',
      'gl-print-paper',
    ]) {
      expect(source).toContain(`--${name}:`);
    }
  });

  /**
   * A density token that is declared in `:root` but forgotten in the compact block silently stops
   * responding to the toggle -- which is exactly how card padding, page rhythm and tab panels came
   * to ignore density for as long as they did. Every token the toggle is supposed to move is listed
   * here, and the compact block has to name all of them.
   */
  it('overrides every density token in the compact block', () => {
    const compact = blockOf(source, /\[data-density='compact'\]\s*\{([\s\S]*?)\n\}/);
    const missing = [
      'gl-table-cell-padding-y',
      'gl-table-cell-padding-x',
      'gl-table-font-size',
      'gl-card-padding',
      'gl-control-padding-y',
      'gl-stack-gap',
      'gl-section-gap',
      'gl-page-gap',
      'gl-field-height',
      'gl-field-label-gap',
    ].filter((name) => !compact.includes(`--${name}:`));
    expect(missing).toEqual([]);
  });
});

function blockOf(source: string, pattern: RegExp): string {
  const match = source.match(pattern);
  if (!match) throw new Error(`tokens.scss has no block matching ${pattern}`);
  return match[1];
}

function readHexTokens(block: string): Record<string, string> {
  const tokens: Record<string, string> = {};
  for (const [, name, hex] of block.matchAll(/--([a-z0-9-]+):\s*(#[0-9a-fA-F]{6})\s*;/g)) {
    tokens[name] = hex.toLowerCase();
  }
  return tokens;
}

/** WCAG 2.x relative luminance of a 6-digit hex colour. */
function luminance(hex: string): number {
  const channel = (index: number) => {
    const value = parseInt(hex.slice(index, index + 2), 16) / 255;
    return value <= 0.03928 ? value / 12.92 : ((value + 0.055) / 1.055) ** 2.4;
  };
  return 0.2126 * channel(1) + 0.7152 * channel(3) + 0.0722 * channel(5);
}

function contrastRatio(a: string, b: string): number {
  const [lighter, darker] = [luminance(a), luminance(b)].sort((x, y) => y - x);
  return (lighter + 0.05) / (darker + 0.05);
}
