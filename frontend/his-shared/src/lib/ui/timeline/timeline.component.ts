import { DatePipe } from '@angular/common';
import { ChangeDetectionStrategy, Component, input, output } from '@angular/core';
import { RouterLink } from '@angular/router';

export type TimelineTone = 'neutral' | 'primary' | 'success' | 'warning' | 'danger';

/** One entry on a timeline: what happened, when, and where it can be opened. */
export interface TimelineEntry {
  id: string;
  /** Free grouping key (`order`, `dispense`, `Issue`…); shown as a small label when `kindLabel` is set. */
  kind: string;
  kindLabel?: string;
  icon?: string;
  tone?: TimelineTone;
  title: string;
  detail?: string | null;
  status?: string | null;
  at: string;
  /** An in-app route: the title becomes a router link. */
  route?: string | null;
  /** A route in another module: the title becomes a plain link. */
  href?: string | null;
}

/**
 * A vertical timeline (HIS-064/065): a rail down the start edge with a toned marker per entry,
 * newest first as given. Tokens only; RTL through logical properties. The title is a link when the
 * entry has somewhere to go, otherwise text -- colour never carries the meaning alone, the status
 * is written out.
 */
@Component({
  selector: 'gl-timeline',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [DatePipe, RouterLink],
  template: `
    <ol class="gl-timeline" [attr.aria-label]="ariaLabel()">
      @for (entry of entries(); track entry.id + entry.kind + entry.at) {
        <li class="gl-timeline__entry" [class]="'gl-timeline__entry gl-timeline__entry--' + (entry.tone ?? 'neutral')">
          <span class="gl-timeline__marker" aria-hidden="true">
            <i class="pi {{ entry.icon ?? 'pi-circle-fill' }}"></i>
          </span>
          <div class="gl-timeline__body">
            <div class="gl-timeline__head">
              @if (entry.kindLabel) {
                <span class="gl-timeline__kind">{{ entry.kindLabel }}</span>
              }
              @if (entry.route) {
                <a class="gl-timeline__title gl-timeline__title--link" [routerLink]="entry.route" (click)="selected.emit(entry)">{{ entry.title }}</a>
              } @else if (entry.href) {
                <a class="gl-timeline__title gl-timeline__title--link" [href]="entry.href">{{ entry.title }}</a>
              } @else {
                <span class="gl-timeline__title">{{ entry.title }}</span>
              }
              @if (entry.status) {
                <span class="gl-timeline__status">{{ entry.status }}</span>
              }
            </div>
            @if (entry.detail) {
              <div class="gl-timeline__detail">{{ entry.detail }}</div>
            }
            <time class="gl-timeline__time" [attr.datetime]="entry.at">{{ entry.at | date: dateFormat() }}</time>
          </div>
        </li>
      } @empty {
        <li class="gl-timeline__empty">{{ emptyText() }}</li>
      }
    </ol>
  `,
  styleUrl: './timeline.component.scss',
})
export class TimelineComponent {
  readonly entries = input.required<TimelineEntry[]>();
  readonly ariaLabel = input<string>('Timeline');
  readonly emptyText = input<string>('—');
  readonly dateFormat = input<string>('short');

  readonly selected = output<TimelineEntry>();
}
