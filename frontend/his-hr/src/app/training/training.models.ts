/** `name` must match the GreenLand.Domain.Entities.Hr.TrainingCategory enum member exactly. */
export const TRAINING_CATEGORIES = [
  { value: 0, name: 'Clinical', label: 'Clinical' },
  { value: 1, name: 'Mandatory', label: 'Mandatory' },
  { value: 2, name: 'Regulatory', label: 'Regulatory' },
  { value: 3, name: 'Leadership', label: 'Leadership' },
  { value: 4, name: 'Technical', label: 'Technical' },
  { value: 5, name: 'Administrative', label: 'Administrative' },
  { value: 6, name: 'Safety', label: 'Safety' },
  { value: 7, name: 'IT', label: 'IT' },
  { value: 8, name: 'Compliance', label: 'Compliance' },
] as const;

/** `name` must match the GreenLand.Domain.Entities.Hr.TrainingDeliveryMode enum member exactly. */
export const TRAINING_DELIVERY_MODES = [
  { value: 0, name: 'Classroom', label: 'Classroom' },
  { value: 1, name: 'ELearning', label: 'E-Learning' },
  { value: 2, name: 'External', label: 'External' },
] as const;

export interface TrainingCourse {
  id: string;
  code: string;
  name: string;
  category: string;
  description: string | null;
  durationHours: number | null;
  isMandatory: boolean;
  validityMonths: number | null;
  positionId: string | null;
  jobId: string | null;
  orgUnitId: string | null;
  facilityId: string | null;
  isActive: boolean;
  createdAt: string;
}

export interface TrainingSession {
  id: string;
  courseId: string;
  courseCode: string;
  courseName: string;
  deliveryMode: string;
  startDate: string;
  endDate: string;
  location: string | null;
  instructorName: string | null;
  capacity: number | null;
  cost: number | null;
  status: string;
  enrolledCount: number;
  createdAt: string;
}

export interface TrainingEnrollment {
  id: string;
  sessionId: string;
  courseId: string;
  courseCode: string;
  courseName: string;
  employeeId: string;
  employeeName: string;
  employeeNumber: string;
  status: string;
  enrolledAt: string;
  completionDate: string | null;
  score: number | null;
  certificateReference: string | null;
  notes: string | null;
}

export interface ExpiringMandatoryTraining {
  employeeId: string;
  employeeName: string;
  employeeNumber: string;
  courseId: string;
  courseCode: string;
  courseName: string;
  lastCompletedDate: string;
  expiryDate: string;
}

export interface TrainingComplianceCourseStatus {
  courseId: string;
  courseCode: string;
  courseName: string;
  status: string;
}

export interface TrainingComplianceRow {
  employeeId: string;
  employeeName: string;
  employeeNumber: string;
  courses: TrainingComplianceCourseStatus[];
}

export interface CreateTrainingCourseRequest {
  code: string;
  name: string;
  category: number;
  description: string | null;
  durationHours: number | null;
  isMandatory: boolean;
  validityMonths: number | null;
  positionId: string | null;
  jobId: string | null;
  orgUnitId: string | null;
  facilityId: string | null;
}

export interface UpdateTrainingCourseRequest {
  id: string;
  name: string;
  category: number;
  description: string | null;
  durationHours: number | null;
  isMandatory: boolean;
  validityMonths: number | null;
  positionId: string | null;
  jobId: string | null;
  orgUnitId: string | null;
  facilityId: string | null;
}

export interface CreateTrainingSessionRequest {
  courseId: string;
  deliveryMode: number;
  startDate: string;
  endDate: string;
  location: string | null;
  instructorName: string | null;
  capacity: number | null;
  cost: number | null;
}

export interface CompleteEnrollmentRequest {
  completionDate: string;
  score: number | null;
  certificateReference: string | null;
}

export interface FailEnrollmentRequest {
  completionDate: string;
  score: number | null;
  notes: string | null;
}
