import { TestBed } from '@angular/core/testing';
import { TranslateService } from '@ngx-translate/core';
import { of, throwError } from 'rxjs';
import { PharmacyGovernanceService } from '../governance/governance.service';
import { ProfileBreakGlassComponent } from './profile-break-glass.component';

type Internals = {
  reason: { set: (v: string) => void };
  reasonCode: { set: (v: { id: string; code: string; nameEn: string; nameAr: string | null } | null) => void };
  canOpen: () => boolean;
  error: () => string | null;
  open: () => void;
};

describe('ProfileBreakGlassComponent', () => {
  const governance = { openBreakGlass: jest.fn() };

  function create() {
    TestBed.configureTestingModule({
      imports: [ProfileBreakGlassComponent],
      providers: [
        { provide: PharmacyGovernanceService, useValue: governance },
        { provide: TranslateService, useValue: { instant: (key: string) => key, get: (key: string) => of(key), onLangChange: of() } },
      ],
    });
    TestBed.overrideComponent(ProfileBreakGlassComponent, { set: { template: '', imports: [] } });
    const fixture = TestBed.createComponent(ProfileBreakGlassComponent);
    fixture.componentRef.setInput('patientId', 'p1');
    const opened = jest.fn();
    fixture.componentInstance.opened.subscribe(opened);
    return { page: fixture.componentInstance as unknown as Internals, opened };
  }

  beforeEach(() => jest.clearAllMocks());

  it('needs a reason a reviewer can read before it opens anything', () => {
    const { page } = create();
    page.reason.set('   short  ');
    expect(page.canOpen()).toBe(false);
    page.open();
    expect(governance.openBreakGlass).not.toHaveBeenCalled();
  });

  it('records the words and the coded reason, then tells the page to read again', () => {
    governance.openBreakGlass.mockReturnValue(of({ id: 'a1' }));
    const { page, opened } = create();
    page.reasonCode.set({ id: 'r1', code: 'CONSULT', nameEn: 'Requested consultation', nameAr: null });
    page.reason.set('  Ward asked about an interaction with a home medicine  ');
    page.open();
    expect(governance.openBreakGlass).toHaveBeenCalledWith('p1', 'Ward asked about an interaction with a home medicine', 'r1');
    expect(opened).toHaveBeenCalled();
  });

  it('shows the server sentence when the access is refused', () => {
    governance.openBreakGlass.mockReturnValue(throwError(() => ({ message: 'The selected reason is not a break-glass reason.' })));
    const { page, opened } = create();
    page.reason.set('Ward asked about an interaction with a home medicine');
    page.open();
    expect(page.error()).toBe('The selected reason is not a break-glass reason.');
    expect(opened).not.toHaveBeenCalled();
  });
});
