using System.Reflection;
using NetArchTest.Rules;

namespace Claims.Architecture.Tests;

/// <summary>
/// Enforces Controller → Service → Repository layering (ADR 0013) inside the single Claims.Api project, where
/// layers are namespaces rather than projects, so the compiler no longer keeps them apart and these tests do.
/// </summary>
public class LayeringTests
{
    private static readonly Assembly ApiAssembly = typeof(Program).Assembly;
    private static readonly Assembly ModelsAssembly = typeof(Claims.Models.AssemblyMarker).Assembly;
    private static readonly Assembly WorkerAssembly = typeof(Claims.Worker.OutboxDispatcher).Assembly;

    private const string EfCore = "Microsoft.EntityFrameworkCore";
    private const string Npgsql = "Npgsql";
    private const string AspNetCore = "Microsoft.AspNetCore";
    private const string Models = "Claims.Models";

    // Layers (namespaces of Claims.Api)
    private const string Controllers = "Claims.Api.Controllers";
    private const string Http = "Claims.Api.Http";
    private const string Auth = "Claims.Api.Auth";
    private const string OpenApi = "Claims.Api.OpenApi";
    private const string Application = "Claims.Api.Application";
    private const string Ports = "Claims.Api.Application.Interfaces";
    private const string Services = "Claims.Api.Application.Services";
    private const string Domain = "Claims.Api.Domain";
    private const string Infrastructure = "Claims.Api.Infrastructure";

    private static readonly string[] HttpLayer = [Controllers, Http, Auth, OpenApi];

    [Fact]
    public void Controllers_never_talk_to_the_database()
    {
        var result = Types.InAssembly(ApiAssembly)
            .That().ResideInNamespaceStartingWith(Controllers)
            .ShouldNot().HaveDependencyOnAny(EfCore, Npgsql, Infrastructure, Ports)
            .GetResult();

        AssertSuccessful(result, "Controllers must only call Application services (no DbContext, EF Core, repositories or Infrastructure)");
    }

    [Fact]
    public void Controllers_never_expose_db_entities()
    {
        var result = Types.InAssembly(ApiAssembly)
            .That().ResideInNamespaceStartingWith(Controllers)
            .ShouldNot().HaveDependencyOnAny(Models, Domain)
            .GetResult();

        AssertSuccessful(result, "Controllers must use DTOs, never Claims.Models entities or domain types");
    }

    [Fact]
    public void Only_the_composition_root_references_infrastructure()
    {
        // Program.cs (top-level statements) lives in the global namespace and is not matched here.
        var result = Types.InAssembly(ApiAssembly)
            .That().ResideInNamespaceStartingWith(Controllers).Or().ResideInNamespaceStartingWith(Http)
            .Or().ResideInNamespaceStartingWith(Auth).Or().ResideInNamespaceStartingWith(OpenApi)
            .ShouldNot().HaveDependencyOnAny(Infrastructure, EfCore, Npgsql)
            .GetResult();

        AssertSuccessful(result, "Only Program.cs may reference Infrastructure");
    }

    [Fact]
    public void Application_does_not_depend_on_ef_core_http_or_infrastructure()
    {
        var result = Types.InAssembly(ApiAssembly)
            .That().ResideInNamespaceStartingWith(Application)
            .ShouldNot().HaveDependencyOnAny([EfCore, Npgsql, AspNetCore, Infrastructure, .. HttpLayer])
            .GetResult();

        AssertSuccessful(result, "Application must depend only on Domain, Models and its own ports");
    }

    [Fact]
    public void Domain_depends_only_on_models()
    {
        var result = Types.InAssembly(ApiAssembly)
            .That().ResideInNamespaceStartingWith(Domain)
            .ShouldNot().HaveDependencyOnAny([EfCore, Npgsql, AspNetCore, Application, Infrastructure, .. HttpLayer])
            .GetResult();

        AssertSuccessful(result, "Domain must contain pure rules over Claims.Models");
    }

    [Fact]
    public void Infrastructure_does_not_reach_up_into_the_http_layer()
    {
        var result = Types.InAssembly(ApiAssembly)
            .That().ResideInNamespaceStartingWith(Infrastructure)
            .ShouldNot().HaveDependencyOnAny(HttpLayer)
            .GetResult();

        AssertSuccessful(result, "Infrastructure implements Application ports; it must not use controllers or HTTP helpers");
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
        var serviceInterfaces = ApiAssembly.GetTypes()
            .Where(t => t.IsInterface && t.Namespace?.StartsWith(Services, StringComparison.Ordinal) == true)
            .ToList();
        Assert.NotEmpty(serviceInterfaces);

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
            .ShouldNot().HaveDependencyOnAny(EfCore, Npgsql, Controllers)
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
