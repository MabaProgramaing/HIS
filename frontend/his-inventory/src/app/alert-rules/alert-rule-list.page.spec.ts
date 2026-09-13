import { TestBed } from '@angular/core/testing';
import { ConfirmDialogService, PermissionService, ToastService } from '@greenland/his-shared';
import { provideTranslateService } from '@ngx-translate/core';
import { of, throwError } from 'rxjs';
import { AlertRuleListPage } from './alert-rule-list.page';
import { InventoryAlertRule } from './alert-rule.models';
import { AlertRuleService } from './alert-rule.service';

const RULE: InventoryAlertRule = {
  id: 'rule-1',
  eventType: 'Inventory.Stock.LowDetected.v1',
  eventTitle: 'Stock below its reorder point',
  module: 'Inventory',
  facilityId: null,
  facilityName: null,
  facilityArabicName: null,
  recipientRoleId: 'role-1',
  recipientRoleName: 'Inventory Controller',
  isActive: true,
  createdAt: '2026-09-12T00:00:00Z',
};

/**
 * The page's decisions, with the template stubbed out: what a duplicate looks like to the person
 * filling the dialog, that a switch flips the row in place, and that delete asks first.
 */
describe('AlertRuleListPage', () => {
  const service = {
    list: jest.fn(),
    catalog: jest.fn(),
    create: jest.fn(),
    setActive: jest.fn(),
    delete: jest.fn(),
  };
  const toast = { success: jest.fn(), error: jest.fn() };
  const confirm = { confirm: jest.fn() };

  function create(): AlertRuleListPage {
    TestBed.configureTestingModule({
      imports: [AlertRuleListPage],
      providers: [
        provideTranslateService({ lang: 'en', fallbackLang: 'en' }),
        { provide: AlertRuleService, useValue: service },
        { provide: ToastService, useValue: toast },
        { provide: ConfirmDialogService, useValue: confirm },
        { provide: PermissionService, useValue: { hasPermission: () => true } },
      ],
    });
    TestBed.overrideComponent(AlertRuleListPage, { set: { template: '', imports: [] } });

    const fixture = TestBed.createComponent(AlertRuleListPage);
    fixture.detectChanges();
    return fixture.componentInstance;
  }

  beforeEach(() => {
    jest.clearAllMocks();
    service.list.mockReturnValue(of([RULE]));
    service.catalog.mockReturnValue(
      of({
        eventTypes: [
          { eventType: RULE.eventType, title: RULE.eventTitle, module: 'Inventory' },
          { eventType: 'Pharmacy.Shortage.Declared.v1', title: 'Medication shortage declared', module: 'Pharmacy' },
        ],
        roles: [{ id: 'role-1', name: 'Inventory Controller' }],
        facilities: [{ id: 'fac-1', code: 'ALPHA', name: 'Alpha Hospital', arabicName: null }],
      }),
    );
  });

  it('loads the rules and the catalog, and offers the facilities as code — name', () => {
    const page = create();

    expect(page['rules']()).toEqual([RULE]);
    expect(page['facilityOptions']()).toEqual([{ value: 'fac-1', label: 'ALPHA — Alpha Hospital' }]);
  });

  it('offers the catalogue grouped by module, inventory first, so both modules share one picker (HIS-057)', () => {
    const page = create();

    const groups = page['eventGroups']();
    expect(groups.map((g) => g.module)).toEqual(['Inventory', 'Pharmacy']);
    expect(groups[0].items.map((e) => e.eventType)).toEqual([RULE.eventType]);
    expect(groups[1].items.map((e) => e.eventType)).toEqual(['Pharmacy.Shortage.Declared.v1']);
  });

  it('tells the person a 409 means that role already hears about this, and keeps the dialog open', () => {
    service.create.mockReturnValue(throwError(() => ({ status: 409, error: { detail: 'dup' } })));
    const page = create();
    page['form'].setValue({ eventType: RULE.eventType, recipientRoleId: 'role-1', facilityId: null });
    page['dialogVisible'].set(true);

    page['save']();

    expect(page['saveError']()).toBe('alertRules.duplicate');
    expect(page['dialogVisible']()).toBe(true);
    expect(page['saving']()).toBe(false);
  });

  it('flips a rule in place when switched, without reloading the list', () => {
    service.setActive.mockReturnValue(of(undefined));
    const page = create();

    page['setActive'](RULE, false);

    expect(service.setActive).toHaveBeenCalledWith('rule-1', false);
    expect(page['rules']()[0].isActive).toBe(false);
    expect(service.list).toHaveBeenCalledTimes(1);
  });

  it('deletes only after a danger confirmation', async () => {
    service.delete.mockReturnValue(of(undefined));
    const page = create();

    confirm.confirm.mockResolvedValueOnce(false);
    await page['remove'](RULE);
    expect(service.delete).not.toHaveBeenCalled();

    confirm.confirm.mockResolvedValueOnce(true);
    await page['remove'](RULE);
    expect(confirm.confirm).toHaveBeenLastCalledWith(expect.objectContaining({ variant: 'danger' }));
    expect(service.delete).toHaveBeenCalledWith('rule-1');
    expect(service.list).toHaveBeenCalledTimes(2);
  });
});
