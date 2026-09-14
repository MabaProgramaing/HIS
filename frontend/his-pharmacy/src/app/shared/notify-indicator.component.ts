import { ChangeDetectionStrategy, Component, computed, effect, inject, input, signal, untracked } from '@angular/core';
import { PermissionService } from '@greenland/his-shared';
import { TranslatePipe } from '@ngx-translate/core';
import { TagModule } from 'primeng/tag';
import { TooltipModule } from 'primeng/tooltip';
import { AlertRecipients, PharmacyAlertEvent, PharmacyAlertsService } from './pharmacy-alerts.service';

/** The one line the indicator shows: "Pharmacy Manager (2), Infection Control (1)". */
export function describeRecipients(recipients: AlertRecipients): string {
  return recipients.roles.map((r) => `${r.roleName} (${r.activeMemberCount})`).join(', ');
}

/**
 * Who is told when this happens (HIS-057). Reads the same alert rules the server routes by, so the
 * badge beside a recall follow-up or a restricted order says who the notification went to rather
 * than who a page thinks should get it. Renders nothing for a user who may not read the routing.
 */
@Component({
  selector: 'his-pharmacy-notify-indicator',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [TagModule, TooltipModule, TranslatePipe],
  template: `
    @if (canRead) {
      @if (recipients(); as r) {
        @if (r.activeRecipientCount > 0) {
          <p-tag
            severity="info"
            icon="pi pi-bell"
            [value]="('notify.label' | translate) + ' ' + summary()"
            [pTooltip]="r.isFacilityOverride ? ('notify.facilityRule' | translate) : ('notify.groupRule' | translate)"
            tooltipPosition="top"
          />
        } @else {
          <p-tag
            severity="secondary"
            icon="pi pi-bell-slash"
            [value]="'notify.nobody' | translate"
            [pTooltip]="'notify.nobodyHint' | translate"
            tooltipPosition="top"
          />
        }
      }
    }
  `,
})
export class NotifyIndicatorComponent {
  private readonly alertsService = inject(PharmacyAlertsService);
  private readonly permissionService = inject(PermissionService);

  readonly eventType = input.required<PharmacyAlertEvent>();
  readonly pharmacyLocationId = input<string | null>(null);

  protected readonly canRead = this.permissionService.hasPermission('pharmacy:alerts:read');
  protected readonly recipients = signal<AlertRecipients | null>(null);
  protected readonly summary = computed(() => {
    const r = this.recipients();
    return r ? describeRecipients(r) : '';
  });

  constructor() {
    effect(() => {
      const eventType = this.eventType();
      const locationId = this.pharmacyLocationId();

      if (!this.canRead) {
        return;
      }

      untracked(() => this.recipients.set(null));
      this.alertsService.recipients(eventType, locationId).subscribe({
        next: (r) => this.recipients.set(r),
        // A routing lookup that fails must not break the page it decorates.
        error: () => this.recipients.set(null),
      });
    });
  }
}
