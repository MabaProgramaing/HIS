import { ChangeDetectionStrategy, Component, computed, inject, signal } from '@angular/core';
import { DecimalPipe } from '@angular/common';
import { ActivatedRoute } from '@angular/router';
import { AppShellLayoutComponent, DataTableComponent, type DataTableColumn } from '@greenland/his-shared';
import { TranslatePipe, TranslateService } from '@ngx-translate/core';
import { HrNavComponent } from '../shared/hr-nav.component';
import { APPLICATION_STAGES, ApplicationComparisonRow } from './application.models';
import { ApplicationService } from './application.service';

@Component({
  selector: 'his-hr-application-comparison-page',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [AppShellLayoutComponent, DataTableComponent, HrNavComponent, TranslatePipe],
  // DecimalPipe is used from a `columns()` cell callback now (not the template).
  providers: [DecimalPipe],
  template: `
    <gl-app-shell-layout [showThemeToggle]="true">
      <div gl-sidebar-nav>
        <his-hr-nav />
      </div>

      <div class="comparison-page">
        <gl-data-table [items]="rows()" [columns]="columns()" [lazy]="false" [rowKey]="'candidateName'" [title]="'applications.comparison.title' | translate" />
      </div>
    </gl-app-shell-layout>
  `,
  styleUrl: './application-comparison.page.scss',
})
export class ApplicationComparisonPage {
  private readonly applicationService = inject(ApplicationService);
  private readonly route = inject(ActivatedRoute);
  private readonly translate = inject(TranslateService);
  private readonly decimalPipe = inject(DecimalPipe);

  protected readonly rows = signal<ApplicationComparisonRow[]>([]);

  protected readonly columns = computed<DataTableColumn<ApplicationComparisonRow>[]>(() => {
    this.translate.currentLang();
    const score = (value: number | null) => (value ? (this.decimalPipe.transform(value, '1.0-1') ?? '') : '—');
    return [
      { key: 'candidate', header: this.translate.instant('applications.comparison.table.candidate'), alwaysVisible: true, cell: (row) => row.candidateName },
      { key: 'stage', header: this.translate.instant('applications.comparison.table.stage'), cell: (row) => this.stageLabel(row.stage) },
      { key: 'interviews', header: this.translate.instant('applications.comparison.table.interviews'), cell: (row) => String(row.interviewCount) },
      { key: 'scorecards', header: this.translate.instant('applications.comparison.table.scorecards'), cell: (row) => String(row.scorecardCount) },
      { key: 'technical', header: this.translate.instant('applications.comparison.table.technical'), cell: (row) => score(row.averageTechnicalScore) },
      { key: 'behavioral', header: this.translate.instant('applications.comparison.table.behavioral'), cell: (row) => score(row.averageBehavioralScore) },
      { key: 'clinical', header: this.translate.instant('applications.comparison.table.clinical'), cell: (row) => score(row.averageClinicalScore) },
      { key: 'overall', header: this.translate.instant('applications.comparison.table.overall'), cell: (row) => score(row.averageOverallScore) },
      { key: 'recommend', header: this.translate.instant('applications.comparison.table.recommend'), cell: (row) => String(row.recommendCount) },
      { key: 'notRecommend', header: this.translate.instant('applications.comparison.table.notRecommend'), cell: (row) => String(row.notRecommendCount) },
    ];
  });

  constructor() {
    const requisitionId = this.route.snapshot.queryParamMap.get('requisitionId');

    if (requisitionId) {
      this.applicationService.comparison(requisitionId).subscribe((rows) => this.rows.set([...rows]));
    }
  }

  protected stageLabel(name: string | null): string {
    const stage = APPLICATION_STAGES.find((s) => s.name === name);
    return stage ? this.translate.instant(`applications.stages.${stage.translationKey}`) : (name ?? '');
  }
}
