namespace GreenLand.Application.Features.Hr.Employees.DTOs;

/// <summary>One entry in the Employee 360 Timeline (spec §231) -- see <see cref="Queries.GetEmployee360Timeline.GetEmployee360TimelineQueryHandler"/> for exactly which real source table each <see cref="Category"/> is pulled live from.</summary>
public sealed record Employee360TimelineEntryDto(
    DateOnly Date, string Category, string Title, string SourceEntityType, Guid SourceEntityId);
