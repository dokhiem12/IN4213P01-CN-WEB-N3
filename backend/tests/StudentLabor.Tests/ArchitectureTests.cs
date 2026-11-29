using StudentLabor.Application.Features.Registrations;
using StudentLabor.Domain;
using Xunit;
namespace StudentLabor.Tests;

public sealed class ArchitectureTests
{
    [Fact]
    public void T33_InfrastructureDoesNotDependOnApiAndControllersReceiveApplicationServices()
    {
        var infrastructure = typeof(StudentLabor.Infrastructure.DependencyInjection).Assembly;
        Assert.DoesNotContain(infrastructure.GetReferencedAssemblies(), reference => reference.Name == "StudentLabor.WebAPI");
        foreach (var controller in typeof(Program).Assembly.GetTypes().Where(type => !type.IsAbstract &&
                     typeof(Microsoft.AspNetCore.Mvc.ControllerBase).IsAssignableFrom(type)))
            foreach (var parameter in controller.GetConstructors().SelectMany(constructor => constructor.GetParameters()))
                Assert.StartsWith("StudentLabor.Application", parameter.ParameterType.Namespace);
    }
    [Fact]
    public void T33_CoreHasNoInfrastructureDependencies()
    {
        var domain = typeof(LaborActivity).Assembly;
        var application = typeof(RegistrationService).Assembly;
        Assert.DoesNotContain(domain.GetReferencedAssemblies(), x => x.Name!.StartsWith("StudentLabor."));
        Assert.DoesNotContain(application.GetReferencedAssemblies(), x => x.Name!.StartsWith("StudentLabor.") && x.Name != domain.GetName().Name);
        foreach (var assembly in new[] {domain, application})
            Assert.DoesNotContain(assembly.GetReferencedAssemblies(), x => new[] {"Npgsql", "OpenAI", "Microsoft.EntityFrameworkCore"}.Any(prefix => x.Name!.StartsWith(prefix)));
    }
}
