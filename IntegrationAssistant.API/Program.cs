using Polly;
using Polly.Extensions.Http;
using IntegrationAssistant.Infrastructure.Data;
using IntegrationAssistant.API.Services;
using IntegrationAssistant.Application.Services;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authorization;
using Microsoft.EntityFrameworkCore;
using Microsoft.OpenApi;
using OpenIddict.Abstractions;
using OpenIddict.Validation.AspNetCore;
using System.Net.Http;
using System.Security.Cryptography.X509Certificates;

var builder = WebApplication.CreateBuilder(args);

var issuer = builder.Configuration["OpenIddict:Issuer"]
    ?? throw new InvalidOperationException("OpenIddict:Issuer yapılandırılmalıdır.");

builder.Services.AddDbContext<AppDbContext>(options =>
    options.UseSqlServer(builder.Configuration.GetConnectionString("DefaultConnection"))
        .UseOpenIddict());

builder.Services.AddSingleton<BackendFeatureState>();
builder.Services.AddStackExchangeRedisCache(options =>
{
    options.Configuration = builder.Configuration["Redis:ConnectionString"] ?? "localhost:6379";
    options.InstanceName = "IntegrationAssistant:";
});
builder.Services.AddScoped<ICompanyCacheInvalidator, RedisCompanyCacheInvalidator>();

builder.Services.AddHttpClient("Elasticsearch", client =>
{
    var url = builder.Configuration["Elasticsearch:Url"] ?? "http://localhost:9200";
    client.BaseAddress = new Uri($"{url.TrimEnd('/')}/");
    client.Timeout = TimeSpan.FromSeconds(30);
});
builder.Services.AddScoped<ElasticsearchIntegrationSearchIndex>(serviceProvider =>
    new ElasticsearchIntegrationSearchIndex(
        serviceProvider.GetRequiredService<IHttpClientFactory>().CreateClient("Elasticsearch"),
        serviceProvider.GetRequiredService<AppDbContext>(),
        serviceProvider.GetRequiredService<ILogger<ElasticsearchIntegrationSearchIndex>>()));
builder.Services.AddScoped<SqlServerIntegrationSearchIndex>();
builder.Services.AddScoped<IIntegrationSearchIndex, SelectableIntegrationSearchIndex>();
builder.Services.AddHostedService<ElasticsearchIndexStartupService>();

builder.Services.AddAuthentication(options =>
{
    options.DefaultScheme = OpenIddictValidationAspNetCoreDefaults.AuthenticationScheme;
    options.DefaultAuthenticateScheme = OpenIddictValidationAspNetCoreDefaults.AuthenticationScheme;
    options.DefaultChallengeScheme = OpenIddictValidationAspNetCoreDefaults.AuthenticationScheme;
    options.DefaultForbidScheme = OpenIddictValidationAspNetCoreDefaults.AuthenticationScheme;
});

builder.Services.AddAuthorization(options =>
{
    options.FallbackPolicy = new AuthorizationPolicyBuilder()
        .RequireAuthenticatedUser()
        .Build();
});

builder.Services.AddOpenIddict()
    .AddCore(options =>
    {
        options.UseEntityFrameworkCore()
            .UseDbContext<AppDbContext>();
    })
    .AddServer(options =>
    {
        options.SetIssuer(new Uri(issuer));
        options.SetTokenEndpointUris("/connect/token");
        options.AllowClientCredentialsFlow();

        if (builder.Environment.IsDevelopment())
        {
            options.AddDevelopmentEncryptionCertificate()
                .AddDevelopmentSigningCertificate();
        }
        else
        {
            var certificatePath = builder.Configuration["OpenIddict:CertificatePath"]
                ?? throw new InvalidOperationException("Production OpenIddict:CertificatePath yapılandırılmalıdır.");
            var certificatePassword = builder.Configuration["OpenIddict:CertificatePassword"];
            var certificate = X509CertificateLoader.LoadPkcs12FromFile(
                certificatePath,
                certificatePassword,
                X509KeyStorageFlags.EphemeralKeySet);

            options.AddSigningCertificate(certificate)
                .AddEncryptionCertificate(certificate);
        }

        options.UseAspNetCore()
            .EnableAuthorizationEndpointPassthrough()
            .EnableTokenEndpointPassthrough();

        if (builder.Environment.IsDevelopment())
        {
            options.UseAspNetCore()
                .DisableTransportSecurityRequirement();
        }
    })
    .AddValidation(options =>
    {
        options.AddAudiences("integration-assistant-api");
        options.UseLocalServer();
        options.UseAspNetCore();
    });

builder.Services.AddScoped<IntegrationAssistant.Domain.Interfaces.ICompanyRepository, IntegrationAssistant.Infrastructure.Repositories.CompanyRepository>();
builder.Services.AddScoped<IntegrationAssistant.Domain.Interfaces.ISyncJobRepository, IntegrationAssistant.Infrastructure.Repositories.SyncJobRepository>();

builder.Services.AddHttpClient<IntegrationAssistant.Application.Services.IProviderService, IntegrationAssistant.Infrastructure.Services.ProviderService>()
    .ConfigureHttpClient(client =>
    {
        client.BaseAddress = new Uri(builder.Configuration["MockApi:BaseUrl"] ?? "http://localhost:5012");
    })
    .AddPolicyHandler(GetRetryPolicy());

builder.Services.AddScoped<IntegrationAssistant.Application.Services.ISyncService, IntegrationAssistant.Application.Services.SyncService>();
builder.Services.AddHostedService<IntegrationAssistant.API.Workers.SyncWorker>();

builder.Services.AddControllers();
builder.Services.AddCors(options =>
{
    options.AddPolicy("ReactUi", policy =>
        policy.WithOrigins("http://localhost:5173", "http://localhost:8081", "http://localhost")
            .AllowAnyHeader()
            .AllowAnyMethod()
            .WithExposedHeaders("X-Search-Backend", "X-Search-Duration-Ms"));
});
builder.Services.AddEndpointsApiExplorer();
builder.Services.AddSwaggerGen(options =>
{
    var issuerUri = new Uri(issuer);
    options.AddSecurityDefinition("oidc", new OpenApiSecurityScheme
    {
        Type = SecuritySchemeType.OAuth2,
        Flows = new OpenApiOAuthFlows
        {
            ClientCredentials = new OpenApiOAuthFlow
            {
                TokenUrl = new Uri(issuerUri, "connect/token"),
                Scopes = new Dictionary<string, string>()
            }
        }
    });
    options.AddSecurityRequirement(document => new OpenApiSecurityRequirement
    {
        {
            new OpenApiSecuritySchemeReference("oidc", document, null),
            new List<string>()
        }
    });
});

builder.Services.AddHttpClient("MockApi", client =>
{
    client.BaseAddress = new Uri(builder.Configuration["MockApi:BaseUrl"] ?? "http://localhost:5012");
})
.AddTransientHttpErrorPolicy(policyBuilder =>
    policyBuilder.WaitAndRetryAsync(3, retryAttempt => TimeSpan.FromSeconds(1)))
.AddTransientHttpErrorPolicy(policyBuilder =>
    policyBuilder.CircuitBreakerAsync(
        handledEventsAllowedBeforeBreaking: 5,
        durationOfBreak: TimeSpan.FromSeconds(30),
        onBreak: (outcome, timespan) =>
        {
            Console.ForegroundColor = ConsoleColor.Red;
            Console.WriteLine($"\n[CRITICAL] SİGORTA ATTI! Karşı API çöktü. {timespan.TotalSeconds} sn boyunca istekler engellenecek.\n");
            Console.ResetColor();
        },
        onReset: () =>
        {
            Console.ForegroundColor = ConsoleColor.Green;
            Console.WriteLine("\n[INFO] Karşı API düzeldi. Sigorta kaldırıldı, sistem normale döndü.\n");
            Console.ResetColor();
        },
        onHalfOpen: () =>
        {
            Console.ForegroundColor = ConsoleColor.Yellow;
            Console.WriteLine("\n[WARNING] Karşı sistem test ediliyor... (Sigorta Yarı Açık)\n");
            Console.ResetColor();
        }));

static IAsyncPolicy<HttpResponseMessage> GetRetryPolicy()
{
    return HttpPolicyExtensions
        .HandleTransientHttpError()
        .OrResult(msg => msg.StatusCode == System.Net.HttpStatusCode.TooManyRequests)
        .WaitAndRetryAsync(3, retryAttempt => TimeSpan.FromSeconds(Math.Pow(2, retryAttempt)));
}

var app = builder.Build();

app.UseCors("ReactUi");

if (app.Environment.IsDevelopment())
{
    app.UseSwagger();
    app.UseSwaggerUI(options =>
    {
        options.OAuthClientId("integration-assistant-swagger");
    });

    await using var scope = app.Services.CreateAsyncScope();
    var dbContext = scope.ServiceProvider.GetRequiredService<AppDbContext>();
    await dbContext.Database.MigrateAsync();

    var applicationManager = scope.ServiceProvider.GetRequiredService<IOpenIddictApplicationManager>();
    var swaggerClientId = builder.Configuration["OpenIddict:SwaggerClientId"] ?? "integration-assistant-swagger";
    var swaggerClientSecret = builder.Configuration["OpenIddict:SwaggerClientSecret"];
    if (string.IsNullOrWhiteSpace(swaggerClientSecret))
    {
        throw new InvalidOperationException("OpenIddict:SwaggerClientSecret yapılandırılmalıdır.");
    }

    var swaggerApplication = await applicationManager.FindByClientIdAsync(swaggerClientId);
    var swaggerDescriptor = new OpenIddictApplicationDescriptor
    {
        ClientId = swaggerClientId,
        ClientSecret = swaggerClientSecret,
        DisplayName = "Integration Assistant Swagger",
        ClientType = OpenIddictConstants.ClientTypes.Confidential,
        ConsentType = OpenIddictConstants.ConsentTypes.Implicit,
        Permissions =
        {
            OpenIddictConstants.Permissions.Endpoints.Token,
            OpenIddictConstants.Permissions.GrantTypes.ClientCredentials
        }
    };

    if (swaggerApplication is null)
    {
        await applicationManager.CreateAsync(swaggerDescriptor);
    }
    else
    {
        await applicationManager.UpdateAsync(swaggerApplication, swaggerDescriptor);
    }

    var legacyApplication = await applicationManager.FindByClientIdAsync("integration-assistant-web");
    if (legacyApplication is not null)
    {
        await applicationManager.DeleteAsync(legacyApplication);
    }
}

app.UseAuthentication();
app.UseAuthorization();
app.MapControllers();
app.Run();
