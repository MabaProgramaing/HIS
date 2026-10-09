import { of, throwError } from 'rxjs';
import { ClinicalOrder, PlaceClinicalOrderRequest } from '../../clinical-orders/clinical-order.models';
import { ClinicalOrderService } from '../../clinical-orders/clinical-order.service';
import { Encounter } from '../../encounters/encounter.models';
import { EncounterService } from '../../encounters/encounter.service';
import { OrderSetService } from '../../order-sets/order-set.service';
import { ChartTab, buttons, catalogItem, page, pick, press, renderChartTab, type } from '../../testing/chart-test-harness';
import { OrdersTabComponent } from './orders-tab.component';

/**
 * Order entry goes through a basket: orders are composed, reviewed, then placed together. These specs pin
 * that nothing is placed until the basket is submitted, that a catalogued order carries its definition id,
 * that a partly failed submission leaves only the failed orders to retry (never re-placing the ones that
 * went through), and that stopping an order always records a reason -- cancel before it starts, discontinue
 * once it is under way.
 */
describe('OrdersTabComponent (order entry)', () => {
  const patientId = 'patient-1';
  const openVisit = { id: 'enc-open', status: 'InProgress', startedAt: '2026-10-09T08:00:00Z', reason: 'Fever' } as Encounter;
  const cbc = catalogItem('CBC', 'Complete blood count', 'lab-cbc');
  const crp = catalogItem('CRP', 'C-reactive protein', 'lab-crp');

  function order(overrides: Partial<ClinicalOrder>): ClinicalOrder {
    return {
      id: 'order-1',
      patientId,
      encounterId: 'enc-open',
      orderType: 'Laboratory',
      priority: 'Routine',
      orderingProviderId: 'dr-1',
      orderedAt: '2026-10-09T08:30:00Z',
      requestedAt: null,
      clinicalIndication: 'Fever',
      instructions: null,
      status: 'Placed',
      cancellationReason: null,
      relatedDiagnosisId: null,
      labTestDefinitionId: 'lab-cbc',
      radiologyStudyDefinitionId: null,
      procedureDefinitionId: null,
      orderableName: 'Complete blood count',
      ...overrides,
    };
  }

  let orders: Record<'listForPatient' | 'place' | 'advanceStatus' | 'cancel' | 'discontinue', jest.Mock>;
  let tab: ChartTab<OrdersTabComponent>;

  async function render(options: { existing?: ClinicalOrder[]; permissions?: string[] } = {}) {
    orders = {
      listForPatient: jest.fn(() => page(options.existing ?? [])),
      place: jest.fn(() => of({ id: 'order-new' })),
      advanceStatus: jest.fn(() => of(undefined)),
      cancel: jest.fn(() => of(undefined)),
      discontinue: jest.fn(() => of(undefined)),
    };

    tab = await renderChartTab(OrdersTabComponent, {
      inputs: { patientId },
      permissions: options.permissions ?? ['emr:orders:write'],
      providers: [
        { provide: ClinicalOrderService, useValue: orders },
        { provide: EncounterService, useValue: { listForPatient: () => page([openVisit]) } },
        { provide: OrderSetService, useValue: { list: () => of([]), listFavourites: () => of([]) } },
      ],
    });
  }

  async function addLabToBasket(test: ReturnType<typeof catalogItem>, indication: string) {
    pick(tab.fixture, { kind: 'lab-tests' }, test);
    type(tab.element, 'gl-input[formControlName="clinicalIndication"] input', indication);
    await tab.settle();
    press(tab.element, 'Add to basket');
    await tab.settle();
  }

  function placed(): PlaceClinicalOrderRequest[] {
    return orders.place.mock.calls.map(([request]) => request as PlaceClinicalOrderRequest);
  }

  it('places nothing until the basket is submitted, then places the coded order on the open visit', async () => {
    await render();
    press(tab.element, 'New order');
    await tab.settle();

    expect(buttons(tab.element, 'Add to basket')[0].disabled).toBe(true);

    await addLabToBasket(cbc, 'Fever for 3 days');

    expect(orders.place).not.toHaveBeenCalled();
    expect(tab.element.textContent).toContain('Complete blood count');

    press(tab.element, 'Submit 1 order');
    await tab.settle();

    expect(placed()).toEqual([
      expect.objectContaining({
        patientId,
        encounterId: 'enc-open',
        orderType: 'Laboratory',
        priority: 'Routine',
        clinicalIndication: 'Fever for 3 days',
        labTestDefinitionId: 'lab-cbc',
        radiologyStudyDefinitionId: null,
        procedureDefinitionId: null,
      }),
    ]);
    expect(tab.toast.success).toHaveBeenCalledWith('1 order placed.');
    expect(buttons(tab.element, 'Submit 1 order')).toHaveLength(0);
  });

  it('needs a catalogued test, not only an indication, for a laboratory order', async () => {
    await render();
    press(tab.element, 'New order');
    await tab.settle();

    type(tab.element, 'gl-input[formControlName="clinicalIndication"] input', 'Fever');
    await tab.settle();

    expect(buttons(tab.element, 'Add to basket')[0].disabled).toBe(true);
  });

  it('keeps only the orders that failed in the basket, so a retry never places one twice', async () => {
    await render();
    press(tab.element, 'New order');
    await tab.settle();
    await addLabToBasket(cbc, 'Fever');
    await addLabToBasket(crp, 'Fever');

    orders.place.mockImplementation((request: PlaceClinicalOrderRequest) =>
      request.labTestDefinitionId === 'lab-crp' ? throwError(() => new Error('409')) : of({ id: 'order-cbc' }),
    );

    press(tab.element, 'Submit 2 orders');
    await tab.settle();

    expect(tab.toast.error).toHaveBeenCalledWith(
      '1 placed; 1 could not be placed and are still in the basket — review them and submit again.',
    );
    expect(buttons(tab.element, 'Submit 1 order')).toHaveLength(1);

    orders.place.mockClear();
    orders.place.mockReturnValue(of({ id: 'order-crp' }));
    press(tab.element, 'Submit 1 order');
    await tab.settle();

    expect(placed().map((request) => request.labTestDefinitionId)).toEqual(['lab-crp']);
    expect(tab.toast.success).toHaveBeenCalledWith('1 order placed.');
  });

  it('cancels an order that has not started only with a reason', async () => {
    await render({ existing: [order({ status: 'Placed' })] });

    press(tab.element, 'Cancel');
    await tab.settle();

    const confirm = buttons(tab.element, 'Cancel order')[0];
    expect(confirm.disabled).toBe(true);

    pick(tab.fixture, { kind: 'catalog', catalog: 'reason-cancellation' }, catalogItem('DUP', 'Duplicate order', 'reason-dup'));
    await tab.settle();
    confirm.click();
    await tab.settle();

    expect(orders.cancel).toHaveBeenCalledWith('order-1', 'Duplicate order', 'reason-dup');
    expect(orders.discontinue).not.toHaveBeenCalled();
    expect(tab.toast.success).toHaveBeenCalledWith('Order cancelled.');
  });

  it('discontinues, rather than cancels, an order already in progress', async () => {
    await render({ existing: [order({ status: 'InProgress' })] });

    expect(buttons(tab.element, 'Cancel')).toHaveLength(0);
    press(tab.element, 'Discontinue');
    await tab.settle();

    type(tab.element, 'gl-input[formControlName="reason"] input', 'Patient transferred out');
    await tab.settle();
    press(tab.element, 'Discontinue order');
    await tab.settle();

    expect(orders.discontinue).toHaveBeenCalledWith('order-1', 'Patient transferred out', null);
    expect(orders.cancel).not.toHaveBeenCalled();
  });

  it('shows the order list read-only without the ordering permission', async () => {
    await render({ existing: [order({ status: 'Placed' })], permissions: [] });

    expect(tab.element.textContent).toContain('Complete blood count');
    expect(buttons(tab.element, 'New order')).toHaveLength(0);
    expect(buttons(tab.element, 'Cancel')).toHaveLength(0);
    expect(buttons(tab.element, 'Advance')).toHaveLength(0);
  });
});
