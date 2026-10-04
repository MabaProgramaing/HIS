namespace GreenLand.Application.Features.Billing.FixedAssets.DTOs;

public sealed record FixedAssetDto(
    Guid Id,
    string Code,
    string Name,
    string? SerialNumber,
    Guid? CostCenterId,
    string? CostCenterCode,
    Guid? AssetCategoryId,
    string? AssetCategoryCode,
    Guid? AssetClassId,
    string? AssetClassCode,
    Guid AssetAccountId,
    string AssetAccountCode,
    Guid AccumulatedDepreciationAccountId,
    string AccumulatedDepreciationAccountCode,
    Guid DepreciationExpenseAccountId,
    string DepreciationExpenseAccountCode,
    DateOnly AcquisitionDate,
    decimal AcquisitionCost,
    decimal ResidualValue,
    int UsefulLifeMonths,
    string DepreciationMethod,
    DateOnly DepreciationStartDate,
    string Status,
    decimal MonthlyDepreciationAmount,
    decimal AccumulatedDepreciation,
    decimal AccumulatedImpairment,
    decimal NetBookValue,
    Guid? SplitFromFixedAssetId,
    Guid? MergedIntoFixedAssetId,
    decimal? TotalExpectedUnits,
    decimal? NextDepreciationAmount,
    Guid? CompanyId = null);

public sealed record DepreciationEntryDto(Guid Id, Guid FixedAssetId, DateOnly PeriodEndDate, decimal Amount, Guid JournalEntryId, decimal? Units = null);

public sealed record AssetImpairmentDto(Guid Id, Guid FixedAssetId, DateOnly ImpairmentDate, decimal Amount, Guid JournalEntryId);

public sealed record RevaluationEntryDto(Guid Id, Guid FixedAssetId, DateOnly RevaluationDate, decimal Amount, Guid JournalEntryId);
