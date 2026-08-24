import { ChangeDetectionStrategy, Component, inject, signal } from '@angular/core';
import { ActivatedRoute, Router } from '@angular/router';
import { FormsModule } from '@angular/forms';
import { AppShellLayoutComponent, ButtonComponent, ToastService } from '@greenland/his-shared';
import { HrNavComponent } from '../shared/hr-nav.component';
import { OnboardingInstanceDetail, OnboardingTaskInstance } from './onboarding.models';
import { OnboardingService } from './onboarding.service';

@Component({
  selector: 'his-hr-onboarding-instance-detail-page',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [AppShellLayoutComponent, ButtonComponent, FormsModule, HrNavComponent],
  template: `
    <gl-app-shell-layout>
      <div gl-sidebar-nav>
        <his-hr-nav />
      </div>

      @if (instance(); as instance) {
        <div class="instance-detail">
          <h1>{{ instance.employeeName }}'s Onboarding</h1>

          <div class="instance-detail__status-bar">
            <span>Template: <strong>{{ instance.templateName }}</strong></span>
            <span>Started: {{ instance.startedOn }}</span>
            <span>Status: <strong>{{ instance.status }}</strong></span>
            @if (instance.status === 'InProgress') {
              <gl-button variant="danger" [loading]="cancelling()" (pressed)="cancelOnboarding()">Cancel</gl-button>
            }
          </div>

          <div class="instance-detail__tasks">
            @for (task of instance.tasks; track task.id) {
              <div class="instance-detail__task">
                <div class="instance-detail__task-header">
                  <span class="instance-detail__task-name">
                    {{ task.taskName }}
                    @if (task.isMandatory) {
                      <span class="instance-detail__mandatory-badge">Mandatory</span>
                    }
                  </span>
                  <span class="instance-detail__status-badge" [attr.data-status]="task.status">{{ task.status }}</span>
                </div>

                @if (task.description) {
                  <p class="instance-detail__task-description">{{ task.description }}</p>
                }

                <div class="instance-detail__task-meta">
                  <span>Owner: {{ task.ownerRole }}</span>
                  <span>Due: {{ task.dueDate }}</span>
                  @if (task.requiredEvidence) {
                    <span>Evidence required: {{ task.requiredEvidence }}</span>
                  }
                </div>

                @if (task.status === 'Completed' || task.status === 'Skipped') {
                  <p class="instance-detail__task-note">
                    {{ task.status === 'Completed' ? 'Completed' : 'Skipped' }} by {{ task.completedBy }} on {{ task.completedAt }}
                    @if (task.evidenceNote) {
                      — {{ task.evidenceNote }}
                    }
                  </p>
                } @else {
                  <div class="instance-detail__task-actions">
                    <input class="instance-detail__note-input" placeholder="Evidence / notes (optional)" [(ngModel)]="noteInputs[task.id]" />
                    <gl-button variant="secondary" [loading]="actionLoading()" (pressed)="skipTask(task)">Skip</gl-button>
                    <gl-button [loading]="actionLoading()" (pressed)="completeTask(task)">Complete</gl-button>
                  </div>
                }
              </div>
            }
          </div>
        </div>
      }
    </gl-app-shell-layout>
  `,
  styleUrl: './onboarding-instance-detail.page.scss',
})
export class OnboardingInstanceDetailPage {
  private readonly onboardingService = inject(OnboardingService);
  private readonly toastService = inject(ToastService);
  private readonly router = inject(Router);
  private readonly route = inject(ActivatedRoute);

  protected readonly instance = signal<OnboardingInstanceDetail | null>(null);
  protected readonly actionLoading = signal(false);
  protected readonly cancelling = signal(false);
  protected readonly noteInputs: Record<string, string> = {};

  private instanceId: string;

  constructor() {
    this.instanceId = this.route.snapshot.paramMap.get('id') as string;
    this.load();
  }

  private load(): void {
    this.onboardingService.getInstanceById(this.instanceId).subscribe((instance) => this.instance.set(instance));
  }

  protected completeTask(task: OnboardingTaskInstance): void {
    this.actionLoading.set(true);

    this.onboardingService.completeTask(task.id, this.noteInputs[task.id] || null).subscribe({
      next: () => {
        this.toastService.success('Task completed.');
        this.actionLoading.set(false);
        this.load();
      },
      error: () => {
        this.toastService.error('Failed to complete task.');
        this.actionLoading.set(false);
      },
    });
  }

  protected skipTask(task: OnboardingTaskInstance): void {
    this.actionLoading.set(true);

    this.onboardingService.skipTask(task.id, this.noteInputs[task.id] || null).subscribe({
      next: () => {
        this.toastService.success('Task skipped.');
        this.actionLoading.set(false);
        this.load();
      },
      error: () => {
        this.toastService.error('Failed to skip task.');
        this.actionLoading.set(false);
      },
    });
  }

  protected cancelOnboarding(): void {
    this.cancelling.set(true);

    this.onboardingService.cancel(this.instanceId).subscribe({
      next: () => {
        this.toastService.success('Onboarding cancelled.');
        this.cancelling.set(false);
        this.router.navigate(['/onboarding']);
      },
      error: () => {
        this.toastService.error('Failed to cancel onboarding.');
        this.cancelling.set(false);
      },
    });
  }
}
