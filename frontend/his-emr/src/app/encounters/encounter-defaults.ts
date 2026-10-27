import { Observable, catchError, map, of } from 'rxjs';
import { ClinicalLookupItem, ClinicalReferenceService } from '../clinical-reference/clinical-reference.service';

/**
 * The hospital has one facility, so a visit is always opened there and the forms do not ask for it. The code is
 * the facility catalog's; if it is ever renamed, the only facility left in the catalog is used instead.
 */
export const DEFAULT_FACILITY_CODE = 'MAIN';

/** Al-Rahma is a rehabilitation hospital: a visit is for physiotherapy unless the desk chooses another department. */
export const DEFAULT_DEPARTMENT_CODE = 'PHYSIO';

/** The visit's fixed facility; null when the catalog has no usable facility at all. */
export function defaultFacility(reference: ClinicalReferenceService): Observable<ClinicalLookupItem | null> {
  return reference.lookup({ kind: 'catalog', catalog: 'facility' }, '', 200).pipe(
    map((items) => items.find((item) => item.code === DEFAULT_FACILITY_CODE) ?? (items.length === 1 ? items[0] : null)),
    catchError(() => of(null)),
  );
}

/** The department a new visit starts with; null when the catalog has no physiotherapy department. */
export function defaultDepartment(reference: ClinicalReferenceService): Observable<ClinicalLookupItem | null> {
  return reference.lookup({ kind: 'catalog', catalog: 'department' }, '', 200).pipe(
    map((items) => items.find((item) => item.code === DEFAULT_DEPARTMENT_CODE) ?? null),
    catchError(() => of(null)),
  );
}
