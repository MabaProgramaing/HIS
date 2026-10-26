import { FormControl, FormGroup } from '@angular/forms';
import { createAutosaveController } from './create-autosave-controller';

describe('createAutosaveController', () => {
  beforeEach(() => jest.useFakeTimers());
  afterEach(() => jest.useRealTimers());

  it('debounces: does not save on every keystroke, only after the quiet period', () => {
    const form = new FormGroup({ name: new FormControl('') });
    const save = jest.fn();
    createAutosaveController(form, save, 500);

    form.get('name')?.setValue('A');
    form.get('name')?.setValue('Al');
    form.get('name')?.setValue('Ali');
    expect(save).not.toHaveBeenCalled();

    jest.advanceTimersByTime(500);
    expect(save).toHaveBeenCalledTimes(1);
    expect(save).toHaveBeenCalledWith({ name: 'Ali' });
  });

  it('flush() saves immediately, bypassing the debounce', () => {
    const form = new FormGroup({ name: new FormControl('Alice') });
    const save = jest.fn();
    const controller = createAutosaveController(form, save, 500);

    controller.flush();

    expect(save).toHaveBeenCalledWith({ name: 'Alice' });
  });

  it('dispose() stops further autosaves', () => {
    const form = new FormGroup({ name: new FormControl('') });
    const save = jest.fn();
    const controller = createAutosaveController(form, save, 500);

    controller.dispose();
    form.get('name')?.setValue('Alice');
    jest.advanceTimersByTime(500);

    expect(save).not.toHaveBeenCalled();
  });
});
