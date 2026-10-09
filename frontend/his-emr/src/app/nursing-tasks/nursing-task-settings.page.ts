import { ChangeDetectionStrategy, Component, DestroyRef, inject, signal } from '@angular/core';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { FormsModule } from '@angular/forms';
import { TranslatePipe, TranslateService } from '@ngx-translate/core';
import { AppShellLayoutComponent, ButtonComponent, PageHeaderComponent, ToastService } from '@greenland/his-shared';
import { EmrNavComponent } from '../shared/emr-nav.component';
import { NursingTaskService } from './nursing-task.service';
import { NursingTaskType } from './nursing-task.models';

/**
 * How long each type of nursing task may run late before it escalates to the ward's charge nurse. The task
 * types themselves are the "nursing-task-type" catalog in Reference Data; a type left at the default uses
 * 30 minutes.
 */
@Component({
  selector: 'his-emr-nursing-task-settings-page',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [AppShellLayoutComponent, ButtonComponent, PageHeaderComponent, EmrNavComponent, FormsModule, TranslatePipe],
  styleUrls: ['../patient-billing/service-prices.page.scss'],
  template: `
    <gl-app-shell-layout>
      <div gl-sidebar-nav>
        <his-emr-nav />
      </div>

      <div class="sp">
        <gl-page-header icon="pi-stopwatch" [title]="'emr.nav.nursingTaskEscalation' | translate" [subtitle]="'emr.nt.settingsSubtitle' | translate" />

        <p class="sp__hint"><i class="pi pi-info-circle" aria-hidden="true"></i>{{ 'emr.nt.settingsHint' | translate }}</p>

        <section class="sp__list pf-card">
          @if (types().length === 0) {
            <p class="sp__empty">{{ 'emr.s.loading' | translate }}</p>
          } @else {
            <div class="sp__table-wrap">
              <table class="sp__table">
                <thead>
                  <tr>
                    <th scope="col">{{ 'emr.nt.taskType' | translate }}</th>
                    <th scope="col">{{ 'emr.nt.graceMinutes' | translate }}</th>
                    <th scope="col"><span class="sp__muted">{{ 'emr.s.actions' | translate }}</span></th>
                  </tr>
                </thead>
                <tbody>
                  @for (t of types(); track t.taskTypeItemId) {
                    <tr>
                      <td>
                        <span class="sp__name">{{ name(t) }}</span>
                        <span class="sp__muted sp__code" dir="ltr">{{ t.code }}</span>
                      </td>
                      <td>
                        <input
                          type="number"
                          class="sp__input"
                          dir="ltr"
                          min="0"
                          max="1440"
                          step="5"
                          [attr.aria-label]="('emr.nt.graceMinutes' | translate) + ' ' + name(t)"
                          [ngModel]="draft()[t.taskTypeItemId] ?? t.graceMinutes"
                          (ngModelChange)="setDraft(t, +$event)"
                        />
                        @if (t.isDefault && draft()[t.taskTypeItemId] === undefined) {
                          <span class="sp__muted">{{ 'emr.nt.defaultGrace' | translate }}</span>
                        }
                      </td>
                      <td class="sp__num">
                        <gl-button variant="secondary" [disabled]="saving() || !changed(t)" (pressed)="save(t)">{{ 'emr.s.save' | translate }}</gl-button>
                      </td>
                    </tr>
                  }
                </tbody>
              </table>
            </div>
          }
        </section>
      </div>
    </gl-app-shell-layout>
  `,
})
export class NursingTaskSettingsPage {
  private readonly service = inject(NursingTaskService);
  private readonly toastService = inject(ToastService);
  private readonly translate = inject(TranslateService);
  private readonly destroyRef = inject(DestroyRef);

  protected readonly types = signal<NursingTaskType[]>([]);
  protected readonly draft = signal<Partial<Record<string, number>>>({});
  protected readonly saving = signal(false);

  constructor() {
    this.load();
  }

  protected name(type: NursingTaskType): string {
    return (this.translate.currentLang() === 'ar' && type.nameAr) || type.nameEn;
  }

  protected setDraft(type: NursingTaskType, minutes: number): void {
    this.draft.set({ ...this.draft(), [type.taskTypeItemId]: minutes });
  }

  protected changed(type: NursingTaskType): boolean {
    const value = this.draft()[type.taskTypeItemId];
    return value !== undefined && value !== type.graceMinutes && value >= 0 && value <= 1440;
  }

  protected save(type: NursingTaskType): void {
    const minutes = this.draft()[type.taskTypeItemId];
    if (minutes === undefined) {
      return;
    }
    this.saving.set(true);
    this.service
      .setGrace(type.taskTypeItemId, minutes)
      .pipe(takeUntilDestroyed(this.destroyRef))
      .subscribe({
        next: () => {
          this.saving.set(false);
          const rest = { ...this.draft() };
          delete rest[type.taskTypeItemId];
          this.draft.set(rest);
          this.toastService.success(this.translate.instant('emr.nt.graceSaved'));
          this.load();
        },
        error: (error: { message?: string }) => {
          this.saving.set(false);
          this.toastService.error(error?.message || this.translate.instant('emr.s.actionFailed'));
        },
      });
  }

  private load(): void {
    this.service
      .types()
      .pipe(takeUntilDestroyed(this.destroyRef))
      .subscribe({ next: (types) => this.types.set(types), error: () => this.types.set([]) });
  }
}
