import { WorkflowTemplateChannel, WorkflowTemplateStatus } from '../shared/workflow.models';

/** The backend's WorkflowNotificationChannel enum. */
export const TEMPLATE_CHANNELS: WorkflowTemplateChannel[] = ['InApp', 'Email'];

/** The UI languages; the engine falls back to 'en' when a recipient's locale has no published version. */
export const TEMPLATE_LOCALES = ['en', 'ar'];

export function templateStatusSeverity(status: WorkflowTemplateStatus): 'success' | 'warn' | 'secondary' {
  return status === 'Published' ? 'success' : status === 'Draft' ? 'warn' : 'secondary';
}

/** The `{{name}}` placeholders a subject or body uses (same pattern as the engine's RenderTemplate). */
export function placeholdersIn(...texts: string[]): string[] {
  const names = texts.flatMap((text) => [...text.matchAll(/\{\{\s*(\w+)\s*\}\}/g)].map((m) => m[1]));
  return [...new Set(names)];
}

export function parseVariables(csv: string): string[] {
  return csv.split(',').map((v) => v.trim()).filter((v) => v.length > 0);
}
