/** `name` must match the GreenLand.Domain.Entities.Hr.SurveyType enum member exactly.
 * `translationKey` maps to `surveys.types.*` in the i18n catalogs. */
export const SURVEY_TYPES = [
  { value: 1, name: 'Engagement', label: 'Engagement', translationKey: 'engagement' },
  { value: 2, name: 'Pulse', label: 'Pulse', translationKey: 'pulse' },
  { value: 3, name: 'Exit', label: 'Exit', translationKey: 'exit' },
  { value: 4, name: 'TrainingFeedback', label: 'Training Feedback', translationKey: 'trainingFeedback' },
  { value: 5, name: 'EmployeeExperience', label: 'Employee Experience', translationKey: 'employeeExperience' },
] as const;

/** `name` must match the GreenLand.Domain.Entities.Hr.SurveyQuestionType enum member exactly.
 * `translationKey` maps to `surveys.questionTypes.*` in the i18n catalogs. */
export const SURVEY_QUESTION_TYPES = [
  { value: 1, name: 'Rating1To5', label: 'Rating (1-5)', translationKey: 'rating1To5' },
  { value: 2, name: 'FreeText', label: 'Free Text', translationKey: 'freeText' },
  { value: 3, name: 'YesNo', label: 'Yes / No', translationKey: 'yesNo' },
] as const;

/** `value` matches the survey status string returned by the API exactly.
 * `translationKey` maps to `surveys.statuses.*` in the i18n catalogs. */
export const SURVEY_STATUSES = [
  { value: 'Draft', translationKey: 'draft' },
  { value: 'Active', translationKey: 'active' },
  { value: 'Closed', translationKey: 'closed' },
] as const;

export interface Survey {
  id: string;
  title: string;
  surveyType: string;
  isAnonymous: boolean;
  status: string;
  opensAt: string | null;
  closesAt: string | null;
  createdAt: string;
}

export interface SurveyQuestion {
  id: string;
  surveyId: string;
  text: string;
  questionType: string;
  displayOrder: number;
}

export interface SurveyDetail {
  survey: Survey;
  questions: SurveyQuestion[];
}

export interface SurveyQuestionResult {
  questionId: string;
  text: string;
  questionType: string;
  answerCount: number;
  averageRating: number | null;
  yesCount: number | null;
  noCount: number | null;
}

export interface SurveyIndividualAnswer {
  questionId: string;
  questionText: string;
  answerText: string | null;
  answerRating: number | null;
}

export interface SurveyIndividualResponse {
  responseId: string;
  respondingEmployeeId: string | null;
  respondingEmployeeName: string | null;
  submittedAt: string;
  answers: SurveyIndividualAnswer[];
}

export interface SurveyResults {
  surveyId: string;
  title: string;
  isAnonymous: boolean;
  totalResponses: number;
  questionResults: SurveyQuestionResult[];
  individualResponses: SurveyIndividualResponse[] | null;
}

export interface CreateSurveyQuestionInput {
  text: string;
  questionType: number;
  displayOrder: number;
}

export interface CreateSurveyRequest {
  title: string;
  surveyType: number;
  isAnonymous: boolean;
  opensAt: string | null;
  closesAt: string | null;
  questions: CreateSurveyQuestionInput[];
}
