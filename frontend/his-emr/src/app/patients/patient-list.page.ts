import { ChangeDetectionStrategy, Component, inject, signal } from '@angular/core';
import { Router, RouterLink } from '@angular/router';
import { AppShellLayoutComponent, ButtonComponent, InputComponent, ToastService } from '@greenland/his-shared';
import { FormsModule } from '@angular/forms';
import { TableModule } from 'primeng/table';
import { TagModule } from 'primeng/tag';
import { EmrNavComponent } from '../shared/emr-nav.component';
import { calculateAge, fullName, Patient } from './patient.models';
import { PatientService } from './patient.service';

@Component({
  selector: 'his-emr-patient-list-page',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [AppShellLayoutComponent, ButtonComponent, InputComponent, FormsModule, RouterLink, EmrNavComponent, TableModule, TagModule],
  template: `
    <gl-app-shell-layout>
      <div gl-sidebar-nav>
        <his-emr-nav />
      </div>

      <div class="patient-list">
        <header class="patient-list__header">
          <h1>Patients</h1>
          <gl-button routerLink="/patients/new">New Patient</gl-button>
        </header>

        <gl-input
          label="Search"
          placeholder="Name, MRN, or National ID..."
          [ngModel]="search()"
          (ngModelChange)="onSearchChange($event)"
        />

        <p-table [value]="patients()" [loading]="loading()" [rowHover]="true">
          <ng-template #header>
            <tr>
              <th>MRN</th>
              <th>Name</th>
              <th>Age</th>
              <th>Sex</th>
              <th>Phone</th>
              <th>Status</th>
            </tr>
          </ng-template>
          <ng-template #body let-patient>
            <tr (click)="openChart(patient)" class="patient-list__row">
              <td class="patient-list__mrn">{{ patient.mrn }}</td>
              <td>{{ fullName(patient) }}</td>
              <td>{{ calculateAge(patient.dateOfBirth) }}</td>
              <td>{{ patient.biologicalSex }}</td>
              <td>{{ patient.phoneNumber || '—' }}</td>
              <td><p-tag [severity]="patient.isActive ? 'success' : 'secondary'" [value]="patient.isActive ? 'Active' : 'Inactive'" /></td>
            </tr>
          </ng-template>
          <ng-template #emptymessage>
            <tr><td colspan="6">No patients found.</td></tr>
          </ng-template>
        </p-table>

        @if (hasMore()) {
          <gl-button variant="secondary" [loading]="loading()" (pressed)="loadMore()">Load more</gl-button>
        }
      </div>
    </gl-app-shell-layout>
  `,
})
export class PatientListPage {
  private readonly patientService = inject(PatientService);
  private readonly toastService = inject(ToastService);
  private readonly router = inject(Router);

  protected readonly patients = signal<Patient[]>([]);
  protected readonly search = signal('');
  protected readonly loading = signal(false);
  protected readonly hasMore = signal(false);

  protected readonly fullName = fullName;
  protected readonly calculateAge = calculateAge;

  private nextCursor: string | null = null;
  private searchDebounce: ReturnType<typeof setTimeout> | undefined;

  constructor() {
    this.load(true);
  }

  protected onSearchChange(value: string): void {
    this.search.set(value);
    clearTimeout(this.searchDebounce);
    this.searchDebounce = setTimeout(() => this.load(true), 300);
  }

  protected loadMore(): void {
    this.load(false);
  }

  protected openChart(patient: Patient): void {
    this.router.navigate(['/patients', patient.id]);
  }

  private load(reset: boolean): void {
    if (reset) {
      this.nextCursor = null;
      this.patients.set([]);
    }

    this.loading.set(true);

    this.patientService.search(this.search() || null, this.nextCursor).subscribe({
      next: (page) => {
        this.patients.update((current) => [...current, ...page.items]);
        this.nextCursor = page.nextCursor;
        this.hasMore.set(page.hasMore);
        this.loading.set(false);
      },
      error: () => {
        this.toastService.error('Failed to load patients.');
        this.loading.set(false);
      },
    });
  }
}
