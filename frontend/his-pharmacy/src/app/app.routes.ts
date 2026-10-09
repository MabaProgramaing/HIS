import { Route } from '@angular/router';
import { authGuard, permissionGuard } from '@greenland/his-shared';

export const appRoutes: Route[] = [
  {
    path: '',
    canActivate: [authGuard, permissionGuard],
    data: { permission: 'module:pharmacy' },
    children: [
      { path: '', pathMatch: 'full', redirectTo: 'dashboard' },
      {
        path: 'dashboard',
        loadComponent: () => import('./dashboard/pharmacy-dashboard.page').then((m) => m.PharmacyDashboardPage),
      },
      {
        path: 'queue',
        canActivate: [permissionGuard],
        data: { permission: 'pharmacy:orders:read' },
        loadComponent: () => import('./queue/queue.page').then((m) => m.QueuePage),
      },
      {
        path: 'queue/board',
        canActivate: [permissionGuard],
        data: { permission: 'pharmacy:orders:read' },
        loadComponent: () => import('./queue/queue-board.page').then((m) => m.QueueBoardPage),
      },
      {
        path: 'queue/:id',
        canActivate: [permissionGuard],
        data: { permission: 'pharmacy:orders:read' },
        loadComponent: () => import('./queue/order-review.page').then((m) => m.OrderReviewPage),
      },
      {
        path: 'cycle-fill',
        canActivate: [permissionGuard],
        data: { permission: 'pharmacy:orders:read' },
        loadComponent: () => import('./queue/cycle-fill.page').then((m) => m.CycleFillPage),
      },
      {
        path: 'queue/:orderId/labels',
        canActivate: [permissionGuard],
        data: { permission: 'pharmacy:dispense:label' },
        loadComponent: () => import('./queue/dispense-labels.page').then((m) => m.DispenseLabelsPage),
      },
      {
        path: 'dispenses/:id/labels',
        canActivate: [permissionGuard],
        data: { permission: 'pharmacy:dispense:label' },
        loadComponent: () => import('./queue/dispense-labels.page').then((m) => m.DispenseLabelsPage),
      },
      {
        path: 'authorizations',
        canActivate: [permissionGuard],
        data: { permission: 'pharmacy:authorizations:read' },
        loadComponent: () => import('./authorizations/authorizations.page').then((m) => m.AuthorizationsPage),
      },
      {
        path: 'pickup',
        canActivate: [permissionGuard],
        data: { permission: 'pharmacy:pickup:read' },
        loadComponent: () => import('./pickup/pickup.page').then((m) => m.PickupPage),
      },
      {
        // The waiting-area screen. Inside the module guard -- it is a hospital display, not a public
        // web page -- but outside the app shell: nothing to navigate, nothing to click (HIS-084).
        path: 'pickup/board/:locationId',
        canActivate: [permissionGuard],
        data: { permission: 'pharmacy:pickup:board' },
        loadComponent: () => import('./pickup/pickup-board.page').then((m) => m.PickupBoardPage),
      },
      {
        // The leaflet library (HIS-119): governed documents, not the sheet the counter renders.
        path: 'pickup/leaflets',
        canActivate: [permissionGuard],
        data: { permission: 'pharmacy:counseling:read' },
        loadComponent: () => import('./leaflets/leaflets.page').then((m) => m.PatientLeafletsPage),
      },
      {
        path: 'outpatient',
        canActivate: [permissionGuard],
        data: { permission: 'pharmacy:outpatient:read' },
        loadComponent: () => import('./outpatient/outpatient.page').then((m) => m.OutpatientPage),
      },
      {
        path: 'patient-medications',
        canActivate: [permissionGuard],
        data: { permission: 'pharmacy:orders:read' },
        loadComponent: () =>
          import('./patient-medications/patient-medications.page').then((m) => m.PatientMedicationsPage),
      },
      {
        path: 'patients/:id/profile',
        canActivate: [permissionGuard],
        data: { permission: 'pharmacy:orders:read' },
        loadComponent: () => import('./patient-profile/patient-profile.page').then((m) => m.PatientProfilePage),
      },
      {
        path: 'settings/governance',
        canActivate: [permissionGuard],
        data: { permission: 'pharmacy:break-glass:review' },
        loadComponent: () => import('./governance/governance.page').then((m) => m.PharmacyGovernancePage),
      },
      {
        path: 'settings/credentials',
        canActivate: [permissionGuard],
        data: { permission: 'pharmacy:credentials:read' },
        loadComponent: () => import('./credentials/credentials.page').then((m) => m.PharmacyCredentialsPage),
      },
      {
        path: 'settings/substitution',
        canActivate: [permissionGuard],
        data: { permission: 'pharmacy:substitution:read' },
        loadComponent: () => import('./substitution/substitution.page').then((m) => m.SubstitutionPage),
      },
      {
        path: 'reconciliation',
        canActivate: [permissionGuard],
        data: { permission: 'pharmacy:reconciliation:read' },
        loadComponent: () => import('./reconciliation/reconciliation.page').then((m) => m.ReconciliationPage),
      },
      {
        path: 'discharge',
        canActivate: [permissionGuard],
        data: { permission: 'pharmacy:discharge:read' },
        loadComponent: () => import('./discharge/discharge.page').then((m) => m.DischargePage),
      },
      {
        path: 'doses',
        canActivate: [permissionGuard],
        data: { permission: 'pharmacy:doses:read' },
        loadComponent: () => import('./doses/doses.page').then((m) => m.DosesPage),
      },
      {
        path: 'controlled',
        canActivate: [permissionGuard],
        data: { permission: 'pharmacy:controlled:read' },
        loadComponent: () => import('./controlled/controlled.page').then((m) => m.ControlledDrugsPage),
      },
      {
        path: 'interventions',
        canActivate: [permissionGuard],
        data: { permission: 'pharmacy:interventions:read' },
        loadComponent: () => import('./interventions/interventions.page').then((m) => m.InterventionsPage),
      },
      {
        path: 'compounding',
        canActivate: [permissionGuard],
        data: { permission: 'pharmacy:compounding:read' },
        loadComponent: () => import('./compounding/compounding.page').then((m) => m.CompoundingPage),
      },
      {
        path: 'compounding/:id',
        canActivate: [permissionGuard],
        data: { permission: 'pharmacy:compounding:read' },
        loadComponent: () => import('./compounding/order-detail.page').then((m) => m.CompoundingOrderDetailPage),
      },
      {
        path: 'formulas',
        canActivate: [permissionGuard],
        data: { permission: 'pharmacy:compounding:read' },
        loadComponent: () => import('./compounding/formulas.page').then((m) => m.FormulasPage),
      },
      {
        path: 'nutrition-profiles',
        canActivate: [permissionGuard],
        data: { permission: 'pharmacy:compounding:read' },
        loadComponent: () => import('./compounding/nutrition-profiles.page').then((m) => m.NutritionProfilesPage),
      },
      {
        path: 'analytics',
        canActivate: [permissionGuard],
        data: { permission: 'pharmacy:analytics:read' },
        loadComponent: () => import('./analytics/analytics.page').then((m) => m.PharmacyAnalyticsPage),
      },
      {
        path: 'shortages',
        canActivate: [permissionGuard],
        data: { permission: 'pharmacy:shortages:read' },
        loadComponent: () => import('./shortages/shortage-board.page').then((m) => m.ShortageBoardPage),
      },
      {
        path: 'worklists/low-stock',
        canActivate: [permissionGuard],
        data: { kind: 'LowStock', permission: 'pharmacy:stock:read' },
        loadComponent: () => import('./stock/worklist.page').then((m) => m.PharmacyWorklistPage),
      },
      {
        path: 'worklists/near-expiry',
        canActivate: [permissionGuard],
        data: { kind: 'NearExpiry', permission: 'pharmacy:stock:read' },
        loadComponent: () => import('./stock/worklist.page').then((m) => m.PharmacyWorklistPage),
      },
      {
        path: 'worklists/stock-out',
        canActivate: [permissionGuard],
        data: { kind: 'StockOut', permission: 'pharmacy:stock:read' },
        loadComponent: () => import('./stock/worklist.page').then((m) => m.PharmacyWorklistPage),
      },
      {
        path: 'recalls',
        canActivate: [permissionGuard],
        data: { permission: 'pharmacy:recalls:read' },
        loadComponent: () => import('./recalls/recalls.page').then((m) => m.RecallsPage),
      },
      // Waste and destruction beyond controlled drugs (HIS-167). Two routes, not one: the waste report
      // is what a regulator asks for, and a report folded into a register as a tab is how it ends up
      // half-built.
      {
        path: 'destruction',
        canActivate: [permissionGuard],
        data: { permission: 'pharmacy:destruction:read' },
        loadComponent: () => import('./destruction/destruction.page').then((m) => m.DestructionPage),
      },
      // Alert fatigue and the demotion proposals raised from it (HIS-168), beside the rule catalogue
      // it governs rather than under reports: the numbers exist to be acted on.
      {
        path: 'cds/alert-fatigue',
        canActivate: [permissionGuard],
        data: { permission: 'pharmacy:cds:read' },
        loadComponent: () => import('./cds/alert-fatigue.page').then((m) => m.AlertFatiguePage),
      },
      {
        path: 'destruction/waste-report',
        canActivate: [permissionGuard],
        data: { permission: 'pharmacy:destruction:read' },
        loadComponent: () => import('./destruction/waste-report.page').then((m) => m.WasteReportPage),
      },
      {
        path: 'medications',
        canActivate: [permissionGuard],
        data: { permission: 'pharmacy:medications:read' },
        loadComponent: () => import('./medications/medication-list.page').then((m) => m.MedicationListPage),
      },
      {
        path: 'medications/new',
        canActivate: [permissionGuard],
        data: { permission: 'pharmacy:medications:read' },
        loadComponent: () => import('./medications/medication-form.page').then((m) => m.MedicationFormPage),
      },
      {
        path: 'medications/:id',
        canActivate: [permissionGuard],
        data: { permission: 'pharmacy:medications:read' },
        loadComponent: () => import('./medications/medication-form.page').then((m) => m.MedicationFormPage),
      },
      {
        path: 'products',
        canActivate: [permissionGuard],
        data: { permission: 'pharmacy:products:read' },
        loadComponent: () => import('./products/product-list.page').then((m) => m.ProductListPage),
      },
      {
        path: 'formulary',
        canActivate: [permissionGuard],
        data: { permission: 'pharmacy:formulary:read' },
        loadComponent: () => import('./formulary/formulary-list.page').then((m) => m.FormularyListPage),
      },
      {
        path: 'formulary/committee',
        canActivate: [permissionGuard],
        data: { permission: 'pharmacy:formulary:read' },
        loadComponent: () => import('./formulary/committee.page').then((m) => m.FormularyCommitteePage),
      },
      {
        path: 'alternatives',
        canActivate: [permissionGuard],
        data: { permission: 'pharmacy:formulary:read' },
        loadComponent: () => import('./formulary/alternatives.page').then((m) => m.AlternativesPage),
      },
      {
        path: 'cold-chain',
        canActivate: [permissionGuard],
        data: { permission: 'pharmacy:cold-chain:read' },
        loadComponent: () => import('./cold-chain/cold-chain.page').then((m) => m.ColdChainPage),
      },
      {
        path: 'clean-room',
        canActivate: [permissionGuard],
        data: { permission: 'pharmacy:environment:read' },
        loadComponent: () => import('./clean-room/clean-room.page').then((m) => m.CleanRoomPage),
      },
      {
        path: 'protocols',
        canActivate: [permissionGuard],
        data: { permission: 'pharmacy:oncology-protocols:read' },
        loadComponent: () => import('./compounding/protocols.page').then((m) => m.OncologyProtocolsPage),
      },
      {
        path: 'kits',
        canActivate: [permissionGuard],
        data: { permission: 'pharmacy:kits:read' },
        loadComponent: () => import('./kits/kits.page').then((m) => m.MedicationKitsPage),
      },
      {
        path: 'floor-stock/lists',
        canActivate: [permissionGuard],
        data: { permission: 'pharmacy:floor-stock:read' },
        loadComponent: () => import('./floor-stock/floor-stock-lists.page').then((m) => m.FloorStockListsPage),
      },
      {
        path: 'floor-stock',
        canActivate: [permissionGuard],
        data: { permission: 'pharmacy:floor-stock:read' },
        loadComponent: () => import('./floor-stock/floor-stock.page').then((m) => m.FloorStockPage),
      },
      {
        path: 'acceptance',
        canActivate: [permissionGuard],
        data: { permission: 'pharmacy:acceptance:read' },
        loadComponent: () => import('./acceptance/acceptance.page').then((m) => m.PharmaceuticalAcceptancePage),
      },
      {
        path: 'replenishment',
        canActivate: [permissionGuard],
        data: { permission: 'pharmacy:replenishment:read' },
        loadComponent: () => import('./replenishment/replenishment.page').then((m) => m.ReplenishmentPage),
      },
      {
        path: 'reports',
        loadComponent: () => import('./reports/reports-hub.page').then((m) => m.ReportsHubPage),
      },
      {
        path: 'reports/dispense-issue-reconciliation',
        canActivate: [permissionGuard],
        data: { permission: 'pharmacy:dispensing:read' },
        loadComponent: () =>
          import('./reports/dispense-issue-reconciliation.page').then((m) => m.DispenseIssueReconciliationPage),
      },
      {
        path: 'settings/decision-support',
        canActivate: [permissionGuard],
        data: { permission: 'pharmacy:cds:read' },
        loadComponent: () => import('./cds/cds-rules.page').then((m) => m.CdsRulesPage),
      },
      {
        path: 'settings/routing',
        canActivate: [permissionGuard],
        data: { permission: 'pharmacy:routing:read' },
        loadComponent: () => import('./routing/routing.page').then((m) => m.RoutingPage),
      },
      {
        path: 'controlled/statement',
        canActivate: [permissionGuard],
        data: { permission: 'pharmacy:controlled:read' },
        loadComponent: () =>
          import('./controlled/controlled-statement.page').then((m) => m.ControlledStatementPage),
      },
      {
        path: 'controlled/custody',
        canActivate: [permissionGuard],
        data: { permission: 'pharmacy:controlled:read' },
        loadComponent: () =>
          import('./controlled/controlled-custody.page').then((m) => m.ControlledCustodyPage),
      },
      {
        path: 'stewardship',
        canActivate: [permissionGuard],
        data: { permission: 'pharmacy:stewardship:read' },
        loadComponent: () => import('./stewardship/stewardship.page').then((m) => m.StewardshipPage),
      },
      {
        path: 'settings/parameter-policies',
        canActivate: [permissionGuard],
        data: { permission: 'pharmacy:dose-calculations:read' },
        loadComponent: () =>
          import('./dose-safety/parameter-policies.page').then((m) => m.ParameterPoliciesPage),
      },
      { path: 'settings', pathMatch: 'full', redirectTo: 'settings/dispensing' },
      {
        path: 'settings/receiving',
        canActivate: [permissionGuard],
        data: { permission: 'pharmacy:acceptance:read' },
        loadComponent: () => import('./settings/receiving-policies.page').then((m) => m.ReceivingPoliciesPage),
      },
      {
        path: 'settings/counter',
        canActivate: [permissionGuard],
        data: { permission: 'pharmacy:counseling:read' },
        loadComponent: () => import('./settings/counter-policies.page').then((m) => m.CounterPoliciesPage),
      },
      {
        path: 'settings/high-alert',
        canActivate: [permissionGuard],
        data: { permission: 'pharmacy:high-alert:read' },
        loadComponent: () => import('./high-alert/high-alert.page').then((m) => m.HighAlertPage),
      },
      {
        path: 'settings/label-templates',
        canActivate: [permissionGuard],
        data: { permission: 'pharmacy:label-templates:read' },
        loadComponent: () => import('./label-templates/label-templates.page').then((m) => m.LabelTemplatesPage),
      },
      {
        path: 'settings/dispensing',
        canActivate: [permissionGuard],
        data: { permission: 'pharmacy:dispensing:read' },
        loadComponent: () => import('./settings/dispensing-policies.page').then((m) => m.DispensingPoliciesPage),
      },
      {
        path: 'notification-settings',
        loadComponent: () =>
          import('./notification-settings/notification-settings.page').then((m) => m.NotificationSettingsPage),
      },
      {
        path: 'locations',
        canActivate: [permissionGuard],
        data: { permission: 'pharmacy:locations:read' },
        loadComponent: () => import('./locations/location-list.page').then((m) => m.LocationListPage),
      },
      // The handheld (HIS-067): a hub that goes wherever a scan points, and the three scanner pages.
      {
        path: 'handheld',
        loadComponent: () => import('./handheld/handheld-hub.page').then((m) => m.HandheldHubPage),
      },
      {
        // The theatre count-back (HIS-126): one line at a time, thumb-sized controls.
        path: 'handheld/case-supply/:surgeryCaseId',
        canActivate: [permissionGuard],
        data: { permission: 'pharmacy:case-supply:read' },
        loadComponent: () => import('./handheld/case-supply.page').then((m) => m.CaseSupplyPage),
      },
      {
        path: 'handheld/pick/:dispenseId',
        canActivate: [permissionGuard],
        data: { permission: 'pharmacy:dispensing:read' },
        loadComponent: () => import('./handheld/dispense-pick.page').then((m) => m.DispensePickPage),
      },
      {
        path: 'handheld/delivery',
        canActivate: [permissionGuard],
        data: { permission: 'pharmacy:dispensing:read' },
        loadComponent: () => import('./handheld/ward-delivery.page').then((m) => m.WardDeliveryPage),
      },
      {
        path: 'handheld/count',
        canActivate: [permissionGuard],
        data: { permission: 'pharmacy:controlled:read' },
        loadComponent: () => import('./handheld/controlled-count.page').then((m) => m.ControlledCountPage),
      },
      { path: '**', redirectTo: 'dashboard' },
    ],
  },
];
