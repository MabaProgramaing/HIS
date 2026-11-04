import { Component, input, output } from '@angular/core';
import { ComponentFixture, TestBed } from '@angular/core/testing';
import { ActivatedRoute, Router, convertToParamMap } from '@angular/router';
import { provideHttpClient } from '@angular/common/http';
import { provideHttpClientTesting } from '@angular/common/http/testing';
import { GREENLAND_APP_CONFIG, LanguageService, PermissionService, ToastService, type GreenLandAppConfig } from '@greenland/his-shared';
import { provideTranslateService } from '@ngx-translate/core';
import { MessageService } from 'primeng/api';
import { of } from 'rxjs';
import { InventoryFormPageComponent } from '../shared/inventory-form-page.component';
import { InventoryPageComponent } from '../shared/inventory-page.component';
import { ItemFormPage } from './item-form.page';
import { Item } from './item.models';
import { ItemService } from './item.service';

// The two page frames drag in the app shell, the nav and the alert feed. None of that is what this
// spec is about; what matters is that the form still talks to the frame through the same outputs,
// so the stubs keep the selectors and the `submitted` output and nothing else.
@Component({ selector: 'his-inventory-page', template: '<ng-content />' })
class InventoryPageStub {
  readonly bare = input<boolean | string>(false);
}

@Component({ selector: 'his-inventory-form-page', template: '<ng-content /><ng-content select="[secondary-actions]" />' })
class InventoryFormPageStub {
  readonly title = input('');
  readonly subtitle = input('');
  readonly backLink = input('');
  readonly backLabel = input('');
  readonly saving = input(false);
  readonly submitDisabled = input(false);
  readonly submitted = output<void>();
  readonly cancelled = output<void>();
}

const testConfig: GreenLandAppConfig = {
  apiBaseUrl: 'http://localhost:5080/api/v1',
  shellUrl: 'http://localhost:4200',
  moduleCode: 'test',
  production: false,
};

const existingItem: Item = {
  id: 'item-1',
  code: 'GLV-100',
  name: 'Nitrile Gloves',
  arabicName: null,
  description: null,
  barcode: 'INTERNAL-0001',
  gtin: '05901234123457',
  udiDeviceIdentifier: null,
  udiIssuingAgency: null,
  categoryId: 'cat-1',
  categoryName: 'Consumables',
  categoryArabicName: null,
  baseUomId: 'uom-1',
  baseUomCode: 'EA',
  lotTrackingRequired: true,
  expiryTrackingRequired: false,
  serialTrackingRequired: false,
  manufacturerId: null,
  type: 'Consumable',
  minQuantity: 10,
  unitsPerCarton: null,
  isActive: true,
  createdAt: '2026-01-01T00:00:00Z',
  tags: [],
};

describe('ItemFormPage', () => {
  let fixture: ComponentFixture<ItemFormPage>;
  let itemService: jest.Mocked<Pick<ItemService, 'listCategories' | 'listUnitsOfMeasure' | 'listTags' | 'getById' | 'create' | 'update' | 'listUnitConversions'>>;
  let router: { navigate: jest.Mock };

  async function setUp(routeId: string | null): Promise<void> {
    itemService = {
      listCategories: jest.fn(() => of([{ id: 'cat-1', code: 'CONS', name: 'Consumables', arabicName: null, isActive: true }])),
      listUnitsOfMeasure: jest.fn(() => of([{ id: 'uom-1', code: 'EA', name: 'Each', arabicName: null, isActive: true }])),
      listTags: jest.fn(() => of([])),
      getById: jest.fn(() => of(existingItem)),
      create: jest.fn(() => of({ id: 'new-item' })),
      update: jest.fn(() => of(undefined)),
      listUnitConversions: jest.fn(() => of([])),
    };
    router = { navigate: jest.fn() };

    await TestBed.configureTestingModule({
      imports: [ItemFormPage],
      providers: [
        provideTranslateService({ lang: 'en', fallbackLang: 'en' }),
        provideHttpClient(),
        provideHttpClientTesting(),
        { provide: GREENLAND_APP_CONFIG, useValue: testConfig },
        MessageService,
        { provide: ItemService, useValue: itemService },
        { provide: ToastService, useValue: { success: jest.fn(), error: jest.fn() } },
        { provide: PermissionService, useValue: { hasPermission: () => true } },
        { provide: LanguageService, useValue: { language: () => 'en' } },
        { provide: Router, useValue: router },
        { provide: ActivatedRoute, useValue: { snapshot: { paramMap: convertToParamMap(routeId ? { id: routeId } : {}) } } },
      ],
    })
      .overrideComponent(ItemFormPage, {
        remove: { imports: [InventoryPageComponent, InventoryFormPageComponent] },
        add: { imports: [InventoryPageStub, InventoryFormPageStub] },
      })
      .compileComponents();

    fixture = TestBed.createComponent(ItemFormPage);
    fixture.detectChanges();
  }

  /** Submits the way a person does: through the frame's Save, not by calling into the component. */
  function submitThroughFrame(): void {
    const frame = fixture.debugElement.query((el) => el.name === 'his-inventory-form-page');
    (frame.componentInstance as InventoryFormPageStub).submitted.emit();
    fixture.detectChanges();
  }

  afterEach(() => fixture.destroy());

  it('creates an item with the same DTO the API expects, identifiers included', async () => {
    await setUp(null);

    fixture.componentInstance['form'].patchValue({
      code: 'glv-100',
      name: 'Nitrile Gloves',
      categoryId: 'cat-1',
      baseUomId: 'uom-1',
      gtin: '5901234123457',
      lotTrackingRequired: true,
    });
    fixture.detectChanges();

    submitThroughFrame();

    expect(itemService.create).toHaveBeenCalledTimes(1);

    const [request, idempotencyKey] = itemService.create.mock.calls[0];

    expect(request).toEqual(
      expect.objectContaining({
        code: 'glv-100',
        name: 'Nitrile Gloves',
        categoryId: 'cat-1',
        baseUomId: 'uom-1',
        barcode: null,
        gtin: '5901234123457',
        udiDeviceIdentifier: null,
        udiIssuingAgency: null,
        type: 'Consumable',
        lotTrackingRequired: true,
        expiryTrackingRequired: false,
        serialTrackingRequired: false,
        manufacturerId: null,
        minQuantity: null,
        unitsPerCarton: null,
      }),
    );
    expect(idempotencyKey).toEqual(expect.any(String));
    expect(router.navigate).toHaveBeenCalledWith(['/items']);
  });

  it('loads an existing item into the form and updates it with the same DTO', async () => {
    await setUp('item-1');

    expect(itemService.getById).toHaveBeenCalledWith('item-1');
    expect(fixture.componentInstance['form'].getRawValue()).toEqual(
      expect.objectContaining({ code: 'GLV-100', name: 'Nitrile Gloves', gtin: '05901234123457', barcode: 'INTERNAL-0001' }),
    );

    submitThroughFrame();

    expect(itemService.update).toHaveBeenCalledTimes(1);
    expect(itemService.update.mock.calls[0][0]).toEqual(
      expect.objectContaining({
        id: 'item-1',
        name: 'Nitrile Gloves',
        categoryId: 'cat-1',
        baseUomId: 'uom-1',
        barcode: 'INTERNAL-0001',
        gtin: '05901234123457',
        lotTrackingRequired: true,
        minQuantity: 10,
      }),
    );
    expect(itemService.create).not.toHaveBeenCalled();
  });

  it('refuses to submit a GTIN that fails its check digit', async () => {
    await setUp(null);

    fixture.componentInstance['form'].patchValue({
      code: 'X',
      name: 'X',
      categoryId: 'cat-1',
      baseUomId: 'uom-1',
      gtin: '5901234123456', // last digit wrong
    });
    fixture.detectChanges();

    expect(fixture.componentInstance['form'].invalid).toBe(true);

    submitThroughFrame();

    expect(itemService.create).not.toHaveBeenCalled();
  });

  it('renders the unit conversions as a PrimeNG table rather than a raw one', async () => {
    await setUp('item-1');

    const host = fixture.nativeElement as HTMLElement;

    expect(host.querySelector('gl-data-table.item-form__conversions')).not.toBeNull();
    expect(host.querySelector('table:not(.p-datatable-table)')).toBeNull();
  });
});
