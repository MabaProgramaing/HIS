import { ChangeDetectionStrategy, Component, inject, signal } from '@angular/core';
import { ActivatedRoute, Router, RouterLink } from '@angular/router';
import { AppShellLayoutComponent, ButtonComponent, InputComponent, ToastService } from '@greenland/his-shared';
import { SelectModule } from 'primeng/select';
import { TableModule } from 'primeng/table';
import { TagModule } from 'primeng/tag';
import { FormsModule } from '@angular/forms';
import { HrNavComponent } from '../shared/hr-nav.component';
import { Facility } from '../facilities/facility.models';
import { FacilityService } from '../facilities/facility.service';
import { ORG_UNIT_TYPES, OrgUnit } from './org-unit.models';
import { OrgUnitService } from './org-unit.service';

const PAGE_SIZE = 50;

@Component({
  selector: 'his-hr-org-unit-list-page',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [
    AppShellLayoutComponent,
    ButtonComponent,
    InputComponent,
    FormsModule,
    RouterLink,
    SelectModule,
    TableModule,
    TagModule,
    HrNavComponent,
  ],
  template: `
    <gl-app-shell-layout>
      <div gl-sidebar-nav>
        <his-hr-nav />
      </div>

      <div class="org-unit-list">
        <header class="org-unit-list__header">
          <h1>Org Units</h1>
          <gl-button [disabled]="!facilityId()" routerLink="/org-units/new" [queryParams]="{ facilityId: facilityId() }">
            + New Org Unit
          </gl-button>
        </header>

        <div class="org-unit-list__filters">
          <label class="org-unit-list__field" for="org-unit-facility-filter">
            Facility <span class="org-unit-list__required" aria-hidden="true">*</span>
            <p-select
              inputId="org-unit-facility-filter"
              [options]="facilities()"
              optionLabel="name"
              optionValue="id"
              [ngModel]="facilityId()"
              (ngModelChange)="onFacilityChange($event)"
              placeholder="Select facility..."
              fluid
            />
          </label>

          @if (facilityId()) {
            <gl-input
              label="Search"
              placeholder="Search by code or name..."
              [ngModel]="search()"
              (ngModelChange)="onSearchChange($event)"
            />
          }
        </div>

        @if (!facilityId()) {
          <p class="org-unit-list__hint">Select a facility to view its org unit tree.</p>
        } @else {
          <p-table [value]="orgUnits()" [loading]="loading()" [rowHover]="true">
            <ng-template #header>
              <tr>
                <th>Code</th>
                <th>Name</th>
                <th>Type</th>
                <th>Parent</th>
                <th>Cost Center</th>
                <th>Status</th>
              </tr>
            </ng-template>
            <ng-template #body let-unit>
              <tr (click)="edit(unit)" class="org-unit-list__row">
                <td class="org-unit-list__code">{{ unit.code }}</td>
                <td>{{ unit.name }}</td>
                <td>{{ orgUnitTypeLabel(unit.type) }}</td>
                <td>{{ unit.parentName || '— (root)' }}</td>
                <td>{{ unit.costCenterName || '—' }}</td>
                <td><p-tag [severity]="unit.isActive ? 'success' : 'secondary'" [value]="unit.isActive ? 'Active' : 'Inactive'" /></td>
              </tr>
            </ng-template>
            <ng-template #emptymessage>
              <tr><td colspan="6" class="org-unit-list__loading">No org units found in this facility yet.</td></tr>
            </ng-template>
          </p-table>
        }
      </div>
    </gl-app-shell-layout>
  `,
  styleUrl: './org-unit-list.page.scss',
})
export class OrgUnitListPage {
  private readonly orgUnitService = inject(OrgUnitService);
  private readonly facilityService = inject(FacilityService);
  private readonly toastService = inject(ToastService);
  private readonly router = inject(Router);
  private readonly route = inject(ActivatedRoute);

  protected readonly orgUnits = signal<OrgUnit[]>([]);
  protected readonly facilities = signal<Facility[]>([]);
  protected readonly facilityId = signal<string | null>(null);
  protected readonly search = signal('');
  protected readonly loading = signal(false);

  private searchDebounce: ReturnType<typeof setTimeout> | undefined;

  constructor() {
    this.facilityService.list(null, null, false, 1, 200).subscribe((page) => this.facilities.set([...page.items]));

    // Kept in the URL so returning from the create/edit form (or a page refresh) doesn't force
    // re-picking the facility every time.
    const initialFacilityId = this.route.snapshot.queryParamMap.get('facilityId');

    if (initialFacilityId) {
      this.facilityId.set(initialFacilityId);
      this.load();
    }
  }

  protected onFacilityChange(value: string | null): void {
    this.facilityId.set(value);
    this.search.set('');
    this.router.navigate([], { relativeTo: this.route, queryParams: { facilityId: value }, replaceUrl: true });

    if (value) {
      this.load();
    } else {
      this.orgUnits.set([]);
    }
  }

  protected onSearchChange(value: string): void {
    this.search.set(value);
    clearTimeout(this.searchDebounce);
    this.searchDebounce = setTimeout(() => this.load(), 300);
  }

  protected edit(unit: OrgUnit): void {
    this.router.navigate(['/org-units', unit.id]);
  }

  protected orgUnitTypeLabel(typeName: string): string {
    return ORG_UNIT_TYPES.find((t) => t.name === typeName)?.label ?? typeName;
  }

  private load(): void {
    const facilityId = this.facilityId();

    if (!facilityId) {
      return;
    }

    this.loading.set(true);

    this.orgUnitService.list(facilityId, this.search() || null, false, 1, PAGE_SIZE).subscribe({
      next: (page) => {
        this.orgUnits.set([...page.items]);
        this.loading.set(false);
      },
      error: () => {
        this.toastService.error('Failed to load org units.');
        this.loading.set(false);
      },
    });
  }
}
