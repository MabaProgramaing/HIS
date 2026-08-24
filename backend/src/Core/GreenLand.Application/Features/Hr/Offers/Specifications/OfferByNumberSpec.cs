using GreenLand.Application.Common.Specifications;
using GreenLand.Domain.Entities.Hr;

namespace GreenLand.Application.Features.Hr.Offers.Specifications;

public sealed class OfferByNumberSpec : BaseSpecification<Offer>
{
    public OfferByNumberSpec(string offerNumber) : base(o => o.OfferNumber == offerNumber)
    {
    }
}
