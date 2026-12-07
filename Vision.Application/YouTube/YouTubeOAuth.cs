using System.Security.Cryptography;
using System.Text;

namespace Vision.Application.YouTube;

// Helpers purs du flux OAuth bureau : PKCE (RFC 7636), URL d'autorisation,
// corps des requetes de jetons et lecture de la redirection locale.
public static class YouTubeOAuth
{
    public const string AuthorizationEndpoint = "https://accounts.google.com/o/oauth2/v2/auth";
    public const string TokenEndpoint = "https://oauth2.googleapis.com/token";
    public const string UploadScope = "https://www.googleapis.com/auth/youtube.upload";

    // Verificateur aleatoire (43 caracteres base64url, sans remplissage)
    public static string GenerateVerifier()
    {
        var bytes = RandomNumberGenerator.GetBytes(32);
        return ToBase64Url(bytes);
    }

    // Defi S256 : base64url(sha256(verificateur en ASCII)), sans remplissage
    public static string ComputeChallenge(string verifier)
    {
        var hash = SHA256.HashData(Encoding.ASCII.GetBytes(verifier));
        return ToBase64Url(hash);
    }

    public static string BuildAuthorizationUrl(string clientId, string redirectUri, string codeChallenge, string state)
    {
        var values = new Dictionary<string, string>
        {
            ["client_id"] = clientId,
            ["redirect_uri"] = redirectUri,
            ["response_type"] = "code",
            ["scope"] = UploadScope,
            ["code_challenge"] = codeChallenge,
            ["code_challenge_method"] = "S256",
            ["state"] = state,
            ["access_type"] = "offline",
            ["prompt"] = "consent"
        };
        return AuthorizationEndpoint + "?" + FormEncode(values);
    }

    // Corps du premier echange code -> jetons
    public static string BuildCodeExchangeBody(string code, string clientId, string clientSecret,
        string codeVerifier, string redirectUri) =>
        FormEncode(new Dictionary<string, string>
        {
            ["code"] = code,
            ["client_id"] = clientId,
            ["client_secret"] = clientSecret,
            ["code_verifier"] = codeVerifier,
            ["grant_type"] = "authorization_code",
            ["redirect_uri"] = redirectUri
        });

    // Corps de l'actualisation du jeton d'acces
    public static string BuildRefreshBody(string refreshToken, string clientId, string clientSecret) =>
        FormEncode(new Dictionary<string, string>
        {
            ["refresh_token"] = refreshToken,
            ["client_id"] = clientId,
            ["client_secret"] = clientSecret,
            ["grant_type"] = "refresh_token"
        });

    // Lecture de la requete de redirection : code + state, ou erreur explicite
    public sealed record CallbackResult(string? Code, string? State, string? Error);

    public static CallbackResult ParseCallback(string urlOrQuery)
    {
        var query = urlOrQuery;
        var question = query.IndexOf('?');
        if (question >= 0) query = query[(question + 1)..];
        var fragment = query.IndexOf('#');
        if (fragment >= 0) query = query[..fragment];

        string? code = null, state = null, error = null;
        foreach (var pair in query.Split('&', StringSplitOptions.RemoveEmptyEntries))
        {
            var eq = pair.IndexOf('=');
            if (eq < 0) continue;
            var key = Uri.UnescapeDataString(pair[..eq].Replace('+', ' '));
            var value = Uri.UnescapeDataString(pair[(eq + 1)..].Replace('+', ' '));
            switch (key)
            {
                case "code": code = value; break;
                case "state": state = value; break;
                case "error": error = value; break;
            }
        }
        return new CallbackResult(code, state, error);
    }

    private static string FormEncode(IReadOnlyDictionary<string, string> values) =>
        string.Join("&", values.Select(pair =>
            $"{Uri.EscapeDataString(pair.Key)}={Uri.EscapeDataString(pair.Value)}"));

    private static string ToBase64Url(byte[] bytes) =>
        Convert.ToBase64String(bytes).TrimEnd('=').Replace('+', '-').Replace('/', '_');
}
