using System.Reflection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using We.Validation;

namespace Microsoft.Extensions.DependencyInjection;

/// <summary>Registers We.Validation validators in an <see cref="IServiceCollection"/>.</summary>
public static class WeValidationServiceCollectionExtensions
{
    /// <summary>Registers every non-abstract <see cref="Validator{T}"/> in <paramref name="assemblies"/> as a scoped <see cref="IValidator{T}"/>.</summary>
    /// <param name="services">The service collection.</param>
    /// <param name="assemblies">The assemblies to scan.</param>
    /// <returns>The service collection.</returns>
    public static IServiceCollection AddWeValidation(this IServiceCollection services, params Assembly[] assemblies) =>
        services.AddWeValidation(ServiceLifetime.Scoped, assemblies);

    /// <summary>Registers every non-abstract <see cref="Validator{T}"/> in <paramref name="assemblies"/> as <see cref="IValidator{T}"/> with the given lifetime.</summary>
    /// <param name="services">The service collection.</param>
    /// <param name="lifetime">The service lifetime.</param>
    /// <param name="assemblies">The assemblies to scan.</param>
    /// <returns>The service collection.</returns>
    /// <exception cref="ArgumentException">No assembly was given.</exception>
    public static IServiceCollection AddWeValidation(this IServiceCollection services, ServiceLifetime lifetime, params Assembly[] assemblies)
    {
        ArgumentNullException.ThrowIfNull(services);
        ArgumentNullException.ThrowIfNull(assemblies);
        if (assemblies.Length == 0) throw new ArgumentException("Pass at least one assembly to scan.", nameof(assemblies));

        foreach (var type in assemblies.SelectMany(GetTypes))
        {
            if (type.IsAbstract || type.IsInterface || type.IsGenericTypeDefinition) continue;
            for (var baseType = type.BaseType; baseType is not null; baseType = baseType.BaseType)
            {
                if (!baseType.IsGenericType || baseType.GetGenericTypeDefinition() != typeof(Validator<>)) continue;
                var serviceType = typeof(IValidator<>).MakeGenericType(baseType.GetGenericArguments());
                services.TryAddEnumerable(ServiceDescriptor.Describe(serviceType, type, lifetime));
                break;
            }
        }
        return services;
    }

    /// <summary>Registers every validator in the assembly that contains <typeparamref name="T"/>.</summary>
    /// <typeparam name="T">Any type in the assembly to scan.</typeparam>
    /// <param name="services">The service collection.</param>
    /// <param name="lifetime">The service lifetime; scoped by default.</param>
    /// <returns>The service collection.</returns>
    public static IServiceCollection AddValidatorsFromAssemblyContaining<T>(this IServiceCollection services, ServiceLifetime lifetime = ServiceLifetime.Scoped) =>
        services.AddWeValidation(lifetime, typeof(T).Assembly);

    private static IEnumerable<Type> GetTypes(Assembly assembly)
    {
        try
        {
            return assembly.GetTypes();
        }
        catch (ReflectionTypeLoadException ex)
        {
            return ex.Types.OfType<Type>();
        }
    }
}
