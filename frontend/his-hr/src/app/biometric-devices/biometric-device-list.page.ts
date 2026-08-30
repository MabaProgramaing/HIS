import { ChangeDetectionStrategy, Component, inject, signal } from '@angular/core';
import { Router, RouterLink } from '@angular/router';
import { AppShellLayoutComponent, ButtonComponent, ToastService } from '@greenland/his-shared';
import { TranslatePipe, TranslateService } from '@ngx-translate/core';
import { TableModule } from 'primeng/table';
import { TagModule } from 'primeng/tag';
import { HrNavComponent } from '../shared/hr-nav.component';
import { BiometricDevice, DEVICE_TYPES } from './biometric-device.models';
import { BiometricDeviceService } from './biometric-device.service';

@Component({
  selector: 'his-hr-biometric-device-list-page',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [AppShellLayoutComponent, ButtonComponent, RouterLink, TableModule, TagModule, HrNavComponent, TranslatePipe],
  template: `
    <gl-app-shell-layout>
      <div gl-sidebar-nav>
        <his-hr-nav />
      </div>

      <div class="contract-list">
        <header class="contract-list__header">
          <h1>{{ 'biometricDevices.list.title' | translate }}</h1>
          <gl-button routerLink="/biometric-devices/new">{{ 'biometricDevices.list.newDevice' | translate }}</gl-button>
        </header>

        <div class="contract-list__filters">
          <gl-button variant="secondary" (pressed)="toggleShowInactive()">
            {{ (showInactive() ? 'biometricDevices.list.hideInactive' : 'common.showInactive') | translate }}
          </gl-button>
        </div>

        <p-table [value]="devices()" [loading]="loading()" [rowHover]="true">
          <ng-template #header>
            <tr>
              <th>{{ 'biometricDevices.list.serial' | translate }}</th>
              <th>{{ 'common.name' | translate }}</th>
              <th>{{ 'common.facility' | translate }}</th>
              <th>{{ 'biometricDevices.list.orgUnit' | translate }}</th>
              <th>{{ 'common.type' | translate }}</th>
              <th>{{ 'biometricDevices.list.vendor' | translate }}</th>
              <th>{{ 'common.status' | translate }}</th>
              <th>{{ 'biometricDevices.list.lastSync' | translate }}</th>
            </tr>
          </ng-template>
          <ng-template #body let-device>
            <tr (click)="edit(device)" class="contract-list__row">
              <td class="contract-list__code">{{ device.deviceSerial }}</td>
              <td>{{ device.name }}</td>
              <td>{{ device.facilityName }}</td>
              <td>{{ device.orgUnitName ?? '—' }}</td>
              <td>{{ deviceTypeLabel(device.type) }}</td>
              <td>{{ device.vendorName }}</td>
              <td><p-tag [severity]="device.isActive ? 'success' : 'secondary'" [value]="(device.isActive ? 'common.active' : 'common.inactive') | translate" /></td>
              <td>{{ device.lastSyncAt ? device.lastSyncAt.substring(0, 10) : '—' }}</td>
            </tr>
          </ng-template>
          <ng-template #emptymessage>
            <tr><td colspan="8" class="contract-list__loading">{{ 'biometricDevices.list.noResults' | translate }}</td></tr>
          </ng-template>
        </p-table>
      </div>
    </gl-app-shell-layout>
  `,
  styleUrl: '../requisitions/requisition-list.page.scss',
})
export class BiometricDeviceListPage {
  private readonly biometricDeviceService = inject(BiometricDeviceService);
  private readonly toastService = inject(ToastService);
  private readonly router = inject(Router);
  private readonly translate = inject(TranslateService);

  protected readonly devices = signal<BiometricDevice[]>([]);
  protected readonly loading = signal(false);
  protected readonly showInactive = signal(false);

  constructor() {
    this.load();
  }

  protected toggleShowInactive(): void {
    this.showInactive.update((value) => !value);
    this.load();
  }

  protected edit(device: BiometricDevice): void {
    this.router.navigate(['/biometric-devices', device.id]);
  }

  protected deviceTypeLabel(type: string): string {
    const found = DEVICE_TYPES.find((t) => t.name === type);
    return found ? this.translate.instant(`biometricDevices.types.${found.translationKey}`) : type;
  }

  private load(): void {
    this.loading.set(true);

    this.biometricDeviceService.list(null, this.showInactive()).subscribe({
      next: (devices) => {
        this.devices.set([...devices]);
        this.loading.set(false);
      },
      error: () => {
        this.toastService.error(this.translate.instant('biometricDevices.toast.loadFailed'));
        this.loading.set(false);
      },
    });
  }
}
