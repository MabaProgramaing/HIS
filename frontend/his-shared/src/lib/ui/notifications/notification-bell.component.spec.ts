import { ComponentFixture, TestBed } from '@angular/core/testing';
import { Router, provideRouter } from '@angular/router';
import { TranslateService } from '@ngx-translate/core';
import { of, throwError } from 'rxjs';
import { ApiClient } from '../../http/api-client.service';
import { ApiConfigService } from '../../config/api-config.service';
import { NotificationBellComponent, groupNotifications } from './notification-bell.component';
import { AppNotification } from './notification.models';
import { NotificationService } from './notification.service';

function note(id: string, category: string, overrides: Partial<AppNotification> = {}): AppNotification {
  return {
    id,
    title: `Title ${id}`,
    body: `Body ${id}`,
    category,
    deepLink: `/inventory/items/${id}`,
    createdAt: '2026-06-01T08:00:00Z',
    readAt: null,
    ...overrides,
  };
}

/**
 * The bell (HIS-066): the badge comes from the poll, the panel groups the inbox by category in
 * the platform's order with the unread count per group, opening a row marks it read and follows
 * its deep link -- inside this app as a router link, into another module as a plain navigation --
 * and "mark all read" narrows to a group when asked from one. The translate stub returns keys, so
 * what renders is the English fallback -- the same thing an app without the catalog keys shows.
 */
describe('NotificationBellComponent', () => {
  let fixture: ComponentFixture<NotificationBellComponent>;
  const api = { get: jest.fn(), post: jest.fn(), put: jest.fn() };

  beforeEach(async () => {
    jest.clearAllMocks();
    api.get.mockImplementation((path: string) =>
      path === '/notifications/badge'
        ? of({ unread: 3, byCategory: [{ category: 'inventory-alert', unread: 2 }, { category: 'task-assigned', unread: 1 }] })
        : of({
            items: [
              note('t1', 'task-assigned', { deepLink: '/workflow/tasks/t1' }),
              note('a1', 'inventory-alert'),
              note('a2', 'inventory-alert', { readAt: '2026-06-01T07:00:00Z' }),
              note('a3', 'inventory-alert'),
            ],
            totalCount: 4,
            pageNumber: 1,
            pageSize: 50,
          }),
    );
    api.post.mockReturnValue(of(undefined));

    await TestBed.configureTestingModule({
      imports: [NotificationBellComponent],
      providers: [
        provideRouter([]),
        { provide: ApiClient, useValue: api },
        { provide: ApiConfigService, useValue: { moduleCode: 'inventory' } },
        { provide: TranslateService, useValue: { instant: (key: string) => key, currentLang: () => 'en' } },
      ],
    }).compileComponents();

    fixture = TestBed.createComponent(NotificationBellComponent);
    await fixture.whenStable();
  });

  function button(): HTMLButtonElement {
    return fixture.nativeElement.querySelector('.gl-bell__button');
  }

  async function openPanel(): Promise<void> {
    button().click();
    fixture.detectChanges();
    await fixture.whenStable();
  }

  it('shows the polled unread count on the bell and in its accessible name', () => {
    expect(api.get).toHaveBeenCalledWith('/notifications/badge');
    expect(fixture.nativeElement.querySelector('.gl-bell__badge')?.textContent?.trim()).toBe('3');
    expect(button().getAttribute('aria-label')).toBe('Notifications: 3 unread');
  });

  it('groups the inbox by category in platform order with per-group unread counts', async () => {
    await openPanel();

    const groups: HTMLElement[] = Array.from(fixture.nativeElement.querySelectorAll('.gl-bell__group'));
    expect(groups.map((g) => g.getAttribute('aria-label'))).toEqual(['Inventory alerts', 'Tasks']);
    expect(groups[0].querySelector('.gl-bell__group-count')?.textContent?.trim()).toBe('2');
    expect(groups[0].querySelectorAll('.gl-bell__item--unread')).toHaveLength(2);

    expect(groupNotifications([note('x', 'custom-kind'), note('y', 'system')]).map((g) => g.category)).toEqual(['system', 'custom-kind']);
  });

  it('opening a row marks it read and follows the deep link inside this app', async () => {
    const navigate = jest.spyOn(TestBed.inject(Router), 'navigateByUrl').mockResolvedValue(true);
    await openPanel();

    const rows: HTMLButtonElement[] = Array.from(fixture.nativeElement.querySelectorAll('.gl-bell__item-button'));
    rows[0].click();
    fixture.detectChanges();

    expect(api.post).toHaveBeenCalledWith('/notifications/a1/read', {});
    expect(navigate).toHaveBeenCalledWith('/items/a1');
    expect(fixture.nativeElement.querySelector('.gl-bell__panel')).toBeNull();
  });

  it('a deep link into another module is a plain navigation, marked as external', async () => {
    const service = TestBed.inject(NotificationService);
    const leave = jest.spyOn(service as unknown as { leaveApp: (r: string) => void }, 'leaveApp').mockImplementation(() => undefined);
    await openPanel();

    const task: HTMLElement = fixture.nativeElement.querySelectorAll('.gl-bell__group')[1];
    expect(task.querySelector('.pi-external-link')).not.toBeNull();
    (task.querySelector('.gl-bell__item-button') as HTMLButtonElement).click();

    expect(leave).toHaveBeenCalledWith('/workflow/tasks/t1');
  });

  it('marks one group read from its header, and everything from the panel header', async () => {
    await openPanel();

    (fixture.nativeElement.querySelector('.gl-bell__link') as HTMLButtonElement).click();
    fixture.detectChanges();
    expect(api.post).toHaveBeenCalledWith('/notifications/read-all?category=inventory-alert', {});
    expect(fixture.nativeElement.querySelectorAll('.gl-bell__item--unread')).toHaveLength(1); // the task stays unread

    (fixture.nativeElement.querySelector('.gl-bell__head-actions p-button button') as HTMLButtonElement).click();
    expect(api.post).toHaveBeenCalledWith('/notifications/read-all', {});
  });

  it('says so when the inbox cannot be loaded, keeping the badge', async () => {
    api.get.mockImplementation((path: string) =>
      path === '/notifications/badge' ? of({ unread: 1, byCategory: [] }) : throwError(() => new Error('down')),
    );
    await openPanel();

    expect(fixture.nativeElement.querySelector('.gl-bell__empty')?.textContent?.trim()).toBe('Notifications could not be loaded.');
    expect(fixture.nativeElement.querySelector('.gl-bell__badge')?.textContent?.trim()).toBe('3');
  });
});
