using MediatR;
using NUnit.Framework;
using Shouldly;
using Tasko.Application.Common.Security;

namespace Tasko.Application.UnitTests.Architecture;

/// <summary>Sprint 2.3: handler'lar başka handler'ı enjekte etmez; paylaşılan servis veya ISender kullanır.</summary>
public class HandlerDependencyTests
{
    [Test]
    public void NoTypeInjectsARequestHandler()
    {
        var offenders = typeof(RoleSets).Assembly.GetTypes()
            .Where(type => type is { IsClass: true, IsAbstract: false })
            .SelectMany(type => type.GetConstructors()
                .SelectMany(constructor => constructor.GetParameters())
                .Where(parameter => parameter.ParameterType.IsGenericType
                    && (parameter.ParameterType.GetGenericTypeDefinition() == typeof(IRequestHandler<,>)
                        || parameter.ParameterType.GetGenericTypeDefinition() == typeof(IRequestHandler<>)))
                .Select(parameter => $"{type.Name}({parameter.ParameterType.Name})"))
            .ToList();

        offenders.ShouldBeEmpty();
    }
}
