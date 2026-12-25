using System.Security.Claims;
using System.Text.Json;
using Microsoft.AspNetCore.Components.Authorization;
using Microsoft.AspNetCore.Components.Server.ProtectedBrowserStorage;

/// <summary>
/// Authentication state based on the JWT issued by IdentityAPI.
/// The token is kept in memory for the Blazor circuit and persisted (encrypted) in the browser's
/// localStorage via ProtectedLocalStorage, so a page reload does not log the user out.
/// </summary>
public class CustomAuthenticationStateProvider : AuthenticationStateProvider
{
    private const string StorageKey = "jwt_token";

    private readonly ProtectedLocalStorage _localStorage;
    private string? _token;
    private bool _restored;

    public CustomAuthenticationStateProvider(ProtectedLocalStorage localStorage)
    {
        _localStorage = localStorage;
    }

    public string? GetToken() => _token;

    public void SetToken(string? token)
    {
        _token = string.IsNullOrEmpty(token) ? null : token;
        _restored = true;
        _ = PersistAsync(_token);
        NotifyAuthenticationStateChanged(GetAuthenticationStateAsync());
    }

    public override async Task<AuthenticationState> GetAuthenticationStateAsync()
    {
        if (!_restored)
        {
            await RestoreAsync();
        }

        if (string.IsNullOrEmpty(_token) || IsExpired(_token))
        {
            return new AuthenticationState(new ClaimsPrincipal(new ClaimsIdentity()));
        }

        var identity = new ClaimsIdentity(ParseClaimsFromJwt(_token), "jwt");
        return new AuthenticationState(new ClaimsPrincipal(identity));
    }

    private async Task RestoreAsync()
    {
        try
        {
            var stored = await _localStorage.GetAsync<string>(StorageKey);
            _token = stored.Success ? stored.Value : null;
            _restored = true;
        }
        catch (InvalidOperationException)
        {
            // JS interop is not available yet (e.g. during prerendering); try again on the next call.
        }
        catch (System.Security.Cryptography.CryptographicException)
        {
            // Stored value was protected with a different key (e.g. after a container rebuild).
            _token = null;
            _restored = true;
        }
    }

    private async Task PersistAsync(string? token)
    {
        try
        {
            if (token is null)
                await _localStorage.DeleteAsync(StorageKey);
            else
                await _localStorage.SetAsync(StorageKey, token);
        }
        catch (InvalidOperationException)
        {
            // Not connected to the browser yet; the in-memory token is still used for this circuit.
        }
    }

    private static string RawJwt(string token) =>
        token.StartsWith("Bearer ", StringComparison.OrdinalIgnoreCase) ? token["Bearer ".Length..].Trim() : token;

    private static bool IsExpired(string token)
    {
        var exp = ParseClaimsFromJwt(token).FirstOrDefault(c => c.Type == "exp")?.Value;
        return long.TryParse(exp, out var seconds) && DateTimeOffset.FromUnixTimeSeconds(seconds) <= DateTimeOffset.UtcNow;
    }

    private static IEnumerable<Claim> ParseClaimsFromJwt(string token)
    {
        var payload = RawJwt(token).Split('.')[1];
        var jsonBytes = Convert.FromBase64String(FixBase64String(payload.Replace('-', '+').Replace('_', '/')));
        var keyValuePairs = JsonSerializer.Deserialize<Dictionary<string, object>>(jsonBytes) ?? new();

        return keyValuePairs.Select(kvp => new Claim(kvp.Key, kvp.Value.ToString() ?? string.Empty));
    }

    private static string FixBase64String(string base64) => (base64.Length % 4) switch
    {
        2 => base64 + "==",
        3 => base64 + "=",
        _ => base64
    };
}
