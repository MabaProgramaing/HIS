import { onConnectivityChange } from './connectivity';

describe('onConnectivityChange', () => {
  it('emits the current state immediately on subscribe', () => {
    const values: boolean[] = [];
    const subscription = onConnectivityChange().subscribe((value) => values.push(value));

    expect(values).toEqual([true]); // jsdom defaults navigator.onLine to true

    subscription.unsubscribe();
  });

  it('emits again on an offline/online transition', () => {
    const values: boolean[] = [];
    const subscription = onConnectivityChange().subscribe((value) => values.push(value));

    window.dispatchEvent(new Event('offline'));
    window.dispatchEvent(new Event('online'));

    expect(values).toEqual([true, false, true]);

    subscription.unsubscribe();
  });

  it('stops emitting once unsubscribed', () => {
    const values: boolean[] = [];
    const subscription = onConnectivityChange().subscribe((value) => values.push(value));
    subscription.unsubscribe();

    window.dispatchEvent(new Event('offline'));

    expect(values).toEqual([true]);
  });
});
