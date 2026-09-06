import { ChangeDetectionStrategy, Component, computed, inject, signal } from '@angular/core';
import { Router } from '@angular/router';
import { FormBuilder, ReactiveFormsModule, Validators } from '@angular/forms';
import { AppShellLayoutComponent, ButtonComponent, InputComponent, ToastService, type AppError } from '@greenland/his-shared';
import { TranslatePipe, TranslateService } from '@ngx-translate/core';
import { HrNavComponent } from '../shared/hr-nav.component';
import { SURVEY_QUESTION_TYPES, SURVEY_TYPES } from './survey.models';
import { SurveyService } from './survey.service';

@Component({
  selector: 'his-hr-survey-form-page',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [AppShellLayoutComponent, ButtonComponent, InputComponent, ReactiveFormsModule, HrNavComponent, TranslatePipe],
  template: `
    <gl-app-shell-layout [showThemeToggle]="true">
      <div gl-sidebar-nav>
        <his-hr-nav />
      </div>

      <div class="template-form">
        <h1>{{ 'surveys.form.title' | translate }}</h1>

        <form [formGroup]="form" (ngSubmit)="save()" class="template-form__card">
          <div class="template-form__section-title">{{ 'surveys.form.sectionIdentification' | translate }}</div>

          <div class="template-form__row">
            <gl-input [label]="'surveys.fields.title' | translate" formControlName="title" [required]="true" [placeholder]="'surveys.form.titlePlaceholder' | translate" />
            <label class="template-form__field">
              {{ 'common.type' | translate }}
              <select class="template-form__select" formControlName="surveyType">
                @for (t of surveyTypes(); track t.value) {
                  <option [ngValue]="t.value">{{ t.label }}</option>
                }
              </select>
            </label>
          </div>

          <label class="template-form__checkbox">
            <input type="checkbox" formControlName="isAnonymous" />
            {{ 'surveys.form.anonymousLabel' | translate }}
          </label>

          <div class="template-form__row">
            <gl-input [label]="'surveys.form.opensAtLabel' | translate" formControlName="opensAt" [placeholder]="'surveys.form.dateTimePlaceholder' | translate" />
            <gl-input [label]="'surveys.form.closesAtLabel' | translate" formControlName="closesAt" [placeholder]="'surveys.form.dateTimePlaceholder' | translate" />
          </div>

          <div class="template-form__section-title">{{ 'surveys.questionsTitle' | translate }}</div>

          <div class="template-form__tasks">
            @for (question of questions.controls; track question; let i = $index) {
              <div [formGroup]="question" class="template-form__task">
                <div class="template-form__row">
                  <gl-input [label]="'surveys.form.questionTextLabel' | translate" formControlName="text" [required]="true" />
                  <label class="template-form__field">
                    {{ 'surveys.form.answerTypeLabel' | translate }}
                    <select class="template-form__select" formControlName="questionType">
                      @for (t of questionTypes(); track t.value) {
                        <option [ngValue]="t.value">{{ t.label }}</option>
                      }
                    </select>
                  </label>
                </div>
                <div class="template-form__task-actions">
                  <gl-button type="button" variant="ghost" [disabled]="questions.length <= 1" (pressed)="removeQuestion(i)">{{ 'surveys.form.removeQuestionButton' | translate }}</gl-button>
                </div>
              </div>
            }
          </div>

          <div class="template-form__form-actions">
            <gl-button type="button" variant="secondary" (pressed)="addQuestion()">{{ 'surveys.form.addQuestionButton' | translate }}</gl-button>
          </div>

          <div class="template-form__actions">
            <gl-button variant="secondary" type="button" (pressed)="cancel()">{{ 'common.cancel' | translate }}</gl-button>
            <gl-button [loading]="saving()" [disabled]="form.invalid" (pressed)="save()">{{ 'surveys.form.createButton' | translate }}</gl-button>
          </div>
        </form>
      </div>
    </gl-app-shell-layout>
  `,
  styleUrl: '../onboarding/onboarding-template-form.page.scss',
})
export class SurveyFormPage {
  private readonly surveyService = inject(SurveyService);
  private readonly toastService = inject(ToastService);
  private readonly router = inject(Router);
  private readonly formBuilder = inject(FormBuilder);
  protected readonly translate = inject(TranslateService);

  protected readonly surveyTypes = computed(() => {
    this.translate.currentLang();
    return SURVEY_TYPES.map((t) => ({ value: t.value, label: this.translate.instant(`surveys.types.${t.translationKey}`) }));
  });
  protected readonly questionTypes = computed(() => {
    this.translate.currentLang();
    return SURVEY_QUESTION_TYPES.map((t) => ({ value: t.value, label: this.translate.instant(`surveys.questionTypes.${t.translationKey}`) }));
  });
  protected readonly saving = signal(false);

  protected readonly form = this.formBuilder.nonNullable.group({
    title: ['', Validators.required],
    surveyType: [1, Validators.required],
    isAnonymous: [true],
    opensAt: [null as string | null],
    closesAt: [null as string | null],
    questions: this.formBuilder.array<ReturnType<typeof this.buildQuestionGroup>>([]),
  });

  protected get questions() {
    return this.form.controls.questions;
  }

  constructor() {
    this.addQuestion();
  }

  private buildQuestionGroup(initial?: { text: string; questionType: number }) {
    return this.formBuilder.nonNullable.group({
      text: [initial?.text ?? '', Validators.required],
      questionType: [initial?.questionType ?? 1, Validators.required],
    });
  }

  protected addQuestion(): void {
    this.questions.push(this.buildQuestionGroup());
  }

  protected removeQuestion(index: number): void {
    this.questions.removeAt(index);
  }

  protected cancel(): void {
    this.router.navigate(['/surveys']);
  }

  protected save(): void {
    if (this.form.invalid) {
      return;
    }

    const value = this.form.getRawValue();
    this.saving.set(true);

    this.surveyService
      .create(
        {
          title: value.title,
          surveyType: value.surveyType,
          isAnonymous: value.isAnonymous,
          opensAt: value.opensAt || null,
          closesAt: value.closesAt || null,
          questions: value.questions.map((q, index) => ({
            text: q.text,
            questionType: q.questionType,
            displayOrder: index + 1,
          })),
        },
        crypto.randomUUID(),
      )
      .subscribe({
        next: (result) => {
          this.toastService.success(this.translate.instant('surveys.toast.created'));
          this.router.navigate(['/surveys', result.id]);
        },
        error: (error: AppError) => {
          this.toastService.error(error.detail);
          this.saving.set(false);
        },
      });
  }
}
