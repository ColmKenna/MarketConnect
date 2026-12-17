using System.Reflection;
using MarketConnect.Admin.Services.Users;

namespace MarketConnect.Admin.Tests.Infrastructure;

/// <summary>
///     Guards the extracted-library invariant behind every persistence port in
///     <c>MarketConnect.Admin.Services</c>: the library must never depend on the web host or
///     on <c>MarketConnect.Admin.Data</c>. A reference either way would silently reintroduce the host
///     coupling the ports exist to remove, defeating the whole extraction.
/// </summary>
public class AdminServicesDependencyDirectionTests
{
    private static readonly Assembly AdminServicesAssembly = typeof(IIdentityUserAdministrationStore).Assembly;

    [Fact]
    public void AdminServicesAssembly_DoesNotReferenceTheWebHostAssembly()
    {
        IEnumerable<string?> referencedAssemblyNames =
            AdminServicesAssembly.GetReferencedAssemblies().Select(a => a.Name);

        Assert.DoesNotContain("MarketConnect.Admin", referencedAssemblyNames);
    }

    [Fact]
    public void AdminServicesAssembly_DefinesNoTypeInTheHostDataNamespace()
    {
        var dataNamespaceTypes = AdminServicesAssembly.GetTypes()
            .Where(t => t.Namespace != null &&
                        t.Namespace.StartsWith("MarketConnect.Admin.Data", StringComparison.Ordinal))
            .ToList();

        Assert.Empty(dataNamespaceTypes);
    }
}