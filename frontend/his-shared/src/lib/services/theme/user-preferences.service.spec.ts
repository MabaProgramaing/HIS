import { signal } from '@angular/core';
import { TestBed } from '@angular/core/testing';
import { of, throwError } from 'rxjs';
import { AuthService } from '../../auth/auth.service';
import { ApiClient } from '../../http/api-client.service';
import { CurrentUser } from '../../models/current-user.model';
import { DensityService } from './density.service';
import { ThemeService } from './theme.service';
import { USER_PREFERENCES_PATH, USER_PREFERENCES_SAVE_DEBOUNCE_MS, UserPreferencesService } from './user-preferences.service';

/**
 * Per-user persistence (HIS-070): a signed-in user's server copy replaces whatever the device had,
 * a change after that is written back once the clicks settle, a change before anyone signed in is
 * not written on their behalf, and a failed read leaves the local preference in place.
 */
describe('UserPreferencesService', () => {
  const user: CurrentUser = { userId: 'u1', username: 'sam', moduleAccess: [], permissions: [] };
  let currentUser: ReturnType<typeof signal<CurrentUser | null>>;
  const api = { get: jest.fn(), put: jest.fn() };

  beforeEach(() => {
    jest.useFakeTimers();
    jest.clearAllMocks();
    localStorage.clear();
    currentUser = signal<CurrentUser | null>(null);
    api.get.mockReturnValue(of({ theme: 'dark', density: 'compact' }));
    api.put.mockImplementation((_path: string, body: unknown) => of(body));
    TestBed.configureTestingModule({
      providers: [
        { provide: ApiClient, useValue: api },
        { provide: AuthService, useValue: { currentUser } },
      ],
    });
  });

  afterEach(() => jest.useRealTimers());

  it('loads the server copy when a user signs in and applies it', () => {
    const service = TestBed.inject(UserPreferencesService);
    service.start();
    service.start();
    TestBed.flushEffects();
    expect(api.get).not.toHaveBeenCalled();

    currentUser.set(user);
    TestBed.flushEffects();

    expect(api.get).toHaveBeenCalledWith(USER_PREFERENCES_PATH);
    expect(TestBed.inject(ThemeService).preference()).toBe('dark');
    expect(TestBed.inject(DensityService).density()).toBe('compact');
    jest.advanceTimersByTime(USER_PREFERENCES_SAVE_DEBOUNCE_MS + 1);
    expect(api.put).not.toHaveBeenCalled();
  });

  it('writes a change back once the clicks settle, and only once', () => {
    TestBed.inject(UserPreferencesService).start();
    currentUser.set(user);
    TestBed.flushEffects();

    const theme = TestBed.inject(ThemeService);
    theme.toggle(); // dark → system
    TestBed.flushEffects();
    theme.toggle(); // system → light
    TestBed.flushEffects();
    TestBed.inject(DensityService).toggle();
    TestBed.flushEffects();
    expect(api.put).not.toHaveBeenCalled();

    jest.advanceTimersByTime(USER_PREFERENCES_SAVE_DEBOUNCE_MS + 1);
    expect(api.put).toHaveBeenCalledTimes(1);
    expect(api.put).toHaveBeenCalledWith(USER_PREFERENCES_PATH, { theme: 'light', density: 'comfortable' });
  });

  it('does not write on behalf of a user whose copy has not loaded, and keeps the local preference when the read fails', () => {
    api.get.mockReturnValue(throwError(() => new Error('down')));
    localStorage.setItem('gl-theme', 'light');
    TestBed.inject(UserPreferencesService).start();
    TestBed.inject(ThemeService).toggle();
    TestBed.flushEffects();
    jest.advanceTimersByTime(USER_PREFERENCES_SAVE_DEBOUNCE_MS + 1);
    expect(api.put).not.toHaveBeenCalled();

    currentUser.set(user);
    TestBed.flushEffects();
    expect(TestBed.inject(ThemeService).preference()).toBe('dark');
    TestBed.inject(ThemeService).toggle();
    TestBed.flushEffects();
    jest.advanceTimersByTime(USER_PREFERENCES_SAVE_DEBOUNCE_MS + 1);
    expect(api.put).not.toHaveBeenCalled();
  });
});
