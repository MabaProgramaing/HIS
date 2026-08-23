import { Injectable, OnDestroy } from '@angular/core';
import { Subject } from 'rxjs';

const CHANNEL_NAME = 'greenland-auth';
const STORAGE_FALLBACK_KEY = 'greenland-auth-broadcast';

type AuthBroadcastMessage = { type: 'logout' } | { type: 'login'; userId: string };

/**
 * Cross-tab session sync. BroadcastChannel is the primary transport; a localStorage 'storage'
 * event is the fallback for browsers/contexts where BroadcastChannel isn't available.
 */
@Injectable({ providedIn: 'root' })
export class AuthBroadcastService implements OnDestroy {
  private readonly channel = 'BroadcastChannel' in window ? new BroadcastChannel(CHANNEL_NAME) : null;
  private readonly messages$ = new Subject<AuthBroadcastMessage>();

  readonly onMessage = this.messages$.asObservable();

  constructor() {
    this.channel?.addEventListener('message', (event: MessageEvent<AuthBroadcastMessage>) => {
      this.messages$.next(event.data);
    });

    window.addEventListener('storage', (event: StorageEvent) => {
      if (event.key === STORAGE_FALLBACK_KEY && event.newValue) {
        this.messages$.next(JSON.parse(event.newValue) as AuthBroadcastMessage);
      }
    });
  }

  postLogout(): void {
    this.post({ type: 'logout' });
  }

  postLogin(userId: string): void {
    this.post({ type: 'login', userId });
  }

  private post(message: AuthBroadcastMessage): void {
    this.channel?.postMessage(message);
    // storage event only fires in OTHER tabs, which is exactly the fallback behavior we want.
    localStorage.setItem(STORAGE_FALLBACK_KEY, JSON.stringify({ ...message, ts: Date.now() }));
  }

  ngOnDestroy(): void {
    this.channel?.close();
  }
}
