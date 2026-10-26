import { Component, signal } from '@angular/core';
import { ComponentFixture, TestBed } from '@angular/core/testing';
import { provideHttpClient } from '@angular/common/http';
import { provideHttpClientTesting } from '@angular/common/http/testing';
import { By } from '@angular/platform-browser';
import { TranslateService } from '@ngx-translate/core';
import { MessageService } from 'primeng/api';
import { Table, TableCheckbox } from 'primeng/table';
import { GREENLAND_APP_CONFIG } from '../../config/api-config.token';
import type { GreenLandAppConfig } from '../../config/api-config.model';
import { DataTableComponent } from './data-table.component';
import { DataTableCellDirective } from './data-table-cell.directive';
import { DataTableExpansionDirective } from './table-expansion.directive';
import type { DataTableColumn, DataTableRowAction } from './data-table.models';

const testConfig: GreenLandAppConfig = {
  apiBaseUrl: 'http://localhost:5080/api/v1',
  shellUrl: 'http://localhost:4200',
  moduleCode: 'test',
  production: false,
};

interface Row {
  id: string;
  code: string;
  name: string;
}

const ROWS: Row[] = [
  { id: 'r1', code: 'A', name: 'Alpha' },
  { id: 'r2', code: 'B', name: 'Beta' },
];

const COLUMNS: DataTableColumn<Row>[] = [
  { key: 'code', header: 'Code', alwaysVisible: true },
  { key: 'name', header: 'Name' },
];

@Component({
  imports: [DataTableComponent, DataTableCellDirective, DataTableExpansionDirective],
  template: `
    <gl-data-table
      [items]="ROWS"
      [columns]="COLUMNS"
      [lazy]="false"
      [rowKey]="'id'"
      [totals]="totals()"
      [totalsLabel]="totalsLabel()"
      [rowClass]="rowClass()"
      [expandable]="expandable()"
      [virtualScroll]="virtualScroll()"
      [virtualScrollItemSize]="30"
      [rowActions]="rowActions()"
      [selectable]="selectable()"
      [selection]="selection()"
      [selectionDisabled]="selectionDisabled()"
      (rowExpand)="expanded.push($event)"
      (rowCollapse)="collapsed.push($event)"
      (selectionChange)="selection.set($event)"
    >
      <ng-template glExpansion let-row>{{ row.name }} detail</ng-template>
    </gl-data-table>
  `,
})
class HostComponent {
  readonly ROWS = ROWS;
  readonly COLUMNS = COLUMNS;
  readonly totals = signal<Readonly<Record<string, string>> | null>(null);
  readonly totalsLabel = signal<string | null>(null);
  readonly rowClass = signal<((row: Row) => string) | null>(null);
  readonly expandable = signal(false);
  readonly virtualScroll = signal(false);
  readonly rowActions = signal<readonly DataTableRowAction<Row>[]>([]);
  readonly selectable = signal(false);
  readonly selection = signal<readonly Row[]>([]);
  readonly selectionDisabled = signal<((row: Row) => boolean) | null>(null);
  readonly expanded: Row[] = [];
  readonly collapsed: Row[] = [];
}

/**
 * Four gaps closed on the shared table so the apps paused behind them (billing/inventory/pharmacy/
 * emr) can resume the gl-data-table migration: a totals/summary footer row, a per-row CSS class
 * hook, virtual scroll passthrough, and row-expand/collapse events.
 */
describe('DataTableComponent', () => {
  let fixture: ComponentFixture<HostComponent>;
  let host: HostComponent;

  beforeEach(async () => {
    await TestBed.configureTestingModule({
      imports: [HostComponent],
      providers: [
        provideHttpClient(),
        provideHttpClientTesting(),
        { provide: GREENLAND_APP_CONFIG, useValue: testConfig },
        { provide: TranslateService, useValue: { instant: (key: string) => key, currentLang: () => 'en' } },
        MessageService,
      ],
    }).compileComponents();

    fixture = TestBed.createComponent(HostComponent);
    host = fixture.componentInstance;
    fixture.detectChanges();
  });

  function dataRows(): HTMLElement[] {
    return Array.from(fixture.nativeElement.querySelectorAll('.p-datatable-tbody > tr'));
  }

  function tableInstance(): Table<Row> {
    return fixture.debugElement.query(By.directive(Table)).componentInstance as Table<Row>;
  }

  it('renders no totals row when totals is not set', () => {
    expect(fixture.nativeElement.querySelector('.gl-data-table__totals-row')).toBeNull();
  });

  it('renders a totals row with the label in the first column and values matching column keys', () => {
    host.totals.set({ name: '42' });
    fixture.detectChanges();

    const cells: HTMLElement[] = Array.from(fixture.nativeElement.querySelectorAll('.gl-data-table__totals-row > td'));
    expect(cells.map((cell) => cell.textContent?.trim())).toEqual(['Total', '42']);
  });

  it('lets the host override the totals label', () => {
    host.totals.set({ name: '7' });
    host.totalsLabel.set('Grand total');
    fixture.detectChanges();

    const firstCell = fixture.nativeElement.querySelector('.gl-data-table__totals-row > td') as HTMLElement;
    expect(firstCell.textContent?.trim()).toBe('Grand total');
  });

  it('applies a per-row class from rowClass() without affecting other rows', () => {
    host.rowClass.set((row) => (row.id === 'r2' ? 'is-critical' : ''));
    fixture.detectChanges();

    const [first, second] = dataRows();
    expect(first.className).not.toContain('is-critical');
    expect(second.className).toContain('is-critical');
  });

  it('passes virtualScroll and virtualScrollItemSize through to the underlying p-table', () => {
    host.virtualScroll.set(true);
    fixture.detectChanges();

    const table = tableInstance();
    expect(table.virtualScroll()).toBe(true);
    expect(table.virtualScrollItemSize()).toBe(30);
    expect(table.scrollable()).toBe(true);
  });

  it('leaves virtualScroll off by default, scrollable false', () => {
    const table = tableInstance();
    expect(table.virtualScroll()).toBeFalsy();
    expect(table.scrollable()).toBeFalsy();
  });

  it('emits rowExpand and rowCollapse when the underlying table fires them', () => {
    host.expandable.set(true);
    fixture.detectChanges();

    const table = tableInstance();
    table.onRowExpand.emit({ originalEvent: new Event('click'), data: ROWS[0] });
    table.onRowCollapse.emit({ originalEvent: new Event('click'), data: ROWS[1] });

    expect(host.expanded).toEqual([ROWS[0]]);
    expect(host.collapsed).toEqual([ROWS[1]]);
  });

  it('reflects a row action\'s loading state on its button without affecting other rows', () => {
    host.rowActions.set([
      { icon: 'pi pi-refresh', label: 'Sync', onClick: jest.fn(), loading: (row: Row) => row.id === 'r1' },
    ]);
    fixture.detectChanges();

    const buttons = fixture.debugElement.queryAll(By.css('.gl-data-table__actions-group p-button'));
    expect(buttons.map((button) => (button.componentInstance as { loading: () => boolean }).loading())).toEqual([true, false]);
  });

  it('renders no checkbox column when selectable is not set', () => {
    expect(fixture.nativeElement.querySelector('p-table-header-checkbox')).toBeNull();
    expect(fixture.nativeElement.querySelector('p-table-checkbox')).toBeNull();
  });

  it('renders a checkbox per row plus a header select-all when selectable, and reports selection changes back', () => {
    host.selectable.set(true);
    fixture.detectChanges();

    expect(fixture.nativeElement.querySelector('p-table-header-checkbox')).not.toBeNull();
    expect(fixture.nativeElement.querySelectorAll('p-table-checkbox').length).toBe(ROWS.length);

    const table = tableInstance();
    table.selection.set([ROWS[1]]);
    fixture.detectChanges();

    expect(host.selection()).toEqual([ROWS[1]]);
    expect(table.selection()).toEqual([ROWS[1]]);
  });

  it('disables one row\'s checkbox via selectionDisabled without affecting the other rows', () => {
    host.selectable.set(true);
    host.selectionDisabled.set((row) => row.id === 'r1');
    fixture.detectChanges();

    const checkboxes = fixture.debugElement.queryAll(By.directive(TableCheckbox));
    expect(checkboxes.map((checkbox) => (checkbox.componentInstance as TableCheckbox<Row>).disabled())).toEqual([true, false]);
  });
});
