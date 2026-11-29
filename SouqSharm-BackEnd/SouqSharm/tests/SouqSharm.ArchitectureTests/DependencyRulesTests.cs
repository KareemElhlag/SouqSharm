using System.Reflection;
using SouqSharm.Api.Shared.Errors;
using SouqSharm.SharedKernel.Infrastructure.Persistence;
using SouqSharm.SharedKernel.Results;
using SouqSharm.SharedServices.Contracts.Providers;

namespace SouqSharm.ArchitectureTests;

/// <summary>
/// Enforces docs/ArchitectureDesigns/01-system-overview.md: which project may depend on which.
/// A failing test here means a piece of code is in the wrong project.
/// </summary>
public sealed class DependencyRulesTests
{
    private static readonly Assembly SharedKernel = typeof(Result).Assembly;
    private static readonly Assembly SharedKernelInfrastructure = typeof(AuditableInterceptor).Assembly;
    private static readonly Assembly SharedServicesContracts = typeof(IProvider).Assembly;
    private static readonly Assembly ApiShared = typeof(ErrorResponseFactory).Assembly;

    private const string EfCore = "Microsoft.EntityFrameworkCore";
    private const string AspNetCore = "Microsoft.AspNetCore";
    private const string FluentValidation = "FluentValidation";
    private const string Npgsql = "Npgsql";

    public static TheoryData<string, string> ForbiddenDependencies() => new()
    {
        // SharedKernel: pure — BCL only, no other SouqSharm project.
        { SharedKernel.GetName().Name!, EfCore },
        { SharedKernel.GetName().Name!, Npgsql },
        { SharedKernel.GetName().Name!, AspNetCore },
        { SharedKernel.GetName().Name!, FluentValidation },
        { SharedKernel.GetName().Name!, "Microsoft.Extensions" },
        { SharedKernel.GetName().Name!, "SouqSharm.SharedKernel.Infrastructure" },
        { SharedKernel.GetName().Name!, "SouqSharm.SharedServices" },
        { SharedKernel.GetName().Name!, "SouqSharm.Api" },

        // SharedKernel.Infrastructure: EF Core yes, HTTP no.
        { SharedKernelInfrastructure.GetName().Name!, AspNetCore },
        { SharedKernelInfrastructure.GetName().Name!, FluentValidation },
        { SharedKernelInfrastructure.GetName().Name!, "SouqSharm.Api" },
        { SharedKernelInfrastructure.GetName().Name!, "SouqSharm.SharedServices" },

        // SharedServices.Contracts: contracts only.
        { SharedServicesContracts.GetName().Name!, EfCore },
        { SharedServicesContracts.GetName().Name!, Npgsql },
        { SharedServicesContracts.GetName().Name!, AspNetCore },
        { SharedServicesContracts.GetName().Name!, FluentValidation },
        { SharedServicesContracts.GetName().Name!, "SouqSharm.Api" },
        { SharedServicesContracts.GetName().Name!, "SouqSharm.SharedKernel.Infrastructure" },

        // Api.Shared: HTTP building blocks, no persistence, never the host.
        { ApiShared.GetName().Name!, EfCore },
        { ApiShared.GetName().Name!, Npgsql },
        { ApiShared.GetName().Name!, "SouqSharm.SharedKernel.Infrastructure" },
        { ApiShared.GetName().Name!, "SouqSharm.Api.dll" },
    };

    [Theory]
    [MemberData(nameof(ForbiddenDependencies))]
    public void Project_DoesNotDependOn(string project, string forbiddenPrefix)
    {
        var assembly = AllProjects().Single(a => a.GetName().Name == project);

        var violations = assembly.GetReferencedAssemblies()
            .Select(reference => reference.Name ?? string.Empty)
            .Where(name => forbiddenPrefix.EndsWith(".dll", StringComparison.Ordinal)
                ? name == forbiddenPrefix[..^4]
                : name.StartsWith(forbiddenPrefix, StringComparison.Ordinal));

        Assert.Empty(violations);
    }

    [Fact]
    public void EveryType_LivesInItsProjectNamespace()
    {
        var violations = AllProjects()
            .SelectMany(assembly => assembly.GetTypes()
                .Where(type => type.Namespace is not null
                    && !type.Name.StartsWith('<')
                    && !type.Namespace.StartsWith(assembly.GetName().Name!, StringComparison.Ordinal)
                    && !IsCompilerGenerated(type))
                .Select(type => $"{assembly.GetName().Name}: {type.FullName}"));

        Assert.Empty(violations);
    }

    [Fact]
    public void SharedKernelErrors_AreImmutableRecords()
    {
        Assert.True(typeof(Error).GetProperties().All(p => p.SetMethod is null || p.SetMethod.IsPrivate
            || p.SetMethod.ReturnParameter.GetRequiredCustomModifiers().Any(m => m.Name == "IsExternalInit")));
    }

    private static Assembly[] AllProjects() =>
        [SharedKernel, SharedKernelInfrastructure, SharedServicesContracts, ApiShared, typeof(Program).Assembly];

    private static bool IsCompilerGenerated(Type type) =>
        type.GetCustomAttributes(typeof(System.Runtime.CompilerServices.CompilerGeneratedAttribute), false).Length > 0
        || type.Namespace!.StartsWith("Microsoft.", StringComparison.Ordinal)
        || type.Namespace.StartsWith("System.", StringComparison.Ordinal);
}
