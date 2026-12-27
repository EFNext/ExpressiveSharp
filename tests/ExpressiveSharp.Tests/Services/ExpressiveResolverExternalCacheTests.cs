using System.Reflection;
using System.Runtime.Loader;
using ExpressiveSharp.Mapping;
using ExpressiveSharp.Services;

namespace ExpressiveSharp.Tests.Services;

[TestClass]
public class ExpressiveResolverExternalCacheTests
{
    private static readonly MethodInfo MappedMethod =
        typeof(ExternalCacheTarget).GetMethod(nameof(ExternalCacheTarget.Twice))!;

    private static readonly PropertyInfo PlainProperty =
        typeof(ExternalCacheTarget).GetProperty(nameof(ExternalCacheTarget.Plain))!;

    private readonly ExpressiveResolver _resolver = new();

    [TestInitialize]
    public void ResetCaches() => ExpressiveResolver.ResetAllCaches();

    [TestMethod]
    public void PlainMember_MissIsCached()
    {
        Assert.IsFalse(ExpressiveResolver.IsExternalExpressionCached(PlainProperty));

        Assert.IsNull(_resolver.FindExternalExpression(PlainProperty));

        Assert.IsTrue(ExpressiveResolver.IsExternalExpressionCached(PlainProperty));
        Assert.IsNull(_resolver.FindExternalExpression(PlainProperty));
    }

    [TestMethod]
    public void MappedMember_HitIsCachedAndReturnsTheSameExpression()
    {
        var first = _resolver.FindExternalExpression(MappedMethod);

        Assert.IsNotNull(first);
        Assert.IsTrue(ExpressiveResolver.IsExternalExpressionCached(MappedMethod));
        Assert.AreSame(first, new ExpressiveResolver().FindExternalExpression(MappedMethod));
    }

    [TestMethod]
    public void AssemblyLoad_InvalidatesCachedMisses()
    {
        _resolver.FindExternalExpression(PlainProperty);
        var generation = ExpressiveResolver.GetRegistryGeneration();

        LoadUnrelatedAssembly();

        Assert.AreNotEqual(generation, ExpressiveResolver.GetRegistryGeneration());
        Assert.IsFalse(ExpressiveResolver.IsExternalExpressionCached(PlainProperty));
        Assert.IsNotNull(_resolver.FindExternalExpression(MappedMethod));
    }

    [TestMethod]
    public void NoAssemblyLoad_KeepsTheGeneration()
    {
        var generation = ExpressiveResolver.GetRegistryGeneration();

        _resolver.FindExternalExpression(PlainProperty);

        Assert.AreEqual(generation, ExpressiveResolver.GetRegistryGeneration());
    }

    [TestMethod]
    public void SetAssemblyScanFilter_InvalidatesCachedResults()
    {
        Assert.IsNotNull(_resolver.FindExternalExpression(MappedMethod));

        try
        {
            ExpressiveResolver.SetAssemblyScanFilter(static _ => false);

            Assert.IsFalse(ExpressiveResolver.IsExternalExpressionCached(MappedMethod));
        }
        finally
        {
            ExpressiveResolver.ResetAllCaches();
        }
    }

    [TestMethod]
    public void EnsureRegistryLoaded_InvalidatesCachedMisses()
    {
        _resolver.FindExternalExpression(PlainProperty);

        ExpressiveResolver.EnsureRegistryLoaded(typeof(ExternalCacheTarget).Assembly);

        Assert.IsFalse(ExpressiveResolver.IsExternalExpressionCached(PlainProperty));
    }

    [TestMethod]
    public void ConcurrentLookupsDuringScan_AllSeeTheMapping()
    {
        const int threadCount = 8;
        var misses = 0;

        for (var round = 0; round < 300; round++)
        {
            ExpressiveResolver.ResetAllCaches();

            using var barrier = new Barrier(threadCount);
            var threads = Enumerable.Range(0, threadCount).Select(_ => new Thread(() =>
            {
                barrier.SignalAndWait();
                if (_resolver.FindExternalExpression(MappedMethod) is null)
                    Interlocked.Increment(ref misses);
            })).ToList();

            threads.ForEach(t => t.Start());
            threads.ForEach(t => t.Join());
        }

        Assert.AreEqual(0, misses);
    }

    private static void LoadUnrelatedAssembly()
    {
        var context = new AssemblyLoadContext("resolver-cache-test");
        using var stream = File.OpenRead(typeof(System.Numerics.BigInteger).Assembly.Location);
        context.LoadFromStream(stream);
    }
}

public static class ExternalCacheTarget
{
    public static int Plain { get; set; }

    public static int Twice(int value) => value * 2;
}

internal static class ExternalCacheMappings
{
    [ExpressiveFor(typeof(ExternalCacheTarget), nameof(ExternalCacheTarget.Twice))]
    private static int Twice(int value) => value + value;
}
