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
