using System.Text.Json;
using Application;
using Base.Contracts.DataAccess;
using Base.Contracts.Message;
using Base.Keycloak.Authentication;
using Base.Message.RabbitMQ;
using Contracts.Application;
using Contracts.DataAccess;
using Contracts.External;
using DataAccess;
using DataAccess.Context;
using DTO.DataAccess.Mappers;
using External.Brevo;
using External.RabbitMQ;
using External.RazorLight;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.HttpOverrides;
using Microsoft.AspNetCore.Mvc.Razor;
using Microsoft.EntityFrameworkCore;

namespace Web.Configuration;

public static class ServiceConfiguration
{
    public static void ConfigureApplicationServices(this WebApplicationBuilder builder)
    {
        builder.ConfigureApplicationLogging();
        builder.ConfigureGlitchTip();

        builder.Services
            .AddDataAccess()
            .AddEmailDelivery()
            .AddEmailQueue()
            .AddApplicationAuthentication()
            .AddApplicationMvc()
            .AddHealthChecks();

        builder.Services.ConfigureForwardedHeaders();
    }

    private static IServiceCollection AddDataAccess(this IServiceCollection services)
    {
        services.AddDbContext<AppDbContext>(options =>
        {
            options.UseNpgsql(Env.GetRequired("DATABASE_CONNECTION_STRING"),
                postgres => postgres.MigrationsHistoryTable("__EFMigrationsHistory", "notification"));
        });

        services.AddScoped<ClientEntityMapper>();
        services.AddScoped<NotificationTypeEntityMapper>();
        services.AddScoped<EmailSenderEntityMapper>();
        services.AddScoped<TemplateEntityMapper>();
        services.AddScoped<TemplateTranslationEntityMapper>();
        services.AddScoped<DeliveryEntityMapper>();

        services.AddScoped<IClientRepository, ClientRepository>();
        services.AddScoped<INotificationTypeRepository, NotificationTypeRepository>();
        services.AddScoped<IEmailSenderRepository, EmailSenderRepository>();
        services.AddScoped<ITemplateRepository, TemplateRepository>();
        services.AddScoped<ITemplateTranslationRepository, TemplateTranslationRepository>();
        services.AddScoped<IDeliveryRepository, DeliveryRepository>();
        services.AddScoped<IAppUow, AppUow>();
        services.AddScoped<IBaseUow>(provider => provider.GetRequiredService<IAppUow>());

        services.AddScoped<IEmailDispatchService, EmailDispatchService>();
        services.AddScoped<IManualEmailService, ManualEmailService>();
        services.AddSingleton<IEmailTemplateRenderer, RazorEmailTemplateRenderer>();

        return services;
    }

    private static IServiceCollection AddEmailDelivery(this IServiceCollection services)
    {
        services.Configure<BrevoEmailSenderOptions>(options =>
        {
            options.ApiKey = Env.GetRequired("BREVO_API_KEY");
            options.BaseUrl = Env.GetRequired("BREVO_BASE_URL");
        });

        services.AddHttpClient<BrevoEmailSender>();
        services.AddTransient<IEmailSender>(provider =>
            provider.GetRequiredService<BrevoEmailSender>());

        return services;
    }

    private static IServiceCollection AddEmailQueue(this IServiceCollection services)
    {
        services.Configure<HostOptions>(options =>
        {
            options.BackgroundServiceExceptionBehavior = BackgroundServiceExceptionBehavior.Ignore;
        });

        // Registers RabbitMqOptions + the shared connection manager. No publisher is wired: this
        // application has no publish permission on the broker and never publishes.
        services.AddRabbitMq(BuildRabbitMqOptions());
        services.AddSingleton(new EmailQueueOptions
        {
            QueueName = Env.GetRequired("RABBITMQ_QUEUE"),
            PrefetchCount = ParsePrefetchCount(Env.Get("RABBITMQ_PREFETCH"))
        });
        services.AddScoped<IEmailCommandProcessor, EmailCommandProcessor>();
        services.AddSingleton<DTO.External.RabbitMQ.Mappers.EmailCommandDtoMapper>();
        services.AddSingleton<EmailCommandReader>();
        services.AddRabbitMqConsumer<EmailEventConsumer>();

        return services;
    }

    private static IServiceCollection AddApplicationAuthentication(this IServiceCollection services)
    {
        var keycloakAuthority = Env.GetRequired("KEYCLOAK_AUTHORITY");

        var keycloakOptions = new KeycloakOptions
        {
            Authority = keycloakAuthority,
            ClientId = Env.GetRequired("KEYCLOAK_CLIENT_ID"),
            ClientSecret = Env.GetRequired("KEYCLOAK_CLIENT_SECRET"),
            RequireHttpsMetadata = keycloakAuthority.StartsWith("https://", StringComparison.OrdinalIgnoreCase),
            DisablePushedAuthorization = true,
            Scopes = ["openid", "profile", "email"],
            NameClaimType = "preferred_username",
            RoleClaimType = "roles",
            AccessDeniedPath = "/Account/AccessDenied",
            LoginPath = "/Account/Login",
            LogoutPath = "/Account/Logout"
        };

        services
            .AddKeycloakOidc(keycloakOptions)
            .AddKeycloakJwtBearer(keycloakOptions);

        services.AddAuthorization(options =>
        {
            options.FallbackPolicy = new AuthorizationPolicyBuilder()
                .RequireAuthenticatedUser()
                .Build();
        });

        return services;
    }

    private static IServiceCollection AddApplicationMvc(this IServiceCollection services)
    {
        services.AddControllersWithViews()
            .AddRazorOptions(options =>
            {
                options.ViewLocationFormats.Clear();
                options.ViewLocationFormats.Add("/MVC/Views/{1}/{0}.cshtml");
                options.ViewLocationFormats.Add("/MVC/Views/Shared/{0}.cshtml");
            });

        return services;
    }

    private static IServiceCollection ConfigureForwardedHeaders(this IServiceCollection services)
    {
        services.Configure<ForwardedHeadersOptions>(options =>
        {
            options.ForwardedHeaders = ForwardedHeaders.XForwardedFor
                                       | ForwardedHeaders.XForwardedHost
                                       | ForwardedHeaders.XForwardedProto;
            options.ForwardLimit = 1;
            options.KnownIPNetworks.Clear();
            options.KnownProxies.Clear();
        });

        return services;
    }

    private static ushort ParsePrefetchCount(string? value)
    {
        // Default to 10 in-flight deliveries; never leave prefetch unbounded (0).
        if (ushort.TryParse(value, out var prefetch) && prefetch > 0)
        {
            return prefetch;
        }

        return 10;
    }

    private static RabbitMqOptions BuildRabbitMqOptions()
    {
        var amqpUri = new Uri(Env.GetRequired("RABBITMQ_URI"));
        var userInfo = amqpUri.UserInfo.Split(':', 2);
        var virtualHost = amqpUri.AbsolutePath.Trim('/');
        var useTls = amqpUri.Scheme.Equals("amqps", StringComparison.OrdinalIgnoreCase);
        var defaultPort = useTls ? 5671 : 5672;

        return new RabbitMqOptions
        {
            Host = amqpUri.Host,
            Port = amqpUri.IsDefaultPort ? defaultPort : amqpUri.Port,
            Username = Uri.UnescapeDataString(userInfo[0]),
            Password = userInfo.Length > 1 ? Uri.UnescapeDataString(userInfo[1]) : string.Empty,
            VirtualHost = string.IsNullOrEmpty(virtualHost) ? "/" : Uri.UnescapeDataString(virtualHost),
            Exchange = string.Empty,
            UseTls = useTls,
            AcceptInvalidTlsCertificate = !string.IsNullOrEmpty(Env.Get("RABBITMQ_ACCEPT_INVALID_CERT"))
        };
    }
}
