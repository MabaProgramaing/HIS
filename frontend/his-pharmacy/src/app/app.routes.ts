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
        loadComponent: () => import('./queue/queue.page').then((m) => m.QueuePage),
      },
      {
        path: 'queue/board',
        loadComponent: () => import('./queue/queue-board.page').then((m) => m.QueueBoardPage),
      },
      {
        path: 'queue/:id',
        loadComponent: () => import('./queue/order-review.page').then((m) => m.OrderReviewPage),
      },
      {
        path: 'cycle-fill',
        loadComponent: () => import('./queue/cycle-fill.page').then((m) => m.CycleFillPage),
      },
      {
        path: 'queue/:orderId/labels',
        loadComponent: () => import('./queue/dispense-labels.page').then((m) => m.DispenseLabelsPage),
      },
      {
        path: 'dispenses/:id/labels',
        loadComponent: () => import('./queue/dispense-labels.page').then((m) => m.DispenseLabelsPage),
      },
      {
        path: 'authorizations',
        loadComponent: () => import('./authorizations/authorizations.page').then((m) => m.AuthorizationsPage),
      },
      {
        path: 'pickup',
        loadComponent: () => import('./pickup/pickup.page').then((m) => m.PickupPage),
      },
      {
        // The waiting-area screen. Inside the module guard -- it is a hospital display, not a public
        // web page -- but outside the app shell: nothing to navigate, nothing to click (HIS-084).
        path: 'pickup/board/:locationId',
        loadComponent: () => import('./pickup/pickup-board.page').then((m) => m.PickupBoardPage),
      },
      {
        // The leaflet library (HIS-119): governed documents, not the sheet the counter renders.
        path: 'pickup/leaflets',
        loadComponent: () => import('./leaflets/leaflets.page').then((m) => m.PatientLeafletsPage),
      },
      {
        path: 'outpatient',
        loadComponent: () => import('./outpatient/outpatient.page').then((m) => m.OutpatientPage),
      },
      {
        path: 'patient-medications',
        loadComponent: () =>
          import('./patient-medications/patient-medications.page').then((m) => m.PatientMedicationsPage),
      },
      {
        path: 'patients/:id/profile',
        loadComponent: () => import('./patient-profile/patient-profile.page').then((m) => m.PatientProfilePage),
      },
      {
        path: 'settings/governance',
        loadComponent: () => import('./governance/governance.page').then((m) => m.PharmacyGovernancePage),
      },
      {
        path: 'settings/credentials',
        loadComponent: () => import('./credentials/credentials.page').then((m) => m.PharmacyCredentialsPage),
      },
      {
        path: 'settings/substitution',
        loadComponent: () => import('./substitution/substitution.page').then((m) => m.SubstitutionPage),
      },
      {
        path: 'reconciliation',
        loadComponent: () => import('./reconciliation/reconciliation.page').then((m) => m.ReconciliationPage),
      },
      {
        path: 'discharge',
        loadComponent: () => import('./discharge/discharge.page').then((m) => m.DischargePage),
      },
      {
        path: 'doses',
        loadComponent: () => import('./doses/doses.page').then((m) => m.DosesPage),
      },
      {
        path: 'controlled',
        loadComponent: () => import('./controlled/controlled.page').then((m) => m.ControlledDrugsPage),
      },
      {
        path: 'interventions',
        loadComponent: () => import('./interventions/interventions.page').then((m) => m.InterventionsPage),
      },
      {
        path: 'compounding',
        loadComponent: () => import('./compounding/compounding.page').then((m) => m.CompoundingPage),
      },
      {
        path: 'compounding/:id',
        loadComponent: () => import('./compounding/order-detail.page').then((m) => m.CompoundingOrderDetailPage),
      },
      {
        path: 'formulas',
        loadComponent: () => import('./compounding/formulas.page').then((m) => m.FormulasPage),
      },
      {
        path: 'nutrition-profiles',
        loadComponent: () => import('./compounding/nutrition-profiles.page').then((m) => m.NutritionProfilesPage),
      },
      {
        path: 'analytics',
        loadComponent: () => import('./analytics/analytics.page').then((m) => m.PharmacyAnalyticsPage),
      },
      {
        path: 'shortages',
        loadComponent: () => import('./shortages/shortage-board.page').then((m) => m.ShortageBoardPage),
      },
      {
        path: 'worklists/low-stock',
        data: { kind: 'LowStock' },
        loadComponent: () => import('./stock/worklist.page').then((m) => m.PharmacyWorklistPage),
      },
      {
        path: 'worklists/near-expiry',
        data: { kind: 'NearExpiry' },
        loadComponent: () => import('./stock/worklist.page').then((m) => m.PharmacyWorklistPage),
      },
      {
        path: 'worklists/stock-out',
        data: { kind: 'StockOut' },
        loadComponent: () => import('./stock/worklist.page').then((m) => m.PharmacyWorklistPage),
      },
      {
        path: 'recalls',
        loadComponent: () => import('./recalls/recalls.page').then((m) => m.RecallsPage),
      },
      // Waste and destruction beyond controlled drugs (HIS-167). Two routes, not one: the waste report
      // is what a regulator asks for, and a report folded into a register as a tab is how it ends up
      // half-built.
      {
        path: 'destruction',
        loadComponent: () => import('./destruction/destruction.page').then((m) => m.DestructionPage),
      },
      // Alert fatigue and the demotion proposals raised from it (HIS-168), beside the rule catalogue
      // it governs rather than under reports: the numbers exist to be acted on.
      {
        path: 'cds/alert-fatigue',
        loadComponent: () => import('./cds/alert-fatigue.page').then((m) => m.AlertFatiguePage),
      },
      {
        path: 'destruction/waste-report',
        loadComponent: () => import('./destruction/waste-report.page').then((m) => m.WasteReportPage),
      },
      {
        path: 'medications',
        loadComponent: () => import('./medications/medication-list.page').then((m) => m.MedicationListPage),
      },
      {
        path: 'medications/new',
        loadComponent: () => import('./medications/medication-form.page').then((m) => m.MedicationFormPage),
      },
      {
        path: 'medications/:id',
        loadComponent: () => import('./medications/medication-form.page').then((m) => m.MedicationFormPage),
      },
      {
        path: 'products',
        loadComponent: () => import('./products/product-list.page').then((m) => m.ProductListPage),
      },
      {
        path: 'formulary',
        loadComponent: () => import('./formulary/formulary-list.page').then((m) => m.FormularyListPage),
      },
      {
        path: 'formulary/committee',
        loadComponent: () => import('./formulary/committee.page').then((m) => m.FormularyCommitteePage),
      },
      {
        path: 'alternatives',
        loadComponent: () => import('./formulary/alternatives.page').then((m) => m.AlternativesPage),
      },
      {
        path: 'cold-chain',
        loadComponent: () => import('./cold-chain/cold-chain.page').then((m) => m.ColdChainPage),
      },
      {
        path: 'clean-room',
        loadComponent: () => import('./clean-room/clean-room.page').then((m) => m.CleanRoomPage),
      },
      {
        path: 'protocols',
        loadComponent: () => import('./compounding/protocols.page').then((m) => m.OncologyProtocolsPage),
      },
      {
        path: 'kits',
        loadComponent: () => import('./kits/kits.page').then((m) => m.MedicationKitsPage),
      },
      {
        path: 'floor-stock/lists',
        loadComponent: () => import('./floor-stock/floor-stock-lists.page').then((m) => m.FloorStockListsPage),
      },
      {
        path: 'floor-stock',
        loadComponent: () => import('./floor-stock/floor-stock.page').then((m) => m.FloorStockPage),
      },
      {
        path: 'acceptance',
        loadComponent: () => import('./acceptance/acceptance.page').then((m) => m.PharmaceuticalAcceptancePage),
      },
      {
        path: 'replenishment',
        loadComponent: () => import('./replenishment/replenishment.page').then((m) => m.ReplenishmentPage),
      },
      {
        path: 'reports',
        loadComponent: () => import('./reports/reports-hub.page').then((m) => m.ReportsHubPage),
      },
      {
        path: 'reports/dispense-issue-reconciliation',
        loadComponent: () =>
          import('./reports/dispense-issue-reconciliation.page').then((m) => m.DispenseIssueReconciliationPage),
      },
      {
        path: 'settings/decision-support',
        loadComponent: () => import('./cds/cds-rules.page').then((m) => m.CdsRulesPage),
      },
      {
        path: 'settings/routing',
        loadComponent: () => import('./routing/routing.page').then((m) => m.RoutingPage),
      },
      {
        path: 'controlled/statement',
        loadComponent: () =>
          import('./controlled/controlled-statement.page').then((m) => m.ControlledStatementPage),
      },
      {
        path: 'controlled/custody',
        loadComponent: () =>
          import('./controlled/controlled-custody.page').then((m) => m.ControlledCustodyPage),
      },
      {
        path: 'stewardship',
        loadComponent: () => import('./stewardship/stewardship.page').then((m) => m.StewardshipPage),
      },
      {
        path: 'settings/parameter-policies',
        loadComponent: () =>
          import('./dose-safety/parameter-policies.page').then((m) => m.ParameterPoliciesPage),
      },
      {
        path: 'settings',
        loadComponent: () => import('./settings/pharmacy-settings.page').then((m) => m.PharmacySettingsPage),
      },
      {
        path: 'settings/receiving',
        loadComponent: () => import('./settings/receiving-policies.page').then((m) => m.ReceivingPoliciesPage),
      },
      {
        path: 'settings/counter',
        loadComponent: () => import('./settings/counter-policies.page').then((m) => m.CounterPoliciesPage),
      },
      {
        path: 'settings/high-alert',
        loadComponent: () => import('./high-alert/high-alert.page').then((m) => m.HighAlertPage),
      },
      {
        path: 'settings/label-templates',
        loadComponent: () => import('./label-templates/label-templates.page').then((m) => m.LabelTemplatesPage),
      },
      {
        path: 'settings/dispensing',
        loadComponent: () => import('./settings/dispensing-policies.page').then((m) => m.DispensingPoliciesPage),
      },
      {
        path: 'notification-settings',
        loadComponent: () =>
          import('./notification-settings/notification-settings.page').then((m) => m.NotificationSettingsPage),
      },
      {
        path: 'locations',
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
        loadComponent: () => import('./handheld/case-supply.page').then((m) => m.CaseSupplyPage),
      },
      {
        path: 'handheld/pick/:dispenseId',
        loadComponent: () => import('./handheld/dispense-pick.page').then((m) => m.DispensePickPage),
      },
      {
        path: 'handheld/delivery',
        loadComponent: () => import('./handheld/ward-delivery.page').then((m) => m.WardDeliveryPage),
      },
      {
        path: 'handheld/count',
        loadComponent: () => import('./handheld/controlled-count.page').then((m) => m.ControlledCountPage),
      },
      { path: '**', redirectTo: 'dashboard' },
    ],
  },
];
