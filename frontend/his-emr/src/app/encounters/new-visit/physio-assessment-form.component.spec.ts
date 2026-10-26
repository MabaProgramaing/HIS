import { Component, signal } from '@angular/core';
import { TestBed } from '@angular/core/testing';
import { renderChartTab } from '../../testing/chart-test-harness';
import { PhysioAssessmentFormComponent } from './physio-assessment-form.component';
import { emptyPhysioAssessment, newPainSite, PhysioAssessment, toAssessmentRequest, vasLevel } from './physio-assessment.models';

@Component({
  selector: 'his-emr-physio-host',
  imports: [PhysioAssessmentFormComponent],
  template: `
    <his-emr-physio-assessment-form [(assessment)]="assessment">
      <p paChiefComplaint class="projected-complaint">Chief complaint</p>
    </his-emr-physio-assessment-form>
  `,
})
class HostComponent {
  readonly assessment = signal<PhysioAssessment>(emptyPhysioAssessment());
}

describe('PhysioAssessmentFormComponent', () => {
  const render = () => renderChartTab(HostComponent, { inputs: {}, permissions: [], providers: [] });

  it('lays out the 13 sections in the form order, with the chief complaint in Subjective Examination', async () => {
    const { element } = await render();

    const headings = Array.from(element.querySelectorAll('.pa__section > summary h3')).map((h) => h.textContent?.trim());
    expect(headings).toEqual([
      '1. Subjective Examination',
      '2. Past History',
      '3. Family History',
      '4. Personal History',
      '5. Medical History',
      '6. Social History',
      '7. Functional History',
      '8. Objective Examination',
      '9. Summary and Main Problem',
      '10. Condition Analysis According to the ICF',
      '11. Goals',
      '12. Treatment Plan',
      '13. Home Programme',
    ]);

    const subjective = element.querySelector('.pa__section') as HTMLElement;
    expect(subjective.querySelector('.projected-complaint')).not.toBeNull();
    expect(Array.from(subjective.querySelectorAll('h4')).map((h) => h.textContent?.trim())).toEqual(['1.1 Present History', '1.2 Pain Assessment']);
  });

  it('numbers the objective examination 8.1 to 8.17', async () => {
    const { element } = await render();

    const objective = element.querySelectorAll('.pa__section')[7];
    const numbers = Array.from(objective.querySelectorAll('h4')).map((h) => h.textContent?.trim().split(' ')[0]);
    expect(numbers).toEqual(Array.from({ length: 17 }, (_, i) => `8.${i + 1}`));
  });

  it('hides every SOCRATE option when pain is not applicable', async () => {
    const tab = await render();
    expect(tab.element.querySelector('his-emr-pain-site-diagram')).not.toBeNull();

    const notApplicable = Array.from(tab.element.querySelectorAll<HTMLLabelElement>('.pa__check')).find((l) =>
      l.textContent?.includes('Not applicable'),
    ) as HTMLLabelElement;
    (notApplicable.querySelector('input') as HTMLInputElement).click();
    await tab.settle();

    expect(tab.element.querySelector('his-emr-pain-site-diagram')).toBeNull();
    expect(tab.element.textContent).not.toContain('SOCRATE Tool');
  });

  it('opens one "Pain n" group per circle', async () => {
    const tab = await render();
    const host = tab.fixture.componentInstance;
    const next = emptyPhysioAssessment();
    next.subjective.pain.sites = [newPainSite('Anterior', 0.5, 0.2), newPainSite('Posterior', 0.4, 0.6)];
    host.assessment.set(next);
    await tab.settle();

    const groups = Array.from(tab.element.querySelectorAll('.pa__pain > legend')).map((l) => l.textContent?.trim());
    expect(groups).toEqual(['Pain 1 · Anterior', 'Pain 2 · Posterior']);
  });

  it('asks for an explanation only behind a Yes', async () => {
    const tab = await render();
    const past = tab.element.querySelectorAll('.pa__section')[1] as HTMLElement;
    const before = past.querySelectorAll('textarea').length;

    const cardiacYes = Array.from(past.querySelectorAll<HTMLButtonElement>('button')).filter((b) => b.textContent?.trim() === 'Yes')[2];
    cardiacYes.click();
    await tab.settle();

    expect(past.querySelectorAll('textarea').length).toBe(before + 1);
  });

  afterEach(() => TestBed.resetTestingModule());
});

/** The request as plain JSON, read by path. */
type Json = { [key: string]: Json } & Json[];
const asJson = (value: unknown): Json => value as Json;

describe('toAssessmentRequest', () => {
  it('records nothing for an untouched form', () => {
    expect(toAssessmentRequest(emptyPhysioAssessment())).toBeNull();
  });

  it('drops SOCRATE answers when pain is not applicable, and explanations without a Yes', () => {
    const a = emptyPhysioAssessment();
    a.subjective.pain.notApplicable = true;
    a.subjective.pain.sites = [newPainSite('Anterior', 0.1, 0.1)];
    a.subjective.pain.radiation = true;
    a.pastHistory.cardiacProblems = { answer: false, explanation: 'left over' };
    a.medicalHistory.allergies = 'Unknown';
    a.medicalHistory.allergyCause = 'left over';

    const request = asJson(toAssessmentRequest(a));

    expect(request['subjective'].pain).toEqual({ notApplicable: true });
    expect(request['pastHistory'].cardiacProblems).toEqual({ answer: false });
    expect(request['medicalHistory']).toEqual({ allergies: 'Unknown' });
  });

  it('keeps a placed circle even before its properties are filled in', () => {
    const a = emptyPhysioAssessment();
    a.subjective.pain.sites = [newPainSite('Lateral', 0.123456, 0.5)];

    const request = asJson(toAssessmentRequest(a));

    expect(request['subjective'].pain.sites).toEqual([{ view: 'Lateral', x: 0.1235, y: 0.5, radius: 0.06 }]);
  });
});

describe('vasLevel', () => {
  it('names the level of the nearest mark on the source VAS line', () => {
    expect([0, 1, 2, 3, 4, 5, 6, 7, 8, 9, 10].map(vasLevel)).toEqual([
      'Nil', 'VeryMild', 'VeryMild', 'Mild', 'Mild', 'Moderate', 'Severe', 'Severe', 'VerySevere', 'VerySevere', 'Intolerable',
    ]);
    expect(vasLevel(null)).toBeNull();
  });
});
