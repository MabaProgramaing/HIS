import { ChangeDetectionStrategy, Component, inject, signal } from '@angular/core';
import { Router } from '@angular/router';
import { FormBuilder, ReactiveFormsModule, Validators } from '@angular/forms';
import { AppShellLayoutComponent, ButtonComponent, InputComponent, ToastService, type AppError } from '@greenland/his-shared';
import { HrNavComponent } from '../shared/hr-nav.component';
import { Committee } from './committee.models';
import { CommitteeService } from './committee.service';

@Component({
  selector: 'his-hr-committee-list-page',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [AppShellLayoutComponent, ButtonComponent, InputComponent, ReactiveFormsModule, HrNavComponent],
  template: `
    <gl-app-shell-layout>
      <div gl-sidebar-nav>
        <his-hr-nav />
      </div>

      <div class="master-data-page">
        <h1>Committees</h1>

        <div class="master-data-page__grid">
          <section class="master-data-page__card">
            <h2 class="master-data-page__card-title">New Committee</h2>

            <form [formGroup]="form" (ngSubmit)="create()" class="master-data-page__form">
              <gl-input label="Name" formControlName="name" [required]="true" placeholder="e.g. Credentials Committee" />
              <gl-input label="Description" formControlName="description" placeholder="optional" />

              <div class="master-data-page__form-actions">
                <gl-button [loading]="creating()" [disabled]="form.invalid" (pressed)="create()">Create Committee</gl-button>
              </div>
            </form>
          </section>

          <section class="master-data-page__card">
            <div class="master-data-page__card-header">
              <h2 class="master-data-page__card-title">Committees</h2>
              <label class="master-data-page__toggle">
                <input type="checkbox" [checked]="showInactive()" (change)="toggleShowInactive()" />
                Show inactive
              </label>
            </div>

            @if (committees().length === 0) {
              <p class="master-data-page__empty">No committees found.</p>
            } @else {
              <div class="master-data-page__table-wrap">
                <table class="master-data-page__table">
                  <thead>
                    <tr>
                      <th>Name</th>
                      <th>Description</th>
                      <th>Status</th>
                      <th class="master-data-page__actions-col">Actions</th>
                    </tr>
                  </thead>
                  <tbody>
                    @for (committee of committees(); track committee.id) {
                      <tr (click)="open(committee)" class="master-data-page__row">
                        <td>{{ committee.name }}</td>
                        <td>{{ committee.description ?? '—' }}</td>
                        <td>{{ committee.isActive ? 'Active' : 'Inactive' }}</td>
                        <td class="master-data-page__actions-col" (click)="$event.stopPropagation()">
                          @if (committee.isActive) {
                            <gl-button variant="ghost" (pressed)="deactivate(committee)">Deactivate</gl-button>
                          }
                        </td>
                      </tr>
                    }
                  </tbody>
                </table>
              </div>
            }
          </section>
        </div>
      </div>
    </gl-app-shell-layout>
  `,
  styleUrl: '../privileges/privileges.page.scss',
})
export class CommitteeListPage {
  private readonly committeeService = inject(CommitteeService);
  private readonly toastService = inject(ToastService);
  private readonly router = inject(Router);
  private readonly formBuilder = inject(FormBuilder);

  protected readonly committees = signal<Committee[]>([]);
  protected readonly creating = signal(false);
  protected readonly showInactive = signal(false);

  protected readonly form = this.formBuilder.nonNullable.group({
    name: ['', Validators.required],
    description: [null as string | null],
  });

  constructor() {
    this.load();
  }

  protected create(): void {
    if (this.form.invalid) {
      return;
    }

    const value = this.form.getRawValue();
    this.creating.set(true);

    this.committeeService.create({ name: value.name, description: value.description }, crypto.randomUUID()).subscribe({
      next: () => {
        this.toastService.success('Committee created.');
        this.form.reset();
        this.creating.set(false);
        this.load();
      },
      error: (error: AppError) => {
        this.toastService.error(error.detail);
        this.creating.set(false);
      },
    });
  }

  protected toggleShowInactive(): void {
    this.showInactive.update((value) => !value);
    this.load();
  }

  protected open(committee: Committee): void {
    this.router.navigate(['/committees', committee.id]);
  }

  protected deactivate(committee: Committee): void {
    this.committeeService.deactivate(committee.id).subscribe({
      next: () => {
        this.toastService.success('Committee deactivated.');
        this.load();
      },
      error: (error: AppError) => this.toastService.error(error.detail),
    });
  }

  private load(): void {
    this.committeeService.list(this.showInactive() ? null : true, 1, 100).subscribe({
      next: (page) => this.committees.set([...page.items]),
      error: (error: AppError) => this.toastService.error(error.detail),
    });
  }
}
