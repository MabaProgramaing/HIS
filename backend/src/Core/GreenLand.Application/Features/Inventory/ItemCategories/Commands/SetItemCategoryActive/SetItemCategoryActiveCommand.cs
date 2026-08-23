using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;

namespace GreenLand.Application.Features.Inventory.ItemCategories.Commands.SetItemCategoryActive;

public sealed record SetItemCategoryActiveCommand(Guid Id, bool IsActive) : ICommand<Result>;
