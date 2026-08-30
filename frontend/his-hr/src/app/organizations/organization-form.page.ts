import { ChangeDetectionStrategy, Component, inject, signal } from '@angular/core';
import { ActivatedRoute, Router } from '@angular/router';
import { FormBuilder, ReactiveFormsModule, Validators } from '@angular/forms';
import { AppShellLayoutComponent, ButtonComponent, InputComponent, ToastService } from '@greenland/his-shared';
import { TranslatePipe, TranslateService } from '@ngx-translate/core';
import { Observable } from 'rxjs';
import { HrNavComponent } from '../shared/hr-nav.component';
import { OrganizationService } from './organization.service';

@Component({
  selector: 'his-hr-organization-form-page',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [AppShellLayoutComponent, ButtonComponent, InputComponent, ReactiveFormsModule, HrNavComponent, TranslatePipe],
  template: `
    <gl-app-shell-layout>
      <div gl-sidebar-nav>
        <his-hr-nav />
      </div>

      <div class="organization-form">
        <h1>{{ (isEditMode() ? 'orgs.form.editTitle' : 'orgs.form.newTitle') | translate }}</h1>

        <form [formGroup]="form" (ngSubmit)="save()" class="organization-form__card">
          <div class="organization-form__row">
            @if (!isEditMode()) {
              <gl-input [label]="'common.code' | translate" formControlName="code" [required]="true" placeholder="e.g. GLHG" />
            }
            <gl-input [label]="'orgs.form.nameEnglish' | translate" formControlName="name" [required]="true" placeholder="GreenLand Healthcare Group" />
          </div>

          <div class="organization-form__row">
            <gl-input [label]="'orgs.form.nameArabic' | translate" formControlName="arabicName" dir="rtl" placeholder="مجموعة جرين لاند الصحية" />
            <gl-input [label]="'orgs.form.legalName' | translate" formControlName="legalName" [placeholder]="'orgs.form.legalNamePlaceholder' | translate" />
          </div>

          <div class="organization-form__row">
            <gl-input [label]="'orgs.form.country' | translate" formControlName="country" placeholder="e.g. JO" />
          </div>

          <div class="organization-form__actions">
            <gl-button variant="secondary" (pressed)="cancel()">{{ 'common.cancel' | translate }}</gl-button>
            @if (isEditMode()) {
              <gl-button variant="danger" [loading]="togglingActive()" (pressed)="toggleActive()">
                {{ (isActive() ? 'common.deactivate' : 'common.activate') | translate }}
              </gl-button>
            }
            <gl-button [loading]="saving()" [disabled]="form.invalid" (pressed)="save()">{{ 'common.save' | translate }}</gl-button>
          </div>
        </form>
      </div>
    </gl-app-shell-layout>
  `,
  styleUrl: './organization-form.page.scss',
})
export class OrganizationFormPage {
  private readonly organizationService = inject(OrganizationService);
  private readonly toastService = inject(ToastService);
  private readonly router = inject(Router);
  private readonly route = inject(ActivatedRoute);
  private readonly formBuilder = inject(FormBuilder);
  private readonly translate = inject(TranslateService);

  protected readonly saving = signal(false);
  protected readonly isEditMode = signal(false);
  protected readonly isActive = signal(true);
  protected readonly togglingActive = signal(false);

  private organizationId: string | null = null;

  protected readonly form = this.formBuilder.nonNullable.group({
    code: ['', Validators.required],
    name: ['', Validators.required],
    arabicName: [''],
    legalName: [''],
    country: [''],
  });

  constructor() {
    const id = this.route.snapshot.paramMap.get('id');

    if (id) {
      this.organizationId = id;
      this.isEditMode.set(true);
      this.form.controls.code.disable();

      this.organizationService.getById(id).subscribe((org) => {
        this.form.patchValue({
          code: org.code,
          name: org.name,
          arabicName: org.arabicName ?? '',
          legalName: org.legalName ?? '',
          country: org.country ?? '',
        });
        this.isActive.set(org.isActive);
      });
    }
  }

  protected cancel(): void {
    this.router.navigate(['/organizations']);
  }

  protected toggleActive(): void {
    if (!this.organizationId) {
      return;
    }

    const nextActive = !this.isActive();
    this.togglingActive.set(true);

    this.organizationService.setActive(this.organizationId, nextActive).subscribe({
      next: () => {
        this.isActive.set(nextActive);
        this.toastService.success(this.translate.instant(nextActive ? 'orgs.toast.activated' : 'orgs.toast.deactivated'));
        this.togglingActive.set(false);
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
          id: this.organizationId as string,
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
        this.router.navigate(['/organizations']);
      },
      error: () => {
        this.toastService.error(this.translate.instant('orgs.toast.saveFailed'));
        this.saving.set(false);
      },
    });
  }
}
