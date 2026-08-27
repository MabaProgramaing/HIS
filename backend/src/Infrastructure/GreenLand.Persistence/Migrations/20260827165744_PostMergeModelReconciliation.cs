using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace GreenLand.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class PostMergeModelReconciliation : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_WorkflowApprovalDecisions_WorkflowInstances_WorkflowInstanc~",
                schema: "workflow",
                table: "WorkflowApprovalDecisions");

            migrationBuilder.DropForeignKey(
                name: "FK_WorkflowAuditEvents_WorkflowInstances_WorkflowInstanceId",
                schema: "workflow",
                table: "WorkflowAuditEvents");

            migrationBuilder.DropForeignKey(
                name: "FK_WorkflowDefinitionVersions_WorkflowDefinitions_WorkflowDefi~",
                schema: "workflow",
                table: "WorkflowDefinitionVersions");

            migrationBuilder.DropForeignKey(
                name: "FK_WorkflowDelegations_AppUsers_DelegateId",
                schema: "workflow",
                table: "WorkflowDelegations");

            migrationBuilder.DropForeignKey(
                name: "FK_WorkflowDelegations_AppUsers_DelegatorId",
                schema: "workflow",
                table: "WorkflowDelegations");

            migrationBuilder.DropForeignKey(
                name: "FK_WorkflowInstances_AppUsers_InitiatorId",
                schema: "workflow",
                table: "WorkflowInstances");

            migrationBuilder.DropForeignKey(
                name: "FK_WorkflowInstances_WorkflowDefinitionVersions_WorkflowDefini~",
                schema: "workflow",
                table: "WorkflowInstances");

            migrationBuilder.DropForeignKey(
                name: "FK_WorkflowInstances_WorkflowDefinitions_WorkflowDefinitionId",
                schema: "workflow",
                table: "WorkflowInstances");

            migrationBuilder.DropForeignKey(
                name: "FK_WorkflowNotifications_WorkflowInstances_WorkflowInstanceId",
                schema: "workflow",
                table: "WorkflowNotifications");

            migrationBuilder.DropForeignKey(
                name: "FK_WorkflowStepInstances_WorkflowInstances_WorkflowInstanceId",
                schema: "workflow",
                table: "WorkflowStepInstances");

            migrationBuilder.DropForeignKey(
                name: "FK_WorkflowTaskComments_WorkflowInstances_WorkflowInstanceId",
                schema: "workflow",
                table: "WorkflowTaskComments");

            migrationBuilder.DropForeignKey(
                name: "FK_WorkflowTasks_WorkflowInstances_WorkflowInstanceId",
                schema: "workflow",
                table: "WorkflowTasks");

            migrationBuilder.DropForeignKey(
                name: "FK_WorkflowTasks_WorkflowStepInstances_StepInstanceId",
                schema: "workflow",
                table: "WorkflowTasks");

            migrationBuilder.DropForeignKey(
                name: "FK_WorkflowTimers_WorkflowInstances_WorkflowInstanceId",
                schema: "workflow",
                table: "WorkflowTimers");

            migrationBuilder.DropForeignKey(
                name: "FK_WorkflowTimers_WorkflowStepInstances_StepInstanceId",
                schema: "workflow",
                table: "WorkflowTimers");

            // 20260825235404_AddHrWorkflowAndBusinessRuleEngine already dropped this table on any
            // database that applied it. This reconciliation was generated from a stale auto-merged
            // snapshot and repeated the drop, which wedged the production migrator in a 42P01
            // crash loop (the migration never completed anywhere, so editing it is safe).
            migrationBuilder.Sql("""DROP TABLE IF EXISTS hr."CompensationChangeRequestApprovals";""");

            migrationBuilder.DropPrimaryKey(
                name: "PK_WorkflowStepInstances",
                schema: "workflow",
                table: "WorkflowStepInstances");

            migrationBuilder.DropPrimaryKey(
                name: "PK_WorkflowInstances",
                schema: "workflow",
                table: "WorkflowInstances");

            migrationBuilder.DropPrimaryKey(
                name: "PK_WorkflowDelegations",
                schema: "workflow",
                table: "WorkflowDelegations");

            migrationBuilder.DropPrimaryKey(
                name: "PK_WorkflowDefinitions",
                schema: "workflow",
                table: "WorkflowDefinitions");

            migrationBuilder.RenameTable(
                name: "WorkflowStepInstances",
                schema: "workflow",
                newName: "PlatformWorkflowStepInstances",
                newSchema: "workflow");

            migrationBuilder.RenameTable(
                name: "WorkflowInstances",
                schema: "workflow",
                newName: "PlatformWorkflowInstances",
                newSchema: "workflow");

            migrationBuilder.RenameTable(
                name: "WorkflowDelegations",
                schema: "workflow",
                newName: "PlatformWorkflowDelegations",
                newSchema: "workflow");

            migrationBuilder.RenameTable(
                name: "WorkflowDefinitions",
                schema: "workflow",
                newName: "PlatformWorkflowDefinitions",
                newSchema: "workflow");

            migrationBuilder.RenameIndex(
                name: "IX_WorkflowStepInstances_WorkflowInstanceId_Status",
                schema: "workflow",
                table: "PlatformWorkflowStepInstances",
                newName: "IX_PlatformWorkflowStepInstances_WorkflowInstanceId_Status");

            migrationBuilder.RenameIndex(
                name: "IX_WorkflowStepInstances_IsDeleted",
                schema: "workflow",
                table: "PlatformWorkflowStepInstances",
                newName: "IX_PlatformWorkflowStepInstances_IsDeleted");

            migrationBuilder.RenameIndex(
                name: "IX_WorkflowInstances_WorkflowDefinitionVersionId",
                schema: "workflow",
                table: "PlatformWorkflowInstances",
                newName: "IX_PlatformWorkflowInstances_WorkflowDefinitionVersionId");

            migrationBuilder.RenameIndex(
                name: "IX_WorkflowInstances_WorkflowDefinitionId",
                schema: "workflow",
                table: "PlatformWorkflowInstances",
                newName: "IX_PlatformWorkflowInstances_WorkflowDefinitionId");

            migrationBuilder.RenameIndex(
                name: "IX_WorkflowInstances_SourceModule_SourceEntityType_SourceEntit~",
                schema: "workflow",
                table: "PlatformWorkflowInstances",
                newName: "IX_PlatformWorkflowInstances_SourceModule_SourceEntityType_Sou~");

            migrationBuilder.RenameIndex(
                name: "IX_WorkflowInstances_IsDeleted",
                schema: "workflow",
                table: "PlatformWorkflowInstances",
                newName: "IX_PlatformWorkflowInstances_IsDeleted");

            migrationBuilder.RenameIndex(
                name: "IX_WorkflowInstances_InitiatorId",
                schema: "workflow",
                table: "PlatformWorkflowInstances",
                newName: "IX_PlatformWorkflowInstances_InitiatorId");

            migrationBuilder.RenameIndex(
                name: "IX_WorkflowInstances_DefinitionCode_Status",
                schema: "workflow",
                table: "PlatformWorkflowInstances",
                newName: "IX_PlatformWorkflowInstances_DefinitionCode_Status");

            migrationBuilder.RenameIndex(
                name: "IX_WorkflowInstances_ActiveBusinessKey",
                schema: "workflow",
                table: "PlatformWorkflowInstances",
                newName: "IX_PlatformWorkflowInstances_ActiveBusinessKey");

            migrationBuilder.RenameIndex(
                name: "IX_WorkflowDelegations_IsDeleted",
                schema: "workflow",
                table: "PlatformWorkflowDelegations",
                newName: "IX_PlatformWorkflowDelegations_IsDeleted");

            migrationBuilder.RenameIndex(
                name: "IX_WorkflowDelegations_DelegatorId_IsRevoked",
                schema: "workflow",
                table: "PlatformWorkflowDelegations",
                newName: "IX_PlatformWorkflowDelegations_DelegatorId_IsRevoked");

            migrationBuilder.RenameIndex(
                name: "IX_WorkflowDelegations_DelegateId",
                schema: "workflow",
                table: "PlatformWorkflowDelegations",
                newName: "IX_PlatformWorkflowDelegations_DelegateId");

            migrationBuilder.RenameIndex(
                name: "IX_WorkflowDefinitions_SourceModule",
                schema: "workflow",
                table: "PlatformWorkflowDefinitions",
                newName: "IX_PlatformWorkflowDefinitions_SourceModule");

            migrationBuilder.RenameIndex(
                name: "IX_WorkflowDefinitions_IsDeleted",
                schema: "workflow",
                table: "PlatformWorkflowDefinitions",
                newName: "IX_PlatformWorkflowDefinitions_IsDeleted");

            migrationBuilder.RenameIndex(
                name: "IX_WorkflowDefinitions_Code",
                schema: "workflow",
                table: "PlatformWorkflowDefinitions",
                newName: "IX_PlatformWorkflowDefinitions_Code");

            migrationBuilder.AddColumn<string>(
                name: "AddressLine1",
                schema: "inventory",
                table: "Warehouses",
                type: "character varying(200)",
                maxLength: 200,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "AddressLine2",
                schema: "inventory",
                table: "Warehouses",
                type: "character varying(200)",
                maxLength: 200,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "ArabicName",
                schema: "inventory",
                table: "Warehouses",
                type: "character varying(300)",
                maxLength: 300,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "CapacityNotes",
                schema: "inventory",
                table: "Warehouses",
                type: "character varying(500)",
                maxLength: 500,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "City",
                schema: "inventory",
                table: "Warehouses",
                type: "character varying(100)",
                maxLength: 100,
                nullable: true);

            migrationBuilder.AddColumn<bool>(
                name: "IsDepartmentDestination",
                schema: "inventory",
                table: "Warehouses",
                type: "boolean",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<string>(
                name: "ManagerContact",
                schema: "inventory",
                table: "Warehouses",
                type: "character varying(150)",
                maxLength: 150,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "ManagerName",
                schema: "inventory",
                table: "Warehouses",
                type: "character varying(150)",
                maxLength: 150,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "Region",
                schema: "inventory",
                table: "Warehouses",
                type: "character varying(100)",
                maxLength: 100,
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "Type",
                schema: "inventory",
                table: "Warehouses",
                type: "integer",
                nullable: false,
                defaultValue: 1);

            migrationBuilder.AddColumn<string>(
                name: "ArabicName",
                schema: "inventory",
                table: "WarehouseLocations",
                type: "character varying(300)",
                maxLength: 300,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "ArabicName",
                schema: "inventory",
                table: "Suppliers",
                type: "character varying(300)",
                maxLength: 300,
                nullable: true);

            migrationBuilder.AddColumn<decimal>(
                name: "BonusQuantity",
                schema: "inventory",
                table: "PurchaseOrderLines",
                type: "numeric(18,4)",
                precision: 18,
                scale: 4,
                nullable: true);

            migrationBuilder.AddColumn<decimal>(
                name: "UnitCost",
                schema: "inventory",
                table: "PurchaseOrderLines",
                type: "numeric(18,4)",
                precision: 18,
                scale: 4,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "ConfidentialityLevel",
                schema: "emr",
                table: "Patients",
                type: "character varying(16)",
                maxLength: 16,
                nullable: false,
                defaultValue: "");

            migrationBuilder.AddColumn<string>(
                name: "Barcode",
                schema: "inventory",
                table: "Items",
                type: "character varying(64)",
                maxLength: 64,
                nullable: true);

            migrationBuilder.AddColumn<decimal>(
                name: "MinQuantity",
                schema: "inventory",
                table: "Items",
                type: "numeric(18,4)",
                precision: 18,
                scale: 4,
                nullable: true);

            migrationBuilder.AddColumn<decimal>(
                name: "UnitsPerCarton",
                schema: "inventory",
                table: "Items",
                type: "numeric(18,4)",
                precision: 18,
                scale: 4,
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "DestinationWarehouseId",
                schema: "inventory",
                table: "InventoryTransactions",
                type: "uuid",
                nullable: true);

            migrationBuilder.AddColumn<DateOnly>(
                name: "ExpiryDate",
                schema: "inventory",
                table: "InventoryTransactions",
                type: "date",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "LotNumber",
                schema: "inventory",
                table: "InventoryTransactions",
                type: "character varying(100)",
                maxLength: 100,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "Status",
                schema: "inventory",
                table: "GoodsReceipts",
                type: "character varying(32)",
                maxLength: 32,
                nullable: false,
                defaultValue: "");

            migrationBuilder.AddColumn<decimal>(
                name: "BonusQuantity",
                schema: "inventory",
                table: "GoodsReceiptLines",
                type: "numeric(18,4)",
                precision: 18,
                scale: 4,
                nullable: true);

            migrationBuilder.AddColumn<decimal>(
                name: "UnitCost",
                schema: "inventory",
                table: "GoodsReceiptLines",
                type: "numeric(18,4)",
                precision: 18,
                scale: 4,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "Disposition",
                schema: "emr",
                table: "Encounters",
                type: "character varying(32)",
                maxLength: 32,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "DispositionNotes",
                schema: "emr",
                table: "Encounters",
                type: "character varying(1000)",
                maxLength: 1000,
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "AppUserId",
                schema: "hr",
                table: "Employees",
                type: "uuid",
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "EntityId",
                schema: "shared",
                table: "AuditEvents",
                type: "uuid",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "EntityType",
                schema: "shared",
                table: "AuditEvents",
                type: "character varying(100)",
                maxLength: 100,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "Facility",
                schema: "shared",
                table: "AuditEvents",
                type: "character varying(300)",
                maxLength: 300,
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "PatientId",
                schema: "shared",
                table: "AuditEvents",
                type: "uuid",
                nullable: true);

            migrationBuilder.AddPrimaryKey(
                name: "PK_PlatformWorkflowStepInstances",
                schema: "workflow",
                table: "PlatformWorkflowStepInstances",
                column: "Id");

            migrationBuilder.AddPrimaryKey(
                name: "PK_PlatformWorkflowInstances",
                schema: "workflow",
                table: "PlatformWorkflowInstances",
                column: "Id");

            migrationBuilder.AddPrimaryKey(
                name: "PK_PlatformWorkflowDelegations",
                schema: "workflow",
                table: "PlatformWorkflowDelegations",
                column: "Id");

            migrationBuilder.AddPrimaryKey(
                name: "PK_PlatformWorkflowDefinitions",
                schema: "workflow",
                table: "PlatformWorkflowDefinitions",
                column: "Id");

            migrationBuilder.CreateIndex(
                name: "IX_Items_Barcode",
                schema: "inventory",
                table: "Items",
                column: "Barcode",
                unique: true,
                filter: "\"Barcode\" IS NOT NULL");

            migrationBuilder.CreateIndex(
                name: "IX_InventoryTransactions_DestinationWarehouseId",
                schema: "inventory",
                table: "InventoryTransactions",
                column: "DestinationWarehouseId");

            migrationBuilder.CreateIndex(
                name: "IX_Employees_AppUserId",
                schema: "hr",
                table: "Employees",
                column: "AppUserId",
                unique: true,
                filter: "\"AppUserId\" IS NOT NULL");

            migrationBuilder.CreateIndex(
                name: "IX_AuditEvents_PatientId",
                schema: "shared",
                table: "AuditEvents",
                column: "PatientId");

            migrationBuilder.AddForeignKey(
                name: "FK_Employees_AppUsers_AppUserId",
                schema: "hr",
                table: "Employees",
                column: "AppUserId",
                principalSchema: "shared",
                principalTable: "AppUsers",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_InventoryTransactions_Warehouses_DestinationWarehouseId",
                schema: "inventory",
                table: "InventoryTransactions",
                column: "DestinationWarehouseId",
                principalSchema: "inventory",
                principalTable: "Warehouses",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_PlatformWorkflowDelegations_AppUsers_DelegateId",
                schema: "workflow",
                table: "PlatformWorkflowDelegations",
                column: "DelegateId",
                principalSchema: "shared",
                principalTable: "AppUsers",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_PlatformWorkflowDelegations_AppUsers_DelegatorId",
                schema: "workflow",
                table: "PlatformWorkflowDelegations",
                column: "DelegatorId",
                principalSchema: "shared",
                principalTable: "AppUsers",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_PlatformWorkflowInstances_AppUsers_InitiatorId",
                schema: "workflow",
                table: "PlatformWorkflowInstances",
                column: "InitiatorId",
                principalSchema: "shared",
                principalTable: "AppUsers",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_PlatformWorkflowInstances_PlatformWorkflowDefinitions_Workf~",
                schema: "workflow",
                table: "PlatformWorkflowInstances",
                column: "WorkflowDefinitionId",
                principalSchema: "workflow",
                principalTable: "PlatformWorkflowDefinitions",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_PlatformWorkflowInstances_WorkflowDefinitionVersions_Workfl~",
                schema: "workflow",
                table: "PlatformWorkflowInstances",
                column: "WorkflowDefinitionVersionId",
                principalSchema: "workflow",
                principalTable: "WorkflowDefinitionVersions",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_PlatformWorkflowStepInstances_PlatformWorkflowInstances_Wor~",
                schema: "workflow",
                table: "PlatformWorkflowStepInstances",
                column: "WorkflowInstanceId",
                principalSchema: "workflow",
                principalTable: "PlatformWorkflowInstances",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_WorkflowApprovalDecisions_PlatformWorkflowInstances_Workflo~",
                schema: "workflow",
                table: "WorkflowApprovalDecisions",
                column: "WorkflowInstanceId",
                principalSchema: "workflow",
                principalTable: "PlatformWorkflowInstances",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_WorkflowAuditEvents_PlatformWorkflowInstances_WorkflowInsta~",
                schema: "workflow",
                table: "WorkflowAuditEvents",
                column: "WorkflowInstanceId",
                principalSchema: "workflow",
                principalTable: "PlatformWorkflowInstances",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_WorkflowDefinitionVersions_PlatformWorkflowDefinitions_Work~",
                schema: "workflow",
                table: "WorkflowDefinitionVersions",
                column: "WorkflowDefinitionId",
                principalSchema: "workflow",
                principalTable: "PlatformWorkflowDefinitions",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_WorkflowNotifications_PlatformWorkflowInstances_WorkflowIns~",
                schema: "workflow",
                table: "WorkflowNotifications",
                column: "WorkflowInstanceId",
                principalSchema: "workflow",
                principalTable: "PlatformWorkflowInstances",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_WorkflowTaskComments_PlatformWorkflowInstances_WorkflowInst~",
                schema: "workflow",
                table: "WorkflowTaskComments",
                column: "WorkflowInstanceId",
                principalSchema: "workflow",
                principalTable: "PlatformWorkflowInstances",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_WorkflowTasks_PlatformWorkflowInstances_WorkflowInstanceId",
                schema: "workflow",
                table: "WorkflowTasks",
                column: "WorkflowInstanceId",
                principalSchema: "workflow",
                principalTable: "PlatformWorkflowInstances",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_WorkflowTasks_PlatformWorkflowStepInstances_StepInstanceId",
                schema: "workflow",
                table: "WorkflowTasks",
                column: "StepInstanceId",
                principalSchema: "workflow",
                principalTable: "PlatformWorkflowStepInstances",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_WorkflowTimers_PlatformWorkflowInstances_WorkflowInstanceId",
                schema: "workflow",
                table: "WorkflowTimers",
                column: "WorkflowInstanceId",
                principalSchema: "workflow",
                principalTable: "PlatformWorkflowInstances",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_WorkflowTimers_PlatformWorkflowStepInstances_StepInstanceId",
                schema: "workflow",
                table: "WorkflowTimers",
                column: "StepInstanceId",
                principalSchema: "workflow",
                principalTable: "PlatformWorkflowStepInstances",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_Employees_AppUsers_AppUserId",
                schema: "hr",
                table: "Employees");

            migrationBuilder.DropForeignKey(
                name: "FK_InventoryTransactions_Warehouses_DestinationWarehouseId",
                schema: "inventory",
                table: "InventoryTransactions");

            migrationBuilder.DropForeignKey(
                name: "FK_PlatformWorkflowDelegations_AppUsers_DelegateId",
                schema: "workflow",
                table: "PlatformWorkflowDelegations");

            migrationBuilder.DropForeignKey(
                name: "FK_PlatformWorkflowDelegations_AppUsers_DelegatorId",
                schema: "workflow",
                table: "PlatformWorkflowDelegations");

            migrationBuilder.DropForeignKey(
                name: "FK_PlatformWorkflowInstances_AppUsers_InitiatorId",
                schema: "workflow",
                table: "PlatformWorkflowInstances");

            migrationBuilder.DropForeignKey(
                name: "FK_PlatformWorkflowInstances_PlatformWorkflowDefinitions_Workf~",
                schema: "workflow",
                table: "PlatformWorkflowInstances");

            migrationBuilder.DropForeignKey(
                name: "FK_PlatformWorkflowInstances_WorkflowDefinitionVersions_Workfl~",
                schema: "workflow",
                table: "PlatformWorkflowInstances");

            migrationBuilder.DropForeignKey(
                name: "FK_PlatformWorkflowStepInstances_PlatformWorkflowInstances_Wor~",
                schema: "workflow",
                table: "PlatformWorkflowStepInstances");

            migrationBuilder.DropForeignKey(
                name: "FK_WorkflowApprovalDecisions_PlatformWorkflowInstances_Workflo~",
                schema: "workflow",
                table: "WorkflowApprovalDecisions");

            migrationBuilder.DropForeignKey(
                name: "FK_WorkflowAuditEvents_PlatformWorkflowInstances_WorkflowInsta~",
                schema: "workflow",
                table: "WorkflowAuditEvents");

            migrationBuilder.DropForeignKey(
                name: "FK_WorkflowDefinitionVersions_PlatformWorkflowDefinitions_Work~",
                schema: "workflow",
                table: "WorkflowDefinitionVersions");

            migrationBuilder.DropForeignKey(
                name: "FK_WorkflowNotifications_PlatformWorkflowInstances_WorkflowIns~",
                schema: "workflow",
                table: "WorkflowNotifications");

            migrationBuilder.DropForeignKey(
                name: "FK_WorkflowTaskComments_PlatformWorkflowInstances_WorkflowInst~",
                schema: "workflow",
                table: "WorkflowTaskComments");

            migrationBuilder.DropForeignKey(
                name: "FK_WorkflowTasks_PlatformWorkflowInstances_WorkflowInstanceId",
                schema: "workflow",
                table: "WorkflowTasks");

            migrationBuilder.DropForeignKey(
                name: "FK_WorkflowTasks_PlatformWorkflowStepInstances_StepInstanceId",
                schema: "workflow",
                table: "WorkflowTasks");

            migrationBuilder.DropForeignKey(
                name: "FK_WorkflowTimers_PlatformWorkflowInstances_WorkflowInstanceId",
                schema: "workflow",
                table: "WorkflowTimers");

            migrationBuilder.DropForeignKey(
                name: "FK_WorkflowTimers_PlatformWorkflowStepInstances_StepInstanceId",
                schema: "workflow",
                table: "WorkflowTimers");

            migrationBuilder.DropIndex(
                name: "IX_Items_Barcode",
                schema: "inventory",
                table: "Items");

            migrationBuilder.DropIndex(
                name: "IX_InventoryTransactions_DestinationWarehouseId",
                schema: "inventory",
                table: "InventoryTransactions");

            migrationBuilder.DropIndex(
                name: "IX_Employees_AppUserId",
                schema: "hr",
                table: "Employees");

            migrationBuilder.DropIndex(
                name: "IX_AuditEvents_PatientId",
                schema: "shared",
                table: "AuditEvents");

            migrationBuilder.DropPrimaryKey(
                name: "PK_PlatformWorkflowStepInstances",
                schema: "workflow",
                table: "PlatformWorkflowStepInstances");

            migrationBuilder.DropPrimaryKey(
                name: "PK_PlatformWorkflowInstances",
                schema: "workflow",
                table: "PlatformWorkflowInstances");

            migrationBuilder.DropPrimaryKey(
                name: "PK_PlatformWorkflowDelegations",
                schema: "workflow",
                table: "PlatformWorkflowDelegations");

            migrationBuilder.DropPrimaryKey(
                name: "PK_PlatformWorkflowDefinitions",
                schema: "workflow",
                table: "PlatformWorkflowDefinitions");

            migrationBuilder.DropColumn(
                name: "AddressLine1",
                schema: "inventory",
                table: "Warehouses");

            migrationBuilder.DropColumn(
                name: "AddressLine2",
                schema: "inventory",
                table: "Warehouses");

            migrationBuilder.DropColumn(
                name: "ArabicName",
                schema: "inventory",
                table: "Warehouses");

            migrationBuilder.DropColumn(
                name: "CapacityNotes",
                schema: "inventory",
                table: "Warehouses");

            migrationBuilder.DropColumn(
                name: "City",
                schema: "inventory",
                table: "Warehouses");

            migrationBuilder.DropColumn(
                name: "IsDepartmentDestination",
                schema: "inventory",
                table: "Warehouses");

            migrationBuilder.DropColumn(
                name: "ManagerContact",
                schema: "inventory",
                table: "Warehouses");

            migrationBuilder.DropColumn(
                name: "ManagerName",
                schema: "inventory",
                table: "Warehouses");

            migrationBuilder.DropColumn(
                name: "Region",
                schema: "inventory",
                table: "Warehouses");

            migrationBuilder.DropColumn(
                name: "Type",
                schema: "inventory",
                table: "Warehouses");

            migrationBuilder.DropColumn(
                name: "ArabicName",
                schema: "inventory",
                table: "WarehouseLocations");

            migrationBuilder.DropColumn(
                name: "ArabicName",
                schema: "inventory",
                table: "Suppliers");

            migrationBuilder.DropColumn(
                name: "BonusQuantity",
                schema: "inventory",
                table: "PurchaseOrderLines");

            migrationBuilder.DropColumn(
                name: "UnitCost",
                schema: "inventory",
                table: "PurchaseOrderLines");

            migrationBuilder.DropColumn(
                name: "ConfidentialityLevel",
                schema: "emr",
                table: "Patients");

            migrationBuilder.DropColumn(
                name: "Barcode",
                schema: "inventory",
                table: "Items");

            migrationBuilder.DropColumn(
                name: "MinQuantity",
                schema: "inventory",
                table: "Items");

            migrationBuilder.DropColumn(
                name: "UnitsPerCarton",
                schema: "inventory",
                table: "Items");

            migrationBuilder.DropColumn(
                name: "DestinationWarehouseId",
                schema: "inventory",
                table: "InventoryTransactions");

            migrationBuilder.DropColumn(
                name: "ExpiryDate",
                schema: "inventory",
                table: "InventoryTransactions");

            migrationBuilder.DropColumn(
                name: "LotNumber",
                schema: "inventory",
                table: "InventoryTransactions");

            migrationBuilder.DropColumn(
                name: "Status",
                schema: "inventory",
                table: "GoodsReceipts");

            migrationBuilder.DropColumn(
                name: "BonusQuantity",
                schema: "inventory",
                table: "GoodsReceiptLines");

            migrationBuilder.DropColumn(
                name: "UnitCost",
                schema: "inventory",
                table: "GoodsReceiptLines");

            migrationBuilder.DropColumn(
                name: "Disposition",
                schema: "emr",
                table: "Encounters");

            migrationBuilder.DropColumn(
                name: "DispositionNotes",
                schema: "emr",
                table: "Encounters");

            migrationBuilder.DropColumn(
                name: "AppUserId",
                schema: "hr",
                table: "Employees");

            migrationBuilder.DropColumn(
                name: "EntityId",
                schema: "shared",
                table: "AuditEvents");

            migrationBuilder.DropColumn(
                name: "EntityType",
                schema: "shared",
                table: "AuditEvents");

            migrationBuilder.DropColumn(
                name: "Facility",
                schema: "shared",
                table: "AuditEvents");

            migrationBuilder.DropColumn(
                name: "PatientId",
                schema: "shared",
                table: "AuditEvents");

            migrationBuilder.RenameTable(
                name: "PlatformWorkflowStepInstances",
                schema: "workflow",
                newName: "WorkflowStepInstances",
                newSchema: "workflow");

            migrationBuilder.RenameTable(
                name: "PlatformWorkflowInstances",
                schema: "workflow",
                newName: "WorkflowInstances",
                newSchema: "workflow");

            migrationBuilder.RenameTable(
                name: "PlatformWorkflowDelegations",
                schema: "workflow",
                newName: "WorkflowDelegations",
                newSchema: "workflow");

            migrationBuilder.RenameTable(
                name: "PlatformWorkflowDefinitions",
                schema: "workflow",
                newName: "WorkflowDefinitions",
                newSchema: "workflow");

            migrationBuilder.RenameIndex(
                name: "IX_PlatformWorkflowStepInstances_WorkflowInstanceId_Status",
                schema: "workflow",
                table: "WorkflowStepInstances",
                newName: "IX_WorkflowStepInstances_WorkflowInstanceId_Status");

            migrationBuilder.RenameIndex(
                name: "IX_PlatformWorkflowStepInstances_IsDeleted",
                schema: "workflow",
                table: "WorkflowStepInstances",
                newName: "IX_WorkflowStepInstances_IsDeleted");

            migrationBuilder.RenameIndex(
                name: "IX_PlatformWorkflowInstances_WorkflowDefinitionVersionId",
                schema: "workflow",
                table: "WorkflowInstances",
                newName: "IX_WorkflowInstances_WorkflowDefinitionVersionId");

            migrationBuilder.RenameIndex(
                name: "IX_PlatformWorkflowInstances_WorkflowDefinitionId",
                schema: "workflow",
                table: "WorkflowInstances",
                newName: "IX_WorkflowInstances_WorkflowDefinitionId");

            migrationBuilder.RenameIndex(
                name: "IX_PlatformWorkflowInstances_SourceModule_SourceEntityType_Sou~",
                schema: "workflow",
                table: "WorkflowInstances",
                newName: "IX_WorkflowInstances_SourceModule_SourceEntityType_SourceEntit~");

            migrationBuilder.RenameIndex(
                name: "IX_PlatformWorkflowInstances_IsDeleted",
                schema: "workflow",
                table: "WorkflowInstances",
                newName: "IX_WorkflowInstances_IsDeleted");

            migrationBuilder.RenameIndex(
                name: "IX_PlatformWorkflowInstances_InitiatorId",
                schema: "workflow",
                table: "WorkflowInstances",
                newName: "IX_WorkflowInstances_InitiatorId");

            migrationBuilder.RenameIndex(
                name: "IX_PlatformWorkflowInstances_DefinitionCode_Status",
                schema: "workflow",
                table: "WorkflowInstances",
                newName: "IX_WorkflowInstances_DefinitionCode_Status");

            migrationBuilder.RenameIndex(
                name: "IX_PlatformWorkflowInstances_ActiveBusinessKey",
                schema: "workflow",
                table: "WorkflowInstances",
                newName: "IX_WorkflowInstances_ActiveBusinessKey");

            migrationBuilder.RenameIndex(
                name: "IX_PlatformWorkflowDelegations_IsDeleted",
                schema: "workflow",
                table: "WorkflowDelegations",
                newName: "IX_WorkflowDelegations_IsDeleted");

            migrationBuilder.RenameIndex(
                name: "IX_PlatformWorkflowDelegations_DelegatorId_IsRevoked",
                schema: "workflow",
                table: "WorkflowDelegations",
                newName: "IX_WorkflowDelegations_DelegatorId_IsRevoked");

            migrationBuilder.RenameIndex(
                name: "IX_PlatformWorkflowDelegations_DelegateId",
                schema: "workflow",
                table: "WorkflowDelegations",
                newName: "IX_WorkflowDelegations_DelegateId");

            migrationBuilder.RenameIndex(
                name: "IX_PlatformWorkflowDefinitions_SourceModule",
                schema: "workflow",
                table: "WorkflowDefinitions",
                newName: "IX_WorkflowDefinitions_SourceModule");

            migrationBuilder.RenameIndex(
                name: "IX_PlatformWorkflowDefinitions_IsDeleted",
                schema: "workflow",
                table: "WorkflowDefinitions",
                newName: "IX_WorkflowDefinitions_IsDeleted");

            migrationBuilder.RenameIndex(
                name: "IX_PlatformWorkflowDefinitions_Code",
                schema: "workflow",
                table: "WorkflowDefinitions",
                newName: "IX_WorkflowDefinitions_Code");

            migrationBuilder.AddPrimaryKey(
                name: "PK_WorkflowStepInstances",
                schema: "workflow",
                table: "WorkflowStepInstances",
                column: "Id");

            migrationBuilder.AddPrimaryKey(
                name: "PK_WorkflowInstances",
                schema: "workflow",
                table: "WorkflowInstances",
                column: "Id");

            migrationBuilder.AddPrimaryKey(
                name: "PK_WorkflowDelegations",
                schema: "workflow",
                table: "WorkflowDelegations",
                column: "Id");

            migrationBuilder.AddPrimaryKey(
                name: "PK_WorkflowDefinitions",
                schema: "workflow",
                table: "WorkflowDefinitions",
                column: "Id");

            migrationBuilder.CreateTable(
                name: "CompensationChangeRequestApprovals",
                schema: "hr",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    ApproverId = table.Column<Guid>(type: "uuid", nullable: false),
                    Comments = table.Column<string>(type: "character varying(1000)", maxLength: 1000, nullable: true),
                    CompensationChangeRequestId = table.Column<Guid>(type: "uuid", nullable: false),
                    CreatedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    CreatedBy = table.Column<string>(type: "text", nullable: true),
                    DecidedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    Decision = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    DeletedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    DeletedBy = table.Column<string>(type: "text", nullable: true),
                    IsDeleted = table.Column<bool>(type: "boolean", nullable: false),
                    RowVersion = table.Column<byte[]>(type: "bytea", nullable: false),
                    Stage = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    UpdatedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    UpdatedBy = table.Column<string>(type: "text", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_CompensationChangeRequestApprovals", x => x.Id);
                    table.ForeignKey(
                        name: "FK_CompensationChangeRequestApprovals_CompensationChangeReques~",
                        column: x => x.CompensationChangeRequestId,
                        principalSchema: "hr",
                        principalTable: "CompensationChangeRequests",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_CompensationChangeRequestApprovals_Employees_ApproverId",
                        column: x => x.ApproverId,
                        principalSchema: "hr",
                        principalTable: "Employees",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "IX_CompensationChangeRequestApprovals_ApproverId",
                schema: "hr",
                table: "CompensationChangeRequestApprovals",
                column: "ApproverId");

            migrationBuilder.CreateIndex(
                name: "IX_CompensationChangeRequestApprovals_CompensationChangeReques~",
                schema: "hr",
                table: "CompensationChangeRequestApprovals",
                column: "CompensationChangeRequestId");

            migrationBuilder.CreateIndex(
                name: "IX_CompensationChangeRequestApprovals_IsDeleted",
                schema: "hr",
                table: "CompensationChangeRequestApprovals",
                column: "IsDeleted",
                filter: "\"IsDeleted\" = false");

            migrationBuilder.AddForeignKey(
                name: "FK_WorkflowApprovalDecisions_WorkflowInstances_WorkflowInstanc~",
                schema: "workflow",
                table: "WorkflowApprovalDecisions",
                column: "WorkflowInstanceId",
                principalSchema: "workflow",
                principalTable: "WorkflowInstances",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_WorkflowAuditEvents_WorkflowInstances_WorkflowInstanceId",
                schema: "workflow",
                table: "WorkflowAuditEvents",
                column: "WorkflowInstanceId",
                principalSchema: "workflow",
                principalTable: "WorkflowInstances",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_WorkflowDefinitionVersions_WorkflowDefinitions_WorkflowDefi~",
                schema: "workflow",
                table: "WorkflowDefinitionVersions",
                column: "WorkflowDefinitionId",
                principalSchema: "workflow",
                principalTable: "WorkflowDefinitions",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_WorkflowDelegations_AppUsers_DelegateId",
                schema: "workflow",
                table: "WorkflowDelegations",
                column: "DelegateId",
                principalSchema: "shared",
                principalTable: "AppUsers",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_WorkflowDelegations_AppUsers_DelegatorId",
                schema: "workflow",
                table: "WorkflowDelegations",
                column: "DelegatorId",
                principalSchema: "shared",
                principalTable: "AppUsers",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_WorkflowInstances_AppUsers_InitiatorId",
                schema: "workflow",
                table: "WorkflowInstances",
                column: "InitiatorId",
                principalSchema: "shared",
                principalTable: "AppUsers",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_WorkflowInstances_WorkflowDefinitionVersions_WorkflowDefini~",
                schema: "workflow",
                table: "WorkflowInstances",
                column: "WorkflowDefinitionVersionId",
                principalSchema: "workflow",
                principalTable: "WorkflowDefinitionVersions",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_WorkflowInstances_WorkflowDefinitions_WorkflowDefinitionId",
                schema: "workflow",
                table: "WorkflowInstances",
                column: "WorkflowDefinitionId",
                principalSchema: "workflow",
                principalTable: "WorkflowDefinitions",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_WorkflowNotifications_WorkflowInstances_WorkflowInstanceId",
                schema: "workflow",
                table: "WorkflowNotifications",
                column: "WorkflowInstanceId",
                principalSchema: "workflow",
                principalTable: "WorkflowInstances",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_WorkflowStepInstances_WorkflowInstances_WorkflowInstanceId",
                schema: "workflow",
                table: "WorkflowStepInstances",
                column: "WorkflowInstanceId",
                principalSchema: "workflow",
                principalTable: "WorkflowInstances",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_WorkflowTaskComments_WorkflowInstances_WorkflowInstanceId",
                schema: "workflow",
                table: "WorkflowTaskComments",
                column: "WorkflowInstanceId",
                principalSchema: "workflow",
                principalTable: "WorkflowInstances",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_WorkflowTasks_WorkflowInstances_WorkflowInstanceId",
                schema: "workflow",
                table: "WorkflowTasks",
                column: "WorkflowInstanceId",
                principalSchema: "workflow",
                principalTable: "WorkflowInstances",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_WorkflowTasks_WorkflowStepInstances_StepInstanceId",
                schema: "workflow",
                table: "WorkflowTasks",
                column: "StepInstanceId",
                principalSchema: "workflow",
                principalTable: "WorkflowStepInstances",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_WorkflowTimers_WorkflowInstances_WorkflowInstanceId",
                schema: "workflow",
                table: "WorkflowTimers",
                column: "WorkflowInstanceId",
                principalSchema: "workflow",
                principalTable: "WorkflowInstances",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_WorkflowTimers_WorkflowStepInstances_StepInstanceId",
                schema: "workflow",
                table: "WorkflowTimers",
                column: "StepInstanceId",
                principalSchema: "workflow",
                principalTable: "WorkflowStepInstances",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);
        }
    }
}
