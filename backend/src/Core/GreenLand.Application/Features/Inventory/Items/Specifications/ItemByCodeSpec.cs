using GreenLand.Application.Common.Specifications;
using GreenLand.Domain.Entities.Inventory;

namespace GreenLand.Application.Features.Inventory.Items.Specifications;

public sealed class ItemByCodeSpec : BaseSpecification<Item>
{
    public ItemByCodeSpec(string code) : base(i => i.Code == code)
    {
    }
}
