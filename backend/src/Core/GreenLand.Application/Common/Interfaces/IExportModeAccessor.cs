namespace GreenLand.Application.Common.Interfaces;

/// <summary>Whether the current request asked for a whole-result-set export (<c>?format=csv</c>) rather than a page.</summary>
public interface IExportModeAccessor
{
    bool IsExport { get; }
}
