using System.Reflection;
using NetArchTest.Rules;

namespace Claims.Architecture.Tests;

/// <summary>
/// Enforces the Controller → Service → Repository layering from ADR 0013.
/// These run from phase 0 so every later phase is checked as it is written.
/// </summary>
public class LayeringTests
{
    private static readonly Assembly ApiAssembly = typeof(Program).Assembly;
    private static readonly Assembly ApplicationAssembly = typeof(Claims.Application.DependencyInjection).Assembly;
    private static readonly Assembly DomainAssembly = typeof(Claims.Domain.AssemblyMarker).Assembly;
    private static readonly Assembly ModelsAssembly = typeof(Claims.Models.AssemblyMarker).Assembly;
    private static readonly Assembly WorkerAssembly = typeof(Claims.Worker.OutboxDispatcher).Assembly;

    private const string EfCore = "Microsoft.EntityFrameworkCore";
    private const string Npgsql = "Npgsql";
    private const string Infrastructure = "Claims.Infrastructure";
    private const string Models = "Claims.Models";
    private const string RepositoryInterfaces = "Claims.Application.Interfaces";

    [Fact]
    public void Controllers_never_talk_to_the_database()
    {
        var result = Types.InAssembly(ApiAssembly)
            .That().ResideInNamespaceStartingWith("Claims.Api.Controllers")
            .ShouldNot().HaveDependencyOnAny(EfCore, Npgsql, Infrastructure, RepositoryInterfaces)
            .GetResult();

        AssertSuccessful(result, "Controllers must only call Application services (no DbContext, EF Core, repositories or Infrastructure)");
    }

    [Fact]
    public void Controllers_never_expose_db_entities()
    {
        var result = Types.InAssembly(ApiAssembly)
            .That().ResideInNamespaceStartingWith("Claims.Api.Controllers")
            .ShouldNot().HaveDependencyOn(Models)
            .GetResult();

        AssertSuccessful(result, "Controllers must use DTOs, never Claims.Models entities");
    }

    [Fact]
    public void Only_the_composition_root_references_infrastructure()
    {
        // Program.cs (top-level statements) lives in the global namespace and is excluded by the filter.
        var result = Types.InAssembly(ApiAssembly)
            .That().ResideInNamespaceStartingWith("Claims.Api")
            .ShouldNot().HaveDependencyOnAny(Infrastructure, EfCore, Npgsql)
            .GetResult();

        AssertSuccessful(result, "Only Program.cs may reference Claims.Infrastructure");
    }

    [Fact]
    public void Application_does_not_depend_on_ef_core_or_infrastructure()
    {
        var result = Types.InAssembly(ApplicationAssembly)
            .ShouldNot().HaveDependencyOnAny(EfCore, Npgsql, Infrastructure, "Microsoft.AspNetCore")
            .GetResult();

        AssertSuccessful(result, "Claims.Application must depend only on Domain, Models and its own interfaces");
    }

    [Fact]
    public void Domain_depends_only_on_models()
    {
        var result = Types.InAssembly(DomainAssembly)
            .ShouldNot().HaveDependencyOnAny(EfCore, Npgsql, Infrastructure, "Claims.Application", "Claims.Api", "Microsoft.AspNetCore")
            .GetResult();

        AssertSuccessful(result, "Claims.Domain must contain pure rules over Claims.Models");
    }

    [Fact]
    public void Models_project_has_no_dependencies()
    {
        // Entities are the code-first source of truth and must stay free of EF Core / attributes / other projects.
        var allowed = new[] { "System", "netstandard", "Microsoft.CSharp" };
        var offending = ModelsAssembly.GetReferencedAssemblies()
            .Where(a => !allowed.Any(p => a.Name!.Equals(p, StringComparison.Ordinal) || a.Name.StartsWith(p + ".", StringComparison.Ordinal)))
            .Select(a => a.Name)
            .ToList();

        Assert.True(offending.Count == 0, $"Claims.Models must not reference: {string.Join(", ", offending)}");
    }

    [Fact]
    public void Service_interfaces_expose_dtos_not_entities()
    {
        var serviceInterfaces = ApplicationAssembly.GetTypes()
            .Where(t => t.IsInterface && t.Namespace?.StartsWith("Claims.Application.Services", StringComparison.Ordinal) == true);

        var violations = (
            from iface in serviceInterfaces
            from method in iface.GetMethods()
            let types = method.GetParameters().Select(p => p.ParameterType).Append(method.ReturnType)
            from type in types.SelectMany(Flatten)
            where type.Assembly == ModelsAssembly
            select $"{iface.Name}.{method.Name} uses {type.Name}").Distinct().ToList();

        Assert.True(violations.Count == 0, "Service interfaces must use DTOs only:\n" + string.Join("\n", violations));
    }

    [Fact]
    public void Worker_does_not_use_ef_core_directly()
    {
        var result = Types.InAssembly(WorkerAssembly)
            .That().ResideInNamespaceStartingWith("Claims.Worker")
            .ShouldNot().HaveDependencyOnAny(EfCore, Npgsql)
            .GetResult();

        AssertSuccessful(result, "The worker must go through Application handlers/services");
    }

    private static IEnumerable<Type> Flatten(Type type)
    {
        yield return type;
        if (type.HasElementType)
        {
            foreach (var t in Flatten(type.GetElementType()!)) yield return t;
        }
        if (type.IsGenericType)
        {
            foreach (var arg in type.GetGenericArguments())
                foreach (var t in Flatten(arg)) yield return t;
        }
    }

    private static void AssertSuccessful(TestResult result, string rule)
    {
        var failing = result.FailingTypeNames ?? [];
        Assert.True(result.IsSuccessful, $"{rule}. Violations:\n{string.Join("\n", failing)}");
    }
}
