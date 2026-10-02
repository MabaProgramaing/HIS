import { ChangeDetectionStrategy, Component } from '@angular/core';
import { TranslatePipe } from '@ngx-translate/core';
import { AppShellLayoutComponent, PageHeaderComponent, ReportsHubComponent } from '@greenland/his-shared';
import { EmrNavComponent } from '../shared/emr-nav.component';

/**
 * Screen: Reports (the Figma sidebar's "Reports"). The shared reports hub narrowed to the EMR: the
 * clinical worklists and boards, each with run and print, filtered to what the caller may open.
 */
@Component({
  selector: 'his-emr-reports-page',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [AppShellLayoutComponent, EmrNavComponent, PageHeaderComponent, ReportsHubComponent, TranslatePipe],
  template: `
    <gl-app-shell-layout>
      <div gl-sidebar-nav>
        <his-emr-nav />
      </div>

      <div class="emr-reports">
        <gl-page-header icon="pi-chart-line" [title]="'emr.s.reports' | translate" [subtitle]="'emr.s.reportsSubtitle' | translate" />
        <gl-reports-hub module="emr" />
      </div>
    </gl-app-shell-layout>
  `,
  styles: `
    .emr-reports {
      display: flex;
      flex-direction: column;
      gap: var(--gl-space-5);
    }
  `,
})
export class EmrReportsPage {}
