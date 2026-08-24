using GreenLand.Application.Common.Specifications;
using GreenLand.Domain.Entities.Hr;

namespace GreenLand.Application.Features.Hr.Letters.Specifications;

public sealed class LetterTemplateByCodeSpec : BaseSpecification<LetterTemplate>
{
    public LetterTemplateByCodeSpec(string code) : base(t => t.Code == code)
    {
    }
}
