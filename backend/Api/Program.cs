using Infra;
using Microsoft.OpenApi;

const string FrontendCorsPolicy = "Frontend";

var builder = WebApplication.CreateBuilder(args);

// Add services to the container.
builder.Services.AddInfrastructure(builder.Configuration);

// The Next.js app calls this API from the browser on another origin (localhost:3000 -> localhost:5218).
// Idempotency-Key is a custom header, so the browser sends a preflight that must allow it explicitly.
var allowedOrigins = builder.Configuration.GetSection("Cors:AllowedOrigins").Get<string[]>() ?? [];
builder.Services.AddCors(options =>
    options.AddPolicy(FrontendCorsPolicy, policy => policy
        .WithOrigins(allowedOrigins)
        .WithMethods("GET", "POST")
        .WithHeaders("Content-Type", "Idempotency-Key")));

builder.Services.AddControllers();

// OpenAPI document at /swagger/v1/swagger.json, browsable UI at /swagger.
builder.Services.AddSwaggerGen(options =>
    options.SwaggerDoc("v1", new OpenApiInfo
    {
        Title = "Rezerv Checkout API",
        Version = "v1",
        Description = "SGD checkout through the 2C2P Payment API v4.3 sandbox.",
    }));

var app = builder.Build();

// Create/upgrade the schema and insert seed data before serving requests.
await app.Services.MigrateDatabaseAsync();

// Configure the HTTP request pipeline.
if (app.Environment.IsDevelopment())
{
    app.UseSwagger();
    app.UseSwaggerUI(options => options.SwaggerEndpoint("/swagger/v1/swagger.json", "Rezerv Checkout API v1"));

    // Nothing is served at "/", so send it to the API docs instead of a 404.
    app.MapGet("/", () => Results.Redirect("/swagger")).ExcludeFromDescription();
}

app.UseHttpsRedirection();

app.UseCors(FrontendCorsPolicy);

app.UseAuthorization();

app.MapControllers();

// Plain-text Healthy / Degraded (200) or Unhealthy (503); used by the docker compose healthcheck.
app.MapHealthChecks("/health");

app.Run();
