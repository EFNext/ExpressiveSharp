using Microsoft.VisualStudio.TestTools.UnitTesting;
using VerifyMSTest;
using ExpressiveSharp.Generator.Tests.Infrastructure;

namespace ExpressiveSharp.Generator.Tests.ExpressiveGenerator;

[TestClass]
public class EnumTests : GeneratorTestBase
{
    [TestMethod]
    public Task ExpandEnumMethodsWithDisplayAttribute()
    {
        var compilation = CreateCompilation(
            """
            using System.ComponentModel.DataAnnotations;

            namespace Foo {
                public enum CustomEnum
                {
                    [Display(Name = "Value 1")]
                    Value1,

                    [Display(Name = "Value 2")]
                    Value2,
                }

                public static class EnumExtensions
                {
                    public static string GetDisplayName(this CustomEnum value)
                    {
                        return value.ToString();
                    }
                }

                public record Entity
                {
                    public int Id { get; set; }
                    public CustomEnum MyValue { get; set; }

                    [Expressive]
                    public string MyEnumName => MyValue.GetDisplayName();
                }
            }
            """);
        var result = RunExpressiveGenerator(compilation);

        Assert.AreEqual(0, result.Diagnostics.Length);
        Assert.AreEqual(1, result.GeneratedTrees.Length);

        return Verifier.Verify(result.GeneratedTrees[0].ToString());
    }

    [TestMethod]
    public Task ExpandEnumMethodsWithNullableEnum()
    {
        var compilation = CreateCompilation(
            """
            using System.ComponentModel.DataAnnotations;

            namespace Foo {
                public enum CustomEnum
                {
                    [Display(Name = "First Value")]
                    First,

                    [Display(Name = "Second Value")]
                    Second,
                }

                public static class EnumExtensions
                {
                    public static string GetDisplayName(this CustomEnum value)
                    {
                        return value.ToString();
                    }
                }

                public record Entity
                {
                    public int Id { get; set; }
                    public CustomEnum? MyValue { get; set; }

                    [Expressive]
                    public string MyEnumName => MyValue.HasValue ? MyValue.Value.GetDisplayName() : null;
                }
            }
            """);
        var result = RunExpressiveGenerator(compilation);

        Assert.AreEqual(0, result.Diagnostics.Length);
        Assert.AreEqual(1, result.GeneratedTrees.Length);

        return Verifier.Verify(result.GeneratedTrees[0].ToString());
    }

    [TestMethod]
    public Task ExpandEnumMethodsWithDescriptionAttribute()
    {
        var compilation = CreateCompilation(
            """
            using System.ComponentModel;

            namespace Foo {
                public enum Status
                {
                    [Description("The item is pending")]
                    Pending,

                    [Description("The item is approved")]
                    Approved,

                    [Description("The item is rejected")]
                    Rejected,
                }

                public static class EnumExtensions
                {
                    public static string GetDescription(this Status value)
                    {
                        return value.ToString();
                    }
                }

                public record Entity
                {
                    public int Id { get; set; }
                    public Status Status { get; set; }

                    [Expressive]
                    public string StatusDescription => Status.GetDescription();
                }
            }
            """);
        var result = RunExpressiveGenerator(compilation);

        Assert.AreEqual(0, result.Diagnostics.Length);
        Assert.AreEqual(1, result.GeneratedTrees.Length);

        return Verifier.Verify(result.GeneratedTrees[0].ToString());
    }

    [TestMethod]
    public Task ExpandEnumMethodsReturningBoolean()
    {
        var compilation = CreateCompilation(
            """
            namespace Foo {
                public enum Status
                {
                    Pending,
                    Approved,
                    Rejected,
                }

                public static class EnumExtensions
                {
                    public static bool IsApproved(this Status value)
                    {
                        return value == Status.Approved;
                    }
                }

                public record Entity
                {
                    public int Id { get; set; }
                    public Status Status { get; set; }

                    [Expressive]
                    public bool IsStatusApproved => Status.IsApproved();
                }
            }
            """);
        var result = RunExpressiveGenerator(compilation);

        Assert.AreEqual(0, result.Diagnostics.Length);
        Assert.AreEqual(1, result.GeneratedTrees.Length);

        return Verifier.Verify(result.GeneratedTrees[0].ToString());
    }

    [TestMethod]
    public Task ExpressiveEnumMethod_IsCalledDirectlyInsteadOfExpanded()
    {
        var compilation = CreateCompilation(
            """
            namespace Foo {
                public enum Status
                {
                    Pending,
                    Approved,
                    Rejected,
                }

                public static class EnumExtensions
                {
                    [Expressive]
                    public static bool IsApproved(this Status value) => value == Status.Approved;
                }

                public record Entity
                {
                    public int Id { get; set; }
                    public Status Status { get; set; }

                    [Expressive]
                    public bool IsStatusApproved => Status.IsApproved();
                }
            }
            """);
        var result = RunExpressiveGenerator(compilation);

        Assert.AreEqual(0, result.Diagnostics.Length);

        var caller = result.GeneratedTrees.Single(t => t.FilePath.Contains("IsStatusApproved"));
        return Verifier.Verify(caller.ToString());
    }

    [TestMethod]
    public Task ExpandEnumMethodsReturningInteger()
    {
        var compilation = CreateCompilation(
            """
            namespace Foo {
                public enum Priority
                {
                    Low,
                    Medium,
                    High,
                }

                public static class EnumExtensions
                {
                    public static int GetSortOrder(this Priority value)
                    {
                        return (int)value;
                    }
                }

                public record Entity
                {
                    public int Id { get; set; }
                    public Priority Priority { get; set; }

                    [Expressive]
                    public int PrioritySortOrder => Priority.GetSortOrder();
                }
            }
            """);
        var result = RunExpressiveGenerator(compilation);

        Assert.AreEqual(0, result.Diagnostics.Length);
        Assert.AreEqual(1, result.GeneratedTrees.Length);

        return Verifier.Verify(result.GeneratedTrees[0].ToString());
    }

    [TestMethod]
    public Task ExpandEnumMethodsWithParameter()
    {
        var compilation = CreateCompilation(
            """
            namespace Foo {
                public enum Status
                {
                    Pending,
                    Approved,
                    Rejected,
                }

                public static class EnumExtensions
                {
                    public static string GetDisplayNameWithPrefix(this Status value, string prefix)
                    {
                        return prefix + value.ToString();
                    }
                }

                public record Entity
                {
                    public int Id { get; set; }
                    public Status Status { get; set; }

                    [Expressive]
                    public string StatusWithPrefix => Status.GetDisplayNameWithPrefix("Status: ");
                }
            }
            """);
        var result = RunExpressiveGenerator(compilation);

        Assert.AreEqual(0, result.Diagnostics.Length);
        Assert.AreEqual(1, result.GeneratedTrees.Length);

        return Verifier.Verify(result.GeneratedTrees[0].ToString());
    }

    [TestMethod]
    public Task EnumRelationalComparison()
    {
        var compilation = CreateCompilation(
            """
            namespace Foo {
                public enum Bucket { Low, Mid, High }

                public record Entity
                {
                    public Bucket Value { get; set; }

                    [Expressive]
                    public string Tier =>
                        Value <= Bucket.Low ? "low" :
                        Value <= Bucket.Mid ? "mid" :
                        "high";
                }
            }
            """);
        var result = RunExpressiveGenerator(compilation);

        Assert.AreEqual(0, result.Diagnostics.Length);
        Assert.AreEqual(1, result.GeneratedTrees.Length);

        return Verifier.Verify(result.GeneratedTrees[0].ToString());
    }

    [TestMethod]
    public Task EnumRelationalComparisonWithNullableEnum()
    {
        var compilation = CreateCompilation(
            """
            namespace Foo {
                public enum Bucket { Low, Mid, High }

                public record Entity
                {
                    public Bucket? Value { get; set; }

                    [Expressive]
                    public bool IsLowOrMid => Value <= Bucket.Mid;
                }
            }
            """);
        var result = RunExpressiveGenerator(compilation);

        Assert.AreEqual(0, result.Diagnostics.Length);
        Assert.AreEqual(1, result.GeneratedTrees.Length);

        return Verifier.Verify(result.GeneratedTrees[0].ToString());
    }

    [TestMethod]
    public Task EnumRelationalPattern()
    {
        var compilation = CreateCompilation(
            """
            namespace Foo {
                public enum Bucket { Low, Mid, High }

                public record Entity
                {
                    public Bucket Value { get; set; }

                    [Expressive]
                    public bool IsLowOrMid => Value is <= Bucket.Mid;
                }
            }
            """);
        var result = RunExpressiveGenerator(compilation);

        Assert.AreEqual(0, result.Diagnostics.Length);
        Assert.AreEqual(1, result.GeneratedTrees.Length);

        return Verifier.Verify(result.GeneratedTrees[0].ToString());
    }

    [TestMethod]
    public Task ExpandToStringOnNullableEnum()
    {
        var compilation = CreateCompilation(
            """
            namespace Foo {
                public enum Trend { Increase, Decrease, NoChange }

                public record Entity
                {
                    public Trend? Trend { get; init; }

                    [Expressive]
                    public string TrendLabel => Trend.ToString() ?? string.Empty;
                }
            }
            """);
        var result = RunExpressiveGenerator(compilation);

        Assert.AreEqual(0, result.Diagnostics.Length);
        Assert.AreEqual(1, result.GeneratedTrees.Length);

        return Verifier.Verify(result.GeneratedTrees[0].ToString());
    }

    [TestMethod]
    public Task ExpandExtensionMethodOnNullableEnum()
    {
        var compilation = CreateCompilation(
            """
            namespace Foo {
                public enum Trend { Increase, Decrease, NoChange }

                public static class TrendExtensions
                {
                    public static string Describe(this Trend? value) =>
                        value.HasValue ? value.Value.ToString() : "n/a";
                }

                public record Entity
                {
                    public Trend? Trend { get; init; }

                    [Expressive]
                    public string TrendLabel => Trend.Describe();
                }
            }
            """);
        var result = RunExpressiveGenerator(compilation);

        Assert.AreEqual(0, result.Diagnostics.Length);
        Assert.AreEqual(1, result.GeneratedTrees.Length);

        return Verifier.Verify(result.GeneratedTrees[0].ToString());
    }

    [TestMethod]
    public Task EnumToEnumSwitchMapping()
    {
        var compilation = CreateCompilation(
            """
            namespace Foo {
                public enum ActualStatus { New, InProgress, Archived }
                public enum GeneralStatus { Defined, PartiallyProcessed, Annulled }

                public record Entity
                {
                    public ActualStatus Status { get; set; }

                    [Expressive]
                    public GeneralStatus General => Status switch
                    {
                        ActualStatus.New => GeneralStatus.Defined,
                        ActualStatus.InProgress => GeneralStatus.PartiallyProcessed,
                        ActualStatus.Archived => GeneralStatus.Annulled,
                        _ => throw new System.NotImplementedException()
                    };
                }
            }
            """);
        var result = RunExpressiveGenerator(compilation);

        Assert.AreEqual(0, result.Diagnostics.Length);
        Assert.AreEqual(1, result.GeneratedTrees.Length);

        return Verifier.Verify(result.GeneratedTrees[0].ToString());
    }

    [TestMethod]
    public Task KeywordNamedEnumMembers()
    {
        var compilation = CreateCompilation(
            """
            namespace Foo {
                public enum Kind { @class, @default }

                public static class KindExtensions
                {
                    public static string Describe(this Kind value) => value.ToString();
                }

                public record Entity
                {
                    public Kind Value { get; set; }

                    [Expressive]
                    public bool IsClass => Value == Kind.@class;

                    [Expressive]
                    public string Description => Value.Describe();
                }
            }
            """);
        var result = RunExpressiveGenerator(compilation);

        Assert.AreEqual(0, result.Diagnostics.Length);
        Assert.AreEqual(2, result.GeneratedTrees.Length);

        return Verifier.Verify(string.Join("\n", result.GeneratedTrees.Select(t => t.ToString())));
    }

    [TestMethod]
    public Task PrivateConstFields()
    {
        var compilation = CreateCompilation(
            """
            namespace Foo {
                public enum Level { Negative = -1, Zero, Positive }

                public record Entity
                {
                    private const Level Floor = Level.Negative;
                    private const long Threshold = 10;
                    private const string Label = "a\"b";

                    public Level Value { get; set; }
                    public long Amount { get; set; }
                    public string Name { get; set; }

                    [Expressive]
                    public bool Matches => Value == Floor && Amount > Threshold && Name == Label;
                }
            }
            """);
        var result = RunExpressiveGenerator(compilation);

        Assert.AreEqual(0, result.Diagnostics.Length);
        Assert.AreEqual(1, result.GeneratedTrees.Length);

        return Verifier.Verify(result.GeneratedTrees[0].ToString());
    }
}
