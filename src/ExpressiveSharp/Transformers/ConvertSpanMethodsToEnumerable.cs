using System.Diagnostics.CodeAnalysis;
using System.Linq.Expressions;
using System.Reflection;

namespace ExpressiveSharp.Transformers;

/// <summary>
/// Rewrites <c>MemoryExtensions</c> calls over an array converted to a span into the equivalent
/// <see cref="Enumerable"/> calls: <c>Contains</c>, <c>SequenceEqual</c> and, from .NET 11, <c>Max</c> and <c>Min</c>.
/// C# 14 binds calls such as <c>array.Contains(x)</c> to the span overloads, which LINQ providers
/// cannot translate and which cannot be client-evaluated because a span cannot be boxed.
/// </summary>
public sealed class ConvertSpanMethodsToEnumerable : ExpressionVisitor, IExpressionTreeTransformer
{
    private static readonly Dictionary<(string Name, bool HasComparer), MethodInfo> EnumerableMethods = new()
    {
        [(nameof(Enumerable.Contains), false)] = Definition(new Func<IEnumerable<object>, object, bool>(Enumerable.Contains)),
        [(nameof(Enumerable.Contains), true)] = Definition(new Func<IEnumerable<object>, object, IEqualityComparer<object>?, bool>(Enumerable.Contains)),
        [(nameof(Enumerable.SequenceEqual), false)] = Definition(new Func<IEnumerable<object>, IEnumerable<object>, bool>(Enumerable.SequenceEqual)),
        [(nameof(Enumerable.SequenceEqual), true)] = Definition(new Func<IEnumerable<object>, IEnumerable<object>, IEqualityComparer<object>?, bool>(Enumerable.SequenceEqual)),
#if NET11_0_OR_GREATER
        [(nameof(Enumerable.Max), false)] = Definition(new Func<IEnumerable<object>, object?>(Enumerable.Max)),
        [(nameof(Enumerable.Max), true)] = Definition(new Func<IEnumerable<object>, IComparer<object>?, object?>(Enumerable.Max)),
        [(nameof(Enumerable.Min), false)] = Definition(new Func<IEnumerable<object>, object?>(Enumerable.Min)),
        [(nameof(Enumerable.Min), true)] = Definition(new Func<IEnumerable<object>, IComparer<object>?, object?>(Enumerable.Min)),
#endif
    };

    public Expression Transform(Expression expression)
        => Visit(expression);

    protected override Expression VisitMethodCall(MethodCallExpression node)
        => TryConvert(node, out var converted) ? converted : base.VisitMethodCall(node);

    private bool TryConvert(MethodCallExpression node, [NotNullWhen(true)] out Expression? converted)
    {
        converted = null;

        var method = node.Method;
        if (method.DeclaringType != typeof(MemoryExtensions)
            || !method.IsGenericMethod
            || method.GetGenericArguments() is not [var elementType])
        {
            return false;
        }

        var (spanCount, valueCount, comparerDefinition) = method.Name switch
        {
            nameof(Enumerable.Contains) => (1, 1, typeof(IEqualityComparer<>)),
            nameof(Enumerable.SequenceEqual) => (2, 0, typeof(IEqualityComparer<>)),
#if NET11_0_OR_GREATER
            nameof(MemoryExtensions.Max) or nameof(MemoryExtensions.Min) => (1, 0, typeof(IComparer<>)),
#endif
            _ => default,
        };

        var requiredCount = spanCount + valueCount;
        if (spanCount == 0 || node.Arguments.Count != requiredCount && node.Arguments.Count != requiredCount + 1)
            return false;

        var arguments = new List<Expression>(3);
        for (var i = 0; i < requiredCount; i++)
        {
            var argument = node.Arguments[i];
            if (i < spanCount && !TryGetArrayBehindSpanConversion(argument, out argument))
                return false;
            arguments.Add(argument);
        }

        if (node.Arguments.Count > requiredCount)
        {
            var comparerType = method.GetParameters()[requiredCount].ParameterType;
            if (!comparerType.IsGenericType || comparerType.GetGenericTypeDefinition() != comparerDefinition)
                return false;

            var comparer = node.Arguments[requiredCount];
            if (comparer is not (DefaultExpression or ConstantExpression { Value: null }))
                arguments.Add(comparer);
        }

        var target = ResolveEnumerableMethod(method.Name, elementType, hasComparer: arguments.Count > requiredCount);
        converted = Expression.Call(target, Visit(arguments.AsReadOnly()));
        return true;
    }

    private static MethodInfo ResolveEnumerableMethod(string name, Type elementType, bool hasComparer)
    {
#if NET11_0_OR_GREATER
        // Before the span overloads existed, int[].Max() bound to the non-generic
        // Max(IEnumerable<int>), which is the overload providers recognise.
        if (name is nameof(Enumerable.Max) or nameof(Enumerable.Min)
            && !hasComparer
            && typeof(Enumerable).GetMethod(name, [typeof(IEnumerable<>).MakeGenericType(elementType)]) is { } numeric)
        {
            return numeric;
        }
#endif

        return EnumerableMethods[(name, hasComparer)].MakeGenericMethod(elementType);
    }

    private static MethodInfo Definition(Delegate method)
        => method.Method.GetGenericMethodDefinition();

    private static bool TryGetArrayBehindSpanConversion(Expression expression, out Expression array)
    {
        array = expression;

        if (!expression.Type.IsGenericType
            || expression.Type.GetGenericTypeDefinition() is var definition
                && definition != typeof(ReadOnlySpan<>)
                && definition != typeof(Span<>))
        {
            return false;
        }

        var operand = expression switch
        {
            UnaryExpression { NodeType: ExpressionType.Convert } convert => convert.Operand,
            MethodCallExpression { Method.Name: "op_Implicit", Arguments: [var argument] } => argument,
            _ => null,
        };

        if (operand is null || !operand.Type.IsSZArray)
            return false;

        array = operand;
        return true;
    }
}
