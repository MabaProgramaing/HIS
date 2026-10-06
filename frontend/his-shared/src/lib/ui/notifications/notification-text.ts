import { TranslateService } from '@ngx-translate/core';

interface MessageParams {
  text?: Record<string, string | null>;
  values?: Record<string, string | null>;
}

/**
 * A notification's title or body in the reader's language. The server stores the English plus an optional
 * message key and parameters (see backend `NotificationKeys`): `text` parameters are shown as written, `values`
 * are fixed words looked up as `notifications.values.<value>`. No key, a key this app's catalogue lacks, or
 * unreadable parameters all show the stored English -- so an app without the templates degrades to today.
 */
export function notificationText(
  translate: TranslateService,
  key: string | null | undefined,
  paramsJson: string | null | undefined,
  english: string,
): string {
  if (!key) {
    return english;
  }

  let params: MessageParams = {};
  try {
    params = paramsJson ? (JSON.parse(paramsJson) as MessageParams) : {};
  } catch {
    return english;
  }

  const values: Record<string, string> = {};
  for (const [name, value] of Object.entries(params.text ?? {})) {
    values[name] = value ?? '';
  }
  for (const [name, value] of Object.entries(params.values ?? {})) {
    if (!value) {
      values[name] = '';
      continue;
    }
    const valueKey = `notifications.values.${value}`;
    const word = translate.instant(valueKey);
    values[name] = word && word !== valueKey ? word : value;
  }

  const fullKey = `notifications.messages.${key}`;
  const rendered = translate.instant(fullKey, values);
  return rendered && rendered !== fullKey ? rendered : english;
}
