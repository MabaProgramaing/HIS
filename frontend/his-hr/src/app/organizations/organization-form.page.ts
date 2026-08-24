import { ChangeDetectionStrategy, Component, inject, signal } from '@angular/core';
import { ActivatedRoute, Router } from '@angular/router';
import { FormBuilder, ReactiveFormsModule, Validators } from '@angular/forms';
import { AppShellLayoutComponent, ButtonComponent, InputComponent, ToastService } from '@greenland/his-shared';
import { Observable } from 'rxjs';
import { HrNavComponent } from '../shared/hr-nav.component';
import { OrganizationService } from './organization.service';

@Component({
  selector: 'his-hr-organization-form-page',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [AppShellLayoutComponent, ButtonComponent, InputComponent, ReactiveFormsModule, HrNavComponent],
  template: `
    <gl-app-shell-layout>
      <div gl-sidebar-nav>
        <his-hr-nav />
      </div>

      <div class="organization-form">
        <h1>{{ isEditMode() ? 'Edit Organization' : 'New Organization' }}</h1>

        <form [formGroup]="form" (ngSubmit)="save()" class="organization-form__card">
          <div class="organization-form__row">
            @if (!isEditMode()) {
              <gl-input label="Code" formControlName="code" [required]="true" placeholder="e.g. GLHG" />
            }
            <gl-input label="Name (English)" formControlName="name" [required]="true" placeholder="GreenLand Healthcare Group" />
          </div>

          <div class="organization-form__row">
            <gl-input label="Name (Arabic)" formControlName="arabicName" dir="rtl" placeholder="مجموعة جرين لاند الصحية" />
            <gl-input label="Legal Name" formControlName="legalName" placeholder="Registered legal entity name" />
          </div>

          <div class="organization-form__row">
            <gl-input label="Country" formControlName="country" placeholder="e.g. JO" />
          </div>

          <div class="organization-form__actions">
            <gl-button variant="secondary" (pressed)="cancel()">Cancel</gl-button>
            @if (isEditMode()) {
              <gl-button variant="danger" [loading]="togglingActive()" (pressed)="toggleActive()">
                {{ isActive() ? 'Deactivate' : 'Activate' }}
              </gl-button>
            }
            <gl-button [loading]="saving()" [disabled]="form.invalid" (pressed)="save()">Save</gl-button>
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
        this.toastService.success(nextActive ? 'Organization activated.' : 'Organization deactivated.');
        this.togglingActive.set(false);
      },
      error: () => {
        this.toastService.error('Failed to update organization status.');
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
        this.toastService.success(this.isEditMode() ? 'Organization updated.' : 'Organization created.');
        this.router.navigate(['/organizations']);
      },
      error: () => {
        this.toastService.error('Failed to save organization.');
        this.saving.set(false);
      },
    });
  }
}
