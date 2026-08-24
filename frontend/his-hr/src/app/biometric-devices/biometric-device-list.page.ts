import { ChangeDetectionStrategy, Component, inject, signal } from '@angular/core';
import { Router, RouterLink } from '@angular/router';
import { AppShellLayoutComponent, ButtonComponent, ToastService } from '@greenland/his-shared';
import { HrNavComponent } from '../shared/hr-nav.component';
import { BiometricDevice } from './biometric-device.models';
import { BiometricDeviceService } from './biometric-device.service';

@Component({
  selector: 'his-hr-biometric-device-list-page',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [AppShellLayoutComponent, ButtonComponent, RouterLink, HrNavComponent],
  template: `
    <gl-app-shell-layout>
      <div gl-sidebar-nav>
        <his-hr-nav />
      </div>

      <div class="contract-list">
        <header class="contract-list__header">
          <h1>Biometric Devices</h1>
          <gl-button routerLink="/biometric-devices/new">+ New Device</gl-button>
        </header>

        <div class="contract-list__filters">
          <gl-button variant="secondary" (pressed)="toggleShowInactive()">
            {{ showInactive() ? 'Hide inactive' : 'Show inactive' }}
          </gl-button>
        </div>

        <div class="contract-list__table-wrap">
          <table class="contract-list__table">
            <thead>
              <tr>
                <th>Serial</th>
                <th>Name</th>
                <th>Facility</th>
                <th>Org Unit</th>
                <th>Type</th>
                <th>Vendor</th>
                <th>Status</th>
                <th>Last Sync</th>
              </tr>
            </thead>
            <tbody>
              @if (loading()) {
                <tr><td colspan="8" class="contract-list__loading">Loading...</td></tr>
              } @else if (devices().length === 0) {
                <tr><td colspan="8" class="contract-list__loading">No biometric devices found.</td></tr>
              } @else {
                @for (device of devices(); track device.id) {
                  <tr (click)="edit(device)" class="contract-list__row">
                    <td class="contract-list__code">{{ device.deviceSerial }}</td>
                    <td>{{ device.name }}</td>
                    <td>{{ device.facilityName }}</td>
                    <td>{{ device.orgUnitName ?? '—' }}</td>
                    <td>{{ device.type }}</td>
                    <td>{{ device.vendorName }}</td>
                    <td>{{ device.isActive ? 'Active' : 'Inactive' }}</td>
                    <td>{{ device.lastSyncAt ? device.lastSyncAt.substring(0, 10) : '—' }}</td>
                  </tr>
                }
              }
            </tbody>
          </table>
        </div>
      </div>
    </gl-app-shell-layout>
  `,
  styleUrl: '../requisitions/requisition-list.page.scss',
})
export class BiometricDeviceListPage {
  private readonly biometricDeviceService = inject(BiometricDeviceService);
  private readonly toastService = inject(ToastService);
  private readonly router = inject(Router);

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

  private load(): void {
    this.loading.set(true);

    this.biometricDeviceService.list(null, this.showInactive()).subscribe({
      next: (devices) => {
        this.devices.set([...devices]);
        this.loading.set(false);
      },
      error: () => {
        this.toastService.error('Failed to load biometric devices.');
        this.loading.set(false);
      },
    });
  }
}
