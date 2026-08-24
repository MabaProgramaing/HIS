import { calculateAge, fullName } from './patient.models';

describe('fullName', () => {
  it('joins first and last name when there is no middle name', () => {
    expect(fullName({ firstName: 'Amina', lastName: 'Haddad', middleName: null })).toBe('Amina Haddad');
  });

  it('includes the middle name when present', () => {
    expect(fullName({ firstName: 'Amina', lastName: 'Haddad', middleName: 'Layla' })).toBe('Amina Layla Haddad');
  });
});

/** Builds a "YYYY-MM-DD" string from local calendar components -- `toISOString()` converts to
 * UTC first, which shifts the calendar day in any non-UTC timezone and desyncs the string from
 * the local date the test just constructed via setFullYear/setDate. */
function toLocalDateOnly(date: Date): string {
  const year = date.getFullYear();
  const month = `${date.getMonth() + 1}`.padStart(2, '0');
  const day = `${date.getDate()}`.padStart(2, '0');
  return `${year}-${month}-${day}`;
}

describe('calculateAge', () => {
  it('calculates the correct age when the birthday has already occurred this year', () => {
    const tenYearsAgo = new Date();
    tenYearsAgo.setFullYear(tenYearsAgo.getFullYear() - 10);
    tenYearsAgo.setDate(tenYearsAgo.getDate() - 1);

    expect(calculateAge(toLocalDateOnly(tenYearsAgo))).toBe(10);
  });

  it('does not count the current year when the birthday has not occurred yet this year', () => {
    const almostTenYearsAgo = new Date();
    almostTenYearsAgo.setFullYear(almostTenYearsAgo.getFullYear() - 10);
    almostTenYearsAgo.setDate(almostTenYearsAgo.getDate() + 1);

    expect(calculateAge(toLocalDateOnly(almostTenYearsAgo))).toBe(9);
  });
});
