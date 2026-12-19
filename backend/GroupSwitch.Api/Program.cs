using GroupSwitch.Api.Hubs;
using GroupSwitch.Business.Interfaces;
using GroupSwitch.Business.Scraping;
using GroupSwitch.Business.Services;
using GroupSwitch.Data.DataAccess;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Authorization;
using Microsoft.EntityFrameworkCore;
using Microsoft.IdentityModel.Tokens;
using Microsoft.OpenApi.Models;
using System.Net.Http.Headers;
using System.Text;

var builder = WebApplication.CreateBuilder(args);

// Add services to the container.

// DbContext : ajouté à la DI en Scoped (1 contexte par requête HTTP)
builder.Services.AddDbContext<GroupSwitchContext>(
    options => options.UseSqlite(builder.Configuration["ConnectionStrings:DefaultConnection"]));

// couche Business : en Scoped aussi car les services utilisent le DbContext
builder.Services.AddScoped<IStudentService, StudentService>();
builder.Services.AddScoped<IStudyBlockService, StudyBlockService>();
builder.Services.AddScoped<IAssignmentService, AssignmentService>();
builder.Services.AddScoped<ICategoryService, CategoryService>();
builder.Services.AddScoped<IChangeRequestService, ChangeRequestService>();
builder.Services.AddScoped<IExchangeService, ExchangeService>();
builder.Services.AddScoped<IUserService, UserService>();
builder.Services.AddScoped<IImportService, ImportService>();
builder.Services.AddScoped<IExportService, ExportService>();
builder.Services.AddScoped<IDistributionService, DistributionService>();
builder.Services.AddScoped<IAnalysisService, AnalysisService>();
builder.Services.AddScoped<IScheduleService, ScheduleService>();
builder.Services.AddScoped<IScheduleScraper, HyperplanningScraper>();
builder.Services.AddScoped<ISolutionService, SolutionService>();
builder.Services.AddScoped<INotificationService, SignalRNotificationService>();

// QuestPDF est gratuit pour un projet scolaire, mais demande de choisir la licence
QuestPDF.Settings.License = QuestPDF.Infrastructure.LicenseType.Community;

// Service d'IA : HttpClient typé, configuré dans la DI (IHttpClientFactory)
// La clé est facultative (un modèle local n'en a pas) et vient des secrets utilisateur, jamais de appsettings.json
if (builder.Configuration.GetValue<bool>("Ai:Simulated"))
{
    // mode simulé : pas de vraie IA, uniquement pour essayer l'interface
    builder.Services.AddScoped<IAiClient, SimulatedAiClient>();
}
else
{
    builder.Services.AddHttpClient<IAiClient, AiClient>(httpClient =>
    {
        httpClient.BaseAddress = new Uri(builder.Configuration["Ai:BaseUrl"]!);
        httpClient.Timeout = TimeSpan.FromSeconds(builder.Configuration.GetValue<int>("Ai:TimeoutSeconds"));

        var aiKey = builder.Configuration["Ai:ApiKey"];
        if (!string.IsNullOrEmpty(aiKey))
            httpClient.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", aiKey);
    });
}

// SignalR : communication en temps réel avec le frontend
builder.Services.AddSignalR();

// controllers
builder.Services.AddControllers();

// swagger
builder.Services.AddEndpointsApiExplorer();

builder.Services.AddSwaggerGen(options =>
{
    options.AddSecurityDefinition("Bearer", new OpenApiSecurityScheme
    {
        Scheme = "Bearer",
        BearerFormat = "JWT",
        In = ParameterLocation.Header,
        Name = "Authorization",
        Description = "Bearer Authentication with JWT Token",
        Type = SecuritySchemeType.Http
    });
    options.AddSecurityRequirement(new OpenApiSecurityRequirement
        {
            {
                new OpenApiSecurityScheme
                {
                    Reference = new OpenApiReference
                    {
                        Id = "Bearer",
                        Type = ReferenceType.SecurityScheme
                    }
                },
                new List<string>()
            }
        });
});

// La clé JWT n'est PAS dans appsettings.json (elle ne doit pas se retrouver dans Git).
// Elle vient des secrets utilisateur : dotnet user-secrets set "Jwt:Key" "..."
var jwtKey = builder.Configuration["Jwt:Key"];
if (string.IsNullOrEmpty(jwtKey) || jwtKey.Length < 32) // min 256 bits => 32 octets
{
    throw new InvalidOperationException("La clé Jwt:Key est absente ou trop courte (voir README : dotnet user-secrets)");
}

// Auth with JWT
builder.Services.AddAuthentication(JwtBearerDefaults.AuthenticationScheme).AddJwtBearer(options =>
{
    options.TokenValidationParameters = new TokenValidationParameters()
    {
        ValidateIssuer = true, // vérifier l'émetteur
        ValidateAudience = true, // empecher les attaques par rejeu. Un site ne peut pas rejouer le jeton sur un autre site
        ValidateLifetime = true, // limiter la durée de vie du Token
        ValidateIssuerSigningKey = true, // demander l'utilisation de signature
        ValidIssuer = builder.Configuration["Jwt:Issuer"], // emetteur token
        ValidAudience = builder.Configuration["Jwt:Audience"], // receveur token
        IssuerSigningKey = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(jwtKey)), // clé de signature
        ClockSkew = TimeSpan.Zero // par défaut c'est 5 minutes de tolérance sur l'expiration
    };

    // Un WebSocket ne peut pas envoyer l'en-tête Authorization depuis un navigateur :
    // SignalR met le token dans l'URL (access_token). On l'accepte uniquement pour le Hub.
    options.Events = new JwtBearerEvents
    {
        OnMessageReceived = context =>
        {
            if (context.HttpContext.Request.Path.StartsWithSegments("/hubs"))
                context.Token = context.Request.Query["access_token"];
            return Task.CompletedTask;
        }
    };
});

// Protégé par défaut : un endpoint sans [Authorize] demande quand même d'être connecté.
// Seul [AllowAnonymous] (le login) est public.
builder.Services.AddAuthorization(options =>
{
    options.FallbackPolicy = new AuthorizationPolicyBuilder().RequireAuthenticatedUser().Build();
});

var app = builder.Build();

// Création du premier compte coordinateur (seulement s'il n'y en a pas encore).
// Son login et son mot de passe viennent aussi des secrets utilisateur.
// On est en dehors d'une requête HTTP => on doit créer nous-même un scope pour obtenir un service Scoped
using (var scope = app.Services.CreateScope())
{
    var userService = scope.ServiceProvider.GetRequiredService<IUserService>();
    await userService.CreateFirstCoordinator(
        builder.Configuration["FirstCoordinator:Username"],
        builder.Configuration["FirstCoordinator:Password"]);
}

// Configure the HTTP request pipeline.
if (app.Environment.IsDevelopment())
{
    // swagger
    app.UseSwagger();
    app.UseSwaggerUI();
}

app.UseHttpsRedirection();

app.UseAuthentication(); // attention l'ordre est important !!
app.UseAuthorization();

app.MapControllers();

// la connexion est coupée quand le token expire
app.MapHub<RequestsHub>("/hubs/requests", options => options.CloseOnAuthenticationExpiration = true);

app.Run();
