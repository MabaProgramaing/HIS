import { TestBed } from '@angular/core/testing';
import { ToastService } from '@greenland/his-shared';
import { provideTranslateService } from '@ngx-translate/core';
import { of } from 'rxjs';
import { ItemBarcode, LabelTemplate } from '../barcodes/barcode.models';
import { BarcodeService } from '../barcodes/barcode.service';
import { ItemLabelDialogComponent } from './item-label-dialog.component';

// bwip-js is a large dependency and drawing a real code is not what these tests are about; the
// helper that wraps it is tested by what it is -- a try/catch round one call.
jest.mock('./item-label-code', () => ({
  renderItemBarcodeSvg: jest.fn((code: string) => '<svg data-code="' + code + '"></svg>'),
}));

/**
 * The label is composed in the browser, because there is no server-side renderer for an inventory
 * item's label and `BarcodesController` says that is deliberate. That makes two things worth
 * testing: that the sensible template and code are already chosen when the dialog opens, and that
 * the composed markup escapes everything, since it is injected with innerHTML and both the item
 * name and the barcode code come from the server.
 */
const ITEM = { id: 'item-1', code: 'ITEM-1', name: 'Paracetamol 500mg', arabicName: null };

function template(overrides: Partial<LabelTemplate> = {}): LabelTemplate {
  return {
    id: 'tpl-1',
    code: 'SHELF',
    name: 'Shelf label',
    arabicName: null,
    purpose: 'StockLabel',
    symbology: 'Code128',
    widthMm: 50,
    heightMm: 25,
    includeItemName: true,
    includeLotNumber: false,
    includeExpiryDate: false,
    includeQuantity: false,
    footerText: null,
    isDefault: false,
    isActive: true,
    ...overrides,
  };
}

function barcode(overrides: Partial<ItemBarcode> = {}): ItemBarcode {
  return {
    id: 'bc-1',
    itemId: 'item-1',
    itemCode: 'ITEM-1',
    itemName: 'Paracetamol 500mg',
    itemArabicName: null,
    code: '5901234123457',
    type: 'Unit',
    unitsPerScan: 1,
    isPrimary: false,
    isActive: true,
    notes: null,
    ...overrides,
  } as ItemBarcode;
}

interface Internals {
  previewHtml: () => string | null;
  error: () => string | null;
  selectedTemplate: () => LabelTemplate | null;
  selectedBarcode: () => ItemBarcode | null;
  templateId: () => string | null;
  barcodeId: () => string | null;
}

describe('ItemLabelDialogComponent', () => {
  const barcodes = { list: jest.fn(), listTemplates: jest.fn() };

  function open(templates: LabelTemplate[], codes: ItemBarcode[], item = ITEM) {
    barcodes.listTemplates.mockReturnValue(of(templates));
    barcodes.list.mockReturnValue(of(codes));

    const fixture = TestBed.createComponent(ItemLabelDialogComponent);
    fixture.componentRef.setInput('item', item);
    fixture.detectChanges();
    fixture.componentInstance.visible.set(true);
    fixture.detectChanges();
    return fixture;
  }

  beforeEach(() => {
    jest.clearAllMocks();
    TestBed.configureTestingModule({
      providers: [
        provideTranslateService({ lang: 'en', fallbackLang: 'en' }),
        { provide: BarcodeService, useValue: barcodes },
        { provide: ToastService, useValue: { success: jest.fn(), error: jest.fn(), info: jest.fn() } },
      ],
    });
  });

  afterEach(() => TestBed.resetTestingModule());

  it('reads nothing until it is opened: most visits to the item never print a label', () => {
    barcodes.listTemplates.mockReturnValue(of([]));
    barcodes.list.mockReturnValue(of([]));
    const fixture = TestBed.createComponent(ItemLabelDialogComponent);
    fixture.componentRef.setInput('item', ITEM);
    fixture.detectChanges();

    expect(barcodes.listTemplates).not.toHaveBeenCalled();
    expect(barcodes.list).not.toHaveBeenCalled();
  });

  it('opens on the default template and the primary code', () => {
    const page = open(
      [template({ id: 'tpl-a' }), template({ id: 'tpl-b', isDefault: true })],
      [barcode({ id: 'bc-a' }), barcode({ id: 'bc-b', isPrimary: true })],
    ).componentInstance as unknown as Internals;

    expect(page.templateId()).toBe('tpl-b');
    expect(page.barcodeId()).toBe('bc-b');
  });

  it('ignores retired templates and codes, which cannot be printed', () => {
    const page = open(
      [template({ id: 'tpl-old', isActive: false }), template({ id: 'tpl-new' })],
      [barcode({ id: 'bc-old', isActive: false }), barcode({ id: 'bc-new' })],
    ).componentInstance as unknown as Internals;

    expect(page.selectedTemplate()?.id).toBe('tpl-new');
    expect(page.selectedBarcode()?.id).toBe('bc-new');
  });

  it('draws a scannable code and the human-readable number beneath it', () => {
    const page = open([template()], [barcode()]).componentInstance as unknown as Internals;
    const html = page.previewHtml() ?? '';

    expect(html).toContain('<svg');
    expect(html).toContain('5901234123457');
    expect(html).toContain('Paracetamol 500mg');
    expect(html).toContain('ITEM-1');
  });

  it('leaves the item name off when the template says not to print it', () => {
    const page = open([template({ includeItemName: false })], [barcode()]).componentInstance as unknown as Internals;

    expect(page.previewHtml()).not.toContain('Paracetamol');
    // The code still prints: a label with no identifier at all is not a label.
    expect(page.previewHtml()).toContain('ITEM-1');
  });

  it('does not state the units per scan for a code that stands for a single unit', () => {
    const page = open([template({ includeQuantity: true })], [barcode({ unitsPerScan: 1 })])
      .componentInstance as unknown as Internals;

    expect(page.previewHtml()).not.toContain('perScan');
  });

  it('states the units per scan for a carton code, which is the figure that gets booked wrong', () => {
    const page = open([template({ includeQuantity: true })], [barcode({ unitsPerScan: 24 })])
      .componentInstance as unknown as Internals;

    expect(page.previewHtml()).toContain('24');
  });

  // The markup is injected with innerHTML and both of these arrive from the server.
  it('escapes the item name and the footer rather than letting them become markup', () => {
    const page = open(
      [template({ footerText: '<img src=x onerror=alert(1)>' })],
      [barcode()],
      { ...ITEM, name: 'Evil <script>alert(1)</script>' },
    ).componentInstance as unknown as Internals;

    const html = page.previewHtml() ?? '';
    expect(html).not.toContain('<script>');
    expect(html).not.toContain('<img');
    expect(html).toContain('&lt;script&gt;');
    expect(html).toContain('&lt;img');
  });

  it('says nothing to print until both a template and a code are chosen', () => {
    const page = open([], []).componentInstance as unknown as Internals;
    expect(page.previewHtml()).toBeNull();
  });
});
