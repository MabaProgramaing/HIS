import { Component, signal } from '@angular/core';
import { ComponentFixture, TestBed } from '@angular/core/testing';
import { provideRouter } from '@angular/router';
import {
  AvailabilityLot,
  AvailabilityPanelComponent,
  AvailabilityPanelLabels,
  AvailabilityQuantities,
} from './availability-panel.component';

const labels: AvailabilityPanelLabels = {
  available: 'Available',
  reserved: 'Reserved',
  quarantined: 'Quarantined',
  damaged: 'Damaged',
  expired: 'Expired',
  inTransit: 'In transit',
  lots: 'Eligible lots',
  lot: 'Lot',
  expiry: 'Expiry',
  manufacturer: 'Manufacturer',
  quantity: 'Quantity',
  fefo: 'FEFO',
  nearExpiry: 'Near expiry',
  noLots: 'No eligible lots.',
  alternatives: 'Other locations',
  noAlternatives: 'Held nowhere else.',
  asOf: 'As of',
};

@Component({
  imports: [AvailabilityPanelComponent],
  template: `
    <gl-availability-panel
      [quantities]="quantities()"
      unit="Box"
      dispensingUnit="Tablet"
      [lots]="lots()"
      [alternatives]="[{ id: 'b', name: 'Inpatient B', quantity: 25 }]"
      [labels]="labels"
      [compact]="compact()"
      [selectable]="true"
      (lotSelected)="picked = $event"
    />
  `,
})
class HostComponent {
  readonly labels = labels;
  readonly quantities = signal<AvailabilityQuantities | null>(null);
  readonly lots = signal<AvailabilityLot[]>([]);
  readonly compact = signal(false);
  picked: AvailabilityLot | null = null;
}

/**
 * HIS-072 (spec §8.1, §9): the panel shows six figures and nothing editable, skeletons until the
 * numbers arrive, the FEFO lot first and marked, and a compact form for a board card.
 */
describe('AvailabilityPanelComponent', () => {
  let fixture: ComponentFixture<HostComponent>;
  let host: HostComponent;

  beforeEach(async () => {
    await TestBed.configureTestingModule({ imports: [HostComponent], providers: [provideRouter([])] }).compileComponents();
    fixture = TestBed.createComponent(HostComponent);
    host = fixture.componentInstance;
    await fixture.whenStable();
  });

  it('shows skeletons, not zeros, until the quantities arrive', () => {
    expect(fixture.nativeElement.querySelectorAll('p-skeleton').length).toBeGreaterThanOrEqual(6);
    expect(fixture.nativeElement.querySelectorAll('.gl-availability__figure').length).toBe(6);
  });

  it('renders the six figures with their unit and no input of any kind', async () => {
    host.quantities.set({ available: 40, reserved: 10, quarantined: 15, damaged: 5, expired: 10, inTransit: 12 });
    fixture.detectChanges();
    await fixture.whenStable();

    const values = Array.from(fixture.nativeElement.querySelectorAll('.gl-availability__figure dd')).map((dd) =>
      (dd as HTMLElement).textContent?.replace(/\s+/g, ' ').trim(),
    );
    expect(values).toEqual(['40 Box', '10 Box', '15 Box', '5 Box', '10 Box', '12 Box']);
    expect(fixture.nativeElement.querySelectorAll('input, button, select, textarea').length).toBe(0);
    expect(fixture.nativeElement.textContent).toContain('No eligible lots.');
    expect(fixture.nativeElement.textContent).toContain('Inpatient B');
  });

  it('lists lots in the order given, marks the FEFO suggestion and hands a picked lot back', async () => {
    host.quantities.set({ available: 40, reserved: 0, quarantined: 0, damaged: 0, expired: 0, inTransit: 0 });
    host.lots.set([
      { id: 'soon', lotNumber: 'LOT-SOON', expiryDate: '2026-07-31', manufacturerName: 'Acme', quantity: 10, dispensingQuantity: 100, isFefoSuggestion: true, isNearExpiry: true },
      { id: 'good', lotNumber: 'LOT-GOOD', expiryDate: '2027-06-30', manufacturerName: null, quantity: 30, dispensingQuantity: 300, isFefoSuggestion: false, isNearExpiry: false },
    ]);
    fixture.detectChanges();
    await fixture.whenStable();

    const rows: HTMLTableRowElement[] = Array.from(fixture.nativeElement.querySelectorAll('tr.gl-availability__lot'));
    expect(rows.map((r) => r.cells[0].textContent?.trim())).toEqual(['LOT-SOON FEFO', 'LOT-GOOD']);
    expect(rows[0].className).toContain('gl-availability__lot--fefo');
    expect(rows[0].className).toContain('gl-availability__lot--near-expiry');
    expect(rows[1].cells[2].textContent?.trim()).toBe('—');
    expect(rows[0].cells[3].textContent?.replace(/\s+/g, '')).toBe('10Box=100Tablet');

    rows[1].click();
    expect(host.picked?.lotNumber).toBe('LOT-GOOD');
  });

  it('in compact form shows only the figures', async () => {
    host.quantities.set({ available: 1, reserved: 0, quarantined: 0, damaged: 0, expired: 0, inTransit: 0 });
    host.compact.set(true);
    fixture.detectChanges();
    await fixture.whenStable();

    expect(fixture.nativeElement.querySelectorAll('.gl-availability__figure').length).toBe(6);
    expect(fixture.nativeElement.querySelector('table')).toBeNull();
    expect(fixture.nativeElement.textContent).not.toContain('Other locations');
  });
});
