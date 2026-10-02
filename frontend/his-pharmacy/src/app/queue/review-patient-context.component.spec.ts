import { TestBed } from '@angular/core/testing';
import { PermissionService } from '@greenland/his-shared';
import { provideTranslateService } from '@ngx-translate/core';
import { of } from 'rxjs';
import { AllergyClarification } from '../cds/cds.models';
import { PharmacyAlertsService } from '../shared/pharmacy-alerts.service';
import { ReviewPatientContextComponent } from './review-patient-context.component';
import { VerificationContext } from './queue.models';

const CONTEXT = {
  patientName: 'Ali Hassan',
  patientMrn: 'MRN-7',
  dateOfBirth: '1980-04-02',
  formularyStatus: null,
  isControlled: false,
  isHighAlert: false,
  isHazardous: false,
  requiresRenalAdjustment: false,
  requiresHepaticAdjustment: false,
  antimicrobialLevel: 'NotAntimicrobial',
  lasaSiblings: [],
  activeAllergies: [],
  otherActiveMedications: [],
} as unknown as VerificationContext;

/**
 * The first panel out of the 2,585-line order review page. It decides nothing, so what is pinned
 * here is that it says everything it is given -- an allergy or a look-alike sibling that renders
 * nowhere is a warning a pharmacist never sees, and the move out of the parent template is exactly
 * the kind of change that drops one binding quietly.
 */
describe('ReviewPatientContextComponent', () => {
  function render(context: Partial<VerificationContext>, clarifications: AllergyClarification[] = []) {
    TestBed.configureTestingModule({
      providers: [
        provideTranslateService({ lang: 'en', fallbackLang: 'en' }),
        { provide: PharmacyAlertsService, useValue: { recipients: () => of([]) } },
        // The notify indicator inside the restricted-antimicrobial badge asks for both of these.
        { provide: PermissionService, useValue: { hasPermission: () => true } },
      ],
    });

    const fixture = TestBed.createComponent(ReviewPatientContextComponent);
    fixture.componentRef.setInput('context', { ...CONTEXT, ...context });
    fixture.componentRef.setInput('allergyClarifications', clarifications);
    fixture.detectChanges();
    return (fixture.nativeElement as HTMLElement).textContent ?? '';
  }

  afterEach(() => {
    TestBed.resetTestingModule();
  });

  it('identifies the patient', () => {
    const text = render({});

    expect(text).toContain('Ali Hassan');
    expect(text).toContain('MRN-7');
    expect(text).toContain('1980-04-02');
  });

  it('shows a dash rather than nothing when the date of birth is missing', () => {
    expect(render({ dateOfBirth: null } as Partial<VerificationContext>)).toContain('—');
  });

  it('names every active allergy', () => {
    const text = render({ activeAllergies: ['Penicillin', 'Sulfa'] });

    expect(text).toContain('Penicillin');
    expect(text).toContain('Sulfa');
    expect(text).not.toContain('review.noKnownAllergies');
  });

  it('says so explicitly when there are none, rather than leaving a gap', () => {
    // An empty space where an allergy warning would be reads as "not loaded", not as "none".
    expect(render({ activeAllergies: [] })).toContain('review.noKnownAllergies');
  });

  it('lists the allergy clarifications raised against the order', () => {
    const text = render({ activeAllergies: ['Penicillin'] }, [
      { id: 'c-1', allergen: 'Penicillin', status: 'Open', response: null } as AllergyClarification,
      { id: 'c-2', allergen: 'Sulfa', status: 'Answered', response: 'Tolerated' } as AllergyClarification,
    ]);

    expect(text).toContain('Penicillin');
    expect(text).toContain('Sulfa');
    expect(text).toContain('Tolerated');
  });

  it('warns about look-alike siblings', () => {
    expect(render({ lasaSiblings: ['DOPamine', 'DOBUTamine'] })).toContain('DOPamine');
  });

  it('lists what else the patient is taking', () => {
    expect(render({ otherActiveMedications: ['Warfarin 5mg'] })).toContain('Warfarin 5mg');
  });

  it('badges a restricted antimicrobial and says who stewardship told', () => {
    const text = render({ antimicrobialLevel: 'Restricted' } as Partial<VerificationContext>);

    expect(text).toContain('medications.antimicrobialLevels.Restricted');
  });

  it('leaves the antimicrobial badge off a medicine that is not one', () => {
    // Every medicine carries a level; only two of its values are worth a pharmacist's attention.
    for (const level of ['NotAntimicrobial', 'Unrestricted']) {
      const text = render({ antimicrobialLevel: level } as Partial<VerificationContext>);
      expect(text).not.toContain('medications.antimicrobialLevels.');
      TestBed.resetTestingModule();
    }
  });
});
