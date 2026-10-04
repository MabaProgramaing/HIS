import { TestBed } from '@angular/core/testing';
import { provideHttpClient } from '@angular/common/http';
import { provideHttpClientTesting } from '@angular/common/http/testing';
import { TranslateService } from '@ngx-translate/core';
import { of } from 'rxjs';
import { MedicationConceptLookup } from '../medications/medication.models';
import { HighAlertService } from '../high-alert/high-alert.service';
import { MedicationService } from '../medications/medication.service';
import { MedicationPickerComponent } from './medication-picker.component';

const amoxicillin: MedicationConceptLookup = {
  id: 'c-1',
  code: 'AMOX-500',
  genericNameEn: 'Amoxicillin',
  genericNameAr: null,
  strengthDisplay: '500 mg',
  doseForm: 'Capsule',
  isControlled: false,
  isHighAlert: false,
  isHazardous: false,
  lasaGroupItemId: 'lasa-1',
  formularyStatus: 'Formulary',
  requiresFormularyApproval: false,
};

type Internals = {
  search: (query: string) => void;
  select: (value: unknown) => void;
  suggestions: () => MedicationConceptLookup[];
  value: () => MedicationConceptLookup | null;
};

/**
 * HIS-071 (spec §7): the one medication picker is server-side and bounded -- every keystroke asks
 * the search endpoint for at most twenty rows -- and hands the form a lookup row or null, never
 * the text that was typed.
 */
describe('MedicationPickerComponent (HIS-071)', () => {
  const search = jest.fn();

  beforeEach(() => {
    search.mockReset().mockReturnValue(of([amoxicillin]));

    TestBed.configureTestingModule({
      imports: [MedicationPickerComponent],
      providers: [
        provideHttpClient(),
        provideHttpClientTesting(),
        { provide: MedicationService, useValue: { search } },
        { provide: HighAlertService, useValue: { advisories: () => of([]) } },
        {
          provide: TranslateService,
          useValue: { instant: (key: string) => key, currentLang: () => 'en', onLangChange: of(), get: (key: string) => of(key) },
        },
      ],
    }).overrideComponent(MedicationPickerComponent, { set: { template: '', imports: [] } });
  });

  it('searches server-side, capped at twenty rows, with the host filters', async () => {
    await TestBed.compileComponents();
    const fixture = TestBed.createComponent(MedicationPickerComponent);
    fixture.componentRef.setInput('isControlled', true);
    fixture.componentRef.setInput('therapeuticClassItemId', 'class-1');
    const picker = fixture.componentInstance as unknown as Internals;

    picker.search('amox');

    expect(search).toHaveBeenCalledWith('amox', {
      limit: 20,
      isControlled: true,
      therapeuticClassItemId: 'class-1',
      includeInactive: false,
    });
    expect(picker.suggestions()).toEqual([amoxicillin]);
  });

  it('hands the form the chosen row, and null for typed text or a clear', async () => {
    await TestBed.compileComponents();
    const fixture = TestBed.createComponent(MedicationPickerComponent);
    const picker = fixture.componentInstance as unknown as Internals;
    const changes: (MedicationConceptLookup | null)[] = [];
    const emitted: (MedicationConceptLookup | null)[] = [];
    fixture.componentInstance.registerOnChange((value) => changes.push(value));
    fixture.componentInstance.selected.subscribe((value) => emitted.push(value));

    picker.select(amoxicillin);
    picker.select('amox');
    picker.select(null);

    expect(changes).toEqual([amoxicillin, null, null]);
    expect(emitted).toEqual([amoxicillin, null, null]);
    expect(picker.value()).toBeNull();
  });

  it('shows a preset value without searching', async () => {
    await TestBed.compileComponents();
    const fixture = TestBed.createComponent(MedicationPickerComponent);
    const picker = fixture.componentInstance as unknown as Internals;

    fixture.componentInstance.writeValue(amoxicillin);

    expect(picker.value()).toEqual(amoxicillin);
    expect(search).not.toHaveBeenCalled();
  });
});
