import { ChangeDetectionStrategy, Component, computed, inject } from '@angular/core';
import { CardModule } from 'primeng/card';
import { AuthService, ModuleIconComponent, type ModuleCode } from '@greenland/his-shared';
import { environment } from '../../../environments/environment';

const MODULE_INFO: Record<string, { label: string; description: string }> = {
  emr: { label: 'Electronic Medical Records', description: 'Patient charts, encounters, and clinical history.' },
  billing: { label: 'Billing', description: 'Invoices, payments, and insurance claims.' },
  pharmacy: { label: 'Pharmacy', description: 'Prescriptions, dispensing, and drug stock.' },
  lab: { label: 'Laboratory', description: 'Test orders, samples, and lab results.' },
  inventory: { label: 'Inventory', description: 'Warehouses, purchase orders, and stock levels.' },
  hr: { label: 'Human Resources', description: 'Staff records, attendance, and payroll.' },
  workflow: { label: 'Workflow', description: 'Approvals, tasks, delegations, and notifications.' },
};

@Component({
  selector: 'his-shell-launcher-page',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [ModuleIconComponent, CardModule],
  templateUrl: './launcher.page.html',
  styleUrl: './launcher.page.scss',
})
export class LauncherPage {
  private readonly authService = inject(AuthService);

  protected readonly tiles = computed(() => {
    const user = this.authService.currentUser();

    return (user?.moduleAccess ?? [])
      .filter((code) => code !== 'shell' && code in environment.moduleUrls)
      .map((code) => ({
        code: code as ModuleCode,
        label: MODULE_INFO[code]?.label ?? code,
        description: MODULE_INFO[code]?.description ?? '',
        url: environment.moduleUrls[code],
      }));
  });
}
