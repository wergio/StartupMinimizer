using System.Reflection;
using System.Runtime.Versioning;

namespace StartupMinimizer.Core.Tests;

/// <summary>
/// The core must stay independent of Windows. It is the structural rule the whole project
/// rests on: only that way does the decision logic stay verifiable through the seam alone,
/// with a stand-in and without opening real windows.
/// </summary>
/// <remarks>
/// The non Windows-specific target framework already closes the main route, the one through
/// the desktop assemblies. These tests cover the two routes that stay open: a package
/// dependency and a P/Invoke declaration, both of which would compile on <c>net10.0</c>
/// without a single warning.
/// </remarks>
public class CoreIsolationTests
{
    private static readonly Assembly Core = typeof(ProgramIdentity).Assembly;

    [Fact]
    public void CoreTargetsAPlatformNeutralFramework()
    {
        var targetFramework = Core.GetCustomAttribute<TargetFrameworkAttribute>()?.FrameworkName;

        Assert.NotNull(targetFramework);
        Assert.DoesNotContain("Windows", targetFramework, StringComparison.OrdinalIgnoreCase);
    }

    /// <summary>
    /// The core depends on nothing beyond the shared framework. It is a stricter criterion
    /// than a list of forbidden assemblies, and it needs no maintenance: any package, Windows
    /// specific or not, fails the test and forces a conversation about the dependency instead
    /// of letting it in silently.
    /// </summary>
    [Fact]
    public void CoreDependsOnNothingBeyondTheSharedFramework()
    {
        var sharedFramework = Path.GetDirectoryName(typeof(object).Assembly.Location);

        var outsiders = Core.GetReferencedAssemblies()
            .Where(reference => !ResolvesInside(sharedFramework, reference))
            .Select(reference => reference.FullName)
            .Order()
            .ToArray();

        Assert.Equal([], outsiders);
    }

    [Fact]
    public void CoreDeclaresNoNativeImport()
    {
        const BindingFlags everyMethod = BindingFlags.Public | BindingFlags.NonPublic
            | BindingFlags.Static | BindingFlags.Instance | BindingFlags.DeclaredOnly;

        var nativeImports = Core.GetTypes()
            .SelectMany(type => type.GetMethods(everyMethod))
            .Where(method => method.Attributes.HasFlag(MethodAttributes.PinvokeImpl))
            .Select(method => $"{method.DeclaringType?.FullName}.{method.Name}")
            .Order()
            .ToArray();

        Assert.Equal([], nativeImports);
    }

    private static bool ResolvesInside(string? directory, AssemblyName reference)
    {
        if (directory is null)
        {
            return false;
        }

        try
        {
            var location = Assembly.Load(reference).Location;
            return Path.GetDirectoryName(location)?.Equals(directory, StringComparison.OrdinalIgnoreCase) == true;
        }
        catch (Exception exception)
            when (exception is FileNotFoundException or FileLoadException or BadImageFormatException)
        {
            return false;
        }
    }
}
