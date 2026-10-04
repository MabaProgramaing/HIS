import { ChangeDetectionStrategy, Component, Input, OnInit, inject, signal } from '@angular/core';
import { DatePipe } from '@angular/common';
import { RouterLink } from '@angular/router';
import { TranslatePipe } from '@ngx-translate/core';
import { NursingHandover } from '../../handover/handover.models';
import { HandoverService } from '../../handover/handover.service';
import { SectionCardComponent } from '../../shared/section-card.component';
import { EmptyStateComponent } from '../../shared/empty-state.component';

/**
 * The patient's shift handovers over the whole stay, newest first. The board is where a handover is
 * given and acknowledged for the current shift; this is where the next team reads what came before.
 */
@Component({
  selector: 'his-emr-handovers-tab',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [DatePipe, RouterLink, TranslatePipe, SectionCardComponent, EmptyStateComponent],
  template: `
    <his-emr-section [heading]="'emr.s.shiftHandovers' | translate" icon="pi-sync" [count]="loading() ? null : handovers().length">
      <a section-actions class="handovers-tab__board" routerLink="/handover">{{ 'emr.s.openHandoverBoard' | translate }}</a>

      @if (loading()) {
        <p class="handovers-tab__muted">{{ 'emr.s.loading' | translate }}</p>
      } @else if (failed()) {
        <his-emr-empty [message]="'emr.s.handoversLoadFailed' | translate" [actionLabel]="'emr.s.tryAgain' | translate" (action)="load()" />
      } @else if (handovers().length === 0) {
        <his-emr-empty [message]="'emr.s.noHandoversRecorded' | translate" [hint]="'emr.s.handoversAreGivenOnTheBoard' | translate" />
      } @else {
        <ol class="handovers-tab__list">
          @for (handover of handovers(); track handover.id) {
            <li class="handovers-tab__item">
              <header class="handovers-tab__head">
                <strong dir="ltr">{{ handover.shiftDate }}</strong>
                <span class="handovers-tab__shift">{{ 'emr.s.shift' + handover.shift | translate }}</span>
                <span class="handovers-tab__muted">{{ handover.outgoingNurseName ?? '—' }} · <span dir="ltr">{{ handover.recordedAt | date: 'short' }}</span></span>
                @if (handover.acknowledgedAt) {
                  <span class="handovers-tab__ack handovers-tab__ack--done">
                    <i class="pi pi-check" aria-hidden="true"></i>{{ 'emr.s.acknowledgedBy' | translate: { name: handover.acknowledgedByName ?? '—' } }}
                  </span>
                } @else {
                  <span class="handovers-tab__ack">{{ 'emr.s.awaitingAcknowledgement' | translate }}</span>
                }
              </header>
              <dl class="handovers-tab__sbar">
                <div><dt>S</dt><dd>{{ handover.situation }}</dd></div>
                @if (handover.background) {
                  <div><dt>B</dt><dd>{{ handover.background }}</dd></div>
                }
                @if (handover.assessment) {
                  <div><dt>A</dt><dd>{{ handover.assessment }}</dd></div>
                }
                @if (handover.recommendation) {
                  <div><dt>R</dt><dd>{{ handover.recommendation }}</dd></div>
                }
                @if (handover.watchItems) {
                  <div class="handovers-tab__watch"><dt><i class="pi pi-eye" [attr.aria-label]="'emr.s.watchThisShift' | translate"></i></dt><dd>{{ handover.watchItems }}</dd></div>
                }
              </dl>
            </li>
          }
        </ol>
      }
    </his-emr-section>
  `,
  styles: `
    .handovers-tab__muted { color: var(--gl-color-text-muted); font-size: 13px; }
    .handovers-tab__board { font-size: 13px; font-weight: 600; }
    .handovers-tab__list { display: grid; gap: 10px; margin: 0; padding: 0; list-style: none; }
    .handovers-tab__item { padding: 12px 14px; border: 1px solid var(--gl-color-border); border-radius: 10px; background: var(--gl-color-bg); }
    .handovers-tab__head { display: flex; flex-wrap: wrap; align-items: center; gap: 6px 12px; margin-bottom: 8px; }
    .handovers-tab__shift { padding: 2px 8px; border-radius: 50px; background: var(--gl-color-info-bg); color: var(--gl-color-info-fg); font-size: 12px; font-weight: 700; }
    .handovers-tab__ack { margin-inline-start: auto; color: var(--gl-color-warning-fg); font-size: 12px; font-weight: 600; }
    .handovers-tab__ack--done { display: inline-flex; align-items: center; gap: 4px; color: var(--gl-color-success-fg); }
    .handovers-tab__sbar { display: grid; gap: 4px; margin: 0; }
    .handovers-tab__sbar > div { display: grid; grid-template-columns: 24px minmax(0, 1fr); gap: 8px; }
    .handovers-tab__sbar dt { color: var(--gl-color-text-muted); font-weight: 700; }
    .handovers-tab__sbar dd { margin: 0; white-space: pre-line; }
    .handovers-tab__watch dd { color: var(--gl-color-warning-fg); font-weight: 600; }
  `,
})
export class HandoversTabComponent implements OnInit {
  @Input({ required: true }) patientId!: string;

  private readonly handoverService = inject(HandoverService);

  protected readonly handovers = signal<NursingHandover[]>([]);
  protected readonly loading = signal(true);
  protected readonly failed = signal(false);

  ngOnInit(): void {
    this.load();
  }

  protected load(): void {
    this.loading.set(true);
    this.failed.set(false);
    this.handoverService.listForPatient(this.patientId).subscribe({
      next: (handovers) => {
        this.handovers.set([...handovers].sort((a, b) => b.recordedAt.localeCompare(a.recordedAt)));
        this.loading.set(false);
      },
      error: () => {
        this.failed.set(true);
        this.loading.set(false);
      },
    });
  }
}
