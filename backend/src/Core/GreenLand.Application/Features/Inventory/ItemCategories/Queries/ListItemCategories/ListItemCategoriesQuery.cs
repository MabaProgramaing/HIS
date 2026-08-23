using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Inventory.ItemCategories.DTOs;

namespace GreenLand.Application.Features.Inventory.ItemCategories.Queries.ListItemCategories;

public sealed record ListItemCategoriesQuery : IQuery<Result<IReadOnlyList<ItemCategoryDto>>>;
