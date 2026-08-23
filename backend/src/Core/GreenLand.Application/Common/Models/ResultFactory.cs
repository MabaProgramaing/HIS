using System.Reflection;

namespace GreenLand.Application.Common.Models;

/// <summary>
/// Builds a failure of a statically-unknown <c>Result</c> or <c>Result&lt;TValue&gt;</c> type.
/// Needed by pipeline behaviors that must short-circuit with the same TResponse the handler would have returned.
/// </summary>
internal static class ResultFactory
{
    private static readonly MethodInfo GenericFailureMethod = typeof(Result)
        .GetMethods(BindingFlags.Public | BindingFlags.Static)
        .First(m => m.Name == nameof(Result.Failure) && m.IsGenericMethodDefinition
                    && m.GetParameters()[0].ParameterType == typeof(Error));

    public static TResponse CreateFailure<TResponse>(Error error) where TResponse : Result
    {
        if (typeof(TResponse) == typeof(Result))
            return (TResponse)(object)Result.Failure(error);

        var valueType = typeof(TResponse).GetGenericArguments()[0];
        var typedMethod = GenericFailureMethod.MakeGenericMethod(valueType);
        return (TResponse)typedMethod.Invoke(null, [error])!;
    }
}
