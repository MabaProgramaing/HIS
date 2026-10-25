import { ChangeDetectionStrategy, Component, computed, inject, signal } from '@angular/core';
import { FormBuilder, FormsModule, ReactiveFormsModule, Validators } from '@angular/forms';
import {
  AppShellLayoutComponent, ButtonComponent, DataTableCellDirective, DataTableComponent, FormDialogComponent,
  InputComponent, ToastService, type DataTableColumn,
} from '@greenland/his-shared';
import { TranslatePipe, TranslateService } from '@ngx-translate/core';
import { Observable } from 'rxjs';
import { TagModule } from 'primeng/tag';
import { HrNavComponent } from '../shared/hr-nav.component';
import { Organization } from './organization.models';
import { OrganizationService } from './organization.service';

const PAGE_SIZE = 20;

@Component({
  selector: 'his-hr-organization-list-page',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [
    AppShellLayoutComponent,
    ButtonComponent,
    InputComponent,
    FormDialogComponent,
    FormsModule,
    ReactiveFormsModule,
    DataTableCellDirective,
    DataTableComponent,
    TagModule,
    HrNavComponent,
    TranslatePipe,
  ],
  template: `
    <gl-app-shell-layout [showThemeToggle]="true">
      <div gl-sidebar-nav>
        <his-hr-nav />
      </div>

      <div class="organization-list">
        <gl-data-table
          [items]="organizations()"
          [columns]="columns()"
          [loading]="loading()"
          [totalCount]="totalCount()"
          [pageSize]="pageSize"
          [pageIndex]="pageNumber() - 1"
          [clickableRows]="true"
          [rowKey]="'id'"
          [title]="'orgs.list.title' | translate"
          [searchable]="true"
          [search]="search()"
          (searchChange)="onSearchChange($event)"
          (pageChange)="onPageChange($event)"
          (rowClick)="openEdit($event)"
        >
          <gl-button toolbar-actions (pressed)="openCreate()">{{ 'orgs.list.new' | translate }}</gl-button>
          <ng-template glCell="status" let-org>
            <p-tag
              [severity]="org.isActive ? 'success' : 'secondary'"
              [value]="(org.isActive ? 'common.active' : 'common.inactive') | translate"
            />
          </ng-template>
        </gl-data-table>
      </div>

      <gl-form-dialog
        [visible]="showDialog()"
        (visibleChange)="showDialog.set($event)"
        [header]="(isEditMode() ? 'orgs.form.editTitle' : 'orgs.form.newTitle') | translate"
        [saving]="saving()"
        [saveDisabled]="form.invalid"
        [saveLabel]="'common.save' | translate"
        [cancelLabel]="'common.cancel' | translate"
        (save)="save()"
        (cancelled)="showDialog.set(false)"
      >
        <form [formGroup]="form" class="organization-list__dialog-form">
          @if (isEditMode()) {
            <div class="organization-list__dialog-status">
              <p-tag [severity]="isActive() ? 'success' : 'secondary'" [value]="(isActive() ? 'common.active' : 'common.inactive') | translate" />
              <gl-button variant="ghost" [loading]="togglingActive()" (pressed)="toggleActive()">
                {{ (isActive() ? 'common.deactivate' : 'common.activate') | translate }}
              </gl-button>
            </div>
          }

          <div class="organization-list__dialog-row">
            @if (!isEditMode()) {
              <gl-input [label]="'common.code' | translate" formControlName="code" [required]="true" placeholder="e.g. GLHG" />
            }
            <gl-input [label]="'orgs.form.nameEnglish' | translate" formControlName="name" [required]="true" placeholder="GreenLand Healthcare Group" />
          </div>

          <div class="organization-list__dialog-row">
            <gl-input [label]="'orgs.form.nameArabic' | translate" formControlName="arabicName" dir="rtl" placeholder="مجموعة جرين لاند الصحية" />
            <gl-input [label]="'orgs.form.legalName' | translate" formControlName="legalName" [placeholder]="'orgs.form.legalNamePlaceholder' | translate" />
          </div>

          <gl-input [label]="'orgs.form.country' | translate" formControlName="country" placeholder="e.g. JO" />
        </form>
      </gl-form-dialog>
    </gl-app-shell-layout>
  `,
  styleUrl: './organization-list.page.scss',
})
export class OrganizationListPage {
  private readonly organizationService = inject(OrganizationService);
  private readonly toastService = inject(ToastService);
  private readonly formBuilder = inject(FormBuilder);
  protected readonly translate = inject(TranslateService);

  protected readonly organizations = signal<Organization[]>([]);
  protected readonly search = signal('');
  protected readonly loading = signal(false);
  protected readonly pageNumber = signal(1);
  protected readonly totalCount = signal(0);
  protected readonly pageSize = PAGE_SIZE;

  protected readonly columns = computed<DataTableColumn<Organization>[]>(() => {
    this.translate.currentLang();
    return [
      { key: 'code', header: this.translate.instant('common.code'), alwaysVisible: true, cell: (row) => row.code },
      { key: 'name', header: this.translate.instant('common.name'), cell: (row) => row.name },
      { key: 'legalName', header: this.translate.instant('orgs.list.legalName'), cell: (row) => row.legalName || '—' },
      { key: 'country', header: this.translate.instant('orgs.list.country'), cell: (row) => row.country || '—' },
      { key: 'status', header: this.translate.instant('common.status'), exportable: false },
    ];
  });

  protected readonly showDialog = signal(false);
  protected readonly isEditMode = signal(false);
  protected readonly isActive = signal(true);
  protected readonly togglingActive = signal(false);
  protected readonly saving = signal(false);

  private editingId: string | null = null;
  private searchDebounce: ReturnType<typeof setTimeout> | undefined;

  protected readonly form = this.formBuilder.nonNullable.group({
    code: ['', Validators.required],
    name: ['', Validators.required],
    arabicName: [''],
    legalName: [''],
    country: [''],
  });

  constructor() {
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

  protected onPageChange(pageIndex: number): void {
    this.pageNumber.set(pageIndex + 1);
    this.load();
  }

  protected openCreate(): void {
    this.editingId = null;
    this.isEditMode.set(false);
    this.form.reset({ code: '', name: '', arabicName: '', legalName: '', country: '' });
    this.form.controls.code.enable();
    this.showDialog.set(true);
  }

  protected openEdit(org: Organization): void {
    this.editingId = org.id;
    this.isEditMode.set(true);
    this.isActive.set(org.isActive);
    this.form.reset({
      code: org.code,
      name: org.name,
      arabicName: org.arabicName ?? '',
      legalName: org.legalName ?? '',
      country: org.country ?? '',
    });
    this.form.controls.code.disable();
    this.showDialog.set(true);
  }

  protected toggleActive(): void {
    if (!this.editingId) {
      return;
    }

    const nextActive = !this.isActive();
    this.togglingActive.set(true);

    this.organizationService.setActive(this.editingId, nextActive).subscribe({
      next: () => {
        this.isActive.set(nextActive);
        this.toastService.success(this.translate.instant(nextActive ? 'orgs.toast.activated' : 'orgs.toast.deactivated'));
        this.togglingActive.set(false);
        this.load();
      },
      error: () => {
        this.toastService.error(this.translate.instant('orgs.toast.updateStatusFailed'));
        this.togglingActive.set(false);
      },
    });
  }

  protected save(): void {
    if (this.form.invalid) {
      return;
    }

    const value = this.form.getRawValue();
    this.saving.set(true);

    const request$: Observable<unknown> = this.isEditMode()
      ? this.organizationService.update({
          id: this.editingId as string,
          name: value.name,
          arabicName: value.arabicName || null,
          legalName: value.legalName || null,
          country: value.country || null,
        })
      : this.organizationService.create(
          {
            code: value.code,
            name: value.name,
            arabicName: value.arabicName || null,
            legalName: value.legalName || null,
            country: value.country || null,
          },
          crypto.randomUUID(),
        );

    request$.subscribe({
      next: () => {
        this.toastService.success(this.translate.instant(this.isEditMode() ? 'orgs.toast.updated' : 'orgs.toast.created'));
        this.saving.set(false);
        this.showDialog.set(false);
        this.load();
      },
      error: () => {
        this.toastService.error(this.translate.instant('orgs.toast.saveFailed'));
        this.saving.set(false);
      },
    });
  }

  private load(): void {
    this.loading.set(true);

    this.organizationService.list(this.search() || null, false, this.pageNumber(), PAGE_SIZE).subscribe({
      next: (page) => {
        this.organizations.set([...page.items]);
        this.totalCount.set(page.totalCount);
        this.loading.set(false);
      },
      error: () => {
        this.toastService.error(this.translate.instant('orgs.toast.loadFailed'));
        this.loading.set(false);
      },
    });
  }
}
