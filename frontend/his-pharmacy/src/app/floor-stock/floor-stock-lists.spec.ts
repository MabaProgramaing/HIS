import { provideHttpClient } from '@angular/common/http';
import { provideHttpClientTesting } from '@angular/common/http/testing';
import { TestBed } from '@angular/core/testing';
import { PermissionService, ToastService } from '@greenland/his-shared';
import { TranslateService } from '@ngx-translate/core';
import { of } from 'rxjs';
import { LocationService } from '../locations/location.service';
import { ProductService } from '../products/product.service';
import { QueueService } from '../queue/queue.service';
import { FloorStockList, SaveFloorStockListRequest } from './floor-stock.models';
import { FloorStockListsPage } from './floor-stock-lists.page';
import { FloorStockService } from './floor-stock.service';

interface PageInternals {
  lists: () => FloorStockList[];
  lines: () => { medicationProductId: string; parQuantity: number; maxQuantity: number; isControlled: boolean }[];
  selectedId: () => string | null;
  isNew: () => boolean;
  canSave: () => boolean;
  invalidLine: () => string | null;
  select: (list: FloorStockList) => void;
  startNew: () => void;
  addProduct: (value: unknown) => void;
  setPar: (line: { medicationProductId: string }, value: number) => void;
  setMax: (line: { medicationProductId: string }, value: number) => void;
  removeLine: (line: { medicationProductId: string }) => void;
  save: () => void;
}

const list: FloorStockList = {
  id: 'list-1',
  wardId: 'ward-1',
  wardCode: 'ICU',
  wardNameEn: 'Intensive Care',
  pharmacyLocationId: 'loc-1',
  pharmacyLocationName: 'Main Pharmacy',
  destinationWarehouseId: 'wh-1',
  destinationWarehouseName: 'ICU Store',
  destinationLocationId: null,
  responsibleNurseManagerUserId: null,
  responsibleNurseManagerName: null,
  method: 'ParLevel',
  consumptionWindowDays: 7,
  requiresWitnessOnReceipt: true,
  isActive: true,
  notes: null,
  lines: [
    {
      id: 'line-1',
      medicationProductId: 'prod-1',
      productCode: 'MOR-10',
      brandNameEn: 'Morphine 10mg',
      medicationConceptId: 'concept-1',
      medicationGenericName: 'Morphine',
      inventoryItemId: 'item-1',
      itemCode: 'ITEM-1',
      parQuantity: 10,
      maxQuantity: 20,
      requiresWitness: true,
      isControlled: true,
      isHighAlert: true,
      isActive: true,
    },
  ],
};

describe('FloorStockListsPage (HIS-108)', () => {
  let saveList: jest.Mock;

  function configure(rows: FloorStockList[] = [list]) {
    saveList = jest.fn().mockReturnValue(of({ id: 'list-1' }));

    TestBed.configureTestingModule({
      imports: [FloorStockListsPage],
      providers: [
        provideHttpClient(),
        provideHttpClientTesting(),
        { provide: FloorStockService, useValue: { lists: () => of(rows), saveList } },
        {
          provide: QueueService,
          useValue: {
            wards: () => of([{ id: 'ward-1', code: 'ICU', nameEn: 'Intensive Care', nameAr: null, isActive: true }]),
            searchStaff: () => of([{ id: 'user-1', name: 'Nurse Manager' }]),
          },
        },
        {
          provide: LocationService,
          useValue: {
            list: () => of([{ id: 'loc-1', nameEn: 'Main Pharmacy' }]),
            searchWarehouses: () => of([{ id: 'wh-1', code: 'ICU', name: 'ICU Store', arabicName: null }]),
          },
        },
        { provide: ProductService, useValue: { list: () => of([]) } },
        { provide: PermissionService, useValue: { hasPermission: () => true } },
        { provide: ToastService, useValue: { error: jest.fn(), success: jest.fn() } },
        {
          provide: TranslateService,
          useValue: { instant: (key: string) => key, currentLang: () => 'en', onLangChange: of(), get: (key: string) => of(key) },
        },
      ],
    }).overrideComponent(FloorStockListsPage, { set: { template: '', imports: [] } });
  }

  async function page(rows: FloorStockList[] = [list]): Promise<PageInternals> {
    configure(rows);
    await TestBed.compileComponents();

    return TestBed.createComponent(FloorStockListsPage).componentInstance as unknown as PageInternals;
  }

  it('loads a list into the editor with its derived flags intact', async () => {
    const editor = await page();
    editor.select(list);

    const [line] = editor.lines();

    // The controlled flag comes from the catalogue and is shown, never edited: a ward must not be
    // able to decide a drug is not controlled.
    expect(line.isControlled).toBe(true);
    expect(line.parQuantity).toBe(10);
    expect(editor.isNew()).toBe(false);
  });

  it('refuses to save a maximum below its par level, and says which product', async () => {
    const editor = await page();
    editor.select(list);

    editor.setMax(editor.lines()[0], 5);

    // A top-up would be proposed and then refused by its own ceiling on every run. Cheaper to catch
    // here than to leave a ward wondering why it never gets restocked.
    expect(editor.invalidLine()).toBe('floorStockLists.maxBelowPar');
    expect(editor.canSave()).toBe(false);
  });

  it('will not save a list with no products', async () => {
    const editor = await page();
    editor.select(list);

    editor.removeLine(editor.lines()[0]);

    expect(editor.lines()).toHaveLength(0);
    expect(editor.canSave()).toBe(false);
  });

  it('ignores a product that is already on the list rather than adding a second par level', async () => {
    const editor = await page();
    editor.select(list);

    editor.addProduct({ id: 'prod-1', code: 'MOR-10', brandNameEn: 'Morphine 10mg' });

    expect(editor.lines()).toHaveLength(1);
  });

  it('sends the whole list, with only the three fields the server accepts per line', async () => {
    const editor = await page();
    editor.select(list);

    editor.setPar(editor.lines()[0], 15);
    editor.save();

    const request = saveList.mock.calls[0][0] as SaveFloorStockListRequest;

    expect(request.id).toBe('list-1');
    expect(request.wardId).toBe('ward-1');
    expect(request.destinationWarehouseId).toBe('wh-1');

    // The derived flags are deliberately absent: the server re-reads them from the catalogue and
    // drops products that are no longer approved (HIS-093).
    expect(request.lines).toEqual([{ medicationProductId: 'prod-1', parQuantity: 15, maxQuantity: 20 }]);
  });

  it('starts a new list empty, and only then lets the ward be chosen', async () => {
    const editor = await page();
    editor.select(list);
    editor.startNew();

    expect(editor.selectedId()).toBeNull();
    expect(editor.isNew()).toBe(true);
    expect(editor.lines()).toHaveLength(0);

    // Nothing to save until a ward, a pharmacy, a destination and at least one product are chosen.
    expect(editor.canSave()).toBe(false);
  });
});
