import { ChangeDetectionStrategy, Component, inject, signal } from '@angular/core';
import { Router, RouterLink } from '@angular/router';
import { ScanFeedbackService } from '@greenland/his-shared';
import { TranslatePipe, TranslateService } from '@ngx-translate/core';
import { HandheldService } from './handheld.service';
import { ScanEcho } from './handheld.models';
import { PharmacyScanFrameComponent } from './scan-frame.component';

/**
 * Where a pharmacy handheld starts (HIS-067): three big targets, and one scan field that goes
 * wherever the code points -- a dispense label opens that dispense's pick with the line already
 * confirmed, a manifest key opens the ward delivery for it, a register location code opens the
 * controlled count there. A technician with a scanner never has to choose first.
 */
@Component({
  selector: 'his-pharmacy-handheld-hub-page',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [RouterLink, TranslatePipe, PharmacyScanFrameComponent],
  styleUrl: './handheld-hub.page.scss',
  template: `
    <his-pharmacy-scan-frame
      [kind]="'handheld.title' | translate"
      [number]="'handheld.hubSubtitle' | translate"
      [backLink]="['/dashboard']"
      [prompt]="'handheld.hubPrompt' | translate"
      [busy]="busy()"
      [echo]="echo()"
      (scanned)="onScan($event)"
    >
      <nav class="hub" [attr.aria-label]="'handheld.title' | translate">
        <a class="hub__target" routerLink="/queue">
          <i class="pi pi-list-check" aria-hidden="true"></i>
          <span class="hub__target-title">{{ 'handheld.pick.title' | translate }}</span>
          <span class="hub__target-hint">{{ 'handheld.pick.hubHint' | translate }}</span>
        </a>
        <a class="hub__target" routerLink="/handheld/delivery">
          <i class="pi pi-truck" aria-hidden="true"></i>
          <span class="hub__target-title">{{ 'handheld.delivery.title' | translate }}</span>
          <span class="hub__target-hint">{{ 'handheld.delivery.hubHint' | translate }}</span>
        </a>
        <a class="hub__target" routerLink="/handheld/count">
          <i class="pi pi-lock" aria-hidden="true"></i>
          <span class="hub__target-title">{{ 'handheld.count.title' | translate }}</span>
          <span class="hub__target-hint">{{ 'handheld.count.hubHint' | translate }}</span>
        </a>
      </nav>
    </his-pharmacy-scan-frame>
  `,
})
export class HandheldHubPage {
  private readonly handheld = inject(HandheldService);
  private readonly router = inject(Router);
  private readonly feedback = inject(ScanFeedbackService);
  private readonly translate = inject(TranslateService);

  protected readonly busy = signal(false);
  protected readonly echo = signal<ScanEcho | null>(null);

  protected onScan(code: string): void {
    this.busy.set(true);
    this.handheld.resolve(code).subscribe({
      next: (resolution) => {
        this.busy.set(false);
        this.feedback.accepted();
        switch (resolution.kind) {
          case 'dispense-line':
            void this.router.navigate(['/handheld/pick', resolution.dispenseLine?.dispenseId], { queryParams: { line: resolution.dispenseLine?.dispenseLineId } });
            return;
          case 'manifest':
            void this.router.navigate(['/handheld/delivery'], { queryParams: { manifest: resolution.manifest?.manifestKey } });
            return;
          default:
            void this.router.navigate(['/handheld/count'], { queryParams: { location: resolution.registerLocation?.code } });
        }
      },
      error: () => {
        this.busy.set(false);
        this.feedback.rejected();
        this.echo.set({ code, outcome: 'rejected', message: this.translate.instant('handheld.unknownCode') });
      },
    });
  }
}
