import { ChangeDetectionStrategy, Component, inject, signal } from '@angular/core';
import { ActivatedRoute } from '@angular/router';
import { FormsModule } from '@angular/forms';
import { AppShellLayoutComponent, ButtonComponent, InputComponent, SelectComponent, SkeletonComponent, ToastService } from '@greenland/his-shared';
import { TranslatePipe, TranslateService } from '@ngx-translate/core';
import { Observable } from 'rxjs';
import { HrNavComponent } from '../shared/hr-nav.component';
import { Employee } from '../employees/employee.models';
import { EmployeeService } from '../employees/employee.service';
import { CONFIDENTIALITY_LEVELS, GRIEVANCE_CATEGORIES, GRIEVANCE_STATUSES, Grievance, GrievanceInvestigationNote } from './grievances.models';
import { GrievanceService } from './grievances.service';

@Component({
  selector: 'his-hr-grievance-detail-page',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [AppShellLayoutComponent, ButtonComponent, InputComponent, SelectComponent, SkeletonComponent, FormsModule, HrNavComponent, TranslatePipe],
  template: `
    <gl-app-shell-layout [showThemeToggle]="true">
      <div gl-sidebar-nav>
        <his-hr-nav />
      </div>

      @if (grievance(); as g) {
        <div class="contract-form">
          <h1>
            {{
              g.isAnonymous
                ? translate.instant('grievances.detail.anonymousGrievance')
                : (g.employeeName ?? translate.instant('grievances.detail.grievanceFallback'))
            }}
          </h1>

          <div class="contract-form__status-bar">
            <span>{{ 'common.status' | translate }}: <strong>{{ statusKey(g.status) | translate }}</strong></span>
            <div class="contract-form__status-actions">
              @if (g.status === 'Filed') {
                <gl-button [loading]="actionLoading()" [disabled]="!investigatorIdInput" (pressed)="assignInvestigator(g)">
                  {{ 'grievances.detail.assignInvestigator' | translate }}
                </gl-button>
              }
              @if (g.status === 'UnderReview' || g.status === 'Escalated') {
                <gl-button [loading]="actionLoading()" [disabled]="!resolutionOutcomeInput" (pressed)="resolve(g)">
                  {{ 'grievances.detail.resolve' | translate }}
                </gl-button>
                <gl-button variant="danger" [loading]="actionLoading()" [disabled]="!dismissalReasonInput" (pressed)="dismiss(g)">
                  {{ 'grievances.detail.dismiss' | translate }}
                </gl-button>
              }
              @if (g.status === 'UnderReview') {
                <gl-button variant="secondary" [loading]="actionLoading()" [disabled]="!escalationReasonInput" (pressed)="escalate(g)">
                  {{ 'grievances.detail.escalate' | translate }}
                </gl-button>
              }
              @if ((g.status === 'Resolved' || g.status === 'Dismissed') && !g.isAppealed) {
                <gl-button variant="secondary" [loading]="actionLoading()" [disabled]="!appealReasonInput" (pressed)="fileAppeal(g)">
                  {{ 'grievances.detail.fileAppeal' | translate }}
                </gl-button>
              }
              @if (g.isAppealed && !g.appealResolvedAt) {
                <gl-button [loading]="actionLoading()" [disabled]="!appealOutcomeInput" (pressed)="resolveAppeal(g)">
                  {{ 'grievances.detail.resolveAppeal' | translate }}
                </gl-button>
              }
            </div>
          </div>

          <div class="contract-form__tabs" role="tablist">
            <button
              type="button"
              role="tab"
              class="contract-form__tab"
              [class.contract-form__tab--active]="activeTab() === 'overview'"
              (click)="activeTab.set('overview')"
            >
              <i class="pi pi-info-circle" aria-hidden="true"></i>
              {{ 'grievances.detail.tabs.overview' | translate }}
            </button>
            <button
              type="button"
              role="tab"
              class="contract-form__tab"
              [class.contract-form__tab--active]="activeTab() === 'notes'"
              (click)="activeTab.set('notes')"
            >
              <i class="pi pi-comments" aria-hidden="true"></i>
              {{ 'grievances.detail.tabs.notes' | translate }}
            </button>
          </div>

          @if (activeTab() === 'overview') {
            @if (g.status === 'Filed') {
              <section class="contract-form__card">
                <div class="contract-form__section-title">{{ 'grievances.detail.assignInvestigator' | translate }}</div>
                <div class="contract-form__row">
                  <gl-select
                    [label]="'grievances.detail.investigator' | translate"
                    [(ngModel)]="investigatorIdInput"
                    [ngModelOptions]="{ standalone: true }"
                    [required]="true"
                    [options]="employees()"
                    optionLabel="fullName"
                    optionValue="id"
                    [placeholder]="'grievances.detail.selectInvestigator' | translate"
                    [filter]="true"
                  />
                  <gl-input
                    [label]="'grievances.detail.slaDueDate' | translate"
                    [(ngModel)]="slaDueDateInput"
                    [ngModelOptions]="{ standalone: true }"
                    [placeholder]="'grievances.detail.slaDueDatePlaceholder' | translate"
                  />
                </div>
              </section>
            }

            @if (g.status === 'UnderReview') {
              <section class="contract-form__card">
                <div class="contract-form__section-title">{{ 'grievances.detail.escalate' | translate }}</div>
                <gl-input [multiline]="true" [label]="'grievances.detail.reason' | translate" [(ngModel)]="escalationReasonInput" [ngModelOptions]="{ standalone: true }" />
              </section>
            }

            @if (g.status === 'UnderReview' || g.status === 'Escalated') {
              <section class="contract-form__card">
                <div class="contract-form__section-title">{{ 'grievances.detail.resolve' | translate }}</div>
                <div class="contract-form__row">
                  <gl-input [multiline]="true" [label]="'grievances.detail.outcome' | translate" [(ngModel)]="resolutionOutcomeInput" [ngModelOptions]="{ standalone: true }" />
                  <gl-input [multiline]="true"
                    [label]="'grievances.detail.notes' | translate"
                    [(ngModel)]="resolutionNotesInput"
                    [ngModelOptions]="{ standalone: true }"
                    [placeholder]="'grievances.detail.optionalPlaceholder' | translate"
                  />
                </div>
              </section>

              <section class="contract-form__card">
                <div class="contract-form__section-title">{{ 'grievances.detail.dismiss' | translate }}</div>
                <gl-input [multiline]="true" [label]="'grievances.detail.reason' | translate" [(ngModel)]="dismissalReasonInput" [ngModelOptions]="{ standalone: true }" />
              </section>
            }

            @if ((g.status === 'Resolved' || g.status === 'Dismissed') && !g.isAppealed) {
              <section class="contract-form__card">
                <div class="contract-form__section-title">{{ 'grievances.detail.fileAppeal' | translate }}</div>
                <gl-input [multiline]="true" [label]="'grievances.detail.reason' | translate" [(ngModel)]="appealReasonInput" [ngModelOptions]="{ standalone: true }" />
              </section>
            }

            @if (g.isAppealed && !g.appealResolvedAt) {
              <section class="contract-form__card">
                <div class="contract-form__section-title">{{ 'grievances.detail.resolveAppeal' | translate }}</div>
                <gl-input [multiline]="true" [label]="'grievances.detail.outcome' | translate" [(ngModel)]="appealOutcomeInput" [ngModelOptions]="{ standalone: true }" />
              </section>
            }

            <section class="contract-form__card">
              <div class="contract-form__section-title">{{ 'grievances.detail.details' | translate }}</div>
              <p>
                {{ 'grievances.list.category' | translate }}: {{ categoryKey(g.category) | translate }}
                &middot; {{ 'grievances.detail.confidentiality' | translate }}: {{ confidentialityKey(g.confidentialityLevel) | translate }}
                &middot; {{ 'grievances.detail.filed' | translate }}: {{ g.filedDate }}
              </p>
              <p>{{ g.description }}</p>
              @if (g.againstEmployeeName) { <p>{{ 'grievances.detail.against' | translate }}: {{ g.againstEmployeeName }}</p> }
              @if (g.investigatorName) {
                <p>
                  {{ 'grievances.detail.investigator' | translate }}: {{ g.investigatorName }}
                  @if (g.slaDueDate) { — {{ 'grievances.detail.slaDue' | translate }} {{ g.slaDueDate }} }
                </p>
              }
              @if (g.escalationReason) { <p>{{ 'grievances.detail.escalated' | translate }}: {{ g.escalationReason }}</p> }
              @if (g.resolutionOutcome) {
                <p>
                  {{ 'grievances.detail.resolution' | translate }}: {{ g.resolutionOutcome }}
                  @if (g.resolutionNotes) { — {{ g.resolutionNotes }} }
                </p>
              }
              @if (g.dismissalReason) { <p>{{ 'grievances.detail.dismissed' | translate }}: {{ g.dismissalReason }}</p> }
              @if (g.isAppealed) {
                <p>
                  {{ 'grievances.detail.appeal' | translate }}: {{ g.appealReason }}
                  @if (g.appealOutcome) { — {{ 'grievances.detail.outcome' | translate }}: {{ g.appealOutcome }} }
                </p>
              }
            </section>
          }

          @if (activeTab() === 'notes') {
            <section class="contract-form__card">
              <div class="contract-form__section-title">{{ 'grievances.detail.addNote' | translate }}</div>
              <form (ngSubmit)="addNote(g)" class="master-data-page__form">
                <div class="contract-form__row">
                  <gl-input [multiline]="true" [label]="'grievances.detail.note' | translate" [(ngModel)]="newNoteInput" [ngModelOptions]="{ standalone: true }" name="newNote" />
                  <gl-input
                    [label]="'grievances.detail.recordedBy' | translate"
                    [(ngModel)]="newNoteRecordedByInput"
                    [ngModelOptions]="{ standalone: true }"
                    name="newNoteRecordedBy"
                  />
                </div>
                <div class="master-data-page__form-actions">
                  <gl-button [loading]="addingNote()" [disabled]="!newNoteInput || !newNoteRecordedByInput" (pressed)="addNote(g)">
                    {{ 'grievances.detail.addNote' | translate }}
                  </gl-button>
                </div>
              </form>
            </section>

            <section class="contract-form__card">
              <div class="contract-form__section-title">{{ 'grievances.detail.investigationNotes' | translate }}</div>
              @if (notes().length === 0) {
                <p class="privilege-detail__empty">{{ 'grievances.detail.noNotes' | translate }}</p>
              } @else {
                <div class="privilege-detail__list">
                  @for (n of notes(); track n.id) {
                    <div class="privilege-detail__item">
                      <span><strong>{{ n.recordedBy }}</strong> ({{ n.recordedAt.substring(0, 10) }}) — {{ n.note }}</span>
                    </div>
                  }
                </div>
              }
            </section>
          }
        </div>
      } @else {
        <div class="contract-form">
          <div class="contract-form__card">
            <gl-skeleton height="1.75rem" width="14rem" />
            <gl-skeleton height="1rem" width="20rem" />
          </div>
          <div class="contract-form__card">
            <gl-skeleton height="1.25rem" width="10rem" />
            <gl-skeleton height="1rem" />
            <gl-skeleton height="1rem" />
            <gl-skeleton height="1rem" width="60%" />
          </div>
        </div>
      }
    </gl-app-shell-layout>
  `,
  styleUrl: '../privileges/privilege-request-detail.page.scss',
})
export class GrievanceDetailPage {
  private readonly grievanceService = inject(GrievanceService);
  private readonly employeeService = inject(EmployeeService);
  private readonly toastService = inject(ToastService);
  private readonly route = inject(ActivatedRoute);
  protected readonly translate = inject(TranslateService);

  protected readonly activeTab = signal<'overview' | 'notes'>('overview');
  protected readonly grievance = signal<Grievance | null>(null);
  protected readonly notes = signal<GrievanceInvestigationNote[]>([]);
  protected readonly employees = signal<Employee[]>([]);
  protected readonly actionLoading = signal(false);
  protected readonly addingNote = signal(false);

  protected investigatorIdInput: string | null = null;
  protected slaDueDateInput = '';
  protected escalationReasonInput = '';
  protected resolutionOutcomeInput = '';
  protected resolutionNotesInput = '';
  protected dismissalReasonInput = '';
  protected appealReasonInput = '';
  protected appealOutcomeInput = '';
  protected newNoteInput = '';
  protected newNoteRecordedByInput = '';

  private grievanceId!: string;

  constructor() {
    this.employeeService.list(null, null, null, false, 1, 200).subscribe((page) => this.employees.set([...page.items]));

    this.route.paramMap.subscribe((params) => {
      const id = params.get('id');

      if (id) {
        this.grievanceId = id;
        this.load();
      }
    });
  }

  protected statusKey(status: string): string {
    const match = GRIEVANCE_STATUSES.find((s) => s.name === status);
    return match ? `grievances.statuses.${match.translationKey}` : status;
  }

  protected categoryKey(category: string): string {
    const match = GRIEVANCE_CATEGORIES.find((c) => c.name === category);
    return match ? `grievances.categories.${match.translationKey}` : category;
  }

  protected confidentialityKey(level: string): string {
    const match = CONFIDENTIALITY_LEVELS.find((c) => c.name === level);
    return match ? `grievances.confidentialityLevels.${match.translationKey}` : level;
  }

  private load(): void {
    this.investigatorIdInput = null;
    this.slaDueDateInput = '';
    this.escalationReasonInput = '';
    this.resolutionOutcomeInput = '';
    this.resolutionNotesInput = '';
    this.dismissalReasonInput = '';
    this.appealReasonInput = '';
    this.appealOutcomeInput = '';
    this.grievanceService.getById(this.grievanceId).subscribe((g) => this.grievance.set(g));
    this.grievanceService.listInvestigationNotes(this.grievanceId).subscribe((notes) => this.notes.set([...notes]));
  }

  private runLifecycleAction(request$: Observable<void>, successMessage: string): void {
    this.actionLoading.set(true);

    request$.subscribe({
      next: () => {
        this.toastService.success(successMessage);
        this.actionLoading.set(false);
        this.load();
      },
      error: () => {
        this.toastService.error(this.translate.instant('grievances.toast.invalidAction'));
        this.actionLoading.set(false);
      },
    });
  }

  protected assignInvestigator(g: Grievance): void {
    if (!this.investigatorIdInput) {
      return;
    }

    this.runLifecycleAction(
      this.grievanceService.assignInvestigator(g.id, this.investigatorIdInput, this.slaDueDateInput || null),
      this.translate.instant('grievances.toast.investigatorAssigned'),
    );
  }

  protected escalate(g: Grievance): void {
    if (!this.escalationReasonInput) {
      return;
    }

    this.runLifecycleAction(this.grievanceService.escalate(g.id, this.escalationReasonInput), this.translate.instant('grievances.toast.escalated'));
  }

  protected resolve(g: Grievance): void {
    if (!this.resolutionOutcomeInput) {
      return;
    }

    this.runLifecycleAction(
      this.grievanceService.resolve(g.id, this.resolutionOutcomeInput, this.resolutionNotesInput || null),
      this.translate.instant('grievances.toast.resolved'),
    );
  }

  protected dismiss(g: Grievance): void {
    if (!this.dismissalReasonInput) {
      return;
    }

    this.runLifecycleAction(this.grievanceService.dismiss(g.id, this.dismissalReasonInput), this.translate.instant('grievances.toast.dismissed'));
  }

  protected fileAppeal(g: Grievance): void {
    if (!this.appealReasonInput) {
      return;
    }

    this.runLifecycleAction(this.grievanceService.appeal(g.id, this.appealReasonInput), this.translate.instant('grievances.toast.appealFiled'));
  }

  protected resolveAppeal(g: Grievance): void {
    if (!this.appealOutcomeInput) {
      return;
    }

    this.runLifecycleAction(this.grievanceService.resolveAppeal(g.id, this.appealOutcomeInput), this.translate.instant('grievances.toast.appealResolved'));
  }

  protected addNote(g: Grievance): void {
    if (!this.newNoteInput || !this.newNoteRecordedByInput) {
      return;
    }

    this.addingNote.set(true);

    this.grievanceService.addInvestigationNote(g.id, this.newNoteInput, this.newNoteRecordedByInput).subscribe({
      next: () => {
        this.toastService.success(this.translate.instant('grievances.toast.noteAdded'));
        this.addingNote.set(false);
        this.newNoteInput = '';
        this.newNoteRecordedByInput = '';
        this.load();
      },
      error: () => {
        this.toastService.error(this.translate.instant('grievances.toast.addNoteFailed'));
        this.addingNote.set(false);
      },
    });
  }
}
