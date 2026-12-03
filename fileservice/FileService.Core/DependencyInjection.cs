using FluentValidation;
using Microsoft.Extensions.DependencyInjection;

namespace FileService.Core;

public static class DependencyInjection
{
    public static IServiceCollection AddCore(this IServiceCollection services)
    {
        return services.AddValidatorsFromAssembly(typeof(DependencyInjection).Assembly);
    }
}
