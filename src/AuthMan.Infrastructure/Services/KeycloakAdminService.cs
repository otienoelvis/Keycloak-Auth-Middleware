using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.Options;
using AuthMan.Contract.Common;
using AuthMan.Domain.Interfaces;
using Microsoft.Extensions.Logging;

namespace AuthMan.Infrastructure.Services;

public class KeycloakAdminService(IHttpClientFactory httpClientFactory,
    IOptions<KeycloakAdminOptions> options,
    ILogger<KeycloakAdminService> logger,
    IMemoryCache cache)
    : IKeycloakAdminService
{
    private readonly KeycloakAdminOptions _options = options.Value;
    private const string AdminTokenCacheKey = "keycloak:admin-token";
    private static string UserOrgsCacheKey(string keycloakUserId) => $"keycloak:user-orgs:{keycloakUserId}";

    /// <summary>Creates the user in Keycloak and returns the new user's Keycloak ID (UUID).</summary>
    public async Task<string> CreateUserAsync(string email, string firstName, string lastName, string? tenantId = null)
    {
        var token = await GetAdminTokenAsync();
        using var client = httpClientFactory.CreateClient();
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token);

        var attributes = new Dictionary<string, List<string>>();
        if (!string.IsNullOrEmpty(tenantId))
            attributes["tenant_id"] = [tenantId];

        var payload = new
        {
            username = email,
            email,
            firstName,
            lastName,
            enabled = true,
            emailVerified = true,
            attributes
        };

        var response = await client.PostAsJsonAsync(
            $"{_options.BaseUrl.TrimEnd('/')}/admin/realms/{_options.Realm}/users", payload);
        var h = await response.Content.ReadAsStringAsync();

        response.EnsureSuccessStatusCode();
        // Keycloak returns the new user URL in the Location header: .../users/{id}
        var location = response.Headers.Location?.ToString()
                       ?? throw new InvalidOperationException("Keycloak did not return a Location header after user creation.");

        return location.Split('/').Last();
    }

    public async Task SetPasswordAsync(string keycloakUserId, string password, bool temporary = false)
    {
        var token = await GetAdminTokenAsync();
        using var client = httpClientFactory.CreateClient();
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token);

        var payload = new { type = "password", value = password, temporary };

        var response = await client.PutAsJsonAsync(
            $"{_options.BaseUrl.TrimEnd('/')}/admin/realms/{_options.Realm}/users/{keycloakUserId}/reset-password", payload);

        response.EnsureSuccessStatusCode();
    }

    private async Task<string> GetAdminTokenAsync()
    {
        // Client-credentials tokens are expensive to mint — cache until just before expiry.
        if (cache.TryGetValue<string>(AdminTokenCacheKey, out var cachedToken))
            return cachedToken!;

        using var client = httpClientFactory.CreateClient();

        var form = new Dictionary<string, string>
        {
            ["grant_type"] = "client_credentials",
            ["client_id"] = _options.ClientId,
            ["client_secret"] = _options.ClientSecret
        };

        var response = await client.PostAsync(
            $"{_options.BaseUrl.TrimEnd('/')}/realms/{_options.Realm}/protocol/openid-connect/token",
            new FormUrlEncodedContent(form));

        response.EnsureSuccessStatusCode();

        var doc = await JsonDocument.ParseAsync(await response.Content.ReadAsStreamAsync());
        var accessToken = doc.RootElement.GetProperty("access_token").GetString()
               ?? throw new InvalidOperationException("Could not retrieve admin access token from Keycloak.");

        var expiresIn = doc.RootElement.TryGetProperty("expires_in", out var expiresProp)
            ? expiresProp.GetInt32()
            : 60;

        // Refresh slightly before expiry so a cached token never fails mid-request.
        cache.Set(AdminTokenCacheKey, accessToken, TimeSpan.FromSeconds(Math.Max(expiresIn - 30, 30)));
        return accessToken;
    }

    public async Task SendForgotPasswordEmailAsync(string email)
    {
        var token = await GetAdminTokenAsync();
        using var client = httpClientFactory.CreateClient();
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token);

        // Resolve the Keycloak user ID by email
        var searchResponse = await client.GetAsync(
            $"{_options.BaseUrl.TrimEnd('/')}/admin/realms/{_options.Realm}/users?email={Uri.EscapeDataString(email)}&exact=true");

        searchResponse.EnsureSuccessStatusCode();

        var users = await JsonDocument.ParseAsync(await searchResponse.Content.ReadAsStreamAsync());
        var userId = users.RootElement.EnumerateArray()
            .Select(u => u.GetProperty("id").GetString())
            .FirstOrDefault();

        // Return silently if user not found — prevents user enumeration
        if (string.IsNullOrEmpty(userId))
            return;

        var actionResponse = await client.PutAsJsonAsync(
            $"{_options.BaseUrl.TrimEnd('/')}/admin/realms/{_options.Realm}/users/{userId}/execute-actions-email",
            new[] { "UPDATE_PASSWORD" });

        actionResponse.EnsureSuccessStatusCode();
    }

    public async Task SendVerifyEmailAsync(string keycloakUserId)
    {
        var token = await GetAdminTokenAsync();
        using var client = httpClientFactory.CreateClient();
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token);

        var response = await client.PutAsJsonAsync(
            $"{_options.BaseUrl.TrimEnd('/')}/admin/realms/{_options.Realm}/users/{keycloakUserId}/execute-actions-email",
            new[] { "VERIFY_EMAIL" });

        response.EnsureSuccessStatusCode();
    }

    public async Task UpdateUserAsync(string keycloakUserId, string? firstName, string? lastName)
    {
        var token = await GetAdminTokenAsync();
        using var client = httpClientFactory.CreateClient();
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token);

        var payload = new { firstName, lastName };

        var response = await client.PatchAsJsonAsync(
            $"{_options.BaseUrl.TrimEnd('/')}/admin/realms/{_options.Realm}/users/{keycloakUserId}", payload);

        response.EnsureSuccessStatusCode();
    }

    public async Task DisableUserAsync(string keycloakUserId)
    {
        var token = await GetAdminTokenAsync();
        using var client = httpClientFactory.CreateClient();
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token);

        var payload = new { enabled = false };

        var response = await client.PatchAsJsonAsync(
            $"{_options.BaseUrl.TrimEnd('/')}/admin/realms/{_options.Realm}/users/{keycloakUserId}", payload);

        response.EnsureSuccessStatusCode();
    }

    public async Task EnableUserAsync(string keycloakUserId)
    {
        var token = await GetAdminTokenAsync();
        using var client = httpClientFactory.CreateClient();
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token);

        var payload = new { enabled = true };

        var response = await client.PatchAsJsonAsync(
            $"{_options.BaseUrl.TrimEnd('/')}/admin/realms/{_options.Realm}/users/{keycloakUserId}", payload);

        response.EnsureSuccessStatusCode();
    }

    public async Task AssignRealmRolesAsync(string keycloakUserId, IEnumerable<string> roleNames)
    {
        var token = await GetAdminTokenAsync();
        using var client = httpClientFactory.CreateClient();
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token);

        var roleRepresentations = await ResolveRealmRolesAsync(client, roleNames);

        var response = await client.PostAsJsonAsync(
            $"{_options.BaseUrl.TrimEnd('/')}/admin/realms/{_options.Realm}/users/{keycloakUserId}/role-mappings/realm",
            roleRepresentations);

        response.EnsureSuccessStatusCode();
    }

    public async Task RemoveRealmRolesAsync(string keycloakUserId, IEnumerable<string> roleNames)
    {
        var token = await GetAdminTokenAsync();
        using var client = httpClientFactory.CreateClient();
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token);

        var roleRepresentations = await ResolveRealmRolesAsync(client, roleNames);

        var request = new HttpRequestMessage(HttpMethod.Delete,
            $"{_options.BaseUrl.TrimEnd('/')}/admin/realms/{_options.Realm}/users/{keycloakUserId}/role-mappings/realm")
        {
            Content = JsonContent.Create(roleRepresentations)
        };

        var response = await client.SendAsync(request);
        response.EnsureSuccessStatusCode();
    }

    public async Task ForcePasswordResetAsync(string keycloakUserId)
    {
        var token = await GetAdminTokenAsync();
        using var client = httpClientFactory.CreateClient();
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token);

        var payload = new { requiredActions = new[] { "UPDATE_PASSWORD" } };

        var response = await client.PatchAsJsonAsync(
            $"{_options.BaseUrl.TrimEnd('/')}/admin/realms/{_options.Realm}/users/{keycloakUserId}", payload);

        response.EnsureSuccessStatusCode();
    }

    /// <summary>Fetches Keycloak role representations for the given role names.</summary>
    private async Task<List<object>> ResolveRealmRolesAsync(HttpClient client, IEnumerable<string> roleNames)
    {
        var result = new List<object>();

        foreach (var name in roleNames)
        {
            var response = await client.GetAsync(
                $"{_options.BaseUrl.TrimEnd('/')}/admin/realms/{_options.Realm}/roles/{Uri.EscapeDataString(name)}");

            response.EnsureSuccessStatusCode();

            var doc = await JsonDocument.ParseAsync(await response.Content.ReadAsStreamAsync());
            var id = doc.RootElement.GetProperty("id").GetString();
            result.Add(new { id, name });
        }

        return result;
    }

    // ──────────────────────────────────────────────
    //  Identity Providers
    // ──────────────────────────────────────────────

    public async Task<List<IdentityProviderDto>> GetIdentityProvidersAsync()
    {
        var token = await GetAdminTokenAsync();
        using var client = httpClientFactory.CreateClient();
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token);

        var response = await client.GetAsync(
            $"{_options.BaseUrl.TrimEnd('/')}/admin/realms/{_options.Realm}/identity-provider/instances");

        response.EnsureSuccessStatusCode();

        var doc = await JsonDocument.ParseAsync(await response.Content.ReadAsStreamAsync());
        var providers = new List<IdentityProviderDto>();

        foreach (var element in doc.RootElement.EnumerateArray())
        {
            // Mirror Keycloak's login-page visibility: enabled, not hidden, not link-only.
            if (!element.TryGetProperty("enabled", out var enabled) ||
                !enabled.GetBoolean())
                continue;

            var config = element.TryGetProperty("config", out var c) ? c : default;
            if (GetConfigValue(config, "hideOnLoginPage") == "true") continue;
            if (GetConfigValue(config, "linkOnly") == "true") continue;

            var alias = element.TryGetProperty("alias", out var a) ? a.GetString() ?? string.Empty : string.Empty;
            var providerId = element.TryGetProperty("providerId", out var p) ? p.GetString() ?? string.Empty : string.Empty;
            var displayName = element.TryGetProperty("displayName", out var d) ? d.GetString() : null;

            providers.Add(new IdentityProviderDto(
                Alias: alias,
                ProviderId: providerId,
                // Fall back to the alias when no display name is set (e.g. org-scoped IdPs).
                DisplayName: string.IsNullOrEmpty(displayName) ? alias : displayName));
        }

        return providers;
    }

    private static string? GetConfigValue(JsonElement config, string key)
    {
        if (config.ValueKind != JsonValueKind.Object) return null;
        return config.TryGetProperty(key, out var value) ? value.GetString() : null;
    }

    // ──────────────────────────────────────────────
    //  Organization Management
    // ──────────────────────────────────────────────

    public async Task<KeycloakOrganization?> GetOrganizationAsync(string keycloakOrgId)
    {
        var token = await GetAdminTokenAsync();
        using var client = httpClientFactory.CreateClient();
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token);

        var response = await client.GetAsync(
            $"{_options.BaseUrl.TrimEnd('/')}/admin/realms/{_options.Realm}/organizations/{keycloakOrgId}");

        if (response.StatusCode == System.Net.HttpStatusCode.NotFound)
            return null;

        response.EnsureSuccessStatusCode();

        var doc = await JsonDocument.ParseAsync(await response.Content.ReadAsStreamAsync());
        return ParseOrganization(doc.RootElement);
    }

    public async Task<List<KeycloakOrganization>> GetAllOrganizationsAsync()
    {
        var token = await GetAdminTokenAsync();
        using var client = httpClientFactory.CreateClient();
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token);

        // Realm scale is small — one page of up to 100 organizations.
        var response = await client.GetAsync(
            $"{_options.BaseUrl.TrimEnd('/')}/admin/realms/{_options.Realm}/organizations?first=0&max=100");

        response.EnsureSuccessStatusCode();

        return ParseOrganizations(await JsonDocument.ParseAsync(await response.Content.ReadAsStreamAsync()));
    }

    public async Task<List<KeycloakOrganization>> GetUserOrganizationsAsync(string keycloakUserId)
    {
        // Me() calls this on every request — cache briefly (invalidated on membership changes).
        var cacheKey = UserOrgsCacheKey(keycloakUserId);
        if (cache.TryGetValue<List<KeycloakOrganization>>(cacheKey, out var cached))
            return cached!;

        var token = await GetAdminTokenAsync();
        using var client = httpClientFactory.CreateClient();
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token);

        // Keycloak 26 admin API: organizations associated with a user (member id = Keycloak user UUID).
        var response = await client.GetAsync(
            $"{_options.BaseUrl.TrimEnd('/')}/admin/realms/{_options.Realm}/organizations/members/{keycloakUserId}/organizations");

        response.EnsureSuccessStatusCode();

        var organizations =
            ParseOrganizations(await JsonDocument.ParseAsync(await response.Content.ReadAsStreamAsync()));

        cache.Set(cacheKey, organizations, TimeSpan.FromSeconds(60));
        return organizations;
    }

    private static List<KeycloakOrganization> ParseOrganizations(JsonDocument doc)
    {
        var organizations = new List<KeycloakOrganization>();

        foreach (var element in doc.RootElement.EnumerateArray())
        {
            var org = ParseOrganization(element);
            if (org is not null)
                organizations.Add(org);
        }

        return organizations;
    }

    public async Task<int> GetOrganizationMemberCountAsync(string keycloakOrgId)
    {
        var token = await GetAdminTokenAsync();
        using var client = httpClientFactory.CreateClient();
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token);

        var response = await client.GetAsync(
            $"{_options.BaseUrl.TrimEnd('/')}/admin/realms/{_options.Realm}/organizations/{keycloakOrgId}/members/count");

        // Older Keycloak versions may not expose /members/count — fall back to the members list.
        if (response.StatusCode == System.Net.HttpStatusCode.NotFound)
            return (await GetOrganizationMembersAsync(keycloakOrgId)).Count;

        response.EnsureSuccessStatusCode();

        // Per the Keycloak 26.2 admin REST API spec, this endpoint returns a raw
        // integer (int64) in the body — not an object with a "count" property.
        var doc = await JsonDocument.ParseAsync(await response.Content.ReadAsStreamAsync());
        return doc.RootElement.ValueKind == JsonValueKind.Number
            ? doc.RootElement.GetInt32()
            : 0;
    }

    public async Task SetUserTenantAttributeAsync(string keycloakUserId, string? keycloakOrgId)
    {
        var token = await GetAdminTokenAsync();
        using var client = httpClientFactory.CreateClient();
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token);

        var payload = new
        {
            attributes = new Dictionary<string, List<string>>
            {
                ["tenant_id"] = keycloakOrgId is null ? [] : [keycloakOrgId]
            }
        };

        var response = await client.PutAsJsonAsync(
            $"{_options.BaseUrl.TrimEnd('/')}/admin/realms/{_options.Realm}/users/{keycloakUserId}", payload);

        response.EnsureSuccessStatusCode();
    }

    /// <summary>Maps a Keycloak organization JSON element to a <see cref="KeycloakOrganization"/>.</summary>
    private static KeycloakOrganization? ParseOrganization(JsonElement element)
    {
        if (element.ValueKind != JsonValueKind.Object)
            return null;

        var id = element.TryGetProperty("id", out var idProp) ? idProp.GetString() ?? string.Empty : string.Empty;
        var name = element.TryGetProperty("name", out var nameProp) ? nameProp.GetString() ?? string.Empty : string.Empty;
        var enabled = element.TryGetProperty("enabled", out var enabledProp) && enabledProp.GetBoolean();

        var domains = new List<string>();
        if (element.TryGetProperty("domains", out var domainsProp) && domainsProp.ValueKind == JsonValueKind.Array)
        {
            foreach (var domain in domainsProp.EnumerateArray())
            {
                if (domain.TryGetProperty("name", out var domainName))
                    domains.Add(domainName.GetString() ?? string.Empty);
            }
        }

        return new KeycloakOrganization(id, name, enabled, domains);
    }

    public async Task<string> CreateOrganizationAsync(string name, string domain)
    {
        var token = await GetAdminTokenAsync();
        using var client = httpClientFactory.CreateClient();
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token);

        var payload = new
        {
            name,
            enabled = true,
            domains = new[] { new { name = domain } }
        };

        var response = await client.PostAsJsonAsync(
            $"{_options.BaseUrl.TrimEnd('/')}/admin/realms/{_options.Realm}/organizations", payload);

        var result = await response.Content.ReadAsStringAsync();
        logger.LogInformation($"Create org res: {result}");
        response.EnsureSuccessStatusCode();

        // Keycloak returns the org in the response body with an "id" field
        var doc = await JsonDocument.ParseAsync(await response.Content.ReadAsStreamAsync());
        return doc.RootElement.GetProperty("id").GetString()
               ?? throw new InvalidOperationException("Keycloak did not return an organization ID.");
    }

    public async Task UpdateOrganizationAsync(string keycloakOrgId, string name)
    {
        var token = await GetAdminTokenAsync();
        using var client = httpClientFactory.CreateClient();
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token);

        var payload = new { name };

        var response = await client.PutAsJsonAsync(
            $"{_options.BaseUrl.TrimEnd('/')}/admin/realms/{_options.Realm}/organizations/{keycloakOrgId}", payload);
        var result = await response.Content.ReadAsStringAsync();
        logger.LogInformation($"Update org res: {result}");
        response.EnsureSuccessStatusCode();
    }

    public async Task DeleteOrganizationAsync(string keycloakOrgId)
    {
        var token = await GetAdminTokenAsync();
        using var client = httpClientFactory.CreateClient();
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token);

        var response = await client.DeleteAsync(
            $"{_options.BaseUrl.TrimEnd('/')}/admin/realms/{_options.Realm}/organizations/{keycloakOrgId}");
        var result = await response.Content.ReadAsStringAsync();
        logger.LogInformation($"Delete org res: {result}");
        response.EnsureSuccessStatusCode();
    }

    public async Task<List<KeycloakOrgMember>> GetOrganizationMembersAsync(string keycloakOrgId)
    {
        var token = await GetAdminTokenAsync();
        using var client = httpClientFactory.CreateClient();
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token);

        var response = await client.GetAsync(
            $"{_options.BaseUrl.TrimEnd('/')}/admin/realms/{_options.Realm}/organizations/{keycloakOrgId}/members");

        response.EnsureSuccessStatusCode();

        var doc = await JsonDocument.ParseAsync(await response.Content.ReadAsStreamAsync());
        var members = new List<KeycloakOrgMember>();

        foreach (var element in doc.RootElement.EnumerateArray())
        {
            members.Add(new KeycloakOrgMember(
                Id: element.GetProperty("id").GetString() ?? string.Empty,
                Username: element.GetProperty("username").GetString() ?? string.Empty,
                Email: element.TryGetProperty("email", out var email) ? email.GetString() : null,
                FirstName: element.TryGetProperty("firstName", out var fn) ? fn.GetString() : null,
                LastName: element.TryGetProperty("lastName", out var ln) ? ln.GetString() : null
            ));
        }

        return members;
    }

    public async Task AddMemberToOrganizationAsync(string keycloakOrgId, string keycloakUserId)
    {
        var token = await GetAdminTokenAsync();
        using var client = httpClientFactory.CreateClient();
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token);

        var response = await client.PostAsync(
            $"{_options.BaseUrl.TrimEnd('/')}/admin/realms/{_options.Realm}/organizations/{keycloakOrgId}/members",
            JsonContent.Create(new { userId = keycloakUserId }));

        response.EnsureSuccessStatusCode();

        cache.Remove(UserOrgsCacheKey(keycloakUserId));
    }

    public async Task RemoveMemberFromOrganizationAsync(string keycloakOrgId, string keycloakUserId)
    {
        var token = await GetAdminTokenAsync();
        using var client = httpClientFactory.CreateClient();
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token);

        var response = await client.DeleteAsync(
            $"{_options.BaseUrl.TrimEnd('/')}/admin/realms/{_options.Realm}/organizations/{keycloakOrgId}/members/{keycloakUserId}");

        response.EnsureSuccessStatusCode();

        cache.Remove(UserOrgsCacheKey(keycloakUserId));
    }
}
