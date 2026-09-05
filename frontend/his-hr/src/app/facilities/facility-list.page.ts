import { ChangeDetectionStrategy, Component, computed, inject, signal } from '@angular/core';
import { Router } from '@angular/router';
import { FormBuilder, FormsModule, ReactiveFormsModule, Validators } from '@angular/forms';
import { AppShellLayoutComponent, ButtonComponent, FormDialogComponent, InputComponent, ToastService } from '@greenland/his-shared';
import { SelectModule } from 'primeng/select';
import { TableModule } from 'primeng/table';
import { TagModule } from 'primeng/tag';
import { TranslatePipe, TranslateService } from '@ngx-translate/core';
import { HrNavComponent } from '../shared/hr-nav.component';
import { Organization } from '../organizations/organization.models';
import { OrganizationService } from '../organizations/organization.service';
import { FACILITY_TYPES, Facility } from './facility.models';
import { FacilityService } from './facility.service';

const PAGE_SIZE = 20;

@Component({
  selector: 'his-hr-facility-list-page',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [
    AppShellLayoutComponent,
    ButtonComponent,
    InputComponent,
    FormDialogComponent,
    FormsModule,
    ReactiveFormsModule,
    SelectModule,
    TableModule,
    TagModule,
    HrNavComponent,
    TranslatePipe,
  ],
  template: `
    <gl-app-shell-layout [showThemeToggle]="true">
      <div gl-sidebar-nav>
        <his-hr-nav />
      </div>

      <div class="facility-list">
        <header class="facility-list__header">
          <h1>{{ 'facilities.list.title' | translate }}</h1>
          <gl-button (pressed)="openCreate()">{{ 'facilities.list.new' | translate }}</gl-button>
        </header>

        <div class="facility-list__filters">
          <gl-input
            [label]="'common.search' | translate"
            [placeholder]="'facilities.list.searchPlaceholder' | translate"
            [ngModel]="search()"
            (ngModelChange)="onSearchChange($event)"
          />

          <label class="facility-list__field" for="facility-org-filter">
            {{ 'facilities.list.organization' | translate }}
            <p-select
              inputId="facility-org-filter"
              [options]="organizationOptions()"
              optionLabel="label"
              optionValue="value"
              [ngModel]="organizationId()"
              (ngModelChange)="onOrganizationChange($event)"
              [placeholder]="'facilities.list.allOrganizations' | translate"
              [showClear]="true"
              fluid
            />
          </label>
        </div>

        <p-table [value]="facilities()" [loading]="loading()" [rowHover]="true">
          <ng-template #header>
            <tr>
              <th>{{ 'common.code' | translate }}</th>
              <th>{{ 'common.name' | translate }}</th>
              <th>{{ 'facilities.list.organization' | translate }}</th>
              <th>{{ 'common.type' | translate }}</th>
              <th>{{ 'common.city' | translate }}</th>
              <th>{{ 'common.status' | translate }}</th>
            </tr>
          </ng-template>
          <ng-template #body let-facility>
            <tr (click)="edit(facility)" class="facility-list__row">
              <td class="facility-list__code">{{ facility.code }}</td>
              <td>{{ facility.name }}</td>
              <td>{{ facility.organizationName }}</td>
              <td>{{ facilityTypeLabel(facility.type) }}</td>
              <td>{{ facility.city || '—' }}</td>
              <td>
                <p-tag
                  [severity]="facility.isActive ? 'success' : 'secondary'"
                  [value]="(facility.isActive ? 'common.active' : 'common.inactive') | translate"
                />
              </td>
            </tr>
          </ng-template>
          <ng-template #emptymessage>
            <tr><td colspan="6" class="facility-list__loading">{{ 'facilities.list.noResults' | translate }}</td></tr>
          </ng-template>
        </p-table>

        @if (totalCount() > 0) {
          <div class="facility-list__pager">
            <gl-button variant="secondary" [disabled]="pageNumber() === 1" (pressed)="previousPage()">{{ 'common.previous' | translate }}</gl-button>
            <span class="facility-list__pager-label">{{ translate.instant('common.pageOf', { page: pageNumber(), total: totalPages() }) }}</span>
            <gl-button variant="secondary" [disabled]="pageNumber() >= totalPages()" (pressed)="nextPage()">{{ 'common.next' | translate }}</gl-button>
          </div>
        }
      </div>

      <gl-form-dialog
        [visible]="showDialog()"
        (visibleChange)="showDialog.set($event)"
        [header]="'facilities.form.newTitle' | translate"
        [saving]="saving()"
        [saveDisabled]="form.invalid"
        [saveLabel]="'common.save' | translate"
        [cancelLabel]="'common.cancel' | translate"
        (save)="save()"
        (cancel)="showDialog.set(false)"
      >
        <form [formGroup]="form" class="facility-list__dialog-form">
          <div class="facility-list__dialog-row">
            <label class="facility-list__field" for="facility-dialog-organization">
              {{ 'facilities.form.organization' | translate }} <span class="facility-list__required" aria-hidden="true">*</span>
              <p-select
                inputId="facility-dialog-organization"
                formControlName="organizationId"
                [options]="organizations()"
                optionLabel="name"
                optionValue="id"
                [placeholder]="'facilities.form.selectOrganization' | translate"
                fluid
              />
            </label>
            <gl-input [label]="'common.code' | translate" formControlName="code" [required]="true" placeholder="e.g. GLH-MAIN" />
          </div>

          <div class="facility-list__dialog-row">
            <gl-input [label]="'common.nameEnglish' | translate" formControlName="name" [required]="true" placeholder="GreenLand Main Hospital" />
            <label class="facility-list__field" for="facility-dialog-type">
              {{ 'common.type' | translate }} <span class="facility-list__required" aria-hidden="true">*</span>
              <p-select inputId="facility-dialog-type" formControlName="type" [options]="facilityTypes()" optionLabel="label" optionValue="value" fluid />
            </label>
          </div>

          <div class="facility-list__dialog-row">
            <gl-input [label]="'common.nameArabic' | translate" formControlName="arabicName" dir="rtl" placeholder="مستشفى جرين لاند الرئيسي" />
            <gl-input [label]="'common.country' | translate" formControlName="country" placeholder="e.g. JO" />
          </div>

          <div class="facility-list__dialog-row">
            <gl-input [label]="'common.city' | translate" formControlName="city" placeholder="e.g. Amman" />
            <gl-input [label]="'common.address' | translate" formControlName="address" placeholder="Street address" />
          </div>

          <div class="facility-list__dialog-row">
            <gl-input [label]="'common.timeZone' | translate" formControlName="timeZone" placeholder="e.g. Asia/Amman" />
            <gl-input [label]="'common.currency' | translate" formControlName="currency" placeholder="e.g. USD" />
          </div>
        </form>
      </gl-form-dialog>
    </gl-app-shell-layout>
  `,
  styleUrl: './facility-list.page.scss',
})
export class FacilityListPage {
  private readonly facilityService = inject(FacilityService);
  private readonly organizationService = inject(OrganizationService);
  private readonly toastService = inject(ToastService);
  private readonly router = inject(Router);
  private readonly formBuilder = inject(FormBuilder);
  protected readonly translate = inject(TranslateService);

  protected readonly facilityTypes = computed(() => {
    this.translate.currentLang();
    return FACILITY_TYPES.map((t) => ({ value: t.value, label: this.translate.instant(`facilities.types.${t.translationKey}`) }));
  });
  protected readonly facilities = signal<Facility[]>([]);
  protected readonly organizations = signal<Organization[]>([]);
  protected readonly organizationOptions = computed(() => this.organizations().map((o) => ({ label: o.name, value: o.id })));
  protected readonly search = signal('');
  protected readonly organizationId = signal<string | null>(null);
  protected readonly loading = signal(false);
  protected readonly pageNumber = signal(1);
  protected readonly totalCount = signal(0);
  protected readonly totalPages = signal(1);

  protected readonly showDialog = signal(false);
  protected readonly saving = signal(false);

  protected readonly form = this.formBuilder.nonNullable.group({
    organizationId: [null as string | null, Validators.required],
    code: ['', Validators.required],
    name: ['', Validators.required],
    type: [1, Validators.required],
    arabicName: [''],
    country: [''],
    city: [''],
    address: [''],
    timeZone: [''],
    currency: [''],
  });

  private searchDebounce: ReturnType<typeof setTimeout> | undefined;

  constructor() {
    this.organizationService.list(null, false, 1, 200).subscribe((page) => this.organizations.set([...page.items]));
    this.load();
  }

  protected openCreate(): void {
    this.form.reset({ organizationId: null, code: '', name: '', type: 1, arabicName: '', country: '', city: '', address: '', timeZone: '', currency: '' });
    this.showDialog.set(true);
  }

  protected save(): void {
    if (this.form.invalid) {
      return;
    }

    const value = this.form.getRawValue();

    if (value.organizationId === null) {
      return;
    }

    this.saving.set(true);

    this.facilityService
      .create(
        {
          organizationId: value.organizationId,
          code: value.code,
          name: value.name,
          type: value.type,
          arabicName: value.arabicName || null,
          country: value.country || null,
          city: value.city || null,
          address: value.address || null,
          timeZone: value.timeZone || null,
          currency: value.currency || null,
        },
        crypto.randomUUID(),
      )
      .subscribe({
        next: () => {
          this.toastService.success(this.translate.instant('facilities.toast.created'));
          this.saving.set(false);
          this.showDialog.set(false);
          this.load();
        },
        error: () => {
          this.toastService.error(this.translate.instant('facilities.toast.saveFailed'));
          this.saving.set(false);
        },
      });
  }

  protected onSearchChange(value: string): void {
    this.search.set(value);
    clearTimeout(this.searchDebounce);
    this.searchDebounce = setTimeout(() => {
      this.pageNumber.set(1);
      this.load();
    }, 300);
  }

  protected onOrganizationChange(value: string | null | undefined): void {
    this.organizationId.set(value ?? null);
    this.pageNumber.set(1);
    this.load();
  }

  protected previousPage(): void {
    if (this.pageNumber() > 1) {
      this.pageNumber.update((page) => page - 1);
      this.load();
    }
  }

  protected nextPage(): void {
    if (this.pageNumber() < this.totalPages()) {
      this.pageNumber.update((page) => page + 1);
      this.load();
    }
  }

  protected edit(facility: Facility): void {
    this.router.navigate(['/facilities', facility.id]);
  }

  protected facilityTypeLabel(typeName: string): string {
    const type = FACILITY_TYPES.find((t) => t.name === typeName);
    return type ? this.translate.instant(`facilities.types.${type.translationKey}`) : typeName;
  }

  private load(): void {
    this.loading.set(true);

    this.facilityService.list(this.organizationId(), this.search() || null, false, this.pageNumber(), PAGE_SIZE).subscribe({
      next: (page) => {
        this.facilities.set([...page.items]);
        this.totalCount.set(page.totalCount);
        this.totalPages.set(Math.max(page.totalPages, 1));
        this.loading.set(false);
      },
      error: () => {
        this.toastService.error(this.translate.instant('facilities.toast.loadFailed'));
        this.loading.set(false);
      },
    });
  }
}
