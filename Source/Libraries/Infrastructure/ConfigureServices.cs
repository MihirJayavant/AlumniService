using Core;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace Infrastructure;

public static class ConfigureServices
{
    extension(IServiceCollection services)
    {
        public IServiceCollection AddInfrastructureServices(ISettingService setting)
        {
            services.AddDbContext<ApplicationContext>(options =>
               options.UseNpgsql(setting.DatabaseSetting.Connection, b => b.MigrationsAssembly("Alumni.Api")));

            services.AddScoped<IApplicationContext>(provider => provider.GetRequiredService<ApplicationContext>());
            services.AddScoped<IMemberDbContext>(provider => provider.GetRequiredService<IApplicationContext>());
            services.AddScoped<IStaffDbContext>(provider => provider.GetRequiredService<IApplicationContext>());
            services.AddScoped<IAuthDbContext>(provider => provider.GetRequiredService<IApplicationContext>());

            services.AddIdentityCore<AuthUser>(options =>
            {
                options.User.RequireUniqueEmail = true;
                options.Password.RequiredLength = 8;
            }).AddRoles<AuthRole>().AddEntityFrameworkStores<ApplicationContext>();

            services.TryAddSingleton(TimeProvider.System);
            services.AddHealthChecks().AddCheck<DatabaseHealthCheck>("Postgres");

            services.AddScoped<CreateAuthUserHandler>();
            services.AddScoped<IHandler<CreateAuthUser, AuthUserCreated>>(provider => provider.GetRequiredService<CreateAuthUserHandler>());
            services.AddScoped<IStaffBootstrapTransaction, StaffBootstrapTransaction>();
            services.AddScoped<BootstrapStaffAdminHandler>();
            services.AddScoped<GetMembersHandler>();
            services.AddScoped<GetMemberHandler>();
            services.AddScoped<AddMemberHandler>();
            services.AddScoped<GetStaffMembersHandler>();
            services.AddScoped<GetStaffMemberHandler>();
            services.AddScoped<AddStaffMemberHandler>();
            services.AddScoped<DeleteStaffMemberHandler>();
            services.AddScoped<GetCompanyHandler>();
            services.AddScoped<AddCompanyHandler>();
            services.AddScoped<GetExamHandler>();
            services.AddScoped<AddExamHandler>();
            services.AddScoped<GetFurtherStudyHandler>();
            services.AddScoped<AddFurtherStudyHandler>();

            return services;
        }
    }
}
