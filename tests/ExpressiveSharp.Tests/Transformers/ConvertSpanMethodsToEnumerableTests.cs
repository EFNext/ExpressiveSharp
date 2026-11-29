using System.Linq.Expressions;
using System.Reflection;
using ExpressiveSharp.Transformers;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace ExpressiveSharp.Tests.Transformers;

[TestClass]
public class ConvertSpanMethodsToEnumerableTests
{
    private readonly ConvertSpanMethodsToEnumerable _sut = new();

    private static readonly int[] Numbers = [1, 2, 3];
    private static readonly string[] Names = ["a", "b"];

    private static MethodInfo SpanMethod(string name, int parameterCount, Type firstParameterDefinition, Type elementType)
        => typeof(MemoryExtensions).GetMethods()
            .Single(m => m.Name == name
                && m.IsGenericMethodDefinition
                && m.GetParameters().Length == parameterCount
                && m.GetParameters()[0].ParameterType.IsGenericType
                && m.GetParameters()[0].ParameterType.GetGenericTypeDefinition() == firstParameterDefinition)
            .MakeGenericMethod(elementType);

    private static Expression AsReadOnlySpan<T>(Expression array)
        => Expression.Convert(array, typeof(ReadOnlySpan<T>));

    [TestMethod]
    public void Contains_OverArrayConversion_BecomesEnumerableContains()
    {
        var array = Expression.Constant(Numbers);
        var value = Expression.Parameter(typeof(int), "value");
        var call = Expression.Call(
            SpanMethod(nameof(MemoryExtensions.Contains), 2, typeof(ReadOnlySpan<>), typeof(int)),
            AsReadOnlySpan<int>(array), value);

        var result = (MethodCallExpression)_sut.Transform(call);

        Assert.AreEqual(typeof(Enumerable), result.Method.DeclaringType);
        Assert.AreEqual(nameof(Enumerable.Contains), result.Method.Name);
        Assert.AreEqual(2, result.Arguments.Count);
        Assert.AreSame(array, result.Arguments[0]);
        Assert.AreSame(value, result.Arguments[1]);
    }

    [TestMethod]
    public void Contains_OverSpanTypedConversion_BecomesEnumerableContains()
    {
        var array = Expression.Constant(Numbers);
        var call = Expression.Call(
            SpanMethod(nameof(MemoryExtensions.Contains), 2, typeof(Span<>), typeof(int)),
            Expression.Convert(array, typeof(Span<int>)), Expression.Constant(2));

        var result = (MethodCallExpression)_sut.Transform(call);

        Assert.AreEqual(typeof(Enumerable), result.Method.DeclaringType);
        Assert.AreSame(array, result.Arguments[0]);
    }

    [TestMethod]
    public void Contains_RewrittenCall_EvaluatesLikeTheOriginal()
    {
        var value = Expression.Parameter(typeof(int), "value");
        var call = Expression.Call(
            SpanMethod(nameof(MemoryExtensions.Contains), 2, typeof(ReadOnlySpan<>), typeof(int)),
            AsReadOnlySpan<int>(Expression.Constant(Numbers)), value);

        var contains = Expression.Lambda<Func<int, bool>>(_sut.Transform(call), value)
            .Compile(preferInterpretation: true);

        Assert.IsTrue(contains(2));
        Assert.IsFalse(contains(9));
    }

    [TestMethod]
    public void SequenceEqual_OverArrayConversions_BecomesEnumerableSequenceEqual()
    {
        var left = Expression.Parameter(typeof(int[]), "left");
        var right = Expression.Constant(Numbers);
        var call = Expression.Call(
            SpanMethod(nameof(MemoryExtensions.SequenceEqual), 2, typeof(ReadOnlySpan<>), typeof(int)),
            AsReadOnlySpan<int>(left), AsReadOnlySpan<int>(right));

        var result = (MethodCallExpression)_sut.Transform(call);

        Assert.AreEqual(typeof(Enumerable), result.Method.DeclaringType);
        Assert.AreEqual(nameof(Enumerable.SequenceEqual), result.Method.Name);
        Assert.AreSame(left, result.Arguments[0]);
        Assert.AreSame(right, result.Arguments[1]);
    }

    [TestMethod]
    public void NestedInsideLambda_IsRewritten()
    {
        var value = Expression.Parameter(typeof(int), "value");
        var call = Expression.Call(
            SpanMethod(nameof(MemoryExtensions.Contains), 2, typeof(ReadOnlySpan<>), typeof(int)),
            AsReadOnlySpan<int>(Expression.Constant(Numbers)), value);
        var lambda = Expression.Lambda<Func<int, bool>>(Expression.Not(call), value);

        var result = (LambdaExpression)_sut.Transform(lambda);

        var inner = (MethodCallExpression)((UnaryExpression)result.Body).Operand;
        Assert.AreEqual(typeof(Enumerable), inner.Method.DeclaringType);
    }

    [TestMethod]
    public void Contains_OverSpanThatIsNotAnArrayConversion_IsLeftAlone()
    {
        var span = Expression.Parameter(typeof(ReadOnlySpan<int>), "span");
        var call = Expression.Call(
            SpanMethod(nameof(MemoryExtensions.Contains), 2, typeof(ReadOnlySpan<>), typeof(int)),
            span, Expression.Constant(2));

        var result = _sut.Transform(call);

        Assert.AreSame(call, result);
    }

    [TestMethod]
    public void OtherMemoryExtensionsMethod_IsLeftAlone()
    {
        var indexOf = typeof(MemoryExtensions).GetMethods()
            .Single(m => m.Name == nameof(MemoryExtensions.IndexOf)
                && m.IsGenericMethodDefinition
                && m.GetParameters().Length == 2
                && m.GetParameters()[0].ParameterType.GetGenericTypeDefinition() == typeof(ReadOnlySpan<>)
                && m.GetParameters()[1].ParameterType.IsGenericParameter)
            .MakeGenericMethod(typeof(int));
        var call = Expression.Call(indexOf, AsReadOnlySpan<int>(Expression.Constant(Numbers)), Expression.Constant(2));

        var result = _sut.Transform(call);

        Assert.AreSame(call, result);
    }

#if NET10_0_OR_GREATER
    [TestMethod]
    public void Contains_WithNullComparer_DropsTheComparer()
    {
        var array = Expression.Constant(Names);
        var call = Expression.Call(
            SpanMethod(nameof(MemoryExtensions.Contains), 3, typeof(ReadOnlySpan<>), typeof(string)),
            AsReadOnlySpan<string>(array),
            Expression.Constant("a"),
            Expression.Default(typeof(IEqualityComparer<string>)));

        var result = (MethodCallExpression)_sut.Transform(call);

        Assert.AreEqual(typeof(Enumerable), result.Method.DeclaringType);
        Assert.AreEqual(2, result.Arguments.Count);
    }

    [TestMethod]
    public void Contains_WithExplicitComparer_KeepsTheComparer()
    {
        var comparer = Expression.Constant(StringComparer.OrdinalIgnoreCase, typeof(IEqualityComparer<string>));
        var call = Expression.Call(
            SpanMethod(nameof(MemoryExtensions.Contains), 3, typeof(ReadOnlySpan<>), typeof(string)),
            AsReadOnlySpan<string>(Expression.Constant(Names)),
            Expression.Constant("A"),
            comparer);

        var result = (MethodCallExpression)_sut.Transform(call);

        Assert.AreEqual(typeof(Enumerable), result.Method.DeclaringType);
        Assert.AreEqual(3, result.Arguments.Count);
        Assert.AreSame(comparer, result.Arguments[2]);

        var contains = Expression.Lambda<Func<bool>>(result).Compile();
        Assert.IsTrue(contains());
    }
#endif

#if NET11_0_OR_GREATER
    [TestMethod]
    public void Max_OverNumericArray_BecomesNonGenericEnumerableMax()
    {
        var array = Expression.Constant(Numbers);
        var call = Expression.Call(
            SpanMethod("Max", 1, typeof(ReadOnlySpan<>), typeof(int)),
            AsReadOnlySpan<int>(array));

        var result = (MethodCallExpression)_sut.Transform(call);

        Assert.AreEqual(typeof(Enumerable).GetMethod(nameof(Enumerable.Max), [typeof(IEnumerable<int>)]), result.Method);
        Assert.AreSame(array, result.Arguments[0]);
        Assert.AreEqual(3, Expression.Lambda<Func<int>>(result).Compile(preferInterpretation: true)());
    }

    [TestMethod]
    public void Min_OverNonNumericArray_BecomesGenericEnumerableMin()
    {
        var call = Expression.Call(
            SpanMethod("Min", 1, typeof(ReadOnlySpan<>), typeof(string)),
            AsReadOnlySpan<string>(Expression.Constant(Names)));

        var result = (MethodCallExpression)_sut.Transform(call);

        Assert.AreEqual(typeof(Enumerable), result.Method.DeclaringType);
        Assert.IsTrue(result.Method.IsGenericMethod);
        Assert.AreEqual("a", Expression.Lambda<Func<string?>>(result).Compile(preferInterpretation: true)());
    }

    [TestMethod]
    public void Max_WithExplicitComparer_KeepsTheComparer()
    {
        var comparer = Expression.Constant(StringComparer.Ordinal, typeof(IComparer<string>));
        var call = Expression.Call(
            SpanMethod("Max", 2, typeof(ReadOnlySpan<>), typeof(string)),
            AsReadOnlySpan<string>(Expression.Constant(Names)),
            comparer);

        var result = (MethodCallExpression)_sut.Transform(call);

        Assert.AreEqual(typeof(Enumerable), result.Method.DeclaringType);
        Assert.AreEqual(2, result.Arguments.Count);
        Assert.AreSame(comparer, result.Arguments[1]);
    }
#endif
}
