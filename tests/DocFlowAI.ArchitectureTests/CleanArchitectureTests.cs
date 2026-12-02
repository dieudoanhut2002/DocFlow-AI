using DocFlowAI.Application.Interfaces;
using DocFlowAI.Domain.Common;
using DocFlowAI.Infrastructure.Persistence;
using DocFlowAI.Shared.Common;
using FluentAssertions;

namespace DocFlowAI.ArchitectureTests;

public class CleanArchitectureTests
{
    [Fact]
    public void Domain_ShouldNotDependOnInfrastructureOrPresentation()
    {
        var domainAssembly = typeof(BaseEntity).Assembly;
        var referenced = domainAssembly.GetReferencedAssemblies().Select(a => a.Name!).ToList();

        referenced.Should().NotContain(n => n.Contains("EntityFrameworkCore"));
        referenced.Should().NotContain(n => n.Contains("AspNetCore"));
        referenced.Should().NotContain(n => n.Contains("AWSSDK"));
        referenced.Should().NotContain("DocFlowAI.Infrastructure");
        referenced.Should().NotContain("DocFlowAI.Application");
        referenced.Should().NotContain("DocFlowAI.Web");
    }

    [Fact]
    public void Application_ShouldNotDependOnInfrastructureOrAwsOrWeb()
    {
        var appAssembly = typeof(IDocumentService).Assembly;
        var referenced = appAssembly.GetReferencedAssemblies().Select(a => a.Name!).ToList();

        referenced.Should().NotContain("DocFlowAI.Infrastructure");
        referenced.Should().NotContain("DocFlowAI.Web");
        referenced.Should().NotContain(n => n.Contains("EntityFrameworkCore.SqlServer"));
        referenced.Should().NotContain(n => n.Contains("AWSSDK"));
    }

    [Fact]
    public void AllTenantEntities_ShouldHaveTenantIdProperty()
    {
        var domainAssembly = typeof(BaseEntity).Assembly;
        var tenantEntities = domainAssembly.GetTypes()
            .Where(t => typeof(ITenantEntity).IsAssignableFrom(t) && !t.IsAbstract && !t.IsInterface)
            .ToList();

        tenantEntities.Should().NotBeEmpty();
        foreach (var type in tenantEntities)
        {
            type.GetProperty(nameof(ITenantEntity.TenantId)).Should().NotBeNull($"{type.Name} must have TenantId");
        }
    }

    [Fact]
    public void SharedAssembly_ShouldHaveNoProjectDependencies()
    {
        var sharedAsm = typeof(Result).Assembly;
        var refs = sharedAsm.GetReferencedAssemblies().Select(a => a.Name!).ToList();
        refs.Should().NotContain(n => n.StartsWith("DocFlowAI."));
    }
}
