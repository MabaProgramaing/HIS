import { ChangeDetectionStrategy, Component, inject, signal } from '@angular/core';
import { FormBuilder, FormsModule, ReactiveFormsModule, Validators } from '@angular/forms';
import { AppShellLayoutComponent, ButtonComponent, FormDialogComponent, InputComponent, ToastService } from '@greenland/his-shared';
import { TranslatePipe, TranslateService } from '@ngx-translate/core';
import { Observable } from 'rxjs';
import { TableModule } from 'primeng/table';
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

      <div class="organization-list">
        <header class="organization-list__header">
          <h1>{{ 'orgs.list.title' | translate }}</h1>
          <gl-button icon="pi pi-plus" (pressed)="openCreate()">{{ 'orgs.list.new' | translate }}</gl-button>
        </header>

        <div class="organization-list__search">
          <gl-input
            [label]="'common.search' | translate"
            [placeholder]="'orgs.list.searchPlaceholder' | translate"
            [ngModel]="search()"
            (ngModelChange)="onSearchChange($event)"
          />
        </div>

        <p-table [value]="organizations()" [loading]="loading()" [rowHover]="true">
          <ng-template #header>
            <tr>
              <th>{{ 'common.code' | translate }}</th>
              <th>{{ 'common.name' | translate }}</th>
              <th>{{ 'orgs.list.legalName' | translate }}</th>
              <th>{{ 'orgs.list.country' | translate }}</th>
              <th>{{ 'common.status' | translate }}</th>
            </tr>
          </ng-template>
          <ng-template #body let-org>
            <tr (click)="openEdit(org)" class="organization-list__row">
              <td class="organization-list__code">{{ org.code }}</td>
              <td>{{ org.name }}</td>
              <td>{{ org.legalName || '—' }}</td>
              <td>{{ org.country || '—' }}</td>
              <td>
                <p-tag
                  [severity]="org.isActive ? 'success' : 'secondary'"
                  [value]="(org.isActive ? 'common.active' : 'common.inactive') | translate"
                />
              </td>
            </tr>
          </ng-template>
          <ng-template #emptymessage>
            <tr><td colspan="5" class="organization-list__loading">{{ 'orgs.list.noResults' | translate }}</td></tr>
          </ng-template>
        </p-table>

        @if (totalCount() > 0) {
          <div class="organization-list__pager">
            <gl-button variant="secondary" [disabled]="pageNumber() === 1" (pressed)="previousPage()">{{ 'common.previous' | translate }}</gl-button>
            <span class="organization-list__pager-label">{{ translate.instant('common.pageOf', { page: pageNumber(), total: totalPages() }) }}</span>
            <gl-button variant="secondary" [disabled]="pageNumber() >= totalPages()" (pressed)="nextPage()">{{ 'common.next' | translate }}</gl-button>
          </div>
        }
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
        (cancel)="showDialog.set(false)"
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
  protected readonly totalPages = signal(1);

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
        this.totalPages.set(Math.max(page.totalPages, 1));
        this.loading.set(false);
      },
      error: () => {
        this.toastService.error(this.translate.instant('orgs.toast.loadFailed'));
        this.loading.set(false);
      },
    });
  }
}
