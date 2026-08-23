using System.Linq.Expressions;
using GreenLand.Domain.Common;

namespace GreenLand.Persistence;

/// <summary>Builds the `e => !e.IsDeleted` global query filter for any AuditableEntity-derived CLR type.</summary>
internal static class SoftDeleteFilterFactory
{
    public static LambdaExpression Build(Type entityClrType)
    {
        var parameter = Expression.Parameter(entityClrType, "e");
        var isDeletedProperty = Expression.Property(parameter, nameof(AuditableEntity.IsDeleted));
        var notDeleted = Expression.Not(isDeletedProperty);

        return Expression.Lambda(notDeleted, parameter);
    }
}
