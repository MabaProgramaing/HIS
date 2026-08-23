import { calculateAge, fullName } from './patient.models';

describe('fullName', () => {
  it('joins first and last name when there is no middle name', () => {
    expect(fullName({ firstName: 'Amina', lastName: 'Haddad', middleName: null })).toBe('Amina Haddad');
  });

  it('includes the middle name when present', () => {
    expect(fullName({ firstName: 'Amina', lastName: 'Haddad', middleName: 'Layla' })).toBe('Amina Layla Haddad');
  });
});

describe('calculateAge', () => {
  it('calculates the correct age when the birthday has already occurred this year', () => {
    const tenYearsAgo = new Date();
    tenYearsAgo.setFullYear(tenYearsAgo.getFullYear() - 10);
    tenYearsAgo.setDate(tenYearsAgo.getDate() - 1);

    expect(calculateAge(tenYearsAgo.toISOString().slice(0, 10))).toBe(10);
  });

  it('does not count the current year when the birthday has not occurred yet this year', () => {
    const almostTenYearsAgo = new Date();
    almostTenYearsAgo.setFullYear(almostTenYearsAgo.getFullYear() - 10);
    almostTenYearsAgo.setDate(almostTenYearsAgo.getDate() + 1);

    expect(calculateAge(almostTenYearsAgo.toISOString().slice(0, 10))).toBe(9);
  });
});
