import { FormControl, FormGroup } from '@angular/forms';
import type { FieldValueReaction } from '../../../contracts/rule';
import { applyValueReactions } from './apply-value-reactions';

describe('applyValueReactions', () => {
  function buildForm(): FormGroup {
    return new FormGroup({
      firstName: new FormControl(''),
      lastName: new FormControl(''),
      fullName: new FormControl(''),
    });
  }

  const FULL_NAME_REACTION: FieldValueReaction = {
    targetKey: 'fullName',
    dependsOn: ['firstName', 'lastName'],
    computeValue: (v) => [v['firstName'], v['lastName']].filter(Boolean).join(' '),
  };

  it('recomputes the target whenever a dependency changes', () => {
    const form = buildForm();
    applyValueReactions(form, [FULL_NAME_REACTION]);

    form.get('firstName')?.setValue('Ada');
    form.get('lastName')?.setValue('Lovelace');

    expect(form.get('fullName')?.value).toBe('Ada Lovelace');
  });

  it('never marks the target dirty -- it is a system write, not a user edit', () => {
    const form = buildForm();
    applyValueReactions(form, [FULL_NAME_REACTION]);

    form.get('firstName')?.setValue('Ada');

    expect(form.get('fullName')?.dirty).toBe(false);
  });

  it('does not write when the computed value is unchanged, avoiding redundant emissions', () => {
    const form = buildForm();
    applyValueReactions(form, [FULL_NAME_REACTION]);
    form.get('firstName')?.setValue('Ada');

    let emissions = 0;
    form.get('fullName')?.valueChanges.subscribe(() => emissions++);

    form.get('firstName')?.setValue('Ada'); // same value -- form-level valueChanges still fires, but the reaction itself shouldn't rewrite fullName

    expect(emissions).toBe(0);
  });

  it('returns one subscription per reaction, all disposable', () => {
    const form = buildForm();
    const subscriptions = applyValueReactions(form, [FULL_NAME_REACTION]);
    subscriptions[0].unsubscribe();

    form.get('firstName')?.setValue('Grace');
    form.get('lastName')?.setValue('Hopper');

    expect(subscriptions).toHaveLength(1);
    expect(form.get('fullName')?.value).toBe(''); // no longer reacting -- never recomputed
  });
});
