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
}
