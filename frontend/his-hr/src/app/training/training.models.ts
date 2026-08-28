/** `name` must match the GreenLand.Domain.Entities.Hr.TrainingCategory enum member exactly. */
export const TRAINING_CATEGORIES = [
  { value: 0, name: 'Clinical', label: 'Clinical', translationKey: 'clinical' },
  { value: 1, name: 'Mandatory', label: 'Mandatory', translationKey: 'mandatory' },
  { value: 2, name: 'Regulatory', label: 'Regulatory', translationKey: 'regulatory' },
  { value: 3, name: 'Leadership', label: 'Leadership', translationKey: 'leadership' },
  { value: 4, name: 'Technical', label: 'Technical', translationKey: 'technical' },
  { value: 5, name: 'Administrative', label: 'Administrative', translationKey: 'administrative' },
  { value: 6, name: 'Safety', label: 'Safety', translationKey: 'safety' },
  { value: 7, name: 'IT', label: 'IT', translationKey: 'it' },
  { value: 8, name: 'Compliance', label: 'Compliance', translationKey: 'compliance' },
] as const;

/** `name` must match the GreenLand.Domain.Entities.Hr.TrainingDeliveryMode enum member exactly. */
export const TRAINING_DELIVERY_MODES = [
  { value: 0, name: 'Classroom', label: 'Classroom', translationKey: 'classroom' },
  { value: 1, name: 'ELearning', label: 'E-Learning', translationKey: 'eLearning' },
  { value: 2, name: 'External', label: 'External', translationKey: 'external' },
] as const;

/** `name` must match the GreenLand.Domain.Entities.Hr.TrainingSessionStatus enum member exactly. */
export const TRAINING_SESSION_STATUSES = [
  { name: 'Scheduled', translationKey: 'scheduled' },
  { name: 'Completed', translationKey: 'completed' },
  { name: 'Cancelled', translationKey: 'cancelled' },
] as const;

/** `name` must match the GreenLand.Domain.Entities.Hr.TrainingEnrollmentStatus enum member exactly. */
export const TRAINING_ENROLLMENT_STATUSES = [
  { name: 'Enrolled', translationKey: 'enrolled' },
  { name: 'Completed', translationKey: 'completed' },
  { name: 'Failed', translationKey: 'failed' },
  { name: 'NoShow', translationKey: 'noShow' },
  { name: 'Cancelled', translationKey: 'cancelled' },
] as const;

/** `name` values are the ad-hoc status strings computed by GetTrainingComplianceMatrixQueryHandler (not a backend enum). */
export const TRAINING_COMPLIANCE_STATUSES = [
  { name: 'Completed', translationKey: 'completed' },
  { name: 'Expired', translationKey: 'expired' },
  { name: 'Expiring', translationKey: 'expiring' },
  { name: 'Missing', translationKey: 'missing' },
  { name: 'Scheduled', translationKey: 'scheduled' },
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
