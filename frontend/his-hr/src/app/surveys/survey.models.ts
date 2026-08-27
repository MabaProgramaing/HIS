/** `name` must match the GreenLand.Domain.Entities.Hr.SurveyType enum member exactly. */
export const SURVEY_TYPES = [
  { value: 1, name: 'Engagement', label: 'Engagement' },
  { value: 2, name: 'Pulse', label: 'Pulse' },
  { value: 3, name: 'Exit', label: 'Exit' },
  { value: 4, name: 'TrainingFeedback', label: 'Training Feedback' },
  { value: 5, name: 'EmployeeExperience', label: 'Employee Experience' },
] as const;

/** `name` must match the GreenLand.Domain.Entities.Hr.SurveyQuestionType enum member exactly. */
export const SURVEY_QUESTION_TYPES = [
  { value: 1, name: 'Rating1To5', label: 'Rating (1-5)' },
  { value: 2, name: 'FreeText', label: 'Free Text' },
  { value: 3, name: 'YesNo', label: 'Yes / No' },
] as const;

export const SURVEY_STATUSES = ['Draft', 'Active', 'Closed'];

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
