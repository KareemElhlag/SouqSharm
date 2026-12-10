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
    /// each wrapped in the handler pipeline: Logging(Validation(Transaction(handler))). Validation runs the
    /// message's <see cref="IMessageValidator{TMessage}"/> registrations (none means pass-through) before
    /// any transaction opens. A command that implements <see cref="ITransactionalCommand"/>
    /// additionally gets the Transaction behavior inside the logging decorator, on the module's own unit of
    /// work: the single <see cref="IUnitOfWork"/>-derived interface declared in the same assembly
    /// (e.g. <c>IStoresUnitOfWork</c>), resolved from DI so it is the module's DbContext.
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
            .ThenBy(handler => handler.Implementation.FullName, StringComparer.Ordinal)
            .ToList();

        // Resolved lazily on first use: assemblies without a transactional command need no unit of work.
        Type? unitOfWorkType = null;

        foreach (var (implementation, handlerInterface) in handlers)
        {
            var definition = handlerInterface.GetGenericTypeDefinition();
            var isDomainEventHandler = definition == typeof(IDomainEventHandler<>);
            if (!isDomainEventHandler && services.Any(d => d.ServiceType == handlerInterface))
            {
                throw new InvalidOperationException(
                    $"'{handlerInterface.GetGenericArguments()[0].Name}' already has a handler; '{implementation.Name}' would be a second one.");
            }

            var commandType = handlerInterface.GetGenericArguments()[0];
            var isTransactional = definition != typeof(IQueryHandler<,>)
                && !isDomainEventHandler
                && typeof(ITransactionalCommand).IsAssignableFrom(commandType);
            if (isTransactional)
            {
                unitOfWorkType ??= UnitOfWorkTypeOf(assembly, commandType);
            }

            var loggingDecorator = DecoratorFor(handlerInterface);
            var validationDecorator = isDomainEventHandler ? null : ValidationDecoratorFor(handlerInterface);
            var transactionDecorator = isTransactional ? TransactionDecoratorFor(handlerInterface) : null;
            var capturedUnitOfWorkType = unitOfWorkType;

            services.TryAddScoped(implementation);
            services.AddScoped(handlerInterface, sp =>
            {
                object handler = sp.GetRequiredService(implementation);
                if (transactionDecorator is not null)
                {
                    handler = ActivatorUtilities.CreateInstance(
                        sp,
                        transactionDecorator,
                        handler,
                        sp.GetRequiredService(capturedUnitOfWorkType!));
                }

                if (validationDecorator is not null)
                {
                    handler = ActivatorUtilities.CreateInstance(sp, validationDecorator, handler);
                }

                return ActivatorUtilities.CreateInstance(sp, loggingDecorator, handler);
            });
        }

        return services;
    }

    /// <summary>
    /// The module's unit-of-work interface: the one interface in the Application assembly that derives from
    /// <see cref="IUnitOfWork"/>. Anything else is a startup error, never a silent missing transaction.
    /// </summary>
    private static Type UnitOfWorkTypeOf(Assembly assembly, Type commandType)
    {
        var candidates = assembly.GetTypes()
            .Where(type => type is { IsInterface: true }
                && type != typeof(IUnitOfWork)
                && typeof(IUnitOfWork).IsAssignableFrom(type))
            .ToList();

        return candidates.Count == 1
            ? candidates[0]
            : throw new InvalidOperationException(
                $"'{commandType.Name}' is transactional, but assembly '{assembly.GetName().Name}' declares " +
                $"{candidates.Count} IUnitOfWork-derived interfaces; exactly one module unit of work is required.");
    }

    private static Type TransactionDecoratorFor(Type handlerInterface)
    {
        var arguments = handlerInterface.GetGenericArguments();
        return handlerInterface.GetGenericTypeDefinition() == typeof(ICommandHandler<>)
            ? typeof(TransactionCommandHandler<>).MakeGenericType(arguments)
            : typeof(TransactionCommandHandler<,>).MakeGenericType(arguments);
    }

    private static Type ValidationDecoratorFor(Type handlerInterface)
    {
        var arguments = handlerInterface.GetGenericArguments();
        return handlerInterface.GetGenericTypeDefinition() switch
        {
            var d when d == typeof(ICommandHandler<>) =>
                typeof(ValidationCommandHandler<>).MakeGenericType(arguments),
            var d when d == typeof(ICommandHandler<,>) =>
                typeof(ValidationCommandHandler<,>).MakeGenericType(arguments),
            _ => typeof(ValidationQueryHandler<,>).MakeGenericType(arguments),
        };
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
