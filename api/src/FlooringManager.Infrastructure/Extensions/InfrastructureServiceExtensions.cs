using FlooringManager.Application.Auth;
using FlooringManager.Application.Common;
using FlooringManager.Application.Companies;
using FlooringManager.Application.Customers;
using FlooringManager.Application.Estimates;
using FlooringManager.Application.Invoices;
using FlooringManager.Application.Jobs;
using FlooringManager.Application.Photos;
using FlooringManager.Application.Properties;
using FlooringManager.Application.Scheduling;
using FlooringManager.Infrastructure.Auth;
using FlooringManager.Infrastructure.Common;
using FlooringManager.Infrastructure.Companies;
using FlooringManager.Infrastructure.Customers;
using FlooringManager.Infrastructure.Estimates;
using FlooringManager.Infrastructure.Invoices;
using FlooringManager.Infrastructure.Jobs;
using FlooringManager.Infrastructure.Persistence;
using FlooringManager.Infrastructure.Photos;
using FlooringManager.Infrastructure.Properties;
using FlooringManager.Infrastructure.Scheduling;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace FlooringManager.Infrastructure.Extensions;

public static class InfrastructureServiceExtensions
{
    public static IServiceCollection AddInfrastructureServices(this IServiceCollection services)
    {
        services.AddHttpContextAccessor();
        services.AddScoped<ICurrentUserService, CurrentUserService>();

        services.AddSingleton(TimeProvider.System);
        services.AddScoped<ICompanySequenceAllocator, CompanySequenceAllocator>();
        services.AddScoped<ICompanyTimeZoneProvider, CompanyTimeZoneProvider>();
        services.AddScoped<ICustomerService, CustomerService>();
        services.AddScoped<IPropertyService, PropertyService>();
        services.AddScoped<IEstimateService, EstimateService>();
        services.AddScoped<IEstimateAcceptanceService, EstimateAcceptanceService>();
        services.AddScoped<IJobService, JobService>();
        services.AddScoped<IJobNoteService, JobNoteService>();
        services.AddScoped<IJobPhotoService, JobPhotoService>();
        services.AddScoped<IScheduleService, ScheduleService>();
        services.AddScoped<IInvoiceService, InvoiceService>();
        services.AddScoped<EstimateRoomSynchronizer>();

        return services;
    }
    /// <summary>
    /// Job photo storage (ADR-010). Without Supabase:Storage settings the API still
    /// starts; photo endpoints answer 503 until it is configured.
    /// </summary>
    public static IServiceCollection AddSupabasePhotoStorage(
        this IServiceCollection services, IConfiguration configuration)
    {
        services.Configure<SupabaseStorageOptions>(configuration.GetSection(SupabaseStorageOptions.SectionName));
        services.AddHttpClient<IPhotoStorage, SupabasePhotoStorage>(c => c.Timeout = TimeSpan.FromSeconds(30));
        services.AddHostedService<PendingPhotoSweeper>();
        return services;
    }

    public static IServiceCollection AddSupabaseDatabase(
        this IServiceCollection services, IConfiguration configuration)
    {
        services.AddDbContext<ApplicationDbContext>((sp, options) =>
        {
            var cfg = sp.GetRequiredService<IConfiguration>();
            var conn = cfg.GetConnectionString("SupabaseDb")
                ?? throw new InvalidOperationException("Missing 'ConnectionStrings:SupabaseDb'.");
            options.UseNpgsql(conn);
        });
        return services;
    }
}