using GreenLand.Application.Common.Specifications;
using GreenLand.Domain.Entities.Inventory;

namespace GreenLand.Application.Features.Inventory.Items.Specifications;

public sealed class ItemByIdSpec : BaseSpecification<Item>
{
    public ItemByIdSpec(Guid id, bool includeTags = false, bool tracked = false) : base(i => i.Id == id)
    {
        if (includeTags)
            AddInclude("Tags");

        if (tracked)
            ApplyTracking();
    }
}
