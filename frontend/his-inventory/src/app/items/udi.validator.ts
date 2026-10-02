import { AbstractControl, ValidationErrors } from '@angular/forms';
import { UdiIssuingAgency } from './item.models';

/**
 * A UDI device identifier and its issuing agency are entered together or not at all — the identifier
 * cannot be decoded without knowing whose scheme it follows, so half of one is a record that looks
 * populated and is not usable. Mirrors the same rule in `Item.SetGlobalIdentifiers`.
 *
 * Lives here rather than inside a page because two screens now collect this pair — the create form
 * and the item workspace's Identification tab — and a validation rule kept in one of them is a rule
 * the other is free to disagree with.
 */
export function udiPairValidator(control: AbstractControl): ValidationErrors | null {
  const deviceIdentifier = (control.get('udiDeviceIdentifier')?.value as string | null)?.trim();
  const agency = control.get('udiIssuingAgency')?.value as UdiIssuingAgency | null;

  return !!deviceIdentifier === !!agency ? null : { udiIncomplete: true };
}
