import { Pipe, PipeTransform, inject } from '@angular/core';
import { TranslateService } from '@ngx-translate/core';
import { humanizeStatus } from './clinical-status';

/**
 * The display label for a raw API enum value ("NotGiven", "InTheatre", "Inpatient"), in the current
 * language. One flat vocabulary, `emr.enum.<Value>`, built from the backend enums: the same word reads
 * the same everywhere, whichever enum it came from. A value with no entry falls back to the humanised
 * English ("NotGiven" -> "Not Given") in the status badge and to the raw value in the pipe, so a new enum
 * member degrades to today's behaviour, never to a raw translation key.
 */
export function enumLabel(
  translate: TranslateService,
  value: string | null | undefined,
  fallback: (value: string) => string = humanizeStatus,
): string {
  if (!value) {
    return '—';
  }

  const key = `emr.enum.${value}`;
  const label = translate.instant(key);
  return label && label !== key ? label : fallback(value);
}

/** `{{ encounter.encounterType | emrEnum }}` -- {@link enumLabel} in a template; re-renders on a language switch. */
// Impure like ngx-translate's own pipe so it follows a language switch; the lookup is a map read.
@Pipe({ name: 'emrEnum', pure: false })
export class EmrEnumPipe implements PipeTransform {
  private readonly translate = inject(TranslateService);

  // Unknown values pass through unchanged: a template may hand this a field that is usually an enum but
  // can carry free text, and that text must not be re-spaced.
  transform(value: string | null | undefined): string {
    return enumLabel(this.translate, value, (raw) => raw);
  }
}
