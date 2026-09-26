import { ChangeDetectionStrategy, Component, input, output } from '@angular/core';
import { FormsModule } from '@angular/forms';
import { TranslatePipe } from '@ngx-translate/core';
import { ButtonModule } from 'primeng/button';
import { DatePickerModule } from 'primeng/datepicker';
import { PROFILE_EVENT_KINDS, ProfileEventKind } from './patient-profile.models';

/**
 * The timeline's filter row (extracted by HIS-172).
 *
 * <p>
 * <b>The pressed state reads without colour.</b> A selected chip is filled rather than merely tinted, and
 * carries <code>aria-pressed</code> — so the filter is legible to somebody who cannot distinguish the
 * fill from the border, and audible to a screen reader, rather than relying on either alone.
 * </p>
 *
 * <p>
 * <b>Stateless on purpose.</b> The selection and the dates stay on the page that owns the query, because
 * they are query parameters, not view state: the page re-reads the timeline when they change, and a
 * component holding its own copy would be a second source of truth for what is on screen.
 * </p>
 */
@Component({
  selector: 'his-pharmacy-profile-timeline-filters',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [ButtonModule, DatePickerModule, FormsModule, TranslatePipe],
  template: `
    <div class="filters" role="group" [attr.aria-label]="'profile.timeline.filters' | translate">
      @for (kind of kinds; track kind) {
        <button
          type="button"
          class="filters__chip"
          [class.filters__chip--on]="selected().has(kind)"
          [attr.aria-pressed]="selected().has(kind)"
          (click)="kindToggled.emit(kind)"
        >
          <i class="pi {{ icons()[kind] }}" aria-hidden="true"></i>
          {{ 'profile.kinds.' + kind | translate }}
        </button>
      }

      <p-datepicker
        [ngModel]="fromDate()"
        (ngModelChange)="datesChanged.emit({ from: $event, to: toDate() })"
        dateFormat="yy-mm-dd"
        [showIcon]="true"
        [placeholder]="'profile.timeline.from' | translate"
        [showClear]="true"
        appendTo="body"
        inputId="profile-from"
      />
      <p-datepicker
        [ngModel]="toDate()"
        (ngModelChange)="datesChanged.emit({ from: fromDate(), to: $event })"
        dateFormat="yy-mm-dd"
        [showIcon]="true"
        [placeholder]="'profile.timeline.to' | translate"
        [showClear]="true"
        appendTo="body"
        inputId="profile-to"
      />

      @if (selected().size || fromDate() || toDate()) {
        <p-button
          size="small"
          [text]="true"
          icon="pi pi-times"
          [label]="'common.clearFilters' | translate"
          (onClick)="filtersCleared.emit()"
        />
      }
    </div>
  `,
  styleUrl: './profile-timeline-filters.component.scss',
})
export class ProfileTimelineFiltersComponent {
  readonly selected = input.required<ReadonlySet<ProfileEventKind>>();
  readonly fromDate = input.required<Date | null>();
  readonly toDate = input.required<Date | null>();

  /** Just the icons: the tone belongs to the timeline entries, which the page still builds. */
  readonly icons = input.required<Record<ProfileEventKind, string>>();

  readonly kindToggled = output<ProfileEventKind>();
  readonly datesChanged = output<{ from: Date | null; to: Date | null }>();
  readonly filtersCleared = output<void>();

  protected readonly kinds = PROFILE_EVENT_KINDS;
}
