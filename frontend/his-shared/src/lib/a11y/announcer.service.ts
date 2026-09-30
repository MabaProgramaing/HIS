import { Injectable, inject } from '@angular/core';
import { LiveAnnouncer } from '@angular/cdk/a11y';

/** How urgently a message interrupts. `assertive` cuts across whatever is being read. */
export type AnnouncePoliteness = 'polite' | 'assertive';

/**
 * Says something out loud to a screen reader when the screen changes without the user acting
 * (HIS-130).
 *
 * <p>
 * The problem it solves: a pharmacist working the queue board by keyboard gets no notification when
 * a card moves stage, a verification finishes, or an order arrives. Sighted users see it; everybody
 * else is told nothing. Before this, the whole of <code>his-shared</code> had zero
 * <code>aria-live</code> regions and the only one in <code>his-pharmacy</code> was the handheld scan
 * frame's accept/reject echo (<code>scan-frame.component.ts</code>, <code>role="status"
 * aria-live="polite"</code>) &mdash; that is the pattern this generalises, not a new house style.
 * </p>
 *
 * <p>
 * <b>Service or component?</b> Use <code>GlLiveRegionComponent</code> for a message that belongs on
 * the page and stays readable &mdash; the scan frame's echo is that shape. Use this service for an
 * event with no home on screen: "three orders moved to ready", said once, owning no pixels.
 * </p>
 *
 * <p>
 * <b>Politeness is a judgement, so it is a parameter.</b> <code>polite</code> waits for a pause and
 * is right for nearly everything. <code>assertive</code> interrupts mid-sentence and is for what a
 * pharmacist must not miss &mdash; a verification refused, a controlled count that will not balance.
 * Marking routine updates assertive trains people to ignore the channel, which is the same failure
 * as a guard that is always red.
 * </p>
 */
@Injectable({ providedIn: 'root' })
export class AnnouncerService {
  private readonly announcer = inject(LiveAnnouncer);

  /**
   * Reads <paramref name="message" /> to a screen reader. Empty and whitespace-only messages are
   * dropped: the CDK would clear the region and announce nothing, which is a silent no-op that
   * looks like a working call at the call site.
   */
  announce(message: string, politeness: AnnouncePoliteness = 'polite'): void {
    if (!message?.trim()) {
      return;
    }

    void this.announcer.announce(message.trim(), politeness);
  }

  /** Empties the live region, so a stale sentence is not read after the screen has moved on. */
  clear(): void {
    this.announcer.clear();
  }
}
