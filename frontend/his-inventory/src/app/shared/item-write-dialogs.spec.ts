import { TestBed } from '@angular/core/testing';
import { ToastService } from '@greenland/his-shared';
import { provideTranslateService } from '@ngx-translate/core';
import { of, throwError } from 'rxjs';
import { PurchaseOrderService } from '../purchase-orders/purchase-order.service';
import { RfqService } from '../rfqs/rfq.service';
import { WarehouseTransferService } from '../warehouse-transfers/warehouse-transfer.service';
import { ItemOrderDialogComponent } from './item-order-dialog.component';
import { ItemRfqDialogComponent } from './item-rfq-dialog.component';
import { ItemTransferDialogComponent } from './item-transfer-dialog.component';

/**
 * The two write dialogs Item 360's action row opens instead of navigating. What matters about them
 * is not the markup but the contract every inventory write in this app is held to: a fresh
 * idempotency key per attempt, a server failure shown inside the dialog rather than as a toast
 * behind it, and an output the host can re-fetch on.
 */
const ITEM = { id: 'item-1', code: 'ITEM-1', name: 'Paracetamol 500mg', unitsPerCarton: null };
const WAREHOUSES = [
  { label: 'WH-A — Main', value: 'wh-a' },
  { label: 'WH-B — Ward', value: 'wh-b' },
];

const UUID = 'ffffffff-ffff-4fff-8fff-ffffffffffff';

interface OrderInternals {
  form: { patchValue: (v: Record<string, unknown>) => void; invalid: boolean };
  submit: () => void;
  error: () => string | null;
  saving: () => boolean;
  cartonsAvailable: () => boolean;
}

interface RfqInternals {
  form: { patchValue: (v: Record<string, unknown>) => void; invalid: boolean };
  submit: () => void;
  error: () => string | null;
}

interface TransferInternals {
  form: { patchValue: (v: Record<string, unknown>) => void; invalid: boolean };
  submit: () => void;
  error: () => string | null;
  sameWarehouse: () => boolean;
}

describe('item write dialogs', () => {
  const purchaseOrders = { create: jest.fn() };
  const transfers = { create: jest.fn() };
  const rfqs = { create: jest.fn(), send: jest.fn() };
  const toast = { success: jest.fn(), error: jest.fn(), info: jest.fn() };

  beforeEach(() => {
    jest.clearAllMocks();
    jest.spyOn(crypto, 'randomUUID').mockReturnValue(UUID);
    TestBed.configureTestingModule({
      providers: [
        provideTranslateService({ lang: 'en', fallbackLang: 'en' }),
        { provide: PurchaseOrderService, useValue: purchaseOrders },
        { provide: WarehouseTransferService, useValue: transfers },
        { provide: RfqService, useValue: rfqs },
        { provide: ToastService, useValue: toast },
      ],
    });
  });

  afterEach(() => {
    jest.restoreAllMocks();
    TestBed.resetTestingModule();
  });

  describe('ItemOrderDialogComponent', () => {
    function create(item = ITEM) {
      const fixture = TestBed.createComponent(ItemOrderDialogComponent);
      fixture.componentRef.setInput('item', item);
      fixture.componentRef.setInput('suppliers', [{ label: 'SUP-1 — Acme', value: 'sup-1' }]);
      fixture.componentRef.setInput('warehouses', WAREHOUSES);
      fixture.detectChanges();
      return fixture;
    }

    it('sends the item as a single line with a fresh idempotency key, and reports the order', () => {
      purchaseOrders.create.mockReturnValue(of({ id: 'po-9' }));
      const fixture = create();
      const page = fixture.componentInstance as unknown as OrderInternals;
      const ordered = jest.fn();
      fixture.componentInstance.ordered.subscribe(ordered);

      page.form.patchValue({ supplierId: 'sup-1', warehouseId: 'wh-a', quantity: 100, unitCost: 12.5 });
      page.submit();

      expect(purchaseOrders.create).toHaveBeenCalledWith(
        {
          supplierId: 'sup-1',
          warehouseId: 'wh-a',
          lines: [
            { itemId: 'item-1', orderedQuantity: 100, orderedQuantityInCartons: null, bonusQuantity: null, unitCost: 12.5 },
          ],
        },
        UUID,
      );
      expect(ordered).toHaveBeenCalledTimes(1);
      expect(fixture.componentInstance.visible()).toBe(false);
      expect(toast.success).toHaveBeenCalled();
    });

    // The command takes exactly one of the two quantity fields, never both.
    it('sends the carton quantity instead of the unit quantity when ordering in cartons', () => {
      purchaseOrders.create.mockReturnValue(of({ id: 'po-9' }));
      const fixture = create({ ...ITEM, unitsPerCarton: 24 });
      const page = fixture.componentInstance as unknown as OrderInternals;

      page.form.patchValue({ supplierId: 'sup-1', warehouseId: 'wh-a', quantity: 5, inCartons: true });
      page.submit();

      expect(purchaseOrders.create.mock.calls[0][0].lines[0]).toEqual({
        itemId: 'item-1',
        orderedQuantity: null,
        orderedQuantityInCartons: 5,
        bonusQuantity: null,
        unitCost: null,
      });
    });

    it('does not offer cartons for an item with no carton size, since the server rejects them', () => {
      const page = create().componentInstance as unknown as OrderInternals;
      expect(page.cartonsAvailable()).toBe(false);

      const withCartons = create({ ...ITEM, unitsPerCarton: 24 }).componentInstance as unknown as OrderInternals;
      expect(withCartons.cartonsAvailable()).toBe(true);
    });

    it('shows a failure inside the dialog and leaves it open to correct', () => {
      purchaseOrders.create.mockReturnValue(throwError(() => ({ message: 'Supplier is inactive' })));
      const fixture = create();
      const page = fixture.componentInstance as unknown as OrderInternals;
      const ordered = jest.fn();
      fixture.componentInstance.ordered.subscribe(ordered);
      fixture.componentInstance.visible.set(true);
      fixture.detectChanges();

      page.form.patchValue({ supplierId: 'sup-1', warehouseId: 'wh-a', quantity: 100 });
      page.submit();

      expect(page.error()).toBe('Supplier is inactive');
      expect(page.saving()).toBe(false);
      expect(fixture.componentInstance.visible()).toBe(true);
      expect(ordered).not.toHaveBeenCalled();
      expect(toast.error).not.toHaveBeenCalled();
    });

    it('sends nothing while the form is incomplete', () => {
      const page = create().componentInstance as unknown as OrderInternals;
      page.submit();
      expect(purchaseOrders.create).not.toHaveBeenCalled();
    });
  });

  describe('ItemTransferDialogComponent', () => {
    function create() {
      const fixture = TestBed.createComponent(ItemTransferDialogComponent);
      fixture.componentRef.setInput('item', ITEM);
      fixture.componentRef.setInput('warehouses', WAREHOUSES);
      fixture.detectChanges();
      return fixture;
    }

    it('posts the move with a fresh idempotency key', () => {
      transfers.create.mockReturnValue(of({ id: 'xfr-3' }));
      const fixture = create();
      const page = fixture.componentInstance as unknown as TransferInternals;
      const transferred = jest.fn();
      fixture.componentInstance.transferred.subscribe(transferred);

      page.form.patchValue({
        sourceWarehouseId: 'wh-a',
        destinationWarehouseId: 'wh-b',
        quantity: 25,
        referenceNumber: ' REQ-2048 ',
      });
      page.submit();

      expect(transfers.create).toHaveBeenCalledWith(
        {
          sourceWarehouseId: 'wh-a',
          destinationWarehouseId: 'wh-b',
          referenceNumber: 'REQ-2048',
          lines: [{ itemId: 'item-1', quantity: 25 }],
        },
        UUID,
      );
      expect(transferred).toHaveBeenCalledTimes(1);
    });

    it('sends a blank reference as null rather than an empty string', () => {
      transfers.create.mockReturnValue(of({ id: 'xfr-3' }));
      const page = create().componentInstance as unknown as TransferInternals;

      page.form.patchValue({ sourceWarehouseId: 'wh-a', destinationWarehouseId: 'wh-b', quantity: 1 });
      page.submit();

      expect(transfers.create.mock.calls[0][0].referenceNumber).toBeNull();
    });

    it('refuses a move to the warehouse it came from', () => {
      const page = create().componentInstance as unknown as TransferInternals;

      page.form.patchValue({ sourceWarehouseId: 'wh-a', destinationWarehouseId: 'wh-a', quantity: 5 });
      expect(page.sameWarehouse()).toBe(true);

      page.submit();
      expect(transfers.create).not.toHaveBeenCalled();
    });

    // The server aggregates every shortfall into one message; it is the one failure here worth
    // reading without a dialog covering it.
    it('surfaces the server shortfall inside the dialog', () => {
      transfers.create.mockReturnValue(throwError(() => ({ message: 'Insufficient stock: 25 requested, 10 on hand' })));
      const page = create().componentInstance as unknown as TransferInternals;

      page.form.patchValue({ sourceWarehouseId: 'wh-a', destinationWarehouseId: 'wh-b', quantity: 25 });
      page.submit();

      expect(page.error()).toBe('Insufficient stock: 25 requested, 10 on hand');
      expect(toast.error).not.toHaveBeenCalled();
    });
  });

  describe('ItemRfqDialogComponent', () => {
    function create() {
      const fixture = TestBed.createComponent(ItemRfqDialogComponent);
      fixture.componentRef.setInput('item', { ...ITEM, baseUomId: 'uom-ea' });
      fixture.componentRef.setInput('suppliers', [
        { label: 'SUP-1 — Acme', value: 'sup-1' },
        { label: 'SUP-2 — Beta', value: 'sup-2' },
      ]);
      fixture.detectChanges();
      return fixture;
    }

    it('creates the request and sends it as one action, on the item’s base unit', () => {
      rfqs.create.mockReturnValue(of({ id: 'rfq-7' }));
      rfqs.send.mockReturnValue(of(undefined));
      const fixture = create();
      const page = fixture.componentInstance as unknown as RfqInternals;
      const sent = jest.fn();
      fixture.componentInstance.sent.subscribe(sent);

      page.form.patchValue({
        quantity: 500,
        supplierIds: ['sup-1', 'sup-2'],
        responseDueDate: '2026-11-01',
        notes: ' sterile packed ',
      });
      page.submit();

      expect(rfqs.create).toHaveBeenCalledWith(
        {
          sourceRequisitionId: null,
          responseDueDate: '2026-11-01',
          notes: 'sterile packed',
          lines: [
            { itemId: 'item-1', quantity: 500, uomId: 'uom-ea', specNotes: null, sourceRequisitionLineId: null },
          ],
          supplierIds: ['sup-1', 'sup-2'],
        },
        UUID,
      );
      // Created but unsent is a draft nobody asked for; the point of the button is that suppliers
      // get asked.
      expect(rfqs.send).toHaveBeenCalledWith('rfq-7');
      expect(sent).toHaveBeenCalledTimes(1);
    });

    // The domain throws on send without an invitation, so an RFQ with no supplier would be created
    // and then fail to go out.
    it('will not send a request with no supplier on it', () => {
      const page = create().componentInstance as unknown as RfqInternals;

      page.form.patchValue({ quantity: 500, supplierIds: [] });
      page.submit();

      expect(rfqs.create).not.toHaveBeenCalled();
    });

    it('does not navigate anywhere afterwards, since there is nothing to compare yet', () => {
      rfqs.create.mockReturnValue(of({ id: 'rfq-7' }));
      rfqs.send.mockReturnValue(of(undefined));
      const fixture = create();
      const page = fixture.componentInstance as unknown as RfqInternals;

      page.form.patchValue({ quantity: 500, supplierIds: ['sup-1'] });
      page.submit();

      expect(fixture.componentInstance.visible()).toBe(false);
      expect(toast.success).toHaveBeenCalled();
    });

    it('reports a failure inside the dialog', () => {
      rfqs.create.mockReturnValue(throwError(() => ({ message: 'Supplier sup-2 is not approved' })));
      const page = create().componentInstance as unknown as RfqInternals;

      page.form.patchValue({ quantity: 500, supplierIds: ['sup-2'] });
      page.submit();

      expect(page.error()).toBe('Supplier sup-2 is not approved');
      expect(rfqs.send).not.toHaveBeenCalled();
    });
  });
});
