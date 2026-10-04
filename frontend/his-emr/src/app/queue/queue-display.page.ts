import { ChangeDetectionStrategy, Component, DestroyRef, computed, inject, signal } from '@angular/core';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { ActivatedRoute } from '@angular/router';
import { TranslatePipe, TranslateService } from '@ngx-translate/core';
import { interval } from 'rxjs';
import { localTime } from '../appointments/appointment.models';
import { QueueService } from './queue.service';
import { QueueDisplay, QueueDisplayCall } from './queue.models';

/** The screen re-reads every few seconds: a call must reach the room while the patient is listening. */
const POLL_MS = 5_000;
/** How long a new call stays highlighted. */
const FLASH_MS = 12_000;

/**
 * The waiting-room screen (a TV on the wall, signed in once). It shows ticket numbers and rooms --
 * never patient names, because the room is public -- and announces each new call with a chime and,
 * where the browser has a voice for it, the number spoken aloud. `?department=<id>` limits it to one
 * clinic's waiting area.
 */
@Component({
  selector: 'his-emr-queue-display-page',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [TranslatePipe],
  styleUrl: './queue-display.page.scss',
  template: `
    <main class="qd" [attr.dir]="rtl() ? 'rtl' : 'ltr'">
      <header class="qd__top">
        <div class="qd__brand">
          <img src="/brand/logo-mark.svg" alt="" class="qd__logo" />
          <div>
            <strong>{{ 'emr.s.hospitalName' | translate }}</strong>
            <span>{{ departmentName() || ('emr.s.outpatientClinics' | translate) }}</span>
          </div>
        </div>
        <div class="qd__clock">
          <strong dir="ltr">{{ clock() }}</strong>
          <span>{{ today() }}</span>
        </div>
      </header>

      <section class="qd__main">
        <div class="qd__current" [class.qd__current--flash]="flashing()">
          @if (latest(); as call) {
            <span class="qd__current-label">{{ 'emr.s.nowCalling' | translate }}</span>
            <span class="qd__ticket" dir="ltr">{{ call.ticketNumber }}</span>
            <span class="qd__room"><i class="pi pi-arrow-circle-left" aria-hidden="true"></i>{{ roomName(call) }}</span>
            <span class="qd__doctor">{{ call.providerName }} · {{ departmentOf(call) }}</span>
          } @else {
            <span class="qd__current-label">{{ 'emr.s.welcomeWaitingRoom' | translate }}</span>
            <span class="qd__idle">{{ 'emr.s.waitForYourNumber' | translate }}</span>
          }
        </div>

        <aside class="qd__recent">
          <h2>{{ 'emr.s.recentCalls' | translate }}</h2>
          <ol>
            @for (call of recent(); track call.id) {
              <li [class.qd__recent-active]="call.status === 'InConsultation'">
                <span class="qd__recent-ticket" dir="ltr">{{ call.ticketNumber }}</span>
                <span class="qd__recent-room">{{ roomName(call) }}</span>
              </li>
            } @empty {
              <li class="qd__recent-empty">—</li>
            }
          </ol>
        </aside>
      </section>

      <footer class="qd__doctors">
        @for (d of display()?.doctors ?? []; track d.providerId) {
          <div class="qd__doc">
            <strong>{{ d.providerName }}</strong>
            <span>
              {{ 'emr.s.nextTickets' | translate }}
              <b dir="ltr">{{ d.nextTickets.length ? d.nextTickets.join(' · ') : '—' }}</b>
            </span>
            <span class="qd__doc-wait">{{ 'emr.s.waitingN' | translate: { count: d.waiting } }}</span>
          </div>
        }
      </footer>

      @if (!soundOn()) {
        <button type="button" class="qd__sound" (click)="enableSound()">
          <i class="pi pi-volume-up" aria-hidden="true"></i>{{ 'emr.s.enableSound' | translate }}
        </button>
      }
      @if (offline()) {
        <div class="qd__offline" role="status"><i class="pi pi-wifi" aria-hidden="true"></i>{{ 'emr.s.displayReconnecting' | translate }}</div>
      }
    </main>
  `,
})
export class QueueDisplayPage {
  private readonly queueService = inject(QueueService);
  private readonly translate = inject(TranslateService);
  private readonly destroyRef = inject(DestroyRef);
  private readonly departmentId = inject(ActivatedRoute).snapshot.queryParamMap.get('department');

  protected readonly display = signal<QueueDisplay | null>(null);
  protected readonly now = signal(new Date());
  protected readonly soundOn = signal(false);
  protected readonly flashing = signal(false);
  protected readonly offline = signal(false);

  protected readonly rtl = computed(() => this.translate.currentLang() !== 'en');
  protected readonly latest = computed(() => this.display()?.calls[0] ?? null);
  protected readonly recent = computed(() => (this.display()?.calls ?? []).slice(1, 7));
  protected readonly clock = computed(() => localTime(this.now().toISOString()));
  protected readonly today = computed(() =>
    this.now().toLocaleDateString(this.rtl() ? 'ar-PS' : 'en-GB', { weekday: 'long', day: 'numeric', month: 'long' }),
  );
  protected readonly departmentName = computed(() => {
    const first = this.display()?.doctors[0];
    if (!this.departmentId || !first) {
      return '';
    }
    return (this.rtl() && first.departmentAr) || first.department;
  });

  /** Calls already seen (id + how many times called), so a recall is announced again but a poll is not. */
  private readonly announced = new Set<string>();
  private firstLoad = true;
  private audio: AudioContext | null = null;
  private flashTimer: ReturnType<typeof setTimeout> | null = null;

  constructor() {
    this.poll();
    interval(POLL_MS)
      .pipe(takeUntilDestroyed(this.destroyRef))
      .subscribe(() => {
        this.now.set(new Date());
        this.poll();
      });
    this.destroyRef.onDestroy(() => {
      if (this.flashTimer) {
        clearTimeout(this.flashTimer);
      }
      void this.audio?.close();
    });
  }

  protected roomName(call: QueueDisplayCall): string {
    return (this.rtl() && call.roomAr) || call.room || call.providerName;
  }

  protected departmentOf(call: QueueDisplayCall): string {
    return (this.rtl() && call.departmentAr) || call.department;
  }

  /** Browsers only play sound after a click on the page; the screen is set up once with this button. */
  protected enableSound(): void {
    try {
      this.audio = new AudioContext();
      this.soundOn.set(true);
      this.chime();
    } catch {
      this.soundOn.set(false);
    }
  }

  private poll(): void {
    this.queueService
      .display(this.departmentId)
      .pipe(takeUntilDestroyed(this.destroyRef))
      .subscribe({
        next: (display) => {
          this.offline.set(false);
          const fresh = display.calls.filter((c) => !this.announced.has(`${c.id}:${c.callCount}`));
          display.calls.forEach((c) => this.announced.add(`${c.id}:${c.callCount}`));
          this.display.set(display);

          // The first read is the state of the room, not news.
          if (!this.firstLoad && fresh.length > 0) {
            this.announce(fresh[0]);
          }
          this.firstLoad = false;
        },
        error: () => this.offline.set(true),
      });
  }

  private announce(call: QueueDisplayCall): void {
    this.flashing.set(true);
    if (this.flashTimer) {
      clearTimeout(this.flashTimer);
    }
    this.flashTimer = setTimeout(() => this.flashing.set(false), FLASH_MS);

    if (!this.soundOn()) {
      return;
    }
    this.chime();
    this.speak(call);
  }

  /** A two-tone "ding-dong", synthesised so there is no audio file to ship. */
  private chime(): void {
    const ctx = this.audio;
    if (!ctx) {
      return;
    }
    [880, 660].forEach((frequency, i) => {
      const oscillator = ctx.createOscillator();
      const gain = ctx.createGain();
      const start = ctx.currentTime + i * 0.45;
      oscillator.frequency.value = frequency;
      oscillator.type = 'sine';
      gain.gain.setValueAtTime(0.0001, start);
      gain.gain.exponentialRampToValueAtTime(0.4, start + 0.03);
      gain.gain.exponentialRampToValueAtTime(0.0001, start + 0.9);
      oscillator.connect(gain).connect(ctx.destination);
      oscillator.start(start);
      oscillator.stop(start + 1);
    });
  }

  private speak(call: QueueDisplayCall): void {
    if (typeof speechSynthesis === 'undefined') {
      return;
    }
    const arabic = this.rtl();
    const text = this.translate.instant('emr.s.announceTicket', { ticket: call.ticketNumber, room: this.roomName(call) });
    const utterance = new SpeechSynthesisUtterance(text);
    utterance.lang = arabic ? 'ar-SA' : 'en-GB';
    utterance.rate = 0.9;
    const voice = speechSynthesis.getVoices().find((v) => v.lang.toLowerCase().startsWith(arabic ? 'ar' : 'en'));
    if (voice) {
      utterance.voice = voice;
    }
    // After the chime has finished.
    setTimeout(() => speechSynthesis.speak(utterance), 1100);
  }
}
