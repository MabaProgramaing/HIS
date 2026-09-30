import { ChangeDetectionStrategy, Component, input } from '@angular/core';
import { RouterLink } from '@angular/router';
import { TranslatePipe } from '@ngx-translate/core';
import { ButtonModule } from 'primeng/button';
import { TagModule } from 'primeng/tag';
import { ProfilePendingOrder } from './patient-profile.models';
import { prioritySeverity } from './profile-tone';

/**
 * Orders still in the pipeline (extracted by HIS-172).
 *
 * <p>
 * Every row links into the review screen, which is where the work actually happens: this panel is a way
 * in, not a place to act. Showing the clarification count and the verified state here means a pharmacist
 * can tell <em>which</em> of a patient's orders needs them before opening any of them.
 * </p>
 */
@Component({
  selector: 'his-pharmacy-profile-pending',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [ButtonModule, RouterLink, TagModule, TranslatePipe],
  template: `
    <section class="pending" aria-labelledby="profile-pending-title">
      <h2 class="pending__title" id="profile-pending-title">
        {{ 'profile.pending.title' | translate }} ({{ orders().length }})
      </h2>

      @if (orders().length) {
        <ul class="pending__list">
          @for (o of orders(); track o.id) {
            <li class="pending__row">
              <p-tag [severity]="tone(o.priority)" [value]="'queue.priorities.' + o.priority | translate" />
              <span class="pending__medication">{{ o.medicationDisplay }}</span>
              <p-tag severity="secondary" [value]="'queue.statuses.' + o.status | translate" />
              @if (o.openClarificationCount > 0) {
                <p-tag severity="info" [value]="('queue.clarifications' | translate) + ' ' + o.openClarificationCount" />
              }
              @if (o.isVerifiedForCurrentVersion) {
                <p-tag severity="success" [value]="'queue.verified' | translate" />
              }
              <p-button
                size="small"
                [text]="true"
                icon="pi pi-external-link"
                [label]="'profile.pending.openInQueue' | translate"
                [routerLink]="['/queue', o.id]"
              />
            </li>
          }
        </ul>
      } @else {
        <p class="pending__muted">{{ 'profile.pending.empty' | translate }}</p>
      }
    </section>
  `,
  styleUrl: './profile-pending.component.scss',
})
export class ProfilePendingComponent {
  readonly orders = input.required<ProfilePendingOrder[]>();

  protected readonly tone = prioritySeverity;
}
