import { sourceLink } from './source-link';

describe('sourceLink', () => {
  it('opens the record itself when the module has a per-record page', () => {
    expect(sourceLink('hr', 'LeaveRequest', 'abc-123')).toEqual({ href: '/hr/leave-requests/abc-123', isRecord: true });
    expect(sourceLink('inventory', 'PurchaseRequisition', 'x'))
      .toEqual({ href: '/inventory/requisitions/x', isRecord: true });
  });

  it('falls back to the list, flagged as such, when the module has no per-record page', () => {
    expect(sourceLink('pharmacy', 'PharmacyAuthorizationRequest', 'id'))
      .toEqual({ href: '/pharmacy/authorizations', isRecord: false });
  });

  it('gives no link for an unmapped type rather than guessing a URL', () => {
    expect(sourceLink('billing', 'CreditLimitApproval', 'id')).toBeNull();
    expect(sourceLink('lab', 'Anything', 'id')).toBeNull();
  });

  it('encodes the id into the path', () => {
    expect(sourceLink('hr', 'ExpenseClaim', 'a/b')?.href).toBe('/hr/expense-claims/a%2Fb');
  });
});
