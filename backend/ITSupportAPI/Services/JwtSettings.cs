using Microsoft.IdentityModel.Tokens;

namespace ITSupportAPI.Services;

public sealed record JwtSettings(string Issuer, string Audience, SymmetricSecurityKey SigningKey)
{
    public const string SessionClaim = "session_version";
    internal static readonly object WebSocketToken = new();

    internal static JwtSettings Load(IHostEnvironment environment, IConfiguration config)
    {
        if (environment.IsEnvironment(Data.TestIsolation.EnvironmentName))
            return Create("it-support-tests", "it-support-tests", Environment.GetEnvironmentVariable("IT_SUPPORT_TEST_JWT"));

        var key = DeploymentConfiguration.ReadSecret(config["Jwt:KeyFile"]) ?? Environment.GetEnvironmentVariable("Jwt__Key");
        if (key is null && environment.IsDevelopment())
            key = new ConfigurationBuilder().AddUserSecrets<Program>(optional: true).Build()["Jwt:Key"];

        return Create(config["Jwt:Issuer"], config["Jwt:Audience"], key);
    }

    internal static JwtSettings Create(string? issuer, string? audience, string? encoded)
    {
        Span<byte> material = stackalloc byte[128];
        if (string.IsNullOrWhiteSpace(issuer) || string.IsNullOrWhiteSpace(audience) || encoded is null ||
            !Convert.TryFromBase64String(encoded, material, out var length) || length < 32 ||
            material[..length].ToArray().Distinct().Count() < 16)
        {
            throw new InvalidOperationException("JWT requires an issuer, an audience and a strong Base64 key containing at least 32 random bytes.");
        }

        return new JwtSettings(issuer, audience, new SymmetricSecurityKey(material[..length].ToArray()));
    }
}
