import { ChangeDetectionStrategy, Component, inject, signal } from '@angular/core';
import { FormBuilder, FormsModule, ReactiveFormsModule, Validators } from '@angular/forms';
import { AppShellLayoutComponent, ButtonComponent, InputComponent, ToastService } from '@greenland/his-shared';
import { HrNavComponent } from '../shared/hr-nav.component';
import { Employee } from '../employees/employee.models';
import { EmployeeService } from '../employees/employee.service';
import { Position } from '../positions/position.models';
import { PositionService } from '../positions/position.service';
import {
  COMPETENCY_ASSESSMENT_RESULTS,
  COMPETENCY_TYPES,
  Competency,
  CompetencyAssessment,
  EmployeeCompetency,
  PositionCompetency,
} from './competency.models';
import { CompetencyService } from './competency.service';

type CompetenciesTab = 'catalog' | 'positions' | 'assessments';

@Component({
  selector: 'his-hr-competencies-page',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [AppShellLayoutComponent, ButtonComponent, InputComponent, ReactiveFormsModule, FormsModule, HrNavComponent],
  template: `
    <gl-app-shell-layout>
      <div gl-sidebar-nav>
        <his-hr-nav />
      </div>

      <div class="master-data-page">
        <h1>Competency Management</h1>

        <div class="master-data-page__tabs" role="tablist">
          <button type="button" role="tab" class="master-data-page__tab" [class.master-data-page__tab--active]="activeTab() === 'catalog'" (click)="activeTab.set('catalog')">
            Catalog
          </button>
          <button type="button" role="tab" class="master-data-page__tab" [class.master-data-page__tab--active]="activeTab() === 'positions'" (click)="activeTab.set('positions')">
            Position Requirements
          </button>
          <button type="button" role="tab" class="master-data-page__tab" [class.master-data-page__tab--active]="activeTab() === 'assessments'" (click)="activeTab.set('assessments')">
            Employee Assessments
          </button>
        </div>

        @if (activeTab() === 'catalog') {
          <div class="master-data-page__grid">
            <section class="master-data-page__card">
              <h2 class="master-data-page__card-title">New Competency</h2>

              <form [formGroup]="catalogForm" (ngSubmit)="createCatalogEntry()" class="master-data-page__form">
                <gl-input label="Code" formControlName="code" [required]="true" placeholder="e.g. VENT-MGMT" />
                <gl-input label="Name" formControlName="name" [required]="true" placeholder="e.g. Ventilator management" />
                <label class="master-data-page__field">
                  Type <span aria-hidden="true">*</span>
                  <select class="master-data-page__select" formControlName="type">
                    @for (t of types; track t.value) {
                      <option [ngValue]="t.value">{{ t.label }}</option>
                    }
                  </select>
                </label>
                <gl-input label="Description" formControlName="description" />
                <div class="master-data-page__form-actions">
                  <gl-button [loading]="creatingCatalogEntry()" [disabled]="catalogForm.invalid" (pressed)="createCatalogEntry()">
                    Add Competency
                  </gl-button>
                </div>
              </form>
            </section>

            <section class="master-data-page__card">
              <div class="master-data-page__card-header">
                <h2 class="master-data-page__card-title">Competencies</h2>
                <label class="master-data-page__toggle">
                  <input type="checkbox" [checked]="showInactiveCatalog()" (change)="toggleShowInactiveCatalog()" />
                  Show inactive
                </label>
              </div>

              @if (catalog().length === 0) {
                <p class="master-data-page__empty">No competencies defined yet.</p>
              } @else {
                <div class="master-data-page__table-wrap">
                  <table class="master-data-page__table">
                    <thead>
                      <tr>
                        <th>Code</th>
                        <th>Name</th>
                        <th>Type</th>
                        <th>Status</th>
                        <th class="master-data-page__actions-col">Actions</th>
                      </tr>
                    </thead>
                    <tbody>
                      @for (c of catalog(); track c.id) {
                        <tr>
                          <td class="master-data-page__code">{{ c.code }}</td>
                          <td>{{ c.name }}</td>
                          <td>{{ c.type }}</td>
                          <td>{{ c.isActive ? 'Active' : 'Inactive' }}</td>
                          <td class="master-data-page__actions-col">
                            <gl-button variant="ghost" (pressed)="toggleCatalogActive(c)">
                              {{ c.isActive ? 'Deactivate' : 'Activate' }}
                            </gl-button>
                          </td>
                        </tr>
                      }
                    </tbody>
                  </table>
                </div>
              }
            </section>
          </div>
        }

        @if (activeTab() === 'positions') {
          <label class="master-data-page__field">
            Position
            <select class="master-data-page__select" [ngModel]="selectedPositionId()" (ngModelChange)="onPositionChange($event)" [ngModelOptions]="{ standalone: true }">
              <option [ngValue]="null">Select a position...</option>
              @for (p of positions(); track p.id) {
                <option [ngValue]="p.id">{{ p.code }} ({{ p.jobName }})</option>
              }
            </select>
          </label>

          @if (selectedPositionId()) {
            <section class="master-data-page__card">
              <h2 class="master-data-page__card-title">Required Competencies</h2>

              @if (positionCompetencies().length === 0) {
                <p class="master-data-page__empty">No competencies linked to this position yet.</p>
              } @else {
                <div class="master-data-page__table-wrap">
                  <table class="master-data-page__table">
                    <thead>
                      <tr>
                        <th>Competency</th>
                        <th>Type</th>
                        <th>Mandatory</th>
                        <th class="master-data-page__actions-col">Actions</th>
                      </tr>
                    </thead>
                    <tbody>
                      @for (pc of positionCompetencies(); track pc.id) {
                        <tr>
                          <td>{{ pc.competencyName }}</td>
                          <td>{{ pc.competencyType }}</td>
                          <td>{{ pc.isMandatory ? 'Yes' : 'No' }}</td>
                          <td class="master-data-page__actions-col">
                            <gl-button variant="ghost" (pressed)="unlink(pc)">Remove</gl-button>
                          </td>
                        </tr>
                      }
                    </tbody>
                  </table>
                </div>
              }

              <div class="eval-page__row">
                <label class="master-data-page__field">
                  Competency
                  <select class="master-data-page__select" [(ngModel)]="linkCompetencyIdInput" [ngModelOptions]="{ standalone: true }">
                    <option [ngValue]="null">Select competency...</option>
                    @for (c of activeCatalog(); track c.id) {
                      <option [ngValue]="c.id">{{ c.name }}</option>
                    }
                  </select>
                </label>
                <label class="master-data-page__field">
                  <input type="checkbox" [(ngModel)]="linkIsMandatoryInput" [ngModelOptions]="{ standalone: true }" />
                  Mandatory
                </label>
              </div>
              <div class="master-data-page__form-actions">
                <gl-button [disabled]="!linkCompetencyIdInput" (pressed)="link()">Link Competency</gl-button>
              </div>
            </section>
          }
        }

        @if (activeTab() === 'assessments') {
          <label class="master-data-page__field">
            Employee
            <select class="master-data-page__select" [ngModel]="selectedEmployeeId()" (ngModelChange)="onEmployeeChange($event)" [ngModelOptions]="{ standalone: true }">
              <option [ngValue]="null">Select an employee...</option>
              @for (e of employees(); track e.id) {
                <option [ngValue]="e.id">{{ e.fullName }}</option>
              }
            </select>
          </label>

          @if (selectedEmployeeId()) {
            <div class="master-data-page__grid">
              <section class="master-data-page__card">
                <h2 class="master-data-page__card-title">Record Assessment</h2>

                <form [formGroup]="assessmentForm" (ngSubmit)="recordAssessment()" class="master-data-page__form">
                  <label class="master-data-page__field">
                    Competency <span aria-hidden="true">*</span>
                    <select class="master-data-page__select" formControlName="competencyId">
                      <option [ngValue]="null">Select competency...</option>
                      @for (c of activeCatalog(); track c.id) {
                        <option [ngValue]="c.id">{{ c.name }}</option>
                      }
                    </select>
                  </label>
                  <label class="master-data-page__field">
                    Assessor <span aria-hidden="true">*</span>
                    <select class="master-data-page__select" formControlName="assessorId">
                      <option [ngValue]="null">Select assessor...</option>
                      @for (e of employees(); track e.id) {
                        <option [ngValue]="e.id">{{ e.fullName }}</option>
                      }
                    </select>
                  </label>
                  <gl-input label="Assessment Date" type="date" placeholder="YYYY-MM-DD" formControlName="assessmentDate" [required]="true" />
                  <gl-input label="Assessment Method" formControlName="assessmentMethod" />
                  <gl-input label="Score (0-100)" type="number" formControlName="score" />
                  <label class="master-data-page__field">
                    Result <span aria-hidden="true">*</span>
                    <select class="master-data-page__select" formControlName="result">
                      @for (r of results; track r.value) {
                        <option [ngValue]="r.value">{{ r.label }}</option>
                      }
                    </select>
                  </label>
                  <gl-input label="Evidence" formControlName="evidence" />
                  <gl-input label="Expiry Date" type="date" placeholder="YYYY-MM-DD" formControlName="expiryDate" />
                  <gl-input label="Reassessment Date" type="date" placeholder="YYYY-MM-DD" formControlName="reassessmentDate" />
                  <div class="master-data-page__form-actions">
                    <gl-button [loading]="recordingAssessment()" [disabled]="assessmentForm.invalid" (pressed)="recordAssessment()">
                      Record Assessment
                    </gl-button>
                  </div>
                </form>
              </section>

              <section class="master-data-page__card">
                <h2 class="master-data-page__card-title">Current Competencies</h2>

                @if (employeeCompetencies().length === 0) {
                  <p class="master-data-page__empty">No competencies assessed yet.</p>
                } @else {
                  <div class="master-data-page__table-wrap">
                    <table class="master-data-page__table">
                      <thead>
                        <tr>
                          <th>Competency</th>
                          <th>Status</th>
                          <th>Last Assessed</th>
                          <th>Expiry</th>
                        </tr>
                      </thead>
                      <tbody>
                        @for (ec of employeeCompetencies(); track ec.id) {
                          <tr>
                            <td>{{ ec.competencyName }}</td>
                            <td>{{ ec.status }}</td>
                            <td>{{ ec.lastAssessedAt ? ec.lastAssessedAt.substring(0, 10) : '—' }}</td>
                            <td>{{ ec.expiryDate ?? '—' }}</td>
                          </tr>
                        }
                      </tbody>
                    </table>
                  </div>
                }
              </section>
            </div>
          }
        }
      </div>
    </gl-app-shell-layout>
  `,
  styleUrl: '../privileges/privileges.page.scss',
})
export class CompetenciesPage {
  private readonly competencyService = inject(CompetencyService);
  private readonly employeeService = inject(EmployeeService);
  private readonly positionService = inject(PositionService);
  private readonly toastService = inject(ToastService);
  private readonly formBuilder = inject(FormBuilder);

  protected readonly types = COMPETENCY_TYPES;
  protected readonly results = COMPETENCY_ASSESSMENT_RESULTS;
  protected readonly activeTab = signal<CompetenciesTab>('catalog');
  protected readonly catalog = signal<Competency[]>([]);
  protected readonly positions = signal<Position[]>([]);
  protected readonly employees = signal<Employee[]>([]);
  protected readonly positionCompetencies = signal<PositionCompetency[]>([]);
  protected readonly employeeCompetencies = signal<EmployeeCompetency[]>([]);
  protected readonly assessments = signal<CompetencyAssessment[]>([]);
  protected readonly selectedPositionId = signal<string | null>(null);
  protected readonly selectedEmployeeId = signal<string | null>(null);
  protected readonly showInactiveCatalog = signal(false);
  protected readonly creatingCatalogEntry = signal(false);
  protected readonly recordingAssessment = signal(false);

  protected linkCompetencyIdInput: string | null = null;
  protected linkIsMandatoryInput = true;

  protected readonly catalogForm = this.formBuilder.nonNullable.group({
    code: ['', Validators.required],
    name: ['', Validators.required],
    type: [1, Validators.required],
    description: [null as string | null],
  });

  protected readonly assessmentForm = this.formBuilder.nonNullable.group({
    competencyId: [null as string | null, Validators.required],
    assessorId: [null as string | null, Validators.required],
    assessmentDate: ['', Validators.required],
    assessmentMethod: [null as string | null],
    score: [null as number | null],
    result: [3, Validators.required],
    evidence: [null as string | null],
    expiryDate: [null as string | null],
    reassessmentDate: [null as string | null],
  });

  protected get activeCatalog(): () => Competency[] {
    return () => this.catalog().filter((c) => c.isActive);
  }

  constructor() {
    this.positionService.list(null, null, null, null, false, 1, 200).subscribe((page) => this.positions.set([...page.items]));
    this.employeeService.list(null, null, null, false, 1, 200).subscribe((page) => this.employees.set([...page.items]));
    this.loadCatalog();
  }

  protected toggleShowInactiveCatalog(): void {
    this.showInactiveCatalog.update((value) => !value);
    this.loadCatalog();
  }

  protected createCatalogEntry(): void {
    if (this.catalogForm.invalid) {
      return;
    }

    const value = this.catalogForm.getRawValue();
    this.creatingCatalogEntry.set(true);

    this.competencyService.createCatalogEntry(value.code, value.name, value.description, value.type, crypto.randomUUID()).subscribe({
      next: () => {
        this.toastService.success('Competency added.');
        this.creatingCatalogEntry.set(false);
        this.catalogForm.reset({ type: 1 });
        this.loadCatalog();
      },
      error: () => {
        this.toastService.error('Failed to add competency.');
        this.creatingCatalogEntry.set(false);
      },
    });
  }

  protected toggleCatalogActive(competency: Competency): void {
    const nextActive = !competency.isActive;

    this.competencyService.setCatalogEntryActive(competency.id, nextActive).subscribe({
      next: () => {
        this.toastService.success(nextActive ? 'Competency activated.' : 'Competency deactivated.');
        this.loadCatalog();
      },
      error: () => this.toastService.error('Failed to update competency status.'),
    });
  }

  protected onPositionChange(positionId: string | null): void {
    this.selectedPositionId.set(positionId);
    this.linkCompetencyIdInput = null;

    if (positionId) {
      this.loadPositionCompetencies(positionId);
    } else {
      this.positionCompetencies.set([]);
    }
  }

  protected link(): void {
    const positionId = this.selectedPositionId();

    if (!positionId || !this.linkCompetencyIdInput) {
      return;
    }

    this.competencyService.linkToPosition(positionId, this.linkCompetencyIdInput, this.linkIsMandatoryInput, crypto.randomUUID()).subscribe({
      next: () => {
        this.toastService.success('Competency linked.');
        this.linkCompetencyIdInput = null;
        this.loadPositionCompetencies(positionId);
      },
      error: () => this.toastService.error('Failed to link competency.'),
    });
  }

  protected unlink(link: PositionCompetency): void {
    this.competencyService.unlinkFromPosition(link.id).subscribe({
      next: () => {
        this.toastService.success('Competency unlinked.');
        this.loadPositionCompetencies(link.positionId);
      },
      error: () => this.toastService.error('Failed to unlink competency.'),
    });
  }

  protected onEmployeeChange(employeeId: string | null): void {
    this.selectedEmployeeId.set(employeeId);

    if (employeeId) {
      this.loadEmployeeCompetencies(employeeId);
    } else {
      this.employeeCompetencies.set([]);
    }
  }

  protected recordAssessment(): void {
    if (this.assessmentForm.invalid) {
      return;
    }

    const value = this.assessmentForm.getRawValue();
    const employeeId = this.selectedEmployeeId();

    if (!employeeId || !value.competencyId || !value.assessorId) {
      return;
    }

    this.recordingAssessment.set(true);

    this.competencyService
      .recordAssessment(
        {
          employeeId,
          competencyId: value.competencyId,
          assessorId: value.assessorId,
          assessmentDate: value.assessmentDate,
          assessmentMethod: value.assessmentMethod,
          score: value.score,
          result: value.result,
          evidence: value.evidence,
          expiryDate: value.expiryDate,
          reassessmentDate: value.reassessmentDate,
        },
        crypto.randomUUID(),
      )
      .subscribe({
        next: () => {
          this.toastService.success('Assessment recorded.');
          this.recordingAssessment.set(false);
          this.assessmentForm.reset({ result: 3 });
          this.loadEmployeeCompetencies(employeeId);
        },
        error: () => {
          this.toastService.error('Failed to record assessment.');
          this.recordingAssessment.set(false);
        },
      });
  }

  private loadCatalog(): void {
    this.competencyService.listCatalog(this.showInactiveCatalog()).subscribe((catalog) => this.catalog.set([...catalog]));
  }

  private loadPositionCompetencies(positionId: string): void {
    this.competencyService.listPositionCompetencies(positionId).subscribe((links) => this.positionCompetencies.set([...links]));
  }

  private loadEmployeeCompetencies(employeeId: string): void {
    this.competencyService.getEmployeeCompetencies(employeeId).subscribe((competencies) => this.employeeCompetencies.set([...competencies]));
  }
}
