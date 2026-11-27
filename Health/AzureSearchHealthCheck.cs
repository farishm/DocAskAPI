using Azure;
using Azure.Search.Documents.Indexes;
using Azure.Search.Documents.Indexes.Models;
using Microsoft.Extensions.Diagnostics.HealthChecks;

namespace DocAskAPI.Health;

public sealed class AzureSearchHealthCheck : IHealthCheck
{
    private readonly SearchIndexClient _indexClient;
    private readonly IConfiguration _configuration;
    private readonly ILogger<AzureSearchHealthCheck> _logger;

    public AzureSearchHealthCheck(
        IConfiguration configuration,
        ILogger<AzureSearchHealthCheck> logger)
    {
        _configuration = configuration;
        _logger = logger;

        var endpoint = configuration["AzureSearch:Endpoint"];
        var apiKey = configuration["AzureSearch:ApiKey"];

        if (string.IsNullOrWhiteSpace(endpoint) || string.IsNullOrWhiteSpace(apiKey))
            throw new InvalidOperationException("Azure Search configuration is incomplete.");

        _indexClient = new SearchIndexClient(
            new Uri(endpoint),
            new AzureKeyCredential(apiKey));
    }

    public async Task<HealthCheckResult> CheckHealthAsync(
        HealthCheckContext context,
        CancellationToken cancellationToken = default)
    {
        var indexNames = new[]
        {
            _configuration["AzureSearch:IndexName"],
            _configuration["AzureSearch:IndexName_Upload"]
        }
        .Where(name => !string.IsNullOrWhiteSpace(name))
        .Distinct(StringComparer.OrdinalIgnoreCase)
        .ToArray();

        if (indexNames.Length == 0)
        {
            return HealthCheckResult.Unhealthy(
                "No Azure AI Search index is configured.");
        }

        try
        {
            foreach (var indexName in indexNames)
            {
                await _indexClient.GetIndexAsync(indexName, cancellationToken);
            }

            return HealthCheckResult.Healthy(
                "Azure AI Search is reachable.",
                new Dictionary<string, object>
                {
                    ["indexes"] = indexNames
                });
        }
        catch (Exception ex) when (ex is RequestFailedException or HttpRequestException)
        {
            _logger.LogError(ex, "Azure AI Search health check failed.");
            return HealthCheckResult.Unhealthy(
                "Azure AI Search is unavailable.",
                ex);
        }
    }
}
