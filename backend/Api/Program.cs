using System.Text.Json.Serialization;
using Api.ErrorHandling;
using Application;
using Infra;
using Microsoft.OpenApi;

const string FrontendCorsPolicy = "Frontend";

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddApplication();
builder.Services.AddInfrastructure(builder.Configuration);

// The Next.js app calls this API from the browser on another origin (localhost:3000 -> localhost:5218).
// Idempotency-Key is a custom header, so the browser sends a preflight that must allow it explicitly.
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

    // XML comments give Swagger the endpoint summaries and the <example> values of the DTOs.
    foreach (var xmlFile in new[] { "Api.xml", "Application.xml" })
    {
        options.IncludeXmlComments(Path.Combine(AppContext.BaseDirectory, xmlFile));
    }
});

var app = builder.Build();

// Create/upgrade the schema and insert seed data before serving requests.
await app.Services.MigrateDatabaseAsync();

// Known Application exceptions → 400/409/502 (ApplicationExceptionHandler); any other exception →
// 500 problem details; bare error status codes (e.g. unmatched route 404) → problem details.
app.UseExceptionHandler();
app.UseStatusCodePages();

if (app.Environment.IsDevelopment())
{
    app.UseSwagger();
    app.UseSwaggerUI(options => options.SwaggerEndpoint("/swagger/v1/swagger.json", "Rezerv Checkout API v1"));

    app.MapGet("/", () => Results.Redirect("/swagger")).ExcludeFromDescription();
}

// No UseHttpsRedirection: the API is served over HTTP (compose, or behind a TLS-terminating tunnel), and a
// redirect would answer 2C2P's notification POST with a 307 to a localhost HTTPS port it can't reach.

app.UseCors(FrontendCorsPolicy);

app.UseAuthorization();

app.MapControllers();

// Plain-text Healthy / Degraded (200) or Unhealthy (503); used by the docker compose healthcheck.
app.MapHealthChecks("/health");

app.Run();
