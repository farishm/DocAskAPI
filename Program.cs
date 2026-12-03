using Azure;
using Azure.AI.OpenAI;
using DocAskAPI.Health;
using DocAskAPI.Infrastructure;
using DocAskAPI.Interfaces;
using DocAskAPI.Services;
using DocAskAPI.Tools;
using Microsoft.AspNetCore.HttpOverrides;
using Microsoft.SemanticKernel;
using Microsoft.SemanticKernel.Services;
using Scalar.AspNetCore;
using Serilog;

var builder = WebApplication.CreateBuilder(args);

builder.Host.UseSerilog((context, _, configuration) => configuration
    .ReadFrom.Configuration(context.Configuration)
    .Enrich.FromLogContext()
    .WriteTo.Console()
    .WriteTo.File(
        Path.Combine(builder.Environment.ContentRootPath, "Log", "api-.log"),
        rollingInterval: RollingInterval.Day,
        retainedFileCountLimit: 14,
        shared: true,
        flushToDiskInterval: TimeSpan.FromSeconds(1)));

// CORS — allowed origins come from configuration.
// Azure/App Service can set Cors__Origins__0, Cors__Origins__1, etc.
var corsOrigins = builder.Configuration
    .GetSection("Cors:Origins")
    .Get<string[]>()
    ?? [
        "http://localhost:4200",
        "http://localhost:5174"
    ];

builder.Services.AddCors(options =>
{
    options.AddPolicy("Frontend", policy =>
    {
        policy
            .WithOrigins(corsOrigins)
            .AllowAnyHeader()
            .AllowAnyMethod();
    });
});

// Add services to the container.

builder.Services.AddControllers();
builder.Services.AddExceptionHandler<GlobalExceptionHandler>();
builder.Services.AddProblemDetails();
builder.Services.AddHealthChecks()
    .AddCheck<AzureSearchHealthCheck>("azure-search");
// Learn more about configuring OpenAPI at https://aka.ms/aspnet/openapi
builder.Services.AddOpenApi();

builder.Services.AddSingleton(sp =>
{
    var config = sp.GetRequiredService<IConfiguration>();
    return new AzureOpenAIClient(
        new Uri(config["AzureOpenAI:Endpoint"]!),
        new AzureKeyCredential(config["AzureOpenAI:ApiKey"]!));
});

// Add Semantic Kernel as a singleton service
builder.Services.AddSingleton(sp =>
{
    var config = sp.GetRequiredService<IConfiguration>();
    var kb = Kernel.CreateBuilder();
    kb.AddAzureOpenAIChatCompletion(
        deploymentName: config["AzureOpenAI:DeploymentName"]!,
        endpoint: config["AzureOpenAI:Endpoint"]!,
        apiKey: config["AzureOpenAI:ApiKey"]!);
    var kernel = kb.Build();
    kernel.Plugins.AddFromType<CompanyTools>();
    kernel.Plugins.AddFromType<ProjectTools>();
    return kernel;
});

builder.Services.AddSingleton<IRagService, RagService>();
builder.Services.AddSingleton<IConversationService, ConversationService>();
builder.Services.AddSingleton<IDocumentService, DocumentService>();
builder.Services.AddSingleton<AgentTools>(); 
builder.Services.AddSingleton<IAgentService, AgentService>();

// App Service runs behind a proxy: trust X-Forwarded-For / X-Forwarded-Proto
// so the rate limiter sees the real client IP.
builder.Services.Configure<ForwardedHeadersOptions>(o =>
{
    o.ForwardedHeaders = ForwardedHeaders.XForwardedFor | ForwardedHeaders.XForwardedProto;
    o.KnownIPNetworks.Clear();
    o.KnownProxies.Clear();
});

var app = builder.Build();

app.UseForwardedHeaders();   // first middleware: before anything reads the client IP


app.UseExceptionHandler();

// Configure the HTTP request pipeline.
//if (app.Environment.IsDevelopment())
//{
    app.MapOpenApi();
    app.MapScalarApiReference();
//}

app.UseHttpsRedirection();

app.UseCors("Frontend");   // must come before UseAuthorization and MapControllers

app.UseAuthorization();

app.UseStaticFiles();

app.MapControllers();
app.MapHealthChecks("/health");

app.Run();
