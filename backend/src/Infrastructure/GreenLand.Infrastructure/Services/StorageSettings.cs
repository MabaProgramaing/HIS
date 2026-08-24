namespace GreenLand.Infrastructure.Services;

public sealed class StorageSettings
{
    public const string SectionName = "Storage";

    /// <summary>Root directory for uploaded files. A relative value is resolved against the API's
    /// content root; an absolute value (e.g. a mounted volume in production) is used as-is.</summary>
    public string RootPath { get; init; } = "App_Data/uploads";
}
