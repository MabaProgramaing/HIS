import { ComponentFixture, TestBed } from '@angular/core/testing';
import { Router, provideRouter } from '@angular/router';
import { TranslateService } from '@ngx-translate/core';
import { signal } from '@angular/core';
import { of } from 'rxjs';
import { ApiClient } from '../../http/api-client.service';
import { ApiConfigService } from '../../config/api-config.service';
import { LanguageService } from '../../services/language/language.service';
import { ConfirmDialogService } from '../confirm-dialog/confirm-dialog.service';
import { ToastService } from '../toast/toast.service';
import { ReportsHubComponent, groupReports } from './reports-hub.component';
import { ReportDescriptor, ReportsService } from './reports.service';

const CATALOGUE: ReportDescriptor[] = [
  { key: 'inventory.items', module: 'inventory', area: 'master-data', titleEn: 'Item master', titleAr: 'دليل الأصناف', descriptionEn: 'The catalogue.', descriptionAr: 'الدليل.', route: '/inventory/items', exportPath: '/inventory/items', permissionCode: 'inventory:items:read', supportsPrint: true },
  { key: 'inventory.stock-overview', module: 'inventory', area: 'stock', titleEn: 'Stock overview', titleAr: 'نظرة عامة', descriptionEn: 'On hand.', descriptionAr: 'المتوفر.', route: '/inventory/stock-overview', exportPath: null, permissionCode: 'inventory:ledger:read', supportsPrint: true },
  { key: 'pharmacy.analytics', module: 'pharmacy', area: 'analytics', titleEn: 'Pharmacy analytics', titleAr: 'تحليلات الصيدلية', descriptionEn: 'Dashboards.', descriptionAr: 'لوحات.', route: '/pharmacy/analytics', exportPath: null, permissionCode: 'pharmacy:analytics:read', supportsPrint: true },
];

/**
 * The hub (HIS-069): the catalogue grouped by area with the caller's saved filters under each
 * report; "run" opens the report in-app or in the other module, a saved filter runs it with its
 * query string, "print" adds ?print=1, an export goes to the list endpoint with the language asked
 * for, and only a report with a list behind it offers CSV.
 */
describe('ReportsHubComponent', () => {
  let fixture: ComponentFixture<ReportsHubComponent>;
  const api = { get: jest.fn(), post: jest.fn(), delete: jest.fn() };
  const toast = { success: jest.fn(), error: jest.fn() };
  const confirm = { confirm: jest.fn() };
  const language = signal('en');

  beforeEach(async () => {
    jest.clearAllMocks();
    language.set('en');
    api.get.mockImplementation((path: string) =>
      path === '/reports'
        ? of(CATALOGUE)
        : of([{ id: 'f1', reportKey: 'inventory.items', name: 'Active only', queryString: 'isActive=true', createdAt: '2026-09-14T00:00:00Z' }]),
    );
    api.delete.mockReturnValue(of(undefined));

    await TestBed.configureTestingModule({
      imports: [ReportsHubComponent],
      providers: [
        provideRouter([]),
        { provide: ApiClient, useValue: api },
        { provide: ApiConfigService, useValue: { moduleCode: 'inventory', apiBaseUrl: 'http://api' } },
        { provide: LanguageService, useValue: { language } },
        { provide: ToastService, useValue: toast },
        { provide: ConfirmDialogService, useValue: confirm },
        { provide: TranslateService, useValue: { instant: (key: string) => key, currentLang: () => 'en' } },
      ],
    }).compileComponents();

    fixture = TestBed.createComponent(ReportsHubComponent);
    await fixture.whenStable();
  });

  function cards(): HTMLElement[] {
    return Array.from(fixture.nativeElement.querySelectorAll('.gl-reports__card'));
  }

  it('groups the catalogue by area and shows saved filters under their report', () => {
    expect(fixture.nativeElement.querySelectorAll('.gl-reports__area')).toHaveLength(3);
    expect(cards()[0].querySelector('.gl-reports__title')?.textContent?.trim()).toBe('Item master');
    expect(cards()[0].querySelector('.gl-reports__filter-run')?.textContent?.trim()).toBe('Active only');
    expect(cards()[1].querySelector('.gl-reports__filter')).toBeNull();
    // CSV only where the report has a list behind it.
    expect(cards()[0].textContent).toContain('CSV · AR');
    expect(cards()[1].textContent).not.toContain('CSV');

    expect(groupReports(CATALOGUE).map((g) => g.area)).toEqual(['master-data', 'stock', 'analytics']);
  });

  it('runs a report in-app, a saved filter with its query string, and print with ?print=1; the other module is a plain navigation', () => {
    const navigate = jest.spyOn(TestBed.inject(Router), 'navigateByUrl').mockResolvedValue(true);
    const service = TestBed.inject(ReportsService);
    const leave = jest.spyOn(service as unknown as { leaveApp: (u: string) => void }, 'leaveApp').mockImplementation(() => undefined);

    (cards()[0].querySelector('.gl-reports__filter-run') as HTMLButtonElement).click();
    expect(navigate).toHaveBeenCalledWith('/items?isActive=true');

    const buttons = (i: number) => Array.from(cards()[i].querySelectorAll('p-button button')) as HTMLButtonElement[];
    buttons(1)[0].click(); // run
    expect(navigate).toHaveBeenCalledWith('/stock-overview');
    buttons(1)[1].click(); // print
    expect(navigate).toHaveBeenCalledWith('/stock-overview?print=1');

    buttons(2)[0].click(); // pharmacy: outside this module
    expect(leave).toHaveBeenCalledWith('/pharmacy/analytics');
  });

  it('exports with the language asked for and saves the file', () => {
    const service = TestBed.inject(ReportsService);
    const exportCsv = jest.spyOn(service, 'exportCsv').mockReturnValue(of(new Blob(['x'])));
    const save = jest.spyOn(service, 'saveBlob').mockImplementation(() => undefined);

    const buttons = Array.from(cards()[0].querySelectorAll('p-button button')) as HTMLButtonElement[];
    buttons[2].click(); // CSV · AR

    expect(exportCsv).toHaveBeenCalledWith('/inventory/items', '', 'ar');
    expect(save).toHaveBeenCalledWith(expect.any(Blob), expect.stringMatching(/^inventory\.items-ar-\d{4}-\d{2}-\d{2}\.csv$/));
    expect(toast.success).toHaveBeenCalled();
  });

  it('deletes a saved filter after confirmation and drops it from the card', async () => {
    confirm.confirm.mockResolvedValue(true);

    (cards()[0].querySelector('.gl-reports__filter-delete') as HTMLButtonElement).click();
    await fixture.whenStable();
    fixture.detectChanges();

    expect(api.delete).toHaveBeenCalledWith('/reports/saved-filters/f1');
    expect(cards()[0].querySelector('.gl-reports__filter')).toBeNull();
  });

  it('titles follow the UI language', async () => {
    language.set('ar');
    fixture.detectChanges();
    await fixture.whenStable();
    expect(cards()[0].querySelector('.gl-reports__title')?.textContent?.trim()).toBe('دليل الأصناف');
  });
});
