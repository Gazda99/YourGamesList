using System;
using System.Diagnostics.CodeAnalysis;
using System.Text;
using FluentValidation;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Microsoft.IdentityModel.Tokens;
using Refit;
using Serilog;
using YourGamesList.Api.Model.Requests.Games;
using YourGamesList.Api.Model.Requests.Lists;
using YourGamesList.Api.Model.Requests.Users;
using YourGamesList.Api.ModelBinders;
using YourGamesList.Api.Services;
using YourGamesList.Api.Services.Auth;
using YourGamesList.Api.Services.Auth.Options;
using YourGamesList.Api.Services.ControllerModelValidators;
using YourGamesList.Api.Services.Games;
using YourGamesList.Api.Services.Games.Options;
using YourGamesList.Api.Services.Igdb;
using YourGamesList.Api.Services.Igdb.Options;
using YourGamesList.Api.Services.Lists;
using YourGamesList.Api.Services.Twitch;
using YourGamesList.Api.Services.Twitch.Options;
using YourGamesList.Api.Services.YourGamesList;
using YourGamesList.Api.Telemetry;
using YourGamesList.Common.Caching;
using YourGamesList.Common.Http;
using YourGamesList.Common.Options.Validators;
using YourGamesList.Common.Telemetry;
using YourGamesList.Database;
using YourGamesList.Database.Options;

namespace YourGamesList.Api;

[ExcludeFromCodeCoverage]
public static class AppBuilder
{
    public static WebApplication GetApp(string[] args)
    {
        var builder = WebApplication.CreateBuilder(args);

        builder.AddConfigAndVariables(args);

        //Logger
        builder.Logging.ClearProviders();
        builder.Host.AddLogger(builder.Configuration);

        builder.Services.AddControllers();

        builder.Services.AddAuthentication(JwtBearerDefaults.AuthenticationScheme).AddJwtBearer(o =>
        {
            o.MapInboundClaims = false;
            o.RequireHttpsMetadata = false;
            o.TokenValidationParameters = new TokenValidationParameters()
            {
                IssuerSigningKey = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(
                    builder.Configuration[$"{TokenAuthOptions.SectionName}:{nameof(TokenAuthOptions.JwtSecret)}"] ??
                    throw new NullReferenceException("JwtSecret is not set in appsettings"))),
                ValidIssuer = builder.Configuration[$"{TokenAuthOptions.SectionName}:{nameof(TokenAuthOptions.Issuer)}"],
                ValidateAudience = false
            };
            o.Events = new JwtBearerEvents
            {
                // Rejects tokens issued before the user's security stamp was rotated (e.g. password change) or for deleted users.
                OnTokenValidated = async ctx =>
                {
                    var securityStampValidator = ctx.HttpContext.RequestServices.GetRequiredService<ISecurityStampValidator>();
                    if (ctx.Principal == null || !await securityStampValidator.IsValid(ctx.Principal))
                    {
                        ctx.Fail("Token security stamp is invalid.");
                    }
                }
            };
        });

        builder.Services.Configure<ApiBehaviorOptions>(options => { options.SuppressModelStateInvalidFilter = true; });

        builder.Services.AddOpenApi();

        builder.Services.AddSingleton<TimeProvider>(TimeProvider.System);
        builder.Services.AddMemoryCache();

        //Telemetry
        builder.Services.AddTelemetry(builder.Configuration, TelemetryCustomConfiguration.CustomTracerConfiguration, TelemetryCustomConfiguration.CustomMeterConfiguration);

        //YGL services
        builder.Services.AddYourGamesListAuthServices();
        builder.Services.AddYourGamesListUsersServices();
        builder.Services.AddYourGamesListListsServices();
        builder.Services.AddYourGamesListDatabase();
        builder.Services.AddSingleton<ICorrelationIdProvider, CorrelationIdProvider>();

        //Other services
        builder.Services.AddRequestModelValidators();
        builder.Services.AddSingleton<IDomainErrorMapper, DomainErrorMapper>();

        builder.Services.AddKeyedSingleton<ICacheProvider, InMemoryCacheProvider>(CacheProviders.InMemory);

        builder.Services.AddTwitchAuthService();
        builder.Services.AddIgdbService();
        builder.Services.AddYourGamesListGamesServices();

        var app = builder.Build();
        return app;
    }

    private static IServiceCollection AddYourGamesListAuthServices(this IServiceCollection services)
    {
        services.Configure<MvcOptions>(options => { options.ModelBinderProviders.Insert(0, new UserInformationTokenModelBinderProvider()); });

        services.AddOptionsWithFluentValidation<TokenAuthOptions, TokenAuthOptionsValidator>(TokenAuthOptions.SectionName);
        services.AddOptionsWithFluentValidation<RequestValidatorOptions, UserValuesValidatorOptionsValidator>(RequestValidatorOptions.SectionName);
        services.AddOptionsWithFluentValidation<UserManagerServiceOptions, UserManagerServiceOptionsValidator>(UserManagerServiceOptions.SectionName);
        services.AddOptionsWithFluentValidation<VerificationEmailSenderOptions, VerificationEmailSenderOptionsValidator>(VerificationEmailSenderOptions.SectionName);
        services.AddOptionsWithFluentValidation<LibSodiumPasswordHashingOptions, LibSodiumPasswordHashingOptionsValidator>(LibSodiumPasswordHashingOptions.SectionName);

        services.AddSingleton<ITokenProvider, UserInformationTokenProvider>();
        services.AddSingleton<ISodiumInitializer, SodiumInitializer>();
        services.AddSingleton<IPasswordHasher, LibSodiumPasswordHasher>();
        services.AddSingleton<IVerificationTokenHasher, VerificationTokenHasher>();
        services.AddSingleton<ISmtpClientFactory, SmtpClientFactory>();
        services.AddScoped<IVerificationEmailSender, VerificationEmailSender>();
        services.AddSingleton<IVerificationEmailQueue, VerificationEmailQueue>();
        services.AddHostedService<VerificationEmailBackgroundService>();
        services.AddScoped<IUserManagerService, UserManagerService>();
        services.AddScoped<ISecurityStampValidator, SecurityStampValidator>();
        
        return services;
    }

    private static IServiceCollection AddYourGamesListListsServices(this IServiceCollection services)
    {
        services.AddScoped<IListsManagerService, ListsManagerService>();
        services.AddSingleton<IDefaultListsCreator, DefaultListsCreator>();

        return services;
    }
    
    private static IServiceCollection AddYourGamesListUsersServices(this IServiceCollection services)
    {
        services.AddScoped<IUsersService, UsersService>();

        return services;
    }

    private static IServiceCollection AddIgdbService(this IServiceCollection services)
    {
        services.AddOptionsWithFluentValidation<IgdbHttpClientOptions, IgdbHttpClientOptionsValidator>(IgdbHttpClientOptions.SectionName);

        services.AddRefitGeneratedClient<IIgdbApi>().ConfigureHttpClient((provider, client) =>
            {
                var options = provider.GetRequiredService<IOptions<IgdbHttpClientOptions>>();
                client.BaseAddress = new Uri(options.Value.BaseAddress);
            })
            .ConfigureLogging()
            .ConfigureResilience<IgdbHttpClientOptions>(options => options.Resilience);

        services.AddScoped<IIgdbService, IgdbService>();
        services.AddScoped<IIgdbGamesService, IgdbGamesService>();

        return services;
    }

    private static IServiceCollection AddYourGamesListGamesServices(this IServiceCollection services)
    {
        services.AddOptionsWithFluentValidation<GamesServiceOptions, GamesServiceOptionsValidator>(GamesServiceOptions.SectionName);

        // The cache provider is picked here; GamesService only depends on the ICacheProvider abstraction.
        services.AddScoped<IGamesService>(x =>
            new GamesService(
                x.GetRequiredService<ILogger<GamesService>>(),
                x.GetRequiredService<IIgdbGamesService>(),
                x.GetRequiredKeyedService<ICacheProvider>(CacheProviders.InMemory),
                x.GetRequiredService<IOptions<GamesServiceOptions>>()
            ));

        return services;
    }

    private static IServiceCollection AddTwitchAuthService(this IServiceCollection services)
    {
        services.AddOptionsWithFluentValidation<TwitchAuthHttpClientOptions, TwitchAuthHttpClientOptionsValidator>(TwitchAuthHttpClientOptions.SectionName);
        services.AddOptionsWithFluentValidation<TwitchAuthOptions, TwitchAuthOptionsValidator>(TwitchAuthOptions.SectionName);

        services.AddRefitGeneratedClient<ITwitchAuthApi>().ConfigureHttpClient((provider, client) =>
            {
                var options = provider.GetRequiredService<IOptions<TwitchAuthHttpClientOptions>>();
                client.BaseAddress = new Uri(options.Value.BaseAddress);
            })
            .ConfigureLogging()
            .ConfigureResilience<TwitchAuthHttpClientOptions>(options => options.Resilience);

        services.AddScoped<TwitchAuthService>();
        services.AddScoped<ITwitchAuthService>(x =>
            new TwitchAuthServiceWithCaching(
                x.GetRequiredService<ILogger<TwitchAuthServiceWithCaching>>(),
                x.GetRequiredKeyedService<ICacheProvider>(CacheProviders.InMemory),
                x.GetRequiredService<TwitchAuthService>(),
                x.GetRequiredService<TimeProvider>()
            ));

        return services;
    }

    private static IServiceCollection AddYourGamesListDatabase(this IServiceCollection services)
    {
        services.AddOptionsWithFluentValidation<YourGamesListDatabaseOptions, YourGamesListDatabaseOptionsValidator>(YourGamesListDatabaseOptions.SectionName);

        services.AddDbContextFactory<YourGamesListDbContext>();
        return services;
    }

    private static IServiceCollection AddRequestModelValidators(this IServiceCollection services)
    {
        //Essentials
        services
            .AddScoped<IValidationFailedResultFactory, ValidationFailedResultFactory>()
            ;

        //Auth controller validators
        services
            .AddScoped<IValidator<UserRegisterRequest>, UserRegisterRequestValidator>()
            .AddScoped<IValidator<ConfirmEmailRequest>, ConfirmEmailRequestValidator>()
            .AddScoped<IValidator<UserLoginRequest>, UserLoginRequestValidator>()
            .AddScoped<IValidator<UserDeleteRequest>, UserDeleteRequestValidator>()
            .AddScoped<IValidator<UserChangePasswordRequest>, UserChangePasswordRequestValidator>()
            ;
        
        //Users controller validators
        services
            .AddScoped<IValidator<UserGetSelfRequest>, UserGetSelfRequestValidator>()
            ;

        //Lists controller validators
        services
            .AddScoped<IValidator<GetSelfListRequest>, GetSelfListRequestValidator>()
            .AddScoped<IValidator<GetListRequest>, GetListRequestValidator>()
            .AddScoped<IValidator<AddListRequest>, CreateListRequestValidator>()
            .AddScoped<IValidator<DeleteListRequest>, DeleteListRequestValidator>()
            .AddScoped<IValidator<UpdateListRequest>, UpdateListRequestValidator>()
            .AddScoped<IValidator<SearchListsRequest>, SearchListsRequestValidator>()
            .AddScoped<IValidator<GetGameListEntryRequest>, GetGameListEntryRequestValidator>()
            .AddScoped<IValidator<AddGameListEntryRequest>, AddGameListEntryRequestValidator>()
            .AddScoped<IValidator<RemoveGameListEntryRequest>, RemoveGameListEntryRequestValidator>()
            .AddScoped<IValidator<UpdateGameListEntryRequest>, UpdateGameListEntryRequestValidator>()
            .AddScoped<IValidator<TransferGameListEntryRequest>, TransferGameListEntryRequestValidator>()
            .AddScoped<IValidator<AddOwnershipInfoRequest>, AddOwnershipInfoRequestValidator>()
            .AddScoped<IValidator<UpdateOwnershipInfoRequest>, UpdateOwnershipInfoRequestValidator>()
            .AddScoped<IValidator<RemoveOwnershipInfoRequest>, RemoveOwnershipInfoRequestValidator>()
            ;

        //Games controller validators
        services
            .AddScoped<IValidator<SearchGamesRequest>, SearchGamesRequestValidator>()
            .AddScoped<IValidator<GetGameRequest>, GetGameRequestValidator>()
            ;

        return services;
    }

    private static ConfigureHostBuilder AddLogger(this ConfigureHostBuilder host, IConfiguration configuration)
    {
        var logger = new LoggerConfiguration().ReadFrom.Configuration(configuration);
        global::Serilog.Log.Logger = logger.CreateLogger();
        host.UseSerilog();

        return host;
    }

    private static WebApplicationBuilder AddConfigAndVariables(this WebApplicationBuilder builder, string[] args)
    {
        const string appsettingsFileName = "appsettings";
        const string serilogsettingsFileName = "serilogsettings";
        const string envVariableName = "ENV";

        var env = Environment.GetEnvironmentVariable(envVariableName);
        env = env?.ToLower();

        Console.WriteLine($"Using environment '{env}'");

        builder.Configuration.AddJsonFile($"{appsettingsFileName}.json", optional: false, reloadOnChange: true);
        builder.Configuration.AddJsonFile($"{appsettingsFileName}.{env}.json", optional: false, reloadOnChange: true);

#if DEBUG
        builder.Configuration.AddJsonFile($"{serilogsettingsFileName}.debug.json", optional: false, reloadOnChange: true);
#else
        builder.Configuration.AddJsonFile($"{serilogsettingsFileName}.{env}.json", optional: false, reloadOnChange: true);
#endif

        // Added last so environment variables and command-line args override JSON files.
        builder.Configuration.AddEnvironmentVariables();
        builder.Configuration.AddCommandLine(args);

        return builder;
    }
}