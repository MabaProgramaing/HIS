import { TranslateService } from '@ngx-translate/core';
import { timelineSummary } from './timeline-summary';
import { ClinicalTimelineEvent } from './timeline.models';

describe('timelineSummary', () => {
  const catalog: Record<string, string> = {
    'emr.timeline.problemStatusChanged': 'تغيّرت حالة المشكلة: {{previous}} ← {{next}}',
    'emr.timeline.allergyRecorded': 'سُجّلت حساسية: {{allergen}}',
    'emr.enum.Active': 'نشط',
    'emr.enum.Resolved': 'محلول',
  };
  const translate = {
    instant: (key: string, params?: Record<string, string>) => {
      const template = catalog[key];
      if (!template) return key;
      return template.replace(/\{\{(\w+)\}\}/g, (_, name: string) => params?.[name] ?? '');
    },
  } as unknown as TranslateService;

  const event = (patch: Partial<ClinicalTimelineEvent>): ClinicalTimelineEvent => ({
    id: '1', patientId: 'p', encounterId: null, eventType: 'x', eventTime: '', summary: 'English summary',
    sourceEntityType: 'X', sourceEntityId: 's', providerId: null, facility: null, department: null, ...patch,
  });

  it('renders the key, translating enum parameters and keeping text parameters as written', () => {
    expect(timelineSummary(translate, event({
      summaryKey: 'problemStatusChanged',
      summaryParams: JSON.stringify({ text: {}, enum: { previous: 'Active', next: 'Resolved' } }),
    }))).toBe('تغيّرت حالة المشكلة: نشط ← محلول');

    // An allergen that happens to look like an enum word is text, so it is not translated.
    expect(timelineSummary(translate, event({
      summaryKey: 'allergyRecorded',
      summaryParams: JSON.stringify({ text: { allergen: 'Active' }, enum: {} }),
    }))).toBe('سُجّلت حساسية: Active');
  });

  it('falls back to the stored English for old entries, unknown keys and broken parameters', () => {
    expect(timelineSummary(translate, event({}))).toBe('English summary');
    expect(timelineSummary(translate, event({ summaryKey: 'notInThisClient' }))).toBe('English summary');
    expect(timelineSummary(translate, event({ summaryKey: 'allergyRecorded', summaryParams: '{oops' }))).toBe('English summary');
  });
});
