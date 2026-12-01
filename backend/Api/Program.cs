using System.Text.Json.Serialization;
using Api.ErrorHandling;
using Application;
using Infra;
using Microsoft.OpenApi;

const string FrontendCorsPolicy = "Frontend";

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddApplication();
builder.Services.AddInfrastructure(builder.Configuration);

// CORS for the Next.js frontend, including the custom Idempotency-Key header.
var allowedOrigins = builder.Configuration.GetSection("Cors:AllowedOrigins").Get<string[]>() ?? [];
builder.Services.AddCors(options =>
    options.AddPolicy(FrontendCorsPolicy, policy => policy
        .WithOrigins(allowedOrigins)
        .WithMethods("GET", "POST")
        .WithHeaders("Content-Type", "Idempotency-Key")));

builder.Services.AddControllers()
    .AddJsonOptions(options => options.JsonSerializerOptions.Converters.Add(new JsonStringEnumConverter()));

builder.Services.AddProblemDetails();
builder.Services.AddExceptionHandler<ApplicationExceptionHandler>();

builder.Services.AddSwaggerGen(options =>
{
    options.SwaggerDoc("v1", new OpenApiInfo
    {
        Title = "Rezerv Checkout API",
        Version = "v1",
        Description = "SGD checkout through the 2C2P Payment API v4.3 sandbox.",
    });

    options.SupportNonNullableReferenceTypes();

    // XML comments feed Swagger summaries and DTO examples.
    foreach (var xmlFile in new[] { "Api.xml", "Application.xml" })
    {
        options.IncludeXmlComments(Path.Combine(AppContext.BaseDirectory, xmlFile));
    }
});

var app = builder.Build();

// Apply migrations and seed data before serving requests.
await app.Services.MigrateDatabaseAsync();

// Map exceptions and bare error status codes to problem details.
app.UseExceptionHandler();
app.UseStatusCodePages();

if (app.Environment.IsDevelopment())
{
    app.UseSwagger();
    app.UseSwaggerUI(options => options.SwaggerEndpoint("/swagger/v1/swagger.json", "Rezerv Checkout API v1"));

    app.MapGet("/", () => Results.Redirect("/swagger")).ExcludeFromDescription();
}

// No HTTPS redirect: it would break 2C2P's notification POST.

app.UseCors(FrontendCorsPolicy);

app.UseAuthorization();

app.MapControllers();

// Health endpoint used by the docker compose healthcheck.
app.MapHealthChecks("/health");

app.Run();
