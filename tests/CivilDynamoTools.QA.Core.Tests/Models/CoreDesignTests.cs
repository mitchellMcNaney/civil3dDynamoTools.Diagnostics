using System.Reflection;
using CivilDynamoTools.QA.Core.Lines;

namespace CivilDynamoTools.QA.Core.Tests.Models;

/// <summary>Properties of the whole library rather than of one type.</summary>
public class CoreDesignTests
{
    private static readonly Assembly Core = typeof(DimensionedLine).Assembly;

    [Fact]
    public void The_core_depends_only_on_dotnet() =>
        Assert.All(Core.GetReferencedAssemblies(), reference => Assert.StartsWith("System", reference.Name));

    [Fact]
    public void Public_types_cannot_be_changed_after_creation()
    {
        const BindingFlags all = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;
        var types = Core.GetExportedTypes().Where(type => type is { IsClass: true } or { IsValueType: true, IsEnum: false });

        Assert.All(types, type =>
        {
            Assert.All(type.GetFields(all), field => Assert.True(field.IsInitOnly, $"{type.Name}.{field.Name}"));
            Assert.All(type.GetProperties(all), property => Assert.False(property.CanWrite, $"{type.Name}.{property.Name}"));
            Assert.All(type.GetProperties(all), property => Assert.False(
                property.PropertyType.IsArray || property.PropertyType.Name.StartsWith("List", StringComparison.Ordinal),
                $"{type.Name}.{property.Name}"));
        });
    }
}
