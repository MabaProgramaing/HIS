import { TestBed } from '@angular/core/testing';
import { TranslateService } from '@ngx-translate/core';
import { of } from 'rxjs';
import { SubstitutionService } from '../substitution/substitution.service';
import { MedicationAlternative } from './formulary.models';
import { InterchangeProtocolDialogComponent } from './interchange-protocol-dialog.component';

const alternative: MedicationAlternative = {
  id: 'alt-1',
  medicationConceptId: 'ordered',
  medicationGenericName: 'Esomeprazole',
  alternativeConceptId: 'swap',
  alternativeCode: 'PANTO',
  alternativeGenericName: 'Pantoprazole',
  alternativeStrength: '40 mg',
  alternativeType: 'TherapeuticInterchange',
  rank: 1,
  requiresPrescriberApproval: false,
  alternativeFormularyStatus: null,
  notes: null,
  isActive: true,
};

type Internals = {
  addMapping(): void;
  patchMapping(i: number, patch: object): void;
  addCondition(): void;
  patchCondition(i: number, patch: object): void;
  factor: { set(v: number | null): void };
  isComplete(): boolean;
  save(): void;
  mappings(): unknown[];
};

describe('InterchangeProtocolDialogComponent (spec §40)', () => {
  const saveInterchangeProtocol = jest.fn();
  const mg = { id: 'mg', code: 'MG', nameEn: 'mg', nameAr: null };

  function create(): { page: Internals; saved: jest.Mock } {
    saveInterchangeProtocol.mockReset().mockReturnValue(of(undefined));
    TestBed.configureTestingModule({
      imports: [InterchangeProtocolDialogComponent],
      providers: [
        {
          provide: SubstitutionService,
          useValue: {
            interchangeProtocols: () =>
              of([
                {
                  medicationAlternativeId: 'alt-1',
                  doseConversionFactor: 2,
                  conditions: [],
                  doseMappings: [
                    { orderedDose: 20, orderedDoseUnitItemId: 'mg', orderedDoseUnitName: 'mg', alternativeDose: 40, alternativeDoseUnitItemId: 'mg', alternativeDoseUnitName: 'mg', notes: null },
                  ],
                },
              ]),
            saveInterchangeProtocol,
          },
        },
        { provide: TranslateService, useValue: { instant: (k: string) => k, currentLang: () => 'en', get: (k: string) => of(k), onLangChange: of() } },
      ],
    });
    TestBed.overrideComponent(InterchangeProtocolDialogComponent, { set: { template: '', imports: [] } });
    const fixture = TestBed.createComponent(InterchangeProtocolDialogComponent);
    fixture.componentRef.setInput('alternative', alternative);
    fixture.componentInstance.visible.set(true);
    const saved = jest.fn();
    fixture.componentInstance.saved.subscribe(saved);
    fixture.detectChanges();
    return { page: fixture.componentInstance as unknown as Internals, saved };
  }

  it('reads the saved protocol when it opens', () => {
    const { page } = create();
    expect(page.mappings()).toHaveLength(1);
  });

  it('will not save a half-written row, then saves the whole protocol wholesale', () => {
    const { page, saved } = create();

    page.addMapping();
    page.patchMapping(1, { orderedDose: 40, orderedUnit: mg, alternativeDose: 80 });
    expect(page.isComplete()).toBe(false); // the alternative unit is missing

    page.patchMapping(1, { alternativeUnit: mg });
    page.addCondition();
    page.patchCondition(0, { conditionType: 'MinimumAgeYears' });
    expect(page.isComplete()).toBe(false); // an age condition needs its years

    page.patchCondition(0, { numericValue: 18 });
    expect(page.isComplete()).toBe(true);

    page.save();

    expect(saveInterchangeProtocol).toHaveBeenCalledWith({
      medicationAlternativeId: 'alt-1',
      doseConversionFactor: 2,
      conditions: [{ conditionType: 'MinimumAgeYears', numericValue: 18, notes: null }],
      doseMappings: [
        { orderedDose: 20, orderedDoseUnitItemId: 'mg', alternativeDose: 40, alternativeDoseUnitItemId: 'mg', notes: null },
        { orderedDose: 40, orderedDoseUnitItemId: 'mg', alternativeDose: 80, alternativeDoseUnitItemId: 'mg', notes: null },
      ],
    });
    expect(saved).toHaveBeenCalled();
  });
});
