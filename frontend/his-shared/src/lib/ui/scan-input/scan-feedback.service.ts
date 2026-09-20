import { Injectable } from '@angular/core';

/**
 * The two sounds and buzzes a handheld operator works by without looking at the screen: a short
 * high tone with one buzz when a scan landed, a lower double tone with two buzzes when it did not.
 * Both are best-effort -- a browser without audio or vibration support simply stays quiet.
 * Shared since HIS-067 so the pharmacy handheld sounds like the inventory one.
 */
@Injectable({ providedIn: 'root' })
export class ScanFeedbackService {
  private context: AudioContext | null = null;

  accepted(): void {
    this.vibrate([40]);
    this.tone(1200, 0.08);
  }

  rejected(): void {
    this.vibrate([70, 50, 70]);
    this.tone(320, 0.12);
    setTimeout(() => this.tone(320, 0.12), 160);
  }

  private vibrate(pattern: number[]): void {
    try {
      navigator.vibrate?.(pattern);
    } catch {
      // Not supported, or blocked until a user gesture; the visual echo still shows.
    }
  }

  private tone(frequency: number, seconds: number): void {
    try {
      const Ctor = window.AudioContext ?? (window as unknown as { webkitAudioContext?: typeof AudioContext }).webkitAudioContext;

      if (!Ctor) {
        return;
      }

      this.context ??= new Ctor();
      const oscillator = this.context.createOscillator();
      const gain = this.context.createGain();

      oscillator.type = 'square';
      oscillator.frequency.value = frequency;
      gain.gain.value = 0.05;
      oscillator.connect(gain);
      gain.connect(this.context.destination);
      oscillator.start();
      oscillator.stop(this.context.currentTime + seconds);
    } catch {
      // No audio device, or the context could not start; silence is acceptable.
    }
  }
}
