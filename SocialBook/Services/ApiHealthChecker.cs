public enum ApiService
{
    Identity,
    People,
    Post
}

/// <summary>
/// Checks whether a backend microservice is reachable by calling its /health endpoint.
/// Base URLs come from configuration (Services:IdentityApi, Services:PeopleApi, Services:PostApi).
/// </summary>
public class ApiHealthChecker
{
    private readonly IHttpClientFactory _httpClientFactory;
    private readonly IConfiguration _configuration;

    public ApiHealthChecker(IHttpClientFactory httpClientFactory, IConfiguration configuration)
    {
        _httpClientFactory = httpClientFactory;
        _configuration = configuration;
    }

    public static string GetBaseUrl(IConfiguration configuration, ApiService service) => service switch
    {
        ApiService.Identity => configuration["Services:IdentityApi"] ?? "http://localhost:5001/",
        ApiService.People => configuration["Services:PeopleApi"] ?? "http://localhost:5002/",
        ApiService.Post => configuration["Services:PostApi"] ?? "http://localhost:5003/",
        _ => throw new ArgumentOutOfRangeException(nameof(service))
    };

    public async Task<bool> IsAvailableAsync(ApiService service)
    {
        try
        {
            var client = _httpClientFactory.CreateClient(nameof(ApiHealthChecker));
            client.Timeout = TimeSpan.FromSeconds(2);
            var response = await client.GetAsync(new Uri(new Uri(GetBaseUrl(_configuration, service)), "health"));
            return response.IsSuccessStatusCode;
        }
        catch (Exception ex)
        {
            Console.WriteLine($"⚠ {service} API is not reachable: {ex.Message}");
            return false;
        }
    }
}
