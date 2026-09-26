import { Component, signal } from '@angular/core';
import { ComponentFixture, TestBed } from '@angular/core/testing';
import { FormControl, ReactiveFormsModule } from '@angular/forms';
import { AutocompleteComponent } from './autocomplete.component';

interface Lot {
  id: string;
  lotNumber: string;
}

@Component({
  imports: [AutocompleteComponent, ReactiveFormsModule],
  template: `
    <gl-autocomplete
      [formControl]="control"
      [label]="label()"
      [required]="required()"
      [hint]="hint()"
      [errorMessage]="error()"
      [suggestions]="suggestions()"
      optionLabel="lotNumber"
      (queryChange)="queries.push($event)"
    />
  `,
})
class HostComponent {
  readonly control = new FormControl<Lot | null>(null);
  readonly label = signal('Lot');
  readonly required = signal(false);
  readonly hint = signal<string | null>(null);
  readonly error = signal<string | null>(null);
  readonly suggestions = signal<Lot[]>([]);
  readonly queries: string[] = [];
}

/**
 * What the wrapper promises beyond PrimeNG: the label/required/hint/error chrome that lines it up
 * with gl-input and gl-select, and -- the part the structured-data policy depends on -- that the
 * form only ever receives a selected suggestion or null, never the text somebody typed.
 */
describe('AutocompleteComponent', () => {
  let fixture: ComponentFixture<HostComponent>;
  let host: HostComponent;

  const query = (selector: string) => fixture.nativeElement.querySelector(selector) as HTMLElement | null;

  beforeEach(async () => {
    // The suggestion overlay asks matchMedia for its breakpoint; jsdom has none.
    Object.defineProperty(window, 'matchMedia', {
      writable: true,
      value: (query: string) => ({ matches: false, media: query, addEventListener: () => undefined, removeEventListener: () => undefined }),
    });

    await TestBed.configureTestingModule({ imports: [HostComponent] }).compileComponents();

    fixture = TestBed.createComponent(HostComponent);
    host = fixture.componentInstance;
    fixture.detectChanges();
  });

  afterEach(() => fixture.destroy());

  it('renders the label with the required marker, wired to the input', () => {
    host.required.set(true);
    fixture.detectChanges();

    const label = query('.gl-autocomplete__label') as HTMLLabelElement;
    const input = query('input') as HTMLInputElement;

    expect(label.textContent).toContain('Lot');
    expect(query('.gl-autocomplete__required')?.textContent).toBe('*');
    expect(label.htmlFor).toBe(input.id);
  });

  it('shows the hint until there is an error, then the error instead', () => {
    host.hint.set('Only lots on hand are listed');
    fixture.detectChanges();

    expect(query('.gl-autocomplete__hint')?.textContent).toContain('Only lots on hand');
    expect(query('.gl-autocomplete__error')).toBeNull();

    host.error.set('Pick a lot');
    fixture.detectChanges();

    expect(query('.gl-autocomplete__error')?.textContent).toContain('Pick a lot');
    expect(query('.gl-autocomplete__hint')).toBeNull();
  });

  it('hands the query to the host and shows what the host answers with', async () => {
    jest.useFakeTimers();
    const input = query('input') as HTMLInputElement;

    input.value = 'LOT-A';
    input.dispatchEvent(new Event('input'));
    // PrimeNG debounces completeMethod (300 ms by default) so a fast typist does not query per key.
    jest.advanceTimersByTime(400);
    fixture.detectChanges();
    jest.useRealTimers();

    expect(host.queries).toContain('LOT-A');

    host.suggestions.set([{ id: '1', lotNumber: 'LOT-A1' }, { id: '2', lotNumber: 'LOT-A2' }]);
    fixture.detectChanges();
    await fixture.whenStable();

    expect(document.body.textContent).toContain('LOT-A1');
  });

  it('never gives the form the typed text -- only a selected suggestion or null', () => {
    const component = fixture.debugElement.query((el) => el.name === 'gl-autocomplete').componentInstance as AutocompleteComponent;
    const change = component as unknown as { onValueChange: (v: unknown) => void };

    change.onValueChange('LOT');
    expect(host.control.value).toBeNull();

    const lot: Lot = { id: '1', lotNumber: 'LOT-A1' };
    change.onValueChange(lot);
    expect(host.control.value).toBe(lot);

    change.onValueChange(null);
    expect(host.control.value).toBeNull();
  });

  it('reflects a value written by the form', async () => {
    const lot: Lot = { id: '9', lotNumber: 'LOT-Z' };
    host.control.setValue(lot);
    fixture.detectChanges();
    await fixture.whenStable();
    fixture.detectChanges();

    expect((query('input') as HTMLInputElement).value).toBe('LOT-Z');
  });

  it('disables with the form control', () => {
    host.control.disable();
    fixture.detectChanges();

    expect((query('input') as HTMLInputElement).disabled).toBe(true);
  });
});
