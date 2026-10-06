import { TranslateService } from '@ngx-translate/core';
import { notificationText } from './notification-text';

describe('notificationText', () => {
  const catalog: Record<string, string> = {
    'notifications.messages.workflowOutcomeBody': 'طلبك «{{definition}}» {{outcome}}.',
    'notifications.messages.approvalRequired': 'مطلوب موافقة',
    'notifications.values.approved': 'تمت الموافقة عليه',
  };
  const translate = {
    instant: (key: string, params?: Record<string, string>) => {
      const template = catalog[key];
      if (!template) return key;
      return template.replace(/\{\{(\w+)\}\}/g, (_, name: string) => params?.[name] ?? '');
    },
  } as unknown as TranslateService;

  it('renders the key, translating fixed values and keeping text as written', () => {
    const params = JSON.stringify({ text: { definition: 'Leave Request' }, values: { outcome: 'approved' } });
    expect(notificationText(translate, 'workflowOutcomeBody', params, 'english'))
      .toBe('طلبك «Leave Request» تمت الموافقة عليه.');
    expect(notificationText(translate, 'approvalRequired', null, 'Approval required')).toBe('مطلوب موافقة');
  });

  it('falls back to the stored English when there is no key, no template, or broken parameters', () => {
    expect(notificationText(translate, null, null, 'Approval required')).toBe('Approval required');
    expect(notificationText(translate, 'unknownKey', null, 'Task overdue')).toBe('Task overdue');
    expect(notificationText(translate, 'workflowOutcomeBody', '{nope', 'English body')).toBe('English body');
  });
});
