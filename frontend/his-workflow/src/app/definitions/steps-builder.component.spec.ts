import { TestBed } from '@angular/core/testing';
import { provideTranslateService } from '@ngx-translate/core';
import { of, throwError } from 'rxjs';
import { WorkflowApiService } from '../shared/workflow-api.service';
import { StepsBuilderComponent } from './steps-builder.component';

const TEMPLATE_GRAPH = JSON.stringify({
  start: 'step1',
  steps: [
    { key: 'step1', type: 'Notification', recipient: { resolver: 'Initiator' }, next: 'done', templateCode: 'LEAVE_APPROVED' },
    { key: 'done', type: 'Terminal', outcome: 'Completed' },
  ],
});

function create(listTemplates = () => of([])): StepsBuilderComponent {
  TestBed.configureTestingModule({
    imports: [StepsBuilderComponent],
    providers: [
      provideTranslateService({ lang: 'en', fallbackLang: 'en' }),
      { provide: WorkflowApiService, useValue: { listAssignableUsers: () => of([]), listTemplates } },
    ],
  });
  return TestBed.createComponent(StepsBuilderComponent).componentInstance;
}

describe('StepsBuilderComponent (notification templates)', () => {
  it('loads a notification step that uses a template instead of falling back to JSON', () => {
    const builder = create();
    let fellBack = false;
    builder.loadFailed.subscribe(() => (fellBack = true));

    expect(builder.tryLoad(TEMPLATE_GRAPH)).toBe(true);
    expect(fellBack).toBe(false);
  });

  it('writes templateCode without inline text, since the two are mutually exclusive', () => {
    const builder = create();
    builder.tryLoad(TEMPLATE_GRAPH);

    const step = JSON.parse(builder.buildJson()).steps[0];

    expect(step.templateCode).toBe('LEAVE_APPROVED');
    expect(step.notificationTitle).toBeUndefined();
    expect(step.notificationBody).toBeUndefined();
  });

  it('still refuses a templateCode on a step type that cannot carry one', () => {
    const builder = create();
    const graph = JSON.parse(TEMPLATE_GRAPH);
    graph.steps[0] = { key: 'step1', type: 'Approval', assignee: { resolver: 'Initiator' }, next: 'done', templateCode: 'X' };

    expect(builder.tryLoad(JSON.stringify(graph))).toBe(false);
  });

  it('keeps working with inline messages when templates cannot be listed', () => {
    const builder = create(() => throwError(() => new Error('403')));
    builder.tryLoad(TEMPLATE_GRAPH);

    expect(JSON.parse(builder.buildJson()).steps[0].templateCode).toBe('LEAVE_APPROVED');
  });
});
