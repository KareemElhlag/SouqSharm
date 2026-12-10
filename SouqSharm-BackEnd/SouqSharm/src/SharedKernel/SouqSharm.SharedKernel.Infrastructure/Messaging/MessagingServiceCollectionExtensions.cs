using System.Reflection;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using SouqSharm.SharedKernel.Abstractions;
using SouqSharm.SharedKernel.Messaging;

namespace SouqSharm.SharedKernel.Infrastructure.Messaging;

public static class MessagingServiceCollectionExtensions
{
    private static readonly Type[] HandlerDefinitions =
        [typeof(ICommandHandler<>), typeof(ICommandHandler<,>), typeof(IQueryHandler<,>), typeof(IDomainEventHandler<>)];

    /// <summary>
    /// Registers every command, query and domain event handler in <paramref name="assembly"/> (scoped),
    /// each wrapped in its logging decorator.
    /// Call once per module from IModule.AddServices with the module's Application assembly.
    /// A command or query with two handlers is a startup error; a domain event may have several handlers,
    /// and they run in implementation-name order so dispatch is deterministic.
    /// </summary>
    public static IServiceCollection AddHandlersFromAssembly(this IServiceCollection services, Assembly assembly)
    {
        ArgumentNullException.ThrowIfNull(services);
        ArgumentNullException.ThrowIfNull(assembly);

        var handlers = assembly.GetTypes()
            .Where(type => type is { IsClass: true, IsAbstract: false, IsGenericTypeDefinition: false })
            .SelectMany(type => type.GetInterfaces()
                .Where(i => i.IsGenericType && HandlerDefinitions.Contains(i.GetGenericTypeDefinition()))
                .Select(handlerInterface => (Implementation: type, Interface: handlerInterface)))
            .OrderBy(handler => handler.Interface.FullName, StringComparer.Ordinal)
            .ThenBy(handler => handler.Implementation.FullName, StringComparer.Ordinal);

        foreach (var (implementation, handlerInterface) in handlers)
        {
            var isDomainEventHandler = handlerInterface.GetGenericTypeDefinition() == typeof(IDomainEventHandler<>);
            if (!isDomainEventHandler && services.Any(d => d.ServiceType == handlerInterface))
            {
                throw new InvalidOperationException(
                    $"'{handlerInterface.GetGenericArguments()[0].Name}' already has a handler; '{implementation.Name}' would be a second one.");
            }

            var decorator = DecoratorFor(handlerInterface);
            services.TryAddScoped(implementation);
            services.AddScoped(handlerInterface, sp =>
                ActivatorUtilities.CreateInstance(sp, decorator, sp.GetRequiredService(implementation)));
        }

        return services;
    }

    private static Type DecoratorFor(Type handlerInterface)
    {
        var definition = handlerInterface.GetGenericTypeDefinition();
        var arguments = handlerInterface.GetGenericArguments();

        if (definition == typeof(IDomainEventHandler<>))
        {
            return typeof(LoggingDomainEventHandler<>).MakeGenericType(arguments);
        }

        if (definition == typeof(ICommandHandler<>))
        {
            return typeof(LoggingCommandHandler<>).MakeGenericType(arguments);
        }

        return definition == typeof(ICommandHandler<,>)
            ? typeof(LoggingCommandHandler<,>).MakeGenericType(arguments)
            : typeof(LoggingQueryHandler<,>).MakeGenericType(arguments);
    }
}
