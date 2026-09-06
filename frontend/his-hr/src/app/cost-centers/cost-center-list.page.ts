import { ChangeDetectionStrategy, Component, computed, inject, signal } from '@angular/core';
import { FormBuilder, FormsModule, ReactiveFormsModule, Validators } from '@angular/forms';
import { AppShellLayoutComponent, ButtonComponent, FormDialogComponent, InputComponent, ToastService } from '@greenland/his-shared';
import { SelectModule } from 'primeng/select';
import { TableModule } from 'primeng/table';
import { TagModule } from 'primeng/tag';
import { TranslatePipe, TranslateService } from '@ngx-translate/core';
import { Observable } from 'rxjs';
import { HrNavComponent } from '../shared/hr-nav.component';
import { Facility } from '../facilities/facility.models';
import { FacilityService } from '../facilities/facility.service';
import { CostCenter } from './cost-center.models';
import { CostCenterService } from './cost-center.service';

const PAGE_SIZE = 20;

@Component({
  selector: 'his-hr-cost-center-list-page',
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

      <div class="cost-center-list">
        <header class="cost-center-list__header">
          <h1>{{ 'costCenters.list.title' | translate }}</h1>
          <gl-button (pressed)="openCreate()">{{ 'costCenters.list.new' | translate }}</gl-button>
        </header>

        <div class="cost-center-list__filters">
          <gl-input
            [label]="'common.search' | translate"
            [placeholder]="'costCenters.list.searchPlaceholder' | translate"
            [ngModel]="search()"
            (ngModelChange)="onSearchChange($event)"
          />

          <label class="cost-center-list__field" for="cost-center-facility-filter">
            {{ 'common.facility' | translate }}
            <p-select
              inputId="cost-center-facility-filter"
              [options]="facilityOptions()"
              optionLabel="label"
              optionValue="value"
              [ngModel]="facilityId()"
              (ngModelChange)="onFacilityChange($event)"
              [placeholder]="'costCenters.list.allFacilities' | translate"
              [showClear]="true"
              fluid
            />
          </label>
        </div>

        <p-table [value]="costCenters()" [loading]="loading()" [rowHover]="true">
          <ng-template #header>
            <tr>
              <th>{{ 'common.code' | translate }}</th>
              <th>{{ 'common.name' | translate }}</th>
              <th>{{ 'common.facility' | translate }}</th>
              <th>{{ 'common.status' | translate }}</th>
            </tr>
          </ng-template>
          <ng-template #body let-cc>
            <tr (click)="openEdit(cc)" class="cost-center-list__row">
              <td class="cost-center-list__code">{{ cc.code }}</td>
              <td>{{ cc.name }}</td>
              <td>{{ cc.facilityName }}</td>
              <td>
                <p-tag
                  [severity]="cc.isActive ? 'success' : 'secondary'"
                  [value]="(cc.isActive ? 'common.active' : 'common.inactive') | translate"
                />
              </td>
            </tr>
          </ng-template>
          <ng-template #emptymessage>
            <tr><td colspan="4" class="cost-center-list__loading">{{ 'costCenters.list.noResults' | translate }}</td></tr>
          </ng-template>
        </p-table>

        @if (totalCount() > 0) {
          <div class="cost-center-list__pager">
            <gl-button variant="secondary" [disabled]="pageNumber() === 1" (pressed)="previousPage()">{{ 'common.previous' | translate }}</gl-button>
            <span class="cost-center-list__pager-label">{{ translate.instant('common.pageOf', { page: pageNumber(), total: totalPages() }) }}</span>
            <gl-button variant="secondary" [disabled]="pageNumber() >= totalPages()" (pressed)="nextPage()">{{ 'common.next' | translate }}</gl-button>
          </div>
        }
      </div>

      <gl-form-dialog
        [visible]="showDialog()"
        (visibleChange)="showDialog.set($event)"
        [header]="(isEditMode() ? 'costCenters.form.editTitle' : 'costCenters.form.newTitle') | translate"
        [saving]="saving()"
        [saveDisabled]="form.invalid"
        [saveLabel]="'common.save' | translate"
        [cancelLabel]="'common.cancel' | translate"
        (save)="save()"
        (cancelled)="showDialog.set(false)"
      >
        <form [formGroup]="form" class="cost-center-list__dialog-form">
          @if (isEditMode()) {
            <div class="cost-center-list__dialog-status">
              <p-tag [severity]="isActive() ? 'success' : 'secondary'" [value]="(isActive() ? 'common.active' : 'common.inactive') | translate" />
              <gl-button variant="ghost" [loading]="togglingActive()" (pressed)="toggleActive()">
                {{ (isActive() ? 'common.deactivate' : 'common.activate') | translate }}
              </gl-button>
            </div>
          }

          @if (!isEditMode()) {
            <div class="cost-center-list__dialog-row">
              <label class="cost-center-list__field" for="cost-center-facility">
                {{ 'common.facility' | translate }} <span class="cost-center-list__required" aria-hidden="true">*</span>
                <p-select
                  inputId="cost-center-facility"
                  formControlName="facilityId"
                  [options]="facilities()"
                  optionLabel="name"
                  optionValue="id"
                  [placeholder]="'costCenters.form.selectFacility' | translate"
                  fluid
                />
              </label>
              <gl-input [label]="'common.code' | translate" formControlName="code" [required]="true" placeholder="e.g. CC-ICU" />
            </div>
          }

          <div class="cost-center-list__dialog-row">
            <gl-input [label]="'common.nameEnglish' | translate" formControlName="name" [required]="true" placeholder="ICU Cost Center" />
            <gl-input [label]="'common.nameArabic' | translate" formControlName="arabicName" dir="rtl" placeholder="مركز تكلفة العناية المركزة" />
          </div>
        </form>
      </gl-form-dialog>
    </gl-app-shell-layout>
  `,
  styleUrl: './cost-center-list.page.scss',
})
export class CostCenterListPage {
  private readonly costCenterService = inject(CostCenterService);
  private readonly facilityService = inject(FacilityService);
  private readonly toastService = inject(ToastService);
  private readonly formBuilder = inject(FormBuilder);
  protected readonly translate = inject(TranslateService);

  protected readonly costCenters = signal<CostCenter[]>([]);
  protected readonly facilities = signal<Facility[]>([]);
  protected readonly facilityOptions = computed(() => this.facilities().map((f) => ({ label: f.name, value: f.id })));
  protected readonly search = signal('');
  protected readonly facilityId = signal<string | null>(null);
  protected readonly loading = signal(false);
  protected readonly pageNumber = signal(1);
  protected readonly totalCount = signal(0);
  protected readonly totalPages = signal(1);

  protected readonly showDialog = signal(false);
  protected readonly isEditMode = signal(false);
  protected readonly isActive = signal(true);
  protected readonly togglingActive = signal(false);
  protected readonly saving = signal(false);

  private editingId: string | null = null;
  private searchDebounce: ReturnType<typeof setTimeout> | undefined;

  protected readonly form = this.formBuilder.nonNullable.group({
    facilityId: [null as string | null, Validators.required],
    code: ['', Validators.required],
    name: ['', Validators.required],
    arabicName: [''],
  });

  constructor() {
    this.facilityService.list(null, null, false, 1, 200).subscribe((page) => this.facilities.set([...page.items]));
    this.load();
  }

  protected onSearchChange(value: string): void {
    this.search.set(value);
    clearTimeout(this.searchDebounce);
    this.searchDebounce = setTimeout(() => {
      this.pageNumber.set(1);
      this.load();
    }, 300);
  }

  protected onFacilityChange(value: string | null | undefined): void {
    this.facilityId.set(value ?? null);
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

  protected openCreate(): void {
    this.editingId = null;
    this.isEditMode.set(false);
    this.form.reset({ facilityId: null, code: '', name: '', arabicName: '' });
    this.form.controls.facilityId.enable();
    this.form.controls.code.enable();
    this.showDialog.set(true);
  }

  protected openEdit(costCenter: CostCenter): void {
    this.editingId = costCenter.id;
    this.isEditMode.set(true);
    this.isActive.set(costCenter.isActive);
    this.form.reset({
      facilityId: costCenter.facilityId,
      code: costCenter.code,
      name: costCenter.name,
      arabicName: costCenter.arabicName ?? '',
    });
    this.form.controls.facilityId.disable();
    this.form.controls.code.disable();
    this.showDialog.set(true);
  }

  protected toggleActive(): void {
    if (!this.editingId) {
      return;
    }

    const nextActive = !this.isActive();
    this.togglingActive.set(true);

    this.costCenterService.setActive(this.editingId, nextActive).subscribe({
      next: () => {
        this.isActive.set(nextActive);
        this.toastService.success(this.translate.instant(nextActive ? 'costCenters.toast.activated' : 'costCenters.toast.deactivated'));
        this.togglingActive.set(false);
        this.load();
      },
      error: () => {
        this.toastService.error(this.translate.instant('costCenters.toast.updateStatusFailed'));
        this.togglingActive.set(false);
      },
    });
  }

  protected save(): void {
    if (this.form.invalid) {
      return;
    }

    const value = this.form.getRawValue();

    if (value.facilityId === null) {
      return;
    }

    this.saving.set(true);

    const request$: Observable<unknown> = this.isEditMode()
      ? this.costCenterService.update({
          id: this.editingId as string,
          name: value.name,
          arabicName: value.arabicName || null,
        })
      : this.costCenterService.create(
          {
            facilityId: value.facilityId,
            code: value.code,
            name: value.name,
            arabicName: value.arabicName || null,
          },
          crypto.randomUUID(),
        );

    request$.subscribe({
      next: () => {
        this.toastService.success(this.translate.instant(this.isEditMode() ? 'costCenters.toast.updated' : 'costCenters.toast.created'));
        this.saving.set(false);
        this.showDialog.set(false);
        this.load();
      },
      error: () => {
        this.toastService.error(this.translate.instant('costCenters.toast.saveFailed'));
        this.saving.set(false);
      },
    });
  }

  private load(): void {
    this.loading.set(true);

    this.costCenterService.list(this.facilityId(), this.search() || null, false, this.pageNumber(), PAGE_SIZE).subscribe({
      next: (page) => {
        this.costCenters.set([...page.items]);
        this.totalCount.set(page.totalCount);
        this.totalPages.set(Math.max(page.totalPages, 1));
        this.loading.set(false);
      },
      error: () => {
        this.toastService.error(this.translate.instant('costCenters.toast.loadFailed'));
        this.loading.set(false);
      },
    });
  }
}
