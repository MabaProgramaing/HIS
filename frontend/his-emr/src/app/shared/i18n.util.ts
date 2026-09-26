import { TranslateService } from '@ngx-translate/core';

/**
 * Key derivation for labels that live in code (nav items, chart tab definitions): the English
 * label stays the source of truth in the definition, the catalog carries the translation under a
 * deterministic slug, and a missing entry falls back to the English label rather than leaking a
 * raw key onto the screen. The slug rule mirrors the catalog generator's.
 */
export function labelKey(prefix: string, label: string): string {
  // Word case must match the Python generator's str.capitalize(): first letter upper, REST
  // lower — otherwise an all-caps word like "UTC" derives a different key than the catalog's.
  const [first, ...rest] = label.match(/[A-Za-z0-9]+/g) ?? [];
  const slug = first === undefined ? 'txt' : first.toLowerCase() + rest.map((w) => w[0].toUpperCase() + w.slice(1).toLowerCase()).join('');
  return `${prefix}.${slug.slice(0, 44)}`;
}

export function translateLabel(translate: TranslateService, prefix: string, label: string): string {
  const key = labelKey(prefix, label);
  const value = translate.instant(key);
  return value === key ? label : value;
}
