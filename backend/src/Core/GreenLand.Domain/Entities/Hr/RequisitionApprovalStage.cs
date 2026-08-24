namespace GreenLand.Domain.Entities.Hr;

/// <summary>Sequential approval chain for a <see cref="RecruitmentRequisition"/> (spec §11): Department Manager → HR → Finance → Executive.</summary>
public enum RequisitionApprovalStage
{
    DepartmentManager = 1,
    Hr = 2,
    Finance = 3,
    Executive = 4
}
