using System.Collections.Immutable;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using ExpressiveSharp.CodeFixers;
using ExpressiveSharp.Generator.Tests.Infrastructure;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.Diagnostics;
using Microsoft.CodeAnalysis.Text;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace ExpressiveSharp.Generator.Tests.ExpressiveGenerator;

[TestClass]
public class MissingExpressiveDiagnosticTests : GeneratorTestBase
{
    [TestMethod]
    public async Task MethodCall_ToSourceMethodWithExpressionBody_WarnsEXP0025()
    {
        var diagnostics = await RunAnalyzerAsync(
            """
            namespace Foo {
                class C {
                    public static int Transform(int x) => x * x;

                    [Expressive]
                    public int Computed => Transform(42);
                }
            }
            """);

        Assert.IsTrue(diagnostics.Any(d => d.Id == "EXP0025"),
            "Expected EXP0025 for method call to source method without [Expressive]");
    }

    [TestMethod]
    public async Task PropertyAccess_ToSourcePropertyWithExpressionBody_WarnsEXP0025()
    {
        var diagnostics = await RunAnalyzerAsync(
            """
            namespace Foo {
                class C {
                    public int Raw { get; set; }
                    public int Doubled => Raw * 2;

                    [Expressive]
                    public int Result => Doubled + 1;
                }
            }
            """);

        Assert.IsTrue(diagnostics.Any(d => d.Id == "EXP0025"),
            "Expected EXP0025 for property access to source property without [Expressive]");
    }

    [TestMethod]
    public async Task PropertyAccess_ToSourcePropertyWithBlockGetter_WarnsEXP0025()
    {
        var diagnostics = await RunAnalyzerAsync(
            """
            namespace Foo {
                class C {
                    public int Raw { get; set; }
                    public int Doubled { get { return Raw * 2; } }

                    [Expressive]
                    public int Result => Doubled + 1;
                }
            }
            """);

        Assert.IsTrue(diagnostics.Any(d => d.Id == "EXP0025"),
            "Expected EXP0025 for property access to source property with block getter without [Expressive]");
    }

    [TestMethod]
    public async Task MethodCall_ToBlockBodyMethod_WarnsEXP0025()
    {
        var diagnostics = await RunAnalyzerAsync(
            """
            namespace Foo {
                class C {
                    public static int Compute(int x) { return x * x; }

                    [Expressive]
                    public int Result => Compute(5);
                }
            }
            """);

        Assert.IsTrue(diagnostics.Any(d => d.Id == "EXP0025"),
            "Expected EXP0025 for method call to block-body method without [Expressive]");
    }

    [TestMethod]
    public async Task ExtensionMethod_OnNonEnumReceiver_WarnsEXP0025()
    {
        var diagnostics = await RunAnalyzerAsync(
            """
            namespace Foo {
                public static class StringExtensions {
                    public static string Shout(this string value) => value.ToUpper() + "!";
                }

                class C {
                    public string Name { get; set; } = "";

                    [Expressive]
                    public string Loud => Name.Shout();
                }
            }
            """);

        Assert.IsTrue(diagnostics.Any(d => d.Id == "EXP0025"),
            "Expected EXP0025 for non-enum extension method without [Expressive]");
    }

    [TestMethod]
    public async Task PropertyWithoutExpressive_ReferencedInExpressive_WarnsEXP0025()
    {
        var diagnostics = await RunAnalyzerAsync(
            """
            namespace Foo {
                class Order {
                    public double Price { get; set; }
                    public int Quantity { get; set; }
                    public double Total => Price * Quantity;

                    [Expressive]
                    public string? Label => Total >= 0 ? "Positive" : "Negative";
                }
            }
            """);

        Assert.IsTrue(diagnostics.Any(d => d.Id == "EXP0025"),
            "Expected EXP0025 for property without [Expressive] referenced in [Expressive] member");
    }

    [TestMethod]
    public async Task EXP0025_HasAdditionalLocation_PointingToDeclaration()
    {
        var diagnostics = await RunAnalyzerAsync(
            """
            namespace Foo {
                class C {
                    public static int Transform(int x) => x * x;

                    [Expressive]
                    public int Computed => Transform(42);
                }
            }
            """);

        var diag = diagnostics.First(d => d.Id == "EXP0025");
        Assert.AreEqual(1, diag.AdditionalLocations.Count,
            "EXP0025 should include the declaration as an additional location");
    }

    [TestMethod]
    public async Task MethodCall_ToMethodWithExpressive_NoWarning()
    {
        var diagnostics = await RunAnalyzerAsync(
            """
            namespace Foo {
                class C {
                    [Expressive]
                    public static int Transform(int x) => x * x;

                    [Expressive]
                    public int Computed => Transform(42);
                }
            }
            """);

        Assert.IsFalse(diagnostics.Any(d => d.Id == "EXP0025"),
            "Should not warn when referenced method already has [Expressive]");
    }

    [TestMethod]
    public async Task PropertyAccess_ToAutoProperty_NoWarning()
    {
        var diagnostics = await RunAnalyzerAsync(
            """
            namespace Foo {
                class C {
                    public int Bar { get; set; }

                    [Expressive]
                    public int Foo => Bar;
                }
            }
            """);

        Assert.IsFalse(diagnostics.Any(d => d.Id == "EXP0025"),
            "Should not warn for auto-property access");
    }

    [TestMethod]
    public async Task MethodCall_ToBclMethod_NoWarning()
    {
        var diagnostics = await RunAnalyzerAsync(
            """
            namespace Foo {
                class C {
                    public string Name { get; set; }

                    [Expressive]
                    public string Upper => Name.ToUpper();
                }
            }
            """);

        Assert.IsFalse(diagnostics.Any(d => d.Id == "EXP0025"),
            "Should not warn for BCL method call");
    }

    [TestMethod]
    public async Task PropertyAccess_ToExpressiveProperty_NoWarning()
    {
        var diagnostics = await RunAnalyzerAsync(
            """
            namespace Foo {
                class C {
                    public int Raw { get; set; }

                    [Expressive]
                    public int Doubled => Raw * 2;

                    [Expressive]
                    public int Result => Doubled + 1;
                }
            }
            """);

        Assert.IsFalse(diagnostics.Any(d => d.Id == "EXP0025"),
            "Should not warn when referenced property already has [Expressive]");
    }

    [TestMethod]
    public async Task ExtensionMethod_OnEnumReceiver_NoWarning()
    {
        var diagnostics = await RunAnalyzerAsync(
            """
            namespace Foo {
                public enum OrderStatus { Pending, Approved, Rejected }

                public static class OrderStatusExtensions {
                    public static string GetDescription(this OrderStatus value) => value switch {
                        OrderStatus.Pending => "Awaiting processing",
                        OrderStatus.Approved => "Order approved",
                        _ => value.ToString(),
                    };
                }

                class Order {
                    public OrderStatus Status { get; set; }

                    [Expressive]
                    public string StatusDescription => Status.GetDescription();
                }
            }
            """);

        Assert.IsFalse(diagnostics.Any(d => d.Id == "EXP0025"),
            "Should not warn for enum extension method — generator expands these via TryEmitEnumMethodExpansion");

        var expansion = diagnostics.Single(d => d.Id == "EXP0033");
        Assert.AreEqual(DiagnosticSeverity.Info, expansion.Severity);
        Assert.AreEqual(1, expansion.AdditionalLocations.Count);
    }

    private const string EnumMethodSource =
        """
        namespace Foo {
            public enum OrderStatus { Pending, Approved, Rejected }

            public static class OrderStatusExtensions {
                ATTRIBUTE
                public static bool IsOpen(this OrderStatus status) => status != OrderStatus.Rejected;
            }

            class Order {
                public OrderStatus Status { get; set; }

                [Expressive]
                public bool IsOpen => Status.IsOpen();

                [Expressive]
                public string StatusName => Status.ToString();
            }
        }
        """;

    [TestMethod]
    public async Task EnumMethod_MarkedExpressive_NoEXP0033()
    {
        var diagnostics = await RunAnalyzerAsync(EnumMethodSource.Replace("ATTRIBUTE", "[Expressive]"));

        Assert.IsFalse(diagnostics.Any(d => d.Id is "EXP0033" or "EXP0025"));
    }

    [TestMethod]
    public async Task EnumMethod_MarkedNotExpressive_NoEXP0033()
    {
        var diagnostics = await RunAnalyzerAsync(EnumMethodSource.Replace("ATTRIBUTE", "[NotExpressive]"));

        Assert.IsFalse(diagnostics.Any(d => d.Id is "EXP0033" or "EXP0025"));
    }

    [TestMethod]
    public async Task EnumMethod_Unmarked_ReportsEXP0033OnlyForSourceMethods()
    {
        var diagnostics = await RunAnalyzerAsync(EnumMethodSource.Replace("ATTRIBUTE", ""));

        var expansion = diagnostics.Single(d => d.Id == "EXP0033");
        StringAssert.Contains(expansion.GetMessage(), "IsOpen");
    }

    [TestMethod]
    public async Task ExpressiveQueryable_Select_WithNonExpressiveExtensionMethod_WarnsEXP0025()
    {
        var diagnostics = await RunAnalyzerAsync(
            """
            using ExpressiveSharp;

            namespace TestNs {
                class Todo {
                    public string Name { get; set; } = "";
                }
                class TodoItem {
                    public string Name { get; set; } = "";
                }

                static class TodoExtensions {
                    public static TodoItem AsTodoItem(this Todo t)
                        => new TodoItem { Name = t.Name };
                }

                class C {
                    void Run(IExpressiveQueryable<Todo> source) {
                        source.Select(t => t.AsTodoItem());
                    }
                }
            }
            """);

        Assert.IsTrue(diagnostics.Any(d => d.Id == "EXP0025"),
            "Expected EXP0025 for non-[Expressive] extension method in IExpressiveQueryable Select lambda");
    }

    [TestMethod]
    public async Task ExpressiveQueryable_Where_WithNonExpressiveInstanceMethod_WarnsEXP0025()
    {
        var diagnostics = await RunAnalyzerAsync(
            """
            using ExpressiveSharp;

            namespace TestNs {
                class Todo {
                    public string Name { get; set; } = "";
                    public bool IsImportant() => Name.Length > 10;
                }

                class C {
                    void Run(IExpressiveQueryable<Todo> source) {
                        source.Where(t => t.IsImportant());
                    }
                }
            }
            """);

        Assert.IsTrue(diagnostics.Any(d => d.Id == "EXP0025"),
            "Expected EXP0025 for non-[Expressive] instance method in IExpressiveQueryable Where lambda");
    }

    [TestMethod]
    public async Task ExpressiveQueryable_Select_WithNonExpressiveProperty_WarnsEXP0025()
    {
        var diagnostics = await RunAnalyzerAsync(
            """
            using ExpressiveSharp;

            namespace TestNs {
                class Todo {
                    public string FirstName { get; set; } = "";
                    public string LastName { get; set; } = "";
                    public string FullName => FirstName + " " + LastName;
                }

                class C {
                    void Run(IExpressiveQueryable<Todo> source) {
                        source.Select(t => t.FullName);
                    }
                }
            }
            """);

        Assert.IsTrue(diagnostics.Any(d => d.Id == "EXP0025"),
            "Expected EXP0025 for non-[Expressive] property in IExpressiveQueryable Select lambda");
    }

    [TestMethod]
    public async Task ExpressiveQueryable_MethodGroup_WithNonExpressiveMethod_WarnsEXP0025()
    {
        var diagnostics = await RunAnalyzerAsync(
            """
            using ExpressiveSharp;

            namespace TestNs {
                class Todo {
                    public string Name { get; set; } = "";
                }
                class TodoItem {
                    public string Name { get; set; } = "";
                }

                static class TodoExtensions {
                    public static TodoItem AsTodoItem(this Todo t)
                        => new TodoItem { Name = t.Name };
                }

                class C {
                    static TodoItem Convert(Todo t) => new TodoItem { Name = t.Name };

                    void Run(IExpressiveQueryable<Todo> source) {
                        source.Select(Convert);
                    }
                }
            }
            """);

        Assert.IsTrue(diagnostics.Any(d => d.Id == "EXP0025"),
            "Expected EXP0025 for non-[Expressive] method group in IExpressiveQueryable Select");
    }

    [TestMethod]
    public async Task ExpressiveQueryable_WithExpressiveMethod_NoWarning()
    {
        var diagnostics = await RunAnalyzerAsync(
            """
            using ExpressiveSharp;

            namespace TestNs {
                class Todo {
                    public string Name { get; set; } = "";
                }
                class TodoItem {
                    public string Name { get; set; } = "";
                }

                static class TodoExtensions {
                    [Expressive]
                    public static TodoItem AsTodoItem(this Todo t)
                        => new TodoItem { Name = t.Name };
                }

                class C {
                    void Run(IExpressiveQueryable<Todo> source) {
                        source.Select(t => t.AsTodoItem());
                    }
                }
            }
            """);

        Assert.IsFalse(diagnostics.Any(d => d.Id == "EXP0025"),
            "Should not warn when referenced method already has [Expressive] in LINQ lambda");
    }

    [TestMethod]
    public async Task ExpressiveQueryable_WithBclMethod_NoWarning()
    {
        var diagnostics = await RunAnalyzerAsync(
            """
            using ExpressiveSharp;

            namespace TestNs {
                class Todo {
                    public string Name { get; set; } = "";
                }

                class C {
                    void Run(IExpressiveQueryable<Todo> source) {
                        source.Select(t => t.Name.ToUpper());
                    }
                }
            }
            """);

        Assert.IsFalse(diagnostics.Any(d => d.Id == "EXP0025"),
            "Should not warn for BCL method call in IExpressiveQueryable LINQ lambda");
    }

    [TestMethod]
    public async Task ExpressiveQueryable_WithAutoProperty_NoWarning()
    {
        var diagnostics = await RunAnalyzerAsync(
            """
            using ExpressiveSharp;

            namespace TestNs {
                class Todo {
                    public string Name { get; set; } = "";
                }

                class C {
                    void Run(IExpressiveQueryable<Todo> source) {
                        source.Select(t => t.Name);
                    }
                }
            }
            """);

        Assert.IsFalse(diagnostics.Any(d => d.Id == "EXP0025"),
            "Should not warn for auto-property access in IExpressiveQueryable LINQ lambda");
    }

    [TestMethod]
    public async Task ExpressiveQueryable_WithEnumExtensionMethod_NoWarning()
    {
        var diagnostics = await RunAnalyzerAsync(
            """
            using ExpressiveSharp;

            namespace TestNs {
                enum Priority { Low, Medium, High }

                static class PriorityExtensions {
                    public static string Label(this Priority p) => p switch {
                        Priority.Low => "Low",
                        Priority.Medium => "Medium",
                        _ => "High",
                    };
                }

                class Todo {
                    public Priority Priority { get; set; }
                }

                class C {
                    void Run(IExpressiveQueryable<Todo> source) {
                        source.Select(t => t.Priority.Label());
                    }
                }
            }
            """);

        Assert.IsFalse(diagnostics.Any(d => d.Id == "EXP0025"),
            "Should not warn for enum extension method in IExpressiveQueryable LINQ lambda");
        Assert.IsTrue(diagnostics.Any(d => d.Id == "EXP0033"),
            "Expected EXP0033 for an unmarked enum extension method in an IExpressiveQueryable LINQ lambda");
    }

    // When a stub on the same type registers an expression for a member via
    // [ExpressiveProperty("X")] or [ExpressiveFor(nameof(X))], the referenced member
    // is effectively expressive — EXP0025 must not fire on it.

    [TestMethod]
    public async Task PropertyAccess_ToExpressivePropertySynthesizedTarget_DoesNotWarn()
    {
        var diagnostics = await RunAnalyzerAsync(
            """
            using ExpressiveSharp.Mapping;
            namespace Foo {
                partial class C {
                    public int Value { get; set; }

                    [ExpressiveProperty("Doubled")]
                    int DoubledExpression => Value * 2;

                    [Expressive]
                    public int Quadrupled => Doubled * 2;
                }
            }
            """);

        Assert.IsFalse(diagnostics.Any(d => d.Id == "EXP0025"),
            "Should not warn for a reference to an [ExpressiveProperty]-synthesized target");
    }

    [TestMethod]
    public async Task PropertyAccess_ToSameTypeExpressiveForTarget_DoesNotWarn()
    {
        var diagnostics = await RunAnalyzerAsync(
            """
            using ExpressiveSharp.Mapping;
            namespace Foo {
                class C {
                    public int Value { get; set; }
                    public int Doubled { get; set; }

                    [ExpressiveFor(nameof(Doubled))]
                    int DoubledExpression => Value * 2;

                    [Expressive]
                    public int Quadrupled => Doubled * 2;
                }
            }
            """);

        Assert.IsFalse(diagnostics.Any(d => d.Id == "EXP0025"),
            "Should not warn for a reference to an [ExpressiveFor]-mapped same-type target");
    }

    private async Task<ImmutableArray<Diagnostic>> RunAnalyzerAsync(string source)
    {
        var parseOptions = CSharpParseOptions.Default.WithLanguageVersion(LanguageVersion.Latest);
        var compilation = CSharpCompilation.Create(
            "TestCompilation",
            new[]
            {
                CSharpSyntaxTree.ParseText(
                    """
                    global using System;
                    global using System.Collections.Generic;
                    global using System.Linq;
                    global using ExpressiveSharp;
                    """, parseOptions, "GlobalUsings.cs"),
                CSharpSyntaxTree.ParseText(source, parseOptions, "TestFile.cs"),
            },
            GetDefaultReferences(),
            new CSharpCompilationOptions(OutputKind.DynamicallyLinkedLibrary));

        var analyzer = new MissingExpressiveAnalyzer();
        var compilationWithAnalyzers = compilation.WithAnalyzers(
            ImmutableArray.Create<DiagnosticAnalyzer>(analyzer));

        var diagnostics = await compilationWithAnalyzers.GetAnalyzerDiagnosticsAsync(CancellationToken.None);
        return diagnostics;
    }
}
