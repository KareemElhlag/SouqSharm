using System.Reflection;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using SouqSharm.SharedKernel.Messaging;

namespace SouqSharm.SharedKernel.Infrastructure.Messaging;

public static class MessagingServiceCollectionExtensions
{
    private static readonly Type[] HandlerDefinitions =
        [typeof(ICommandHandler<>), typeof(ICommandHandler<,>), typeof(IQueryHandler<,>)];

    /// <summary>
    /// Registers every command/query handler in <paramref name="assembly"/> (scoped), each wrapped in its logging decorator.
    /// Call once per module from IModule.AddServices with the module's Application assembly.
    /// A message with two handlers is a startup error.
    /// </summary>
    public static IServiceCollection AddHandlersFromAssembly(this IServiceCollection services, Assembly assembly)
    {
        ArgumentNullException.ThrowIfNull(services);
        ArgumentNullException.ThrowIfNull(assembly);

        var handlers = assembly.GetTypes()
            .Where(type => type is { IsClass: true, IsAbstract: false, IsGenericTypeDefinition: false })
            .SelectMany(type => type.GetInterfaces()
                .Where(i => i.IsGenericType && HandlerDefinitions.Contains(i.GetGenericTypeDefinition()))
                .Select(handlerInterface => (Implementation: type, Interface: handlerInterface)));

        foreach (var (implementation, handlerInterface) in handlers)
        {
            if (services.Any(d => d.ServiceType == handlerInterface))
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

        if (definition == typeof(ICommandHandler<>))
        {
            return typeof(LoggingCommandHandler<>).MakeGenericType(arguments);
        }

        return definition == typeof(ICommandHandler<,>)
            ? typeof(LoggingCommandHandler<,>).MakeGenericType(arguments)
            : typeof(LoggingQueryHandler<,>).MakeGenericType(arguments);
    }
}
