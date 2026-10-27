import { firstValueFrom, of, throwError } from 'rxjs';
import { ClinicalLookupItem, ClinicalReferenceService } from '../clinical-reference/clinical-reference.service';
import { defaultDepartment, defaultFacility } from './encounter-defaults';

/** Visits open in the hospital's one facility, for physiotherapy unless the desk says otherwise. */
describe('visit defaults', () => {
  const item = (code: string): ClinicalLookupItem => ({ id: code.toLowerCase(), code, nameEn: code, nameAr: null, detail: null });
  const reference = (items: ClinicalLookupItem[] | Error) =>
    ({ lookup: () => (items instanceof Error ? throwError(() => items) : of(items)) }) as unknown as ClinicalReferenceService;

  it('opens a visit in the main hospital', async () => {
    expect(await firstValueFrom(defaultFacility(reference([item('EMERGENCY'), item('MAIN')])))).toEqual(item('MAIN'));
  });

  it('falls back to the only facility when the main one is renamed, and to none when there is a choice', async () => {
    expect(await firstValueFrom(defaultFacility(reference([item('AL-RAHMA')])))).toEqual(item('AL-RAHMA'));
    expect(await firstValueFrom(defaultFacility(reference([item('A'), item('B')])))).toBeNull();
    expect(await firstValueFrom(defaultFacility(reference(new Error('offline'))))).toBeNull();
  });

  it('starts the department at physiotherapy', async () => {
    expect(await firstValueFrom(defaultDepartment(reference([item('ORTHO'), item('PHYSIO')])))).toEqual(item('PHYSIO'));
    expect(await firstValueFrom(defaultDepartment(reference([item('ORTHO')])))).toBeNull();
  });
});
