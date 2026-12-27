using System.Reflection;
using BoardgameTracker.Application.Groups;

namespace BoardgameTracker.Application.Tests.Architecture;

public sealed class GroupModuleBoundaryTests {
    [Fact(DisplayName = "General group contracts do not expose game specific types")]
    public void GeneralGroupContractsDoNotExposeGameSpecificTypes() {
        var types = typeof(EditGroupCommand).Assembly.GetExportedTypes()
            .Where(type => type.Namespace == "BoardgameTracker.Application.Groups"
                || type.Namespace?.StartsWith("BoardgameTracker.Application.Groups.", StringComparison.Ordinal) == true)
            .ToArray();
        Assert.Contains(typeof(CreateGroupUseCase), types);
        Assert.Contains(typeof(EditGroupUseCase), types);
        Assert.Contains(typeof(GroupsQuery), types);
        foreach (var type in types) {
            AssertNeutral(type.BaseType);
            foreach (var property in type.GetProperties())
                AssertNeutral(property.PropertyType);
            foreach (var method in type.GetMethods(BindingFlags.Public | BindingFlags.Instance | BindingFlags.Static | BindingFlags.DeclaredOnly)) {
                AssertNeutral(method.ReturnType);
                foreach (var parameter in method.GetParameters())
                    AssertNeutral(parameter.ParameterType);
            }
            foreach (var constructor in type.GetConstructors())
                foreach (var parameter in constructor.GetParameters())
                    AssertNeutral(parameter.ParameterType);
        }
    }

    private static void AssertNeutral(Type? type) {
        if (type is null)
            return;
        Assert.False(type.Namespace?.StartsWith("BoardgameTracker.Core.Games.", StringComparison.Ordinal) == true, type.FullName);
        Assert.False(type.Namespace?.StartsWith("BoardgameTracker.Application.Games.", StringComparison.Ordinal) == true, type.FullName);
        if (type.HasElementType)
            AssertNeutral(type.GetElementType());
        foreach (var argument in type.GenericTypeArguments)
            AssertNeutral(argument);
    }
}
