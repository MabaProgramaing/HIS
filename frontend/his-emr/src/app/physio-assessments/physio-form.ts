import { TranslateService } from '@ngx-translate/core';
import { ChoiceOption } from './physio-controls';
import { DurationUnit } from './physio-assessment.models';
import { PhysioCatalogItems } from './physio-assessment.service';

/** A catalog's items as chip options, named in the reading language. */
export function catalogOptions(items: PhysioCatalogItems, catalog: keyof PhysioCatalogItems, arabic: boolean) {
  return (items[catalog] ?? []).map((item) => ({ id: item.id, code: item.code, label: (arabic && item.nameAr) || item.nameEn }));
}

/** An enum's values as choice options, each labelled from `emr.pa.<prefix><Value>`. */
export function enumOptions<T extends string>(translate: TranslateService, prefix: string, values: readonly T[]): ChoiceOption<T>[] {
  translate.currentLang();
  return values.map((value) => ({ value, label: translate.instant(`emr.pa.${prefix}${value}`) }));
}

export function durationUnits(translate: TranslateService): ChoiceOption<DurationUnit>[] {
  return enumOptions(translate, 'unit', ['Days', 'Weeks', 'Months', 'Years'] as const);
}

export function yesNoOptions(translate: TranslateService): ChoiceOption<boolean>[] {
  translate.currentLang();
  return [
    { value: true, label: translate.instant('emr.pa.yes') },
    { value: false, label: translate.instant('emr.pa.no') },
  ];
}

/** A number typed in a field, or null when it is empty or not a number. */
export function numberOrNull(value: unknown): number | null {
  if (value === null || value === undefined || value === '') {
    return null;
  }
  const n = Number(value);
  return Number.isFinite(n) ? n : null;
}
