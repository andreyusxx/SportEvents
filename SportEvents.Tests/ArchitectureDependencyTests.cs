using System.Reflection;
using SportEvents.Core.Domain;
using Xunit;

namespace SportEvents.Tests;

/// <summary>
/// Архітектурні тести для перевірки правила односпрямованих залежностей між шарами SportEvents.
/// </summary>
public sealed class ArchitectureDependencyTests
{
    /// <summary>
    /// Перевіряє, що бібліотека ядра SportEvents.Core не має посилань на консольний застосунок SportEvents.App.
    /// </summary>
    [Fact]
    public void CoreAssemblyDoesNotReferenceAppAssembly()
    {
        Assembly coreAssembly = typeof(Registration).Assembly;
        IEnumerable<string> appLinks = coreAssembly.GetReferencedAssemblies()
            .Select(a => a.Name ?? string.Empty)
            .Where(name => name.Contains("SportEvents.App", StringComparison.OrdinalIgnoreCase));

        Assert.Empty(appLinks);
    }

    /// <summary>
    /// Перевіряє, що типи доменного шару (SportEvents.Core.Domain) не посилаються на типи інфраструктури чи сервісів.
    /// </summary>
    [Fact]
    public void DomainTypesDoNotDependOnInfrastructureOrServices()
    {
        Assembly coreAssembly = typeof(Registration).Assembly;
        IEnumerable<Type> domainTypes = coreAssembly.GetTypes()
            .Where(t => t.Namespace == "SportEvents.Core.Domain");

        foreach (Type domainType in domainTypes)
        {
            IEnumerable<Type> referencedTypes = GetReferencedMemberTypes(domainType);
            foreach (Type refType in referencedTypes)
            {
                string ns = refType.Namespace ?? string.Empty;
                Assert.False(
                    ns.StartsWith("SportEvents.Core.Infrastructure", StringComparison.Ordinal) ||
                    ns.StartsWith("SportEvents.Core.Services", StringComparison.Ordinal) ||
                    ns.StartsWith("System.IO", StringComparison.Ordinal),
                    $"Доменний тип {domainType.Name} порушує правило залежностей через тип {refType.FullName}.");
            }
        }
    }

    private static IEnumerable<Type> GetReferencedMemberTypes(Type type)
    {
        const BindingFlags flags = BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance | BindingFlags.Static | BindingFlags.DeclaredOnly;

        foreach (FieldInfo field in type.GetFields(flags))
        {
            yield return field.FieldType;
        }

        foreach (PropertyInfo prop in type.GetProperties(flags))
        {
            yield return prop.PropertyType;
        }

        foreach (ConstructorInfo ctor in type.GetConstructors(flags))
        {
            foreach (ParameterInfo param in ctor.GetParameters())
            {
                yield return param.ParameterType;
            }
        }

        foreach (MethodInfo method in type.GetMethods(flags))
        {
            yield return method.ReturnType;
            foreach (ParameterInfo param in method.GetParameters())
            {
                yield return param.ParameterType;
            }
        }
    }
}
