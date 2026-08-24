namespace GreenLand.Infrastructure.Services;

public sealed class FileStorageSettings
{
    public const string SectionName = "FileStorage";

    public string RootPath { get; init; } = "storage/documents";
}
