using System.Reflection;
using NetArchTest.Rules;
using Xunit;

namespace ArchitectureTests;

/// <summary>
/// CLAUDE.md: "*.Domain projeleri hiçbir altyapı paketine referans vermez."
/// Yeni bir servis eklenince Domain assembly'si <see cref="DomainAssemblies"/> listesine eklenir.
/// </summary>
public class DomainLayerTests
{
    private static readonly string[] ForbiddenNamespaces =
    [
        "Microsoft.EntityFrameworkCore",
        "Microsoft.AspNetCore",
        "Microsoft.Extensions.DependencyInjection",
        "Npgsql",
        "StackExchange.Redis",
        "Confluent.Kafka",
        "MassTransit",
        "BuildingBlocks.Infrastructure",
    ];

    public static TheoryData<string> DomainAssemblies =>
    [
        "BuildingBlocks.Domain",
        "Restaurant.Domain",
        "Ordering.Domain",
    ];

    public static TheoryData<string> Services =>
    [
        "Restaurant",
        "Ordering",
    ];

    [Theory]
    [MemberData(nameof(DomainAssemblies))]
    public void Domain_types_do_not_depend_on_infrastructure(string assemblyName)
    {
        var result = Types.InAssembly(Assembly.Load(assemblyName))
            .ShouldNot()
            .HaveDependencyOnAny(ForbiddenNamespaces)
            .GetResult();

        Assert.True(
            result.IsSuccessful,
            $"{assemblyName} altyapıya bağımlı: {string.Join(", ", result.FailingTypeNames ?? [])}");
    }

    [Theory]
    [MemberData(nameof(DomainAssemblies))]
    public void Domain_assembly_does_not_reference_infrastructure_assemblies(string assemblyName)
    {
        // Tip seviyesindeki kontrol boş bir assembly'de her zaman geçer;
        // bu test derlenmiş assembly referanslarını da denetler.
        var referenced = Assembly.Load(assemblyName)
            .GetReferencedAssemblies()
            .Select(a => a.Name ?? string.Empty);

        var violations = referenced
            .Where(r => ForbiddenNamespaces.Any(f => r.StartsWith(f, StringComparison.Ordinal)))
            .ToList();

        Assert.Empty(violations);
    }

    [Theory]
    [MemberData(nameof(Services))]
    public void Contracts_do_not_depend_on_domain(string service)
    {
        // Contracts diğer servislere açılan yüzdür; iç modeli (Domain) sızdırmamalı.
        var result = Types.InAssembly(Assembly.Load($"{service}.Contracts"))
            .ShouldNot()
            .HaveDependencyOn($"{service}.Domain")
            .GetResult();

        Assert.True(result.IsSuccessful);
    }
}
