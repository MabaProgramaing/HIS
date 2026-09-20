import { TestBed } from '@angular/core/testing';
import { ActivatedRoute, convertToParamMap, provideRouter } from '@angular/router';
import { PermissionService, ToastService } from '@greenland/his-shared';
import { provideTranslateService } from '@ngx-translate/core';
import { of, throwError } from 'rxjs';
import { ItemService } from '../items/item.service';
import { PurchaseOrderService } from '../purchase-orders/purchase-order.service';
import { RequisitionService } from '../requisitions/requisition.service';
import { RfqService } from '../rfqs/rfq.service';
import { WarehouseService } from '../warehouses/warehouse.service';
import { ProcurementWizardPage, stepForRfq, toCompareModel } from './procurement-wizard.page';
import { QuoteComparison, WizardStep } from './procurement.models';
import { ProcurementService } from './procurement.service';

const COMPARISON: QuoteComparison = {
  rfqId: 'rfq-1',
  rfqNumber: 'RFQ-1',
  rfqVersion: 1,
  rfqStatus: 'Sent',
  scorecardUnavailable: false,
  suppliers: [
    { supplierId: 'sx', supplierName: 'Supplier X', quotationId: 'qx', quotationNumber: 'Q-X', currency: 'USD', leadTimeDays: 5, isExpired: false, isStaleVersion: false, priorReceiptCount: 3, onTimeDeliveryPercent: 95, fillRatePercent: 98, grade: 'A', quotedTotal: 2500 },
    { supplierId: 'sy', supplierName: 'Supplier Y', quotationId: 'qy', quotationNumber: 'Q-Y', currency: 'USD', leadTimeDays: 12, isExpired: false, isStaleVersion: false, priorReceiptCount: 0, onTimeDeliveryPercent: null, fillRatePercent: null, grade: null, quotedTotal: 2500 },
  ],
  rows: [
    {
      rfqLineId: 'l1', itemId: 'a', itemCode: 'ITM-A', itemName: 'Item A', quantity: 100, recommendedSupplierId: 'sx',
      cells: [
        { supplierId: 'sx', quotationId: 'qx', quotationLineId: 'qxl1', unitPrice: 10, lineTotal: 1000, isAvailable: true, awardState: 'Pending', isBestPrice: true, lastPrice: 12, lastPriceEffectiveDate: '2026-05-01', changeFromLastPricePercent: -16.7, minimumOrderQuantity: 200, meetsMinimumOrder: false },
        { supplierId: 'sy', quotationId: 'qy', quotationLineId: 'qyl1', unitPrice: 15, lineTotal: 1500, isAvailable: true, awardState: 'Pending', isBestPrice: false, lastPrice: null, lastPriceEffectiveDate: null, changeFromLastPricePercent: null, minimumOrderQuantity: null, meetsMinimumOrder: true },
      ],
    },
    {
      rfqLineId: 'l2', itemId: 'b', itemCode: 'ITM-B', itemName: 'Item B', quantity: 50, recommendedSupplierId: 'sy',
      cells: [
        { supplierId: 'sx', quotationId: 'qx', quotationLineId: 'qxl2', unitPrice: 30, lineTotal: 1500, isAvailable: true, awardState: 'Pending', isBestPrice: false, lastPrice: null, lastPriceEffectiveDate: null, changeFromLastPricePercent: null, minimumOrderQuantity: null, meetsMinimumOrder: true },
        { supplierId: 'sy', quotationId: 'qy', quotationLineId: 'qyl2', unitPrice: 20, lineTotal: 1000, isAvailable: true, awardState: 'Awarded', isBestPrice: true, lastPrice: null, lastPriceEffectiveDate: null, changeFromLastPricePercent: null, minimumOrderQuantity: null, meetsMinimumOrder: true },
      ],
    },
  ],
};

const RFQ = {
  id: 'rfq-1', number: 'RFQ-1', sourceRequisitionId: 'req-1', status: 'Sent', version: 1, responseDueDate: null, notes: null, createdAt: '', sentAt: '',
  lines: [{ id: 'l1', itemId: 'a', itemCode: 'ITM-A', itemName: 'Item A', quantity: 100, uomId: 'u', specNotes: null, sourceRequisitionLineId: null }],
  invitations: [{ id: 'i1', supplierId: 'sx', supplierCode: 'SUP-X', supplierName: 'Supplier X', response: 'Pending' }],
};

type PageInternals = {
  step: () => WizardStep;
  lines: () => { itemId: string; quantity: number }[];
  selectedSuppliers: () => ReadonlySet<string>;
  selectionByRow: () => Record<string, string | undefined>;
  pickedCount: () => number;
  awardTotal: () => number | null;
  pick: (s: { rowId: string; columnId: string }) => void;
  award: () => void;
  createOrders: () => void;
  goTo: (s: WizardStep) => void;
  warehouseId: () => string | null;
  orders: () => { id: string; state: string }[];
  error: () => string | null;
};

/**
 * The wizard (HIS-068) with the template stubbed out: an RFQ id resumes on the step its status
 * implies with the lines and invitations loaded; the comparison pre-picks the recommendation and
 * keeps an award already made; picking again toggles; awarding sends one call per winning
 * quotation with only the lines not yet awarded; creating orders makes one purchase order per
 * supplier priced from the award, submits it, and goes on to approve and send where permitted.
 */
describe('ProcurementWizardPage', () => {
  const rfq = { getById: jest.fn(), create: jest.fn(), send: jest.fn(), awardLines: jest.fn() };
  const procurement = { supplierHints: jest.fn(), quoteComparison: jest.fn() };
  const po = { create: jest.fn(), setTerms: jest.fn(), submit: jest.fn(), approve: jest.fn(), send: jest.fn(), getById: jest.fn() };
  const toast = { success: jest.fn(), error: jest.fn() };
  const granted = new Set(['inventory:quotations:award', 'inventory:purchase-orders:confirm']);

  function create(query: Record<string, string>): PageInternals {
    TestBed.configureTestingModule({
      imports: [ProcurementWizardPage],
      providers: [
        provideRouter([]),
        provideTranslateService({ lang: 'en', fallbackLang: 'en' }),
        { provide: ActivatedRoute, useValue: { snapshot: { queryParamMap: convertToParamMap(query) } } },
        { provide: RfqService, useValue: rfq },
        { provide: ProcurementService, useValue: procurement },
        { provide: PurchaseOrderService, useValue: po },
        { provide: ItemService, useValue: { list: () => of({ items: [] }), getById: jest.fn() } },
        { provide: WarehouseService, useValue: { list: () => of([]) } },
        { provide: RequisitionService, useValue: { getById: jest.fn() } },
        { provide: ToastService, useValue: toast },
        { provide: PermissionService, useValue: { hasPermission: (c: string) => granted.has(c) } },
      ],
    });
    TestBed.overrideComponent(ProcurementWizardPage, { set: { template: '', imports: [] } });
    const fixture = TestBed.createComponent(ProcurementWizardPage);
    fixture.detectChanges();
    return fixture.componentInstance as unknown as PageInternals;
  }

  beforeEach(() => {
    jest.clearAllMocks();
    rfq.getById.mockReturnValue(of(RFQ));
    procurement.quoteComparison.mockReturnValue(of(COMPARISON));
    procurement.supplierHints.mockReturnValue(of([]));
    rfq.awardLines.mockReturnValue(of(undefined));
    po.create.mockImplementation(() => of({ id: `po-${po.create.mock.calls.length}` }));
    po.setTerms.mockReturnValue(of(undefined));
    po.submit.mockReturnValue(of(undefined));
    po.approve.mockReturnValue(of(undefined));
    po.send.mockReturnValue(of(undefined));
    po.getById.mockImplementation((id: string) => of({ id, number: `PO-${id}` }));
  });

  it('resumes a sent RFQ on the comparison with the recommendation pre-picked and an existing award kept', () => {
    const page = create({ rfqId: 'rfq-1', warehouseId: 'wh-1' });

    expect(stepForRfq('Draft')).toBe('send');
    expect(page.step()).toBe('compare');
    expect(page.lines().map((l) => l.itemId)).toEqual(['a']);
    expect([...page.selectedSuppliers()]).toEqual(['sx']);
    expect(page.selectionByRow()).toEqual({ l1: 'qx', l2: 'qy' });
    expect(page.pickedCount()).toBe(2);
    expect(page.awardTotal()).toBe(2000);
  });

  it('draws the matrix with the best price starred, the MOQ shortfall as a warning and the last price under the cell', () => {
    const model = toCompareModel(COMPARISON, { leadTime: 'lead', days: 'd', onTime: 'on time', fill: 'fill', expired: 'expired', stale: 'stale', belowMoq: 'below MOQ', unavailable: 'n/a', lastPrice: 'last' });

    expect(model.columns.map((c) => c.id)).toEqual(['qx', 'qy']);
    expect(model.columns[0].badges?.map((b) => b.text)).toEqual(['lead 5 d', 'on time 95%', 'fill 98%', 'A']);
    const xa = model.rows[0].cells['qx'];
    expect(xa?.best).toBe(true);
    expect(xa?.warning).toBe('below MOQ 200');
    expect(xa?.sublabel).toBe('last 12 (-16.7%)');
    expect(model.rows[0].cells['qy']?.warning).toBeNull();
  });

  it('toggles a pick, then awards one call per winning quotation with only the lines not yet awarded', () => {
    const page = create({ rfqId: 'rfq-1', warehouseId: 'wh-1' });

    page.pick({ rowId: 'l1', columnId: 'qy' }); // move line 1 to Y
    expect(page.selectionByRow()['l1']).toBe('qy');
    page.pick({ rowId: 'l1', columnId: 'qy' }); // toggle off
    expect(page.selectionByRow()['l1']).toBeUndefined();
    page.pick({ rowId: 'l1', columnId: 'qx' });

    page.award();

    // Line 2 on Y is already awarded, so only X's line 1 goes out.
    expect(rfq.awardLines).toHaveBeenCalledTimes(1);
    expect(rfq.awardLines).toHaveBeenCalledWith('qx', [{ quotationLineId: 'qxl1', rationale: expect.any(String) }], null);
    expect(page.step()).toBe('order');
  });

  it('creates one purchase order per supplier from the award, priced from it, and takes it through approve and send', () => {
    const page = create({ rfqId: 'rfq-1', warehouseId: 'wh-1' });
    page.goTo('order');

    page.createOrders();

    expect(po.create).toHaveBeenCalledTimes(2);
    expect(po.create).toHaveBeenCalledWith(
      { supplierId: 'sx', warehouseId: 'wh-1', lines: [{ itemId: 'a', orderedQuantity: 100, orderedQuantityInCartons: null, bonusQuantity: null, unitCost: 10 }] },
      expect.any(String),
    );
    expect(po.setTerms).toHaveBeenCalledWith('po-1', expect.objectContaining({ currency: 'USD', sourceQuotationId: 'qx', sourceRequisitionId: 'req-1' }));
    expect(po.submit).toHaveBeenCalledTimes(2);
    expect(po.approve).toHaveBeenCalledTimes(2);
    expect(po.send).toHaveBeenCalledTimes(2);
    expect(page.orders().map((o) => o.state)).toEqual(['sent', 'sent']);
  });

  it('stops at submitted when the caller may not approve, and says so when the RFQ cannot be sent', () => {
    granted.delete('inventory:purchase-orders:confirm');
    const page = create({ rfqId: 'rfq-1', warehouseId: 'wh-1' });
    page.goTo('order');
    page.createOrders();
    expect(po.approve).not.toHaveBeenCalled();
    expect(page.orders().map((o) => o.state)).toEqual(['submitted', 'submitted']);
    granted.add('inventory:purchase-orders:confirm');

    TestBed.resetTestingModule();
    rfq.getById.mockReturnValue(of({ ...RFQ, status: 'Draft' }));
    rfq.send.mockReturnValue(throwError(() => new Error('down')));
    const draft = create({ rfqId: 'rfq-1' });
    expect(draft.step()).toBe('send');
    (draft as unknown as { sendRfq: () => void }).sendRfq();
    expect(draft.error()).toBe('procurement.send.failed');
  });
});
