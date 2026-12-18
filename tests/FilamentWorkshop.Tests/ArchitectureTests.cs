using System.Reflection;
using FilamentWorkshop.Core;
using NetArchTest.Rules;

namespace FilamentWorkshop.Tests;

public class ArchitectureTests
{
    private static readonly Assembly Core = typeof(InstanceClock).Assembly;
    private static readonly Assembly Web = typeof(Program).Assembly;

    [Fact]
    public void Core_references_nothing_but_the_base_class_library()
    {
        var references = Core.GetReferencedAssemblies().Select(reference => reference.Name!);

        Assert.All(references, name => Assert.StartsWith("System.", name));
    }

    [Fact]
    public void Pages_and_components_do_not_reach_into_Infrastructure()
    {
        var result = Types.InAssembly(Web)
            .That().ResideInNamespaceStartingWith("FilamentWorkshop.Web.Components")
            .ShouldNot().HaveDependencyOn("FilamentWorkshop.Infrastructure")
            .GetResult();

        Assert.True(
            result.IsSuccessful,
            "These components use Infrastructure: " + string.Join(", ", result.FailingTypeNames ?? []));
    }

    [Fact]
    public void Web_knows_Infrastructure_only_where_it_registers_and_starts_the_instance()
    {
        string[] registration = ["Program", "FilamentWorkshop.Web.InstanceServices", "FilamentWorkshop.Web.InstanceConfiguration"];

        var result = Types.InAssembly(Web)
            .ShouldNot().HaveDependencyOn("FilamentWorkshop.Infrastructure")
            .GetResult();

        // Nested types the compiler makes for lambdas and async methods belong to the type they sit in.
        var outside = (result.FailingTypeNames ?? [])
            .Where(name => !registration.Any(allowed => name == allowed || name.StartsWith(allowed + "/") || name.StartsWith(allowed + "+")));
        Assert.Empty(outside);
    }
}
