import { Pipe, PipeTransform, inject } from '@angular/core';
import { TranslateService } from '@ngx-translate/core';
import { enumLabel } from '../shared/enum-label';
import { ClinicalTimelineEvent } from './timeline.models';

interface SummaryParams {
  text?: Record<string, string | null>;
  enum?: Record<string, string | null>;
}

/**
 * A timeline entry in the reader's language. The server stores the English summary plus a message key and
 * typed parameters: `text` values (names, free text) are shown as written, `enum` values (raw API enum names)
 * go through the EMR enum vocabulary. Entries written before keys existed -- or a key this client has no
 * template for -- show the stored English.
 */
export function timelineSummary(translate: TranslateService, event: ClinicalTimelineEvent): string {
  if (!event.summaryKey) {
    return event.summary;
  }

  const key = `emr.timeline.${event.summaryKey}`;
  let params: SummaryParams = {};
  try {
    params = event.summaryParams ? (JSON.parse(event.summaryParams) as SummaryParams) : {};
  } catch {
    return event.summary;
  }

  const values: Record<string, string> = {};
  for (const [name, value] of Object.entries(params.text ?? {})) {
    values[name] = value ?? '—';
  }
  for (const [name, value] of Object.entries(params.enum ?? {})) {
    values[name] = enumLabel(translate, value, (raw) => raw);
  }

  const rendered = translate.instant(key, values);
  return rendered && rendered !== key ? rendered : event.summary;
}

// Impure like ngx-translate's own pipe so the entry follows a language switch.
@Pipe({ name: 'emrTimelineSummary', pure: false })
export class TimelineSummaryPipe implements PipeTransform {
  private readonly translate = inject(TranslateService);

  transform(event: ClinicalTimelineEvent): string {
    return timelineSummary(this.translate, event);
  }
}
