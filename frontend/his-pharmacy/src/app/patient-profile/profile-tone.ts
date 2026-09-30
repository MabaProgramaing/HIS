/**
 * The two severity mappers the profile's panels share (HIS-172).
 *
 * <p>
 * They lived on `PatientProfilePage` and were read by markup that has moved into panel components. A
 * component cannot call its parent's method, and copying a four-line `switch` into each panel is how two
 * copies start disagreeing about what "High" means — so they moved out rather than being duplicated.
 * </p>
 */

/** A clinical alert's severity as a tag tone. Anything unrecognised reads as information, not as safe. */
export function alertSeverity(severity: string): 'danger' | 'warn' | 'info' {
  switch (severity) {
    case 'Critical':
    case 'High':
      return 'danger';
    case 'Moderate':
    case 'Medium':
      return 'warn';
    default:
      return 'info';
  }
}

/** An order's priority as a tag tone. */
export function prioritySeverity(priority: string): 'danger' | 'warn' | 'secondary' {
  switch (priority) {
    case 'Stat':
      return 'danger';
    case 'Urgent':
      return 'warn';
    default:
      return 'secondary';
  }
}
