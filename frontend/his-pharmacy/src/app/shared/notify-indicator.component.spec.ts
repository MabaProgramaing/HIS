import { TestBed } from '@angular/core/testing';
import { provideHttpClient } from '@angular/common/http';
import { provideHttpClientTesting } from '@angular/common/http/testing';
import { PermissionService } from '@greenland/his-shared';
import { TranslateService } from '@ngx-translate/core';
import { of, throwError } from 'rxjs';
import { NotifyIndicatorComponent, describeRecipients } from './notify-indicator.component';
import { AlertRecipients, PHARMACY_ALERT_EVENTS, PharmacyAlertsService } from './pharmacy-alerts.service';

const routed: AlertRecipients = {
  eventType: PHARMACY_ALERT_EVENTS.recallFollowUpCreated,
  title: 'Recall reached a patient: follow-up to record',
  facilityId: 'alpha',
  isFacilityOverride: true,
  roles: [
    { roleId: 'r1', roleName: 'Infection Control', activeMemberCount: 1 },
    { roleId: 'r2', roleName: 'Pharmacy Manager', activeMemberCount: 2 },
  ],
  activeRecipientCount: 3,
};

type Internals = {
  recipients: () => AlertRecipients | null;
  summary: () => string;
  canRead: boolean;
};

describe('NotifyIndicatorComponent (HIS-057)', () => {
  const recipients = jest.fn();

  function configure(hasPermission: boolean): void {
    recipients.mockReset().mockReturnValue(of(routed));

    TestBed.configureTestingModule({
      imports: [NotifyIndicatorComponent],
      providers: [
        provideHttpClient(),
        provideHttpClientTesting(),
        { provide: PharmacyAlertsService, useValue: { recipients } },
        { provide: PermissionService, useValue: { hasPermission: () => hasPermission } },
        {
          provide: TranslateService,
          useValue: { instant: (key: string) => key, currentLang: () => 'en', onLangChange: of(), get: (key: string) => of(key) },
        },
      ],
    }).overrideComponent(NotifyIndicatorComponent, { set: { template: '', imports: [] } });
  }

  it('describes the recipients as role (count) pairs', () => {
    expect(describeRecipients(routed)).toBe('Infection Control (1), Pharmacy Manager (2)');
  });

  it('asks who the event reaches for the given location and summarises the answer', async () => {
    configure(true);
    await TestBed.compileComponents();
    const fixture = TestBed.createComponent(NotifyIndicatorComponent);
    fixture.componentRef.setInput('eventType', PHARMACY_ALERT_EVENTS.recallFollowUpCreated);
    fixture.componentRef.setInput('pharmacyLocationId', 'loc-1');
    await fixture.whenStable();

    const component = fixture.componentInstance as unknown as Internals;
    expect(recipients).toHaveBeenCalledWith(PHARMACY_ALERT_EVENTS.recallFollowUpCreated, 'loc-1');
    expect(component.recipients()?.activeRecipientCount).toBe(3);
    expect(component.summary()).toBe('Infection Control (1), Pharmacy Manager (2)');
  });

  it('does not ask at all without the permission, and survives a failed lookup', async () => {
    configure(false);
    await TestBed.compileComponents();
    const fixture = TestBed.createComponent(NotifyIndicatorComponent);
    fixture.componentRef.setInput('eventType', PHARMACY_ALERT_EVENTS.restrictedAntimicrobialRequested);
    await fixture.whenStable();

    expect(recipients).not.toHaveBeenCalled();
    expect((fixture.componentInstance as unknown as Internals).canRead).toBe(false);

    TestBed.resetTestingModule();
    configure(true);
    recipients.mockReturnValue(throwError(() => new Error('boom')));
    await TestBed.compileComponents();
    const failing = TestBed.createComponent(NotifyIndicatorComponent);
    failing.componentRef.setInput('eventType', PHARMACY_ALERT_EVENTS.restrictedAntimicrobialRequested);
    await failing.whenStable();

    expect((failing.componentInstance as unknown as Internals).recipients()).toBeNull();
  });
});
