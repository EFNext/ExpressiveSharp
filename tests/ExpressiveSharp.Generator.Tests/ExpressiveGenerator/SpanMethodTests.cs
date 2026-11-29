using Microsoft.VisualStudio.TestTools.UnitTesting;
using VerifyMSTest;
using ExpressiveSharp.Generator.Tests.Infrastructure;

namespace ExpressiveSharp.Generator.Tests.ExpressiveGenerator;

[TestClass]
public class SpanMethodTests : GeneratorTestBase
{
    [TestMethod]
    public Task ArrayContains_KeepsSpanOverload()
    {
        var compilation = CreateCompilation(
            """
            namespace Foo {
                class C {
                    private static readonly int[] Featured = [1, 3];
                    public int Id { get; set; }

                    [Expressive]
                    public bool IsFeatured => Featured.Contains(Id);
                }
            }
            """);
        var result = RunExpressiveGenerator(compilation);

        Assert.AreEqual(0, result.Diagnostics.Length);
        Assert.AreEqual(1, result.GeneratedTrees.Length);

        return Verifier.Verify(result.GeneratedTrees[0].ToString());
    }

    [TestMethod]
    public Task ArrayIndexOf_PinsReadOnlySpanOverload()
    {
        var compilation = CreateCompilation(
            """
            namespace Foo {
                class C {
                    private static readonly int[] Ranked = [30, 10, 20];
                    public int Id { get; set; }

                    [Expressive]
                    public int Rank => Ranked.IndexOf(Id);
                }
            }
            """);
        var result = RunExpressiveGenerator(compilation);

        Assert.AreEqual(0, result.Diagnostics.Length);
        Assert.AreEqual(1, result.GeneratedTrees.Length);

        return Verifier.Verify(result.GeneratedTrees[0].ToString());
    }

    [TestMethod]
    public Task ArraySequenceEqual_KeepsSpanOverload()
    {
        var compilation = CreateCompilation(
            """
            namespace Foo {
                class C {
                    private static readonly int[] Expected = [1, 2, 3];
                    public int[] Values { get; set; } = [];

                    [Expressive]
                    public bool Matches => Values.SequenceEqual(Expected);
                }
            }
            """);
        var result = RunExpressiveGenerator(compilation);

        Assert.AreEqual(0, result.Diagnostics.Length);
        Assert.AreEqual(1, result.GeneratedTrees.Length);

        return Verifier.Verify(result.GeneratedTrees[0].ToString());
    }
}
