using System.Reflection;
using System.Runtime.Loader;
using Spydersoft.HomeLens.Plugins;

namespace Spydersoft.HomeLens.Host.Plugins;

internal sealed class PluginLoadContext(string assemblyPath) : AssemblyLoadContext(assemblyPath)
{
    private readonly AssemblyDependencyResolver _resolver = new(assemblyPath);

    protected override Assembly? Load(AssemblyName assemblyName)
    {
        // Types that cross the boundary must be the host's own, so these always come from the default context.
        if (assemblyName.Name == typeof(IHomeLensPlugin).Assembly.GetName().Name ||
            assemblyName.Name?.StartsWith("Microsoft.Extensions.", StringComparison.Ordinal) == true)
        {
            return null;
        }

        var path = _resolver.ResolveAssemblyToPath(assemblyName);
        return path is null ? null : LoadFromAssemblyPath(path);
    }

    protected override IntPtr LoadUnmanagedDll(string unmanagedDllName)
    {
        var path = _resolver.ResolveUnmanagedDllToPath(unmanagedDllName);
        return path is null ? IntPtr.Zero : LoadUnmanagedDllFromPath(path);
    }
}
