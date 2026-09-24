import { alertSeverity, prioritySeverity } from './profile-tone';

/**
 * The two mappers the profile's panels share (HIS-172).
 *
 * <p>
 * They were protected methods on the page until four panels moved into components, and a component
 * cannot call its parent's method. The alternative to moving them was a copy in each panel — which is
 * how two copies start disagreeing about what "High" means, on a clinical alert.
 * </p>
 *
 * <p>
 * Worth its own spec for one reason: <b>both mappers have a default branch</b>, and a default that
 * returned the reassuring tone would paint an unrecognised severity as safe.
 * </p>
 */
describe('profile tone (HIS-172)', () => {
  it('treats both spellings of a serious alert as serious', () => {
    // Two vocabularies reach this: the EMR's three-value scale and pharmacy's four-value one.
    expect(alertSeverity('Critical')).toBe('danger');
    expect(alertSeverity('High')).toBe('danger');
    expect(alertSeverity('Moderate')).toBe('warn');
    expect(alertSeverity('Medium')).toBe('warn');
  });

  it('falls back to information, never to success', () => {
    // An unrecognised severity is something nobody has classified yet -- painting it green would be the
    // one answer the data does not support.
    expect(alertSeverity('Low')).toBe('info');
    expect(alertSeverity('')).toBe('info');
    expect(alertSeverity('SomethingNew')).toBe('info');
  });

  it('tones an order priority by urgency', () => {
    expect(prioritySeverity('Stat')).toBe('danger');
    expect(prioritySeverity('Urgent')).toBe('warn');
    expect(prioritySeverity('Routine')).toBe('secondary');
    expect(prioritySeverity('AnythingElse')).toBe('secondary');
  });
});
