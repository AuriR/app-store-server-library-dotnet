using System.Collections.Specialized;
using System.Net.Http.Headers;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Web;
using Microsoft.Extensions.Logging;
using Microsoft.IdentityModel.JsonWebTokens;
using Microsoft.IdentityModel.Tokens;
using Mimo.AppStoreServerLibrary.Exceptions;
using Mimo.AppStoreServerLibrary.Models;

namespace Mimo.AppStoreServerLibrary;

/// <summary>
/// Create an App Store Server API client
/// </summary>
public class AppStoreServerApiClient
{
    #region Properties

    private static readonly Lazy<HttpClient> DefaultHttpClient = new(() => new HttpClient());
    private readonly HttpClient httpClient;
    private string appleApiToken;
    private readonly string _signingKey;
    private readonly string _keyId;
    private readonly string _issuerId;
    private readonly string _bundleId;
    private readonly AppStoreEnvironment _environment;
    private readonly ILogger _logger;

    /// <summary>
    /// To enable logging.
    /// </summary>
    public bool LoggingEnabled { get; set; } = false;

    #endregion

    #region ctors

    /// <summary>
    /// Create an App Store Server API client
    /// </summary>
    /// <param name="signingKey">Your private key downloaded from App Store Connect</param>
    /// <param name="keyId">Your private key ID from App Store Connect</param>
    /// <param name="issuerId">Your issuer ID from the Keys page in App Store Connect</param>
    /// <param name="bundleId">Your app's bundle ID</param>
    /// <param name="environment">The environment to target</param>
    /// <param name="httpClient">An optional HttpClient instance to use for requests</param>
    /// <param name="logger">An optional logger so you can see calls being made and errors occurring</param>
    public AppStoreServerApiClient(
        string signingKey,
        string keyId,
        string issuerId,
        string bundleId,
        AppStoreEnvironment environment,
        HttpClient? httpClient = null,
        ILogger logger = null
    )
    {
        _signingKey = signingKey;
        _keyId = keyId;
        _issuerId = issuerId;
        _bundleId = bundleId;
        _environment = environment;
        this.httpClient = httpClient ?? DefaultHttpClient.Value;
        _logger = logger;
    }

    /// <summary>
    /// Create an App Store Server API client
    /// </summary>
    /// <param name="signingKey">Your private key downloaded from App Store Connect</param>
    /// <param name="keyId">Your private key ID from App Store Connect</param>
    /// <param name="issuerId">Your issuer ID from the Keys page in App Store Connect</param>
    /// <param name="bundleId">Your app's bundle ID</param>
    /// <param name="environment">The environment to target</param>
    /// <param name="httpClient">An optional HttpClient instance to use for requests</param>
    /// <param name="logger">An optional logger so you can see calls being made and errors occurring</param>
    /// <param name="pregeneratedAppleApiKey">AN optional pre-generated Apple API key, in case you have to generate your API keys on Windows and deploy to Azure Windows, which doesn't fully support certain encryption packages</param>
    public AppStoreServerApiClient(
        string signingKey,
        string keyId,
        string issuerId,
        string bundleId,
        AppStoreEnvironment environment,
        HttpClient? httpClient = null,
        ILogger logger = null,
        string pregeneratedAppleApiKey = null
    )
    {
        _signingKey = signingKey;
        _keyId = keyId;
        _issuerId = issuerId;
        _bundleId = bundleId;
        _environment = environment;
        this.httpClient = httpClient ?? DefaultHttpClient.Value;
        _logger = logger;
        appleApiToken = pregeneratedAppleApiKey;
    }

    /// <summary>
    /// Create an App Store Server API client
    /// </summary>
    /// <param name="signingKey">Your private key downloaded from App Store Connect</param>
    /// <param name="keyId">Your private key ID from App Store Connect</param>
    /// <param name="issuerId">Your issuer ID from the Keys page in App Store Connect</param>
    /// <param name="bundleId">Your app's bundle ID</param>
    /// <param name="environment">The environment to target</param>
    /// <param name="httpClient">An optional HttpClient instance to use for requests</param>
    public AppStoreServerApiClient(
        string signingKey,
        string keyId,
        string issuerId,
        string bundleId,
        AppStoreEnvironment environment,
        HttpClient? httpClient = null
    )
    {
        _signingKey = signingKey;
        _keyId = keyId;
        _issuerId = issuerId;
        _bundleId = bundleId;
        _environment = environment;
        this.httpClient = httpClient ?? DefaultHttpClient.Value;
    }

    #endregion

    #region API Call Handling

    /// <summary>
    /// Get the statuses for all of a customer’s auto-renewable subscriptions in your app.
    /// </summary>
    /// <param name="transactionId"> The identifier of a transaction that belongs to the customer, and which may be an original transaction identifier</param>
    /// <returns>The status for all the customer’s subscriptions, organized by their subscription group identifier.</returns>
    public Task<SubscriptionStatusResponse> GetAllSubscriptionStatuses(string transactionId)
    {
        //Call to https://developer.apple.com/documentation/appstoreserverapi/get_all_subscription_statuses

        string path = $"/inApps/v1/subscriptions/{transactionId}";

        return this.MakeRequest<SubscriptionStatusResponse>(path, HttpMethod.Get)!;
    }

    /// <summary>
    /// Get a list of notifications that the App Store server attempted to send to your server.
    /// </summary>
    /// <returns>A list of notifications and their attempts</returns>
    public Task<NotificationHistoryResponse?> GetNotificationHistory(
        NotificationHistoryRequest notificationHistoryRequest,
        string paginationToken = ""
    )
    {
        //Call to https://developer.apple.com/documentation/appstoreserverapi/get_notification_history
        Dictionary<string, string> queryParameters = new();
        if (!string.IsNullOrEmpty(paginationToken))
        {
            queryParameters.Add("paginationToken", paginationToken);
        }

        const string path = "/inApps/v1/notifications/history";

        return this.MakeRequest<NotificationHistoryResponse>(
            path,
            HttpMethod.Post,
            queryParameters,
            notificationHistoryRequest
        );
    }

    /// <summary>
    /// Get a customer’s in-app purchase transaction history for your app.
    /// </summary>
    /// <returns>A list of transactions associated with the provided Transaction ID</returns>
    public Task<TransactionHistoryResponse?> GetTransactionHistory(string transactionId, string revisionToken = "")
    {
        //Call to https://developer.apple.com/documentation/appstoreserverapi/get_transaction_history
        Dictionary<string, string> queryParameters = new();
        if (!string.IsNullOrEmpty(revisionToken))
        {
            queryParameters.Add("revision", revisionToken);
        }

        string path = $"/inApps/v2/history/{transactionId}";

        return this.MakeRequest<TransactionHistoryResponse>(path, HttpMethod.Get, queryParameters);
    }

    /// <summary>
    /// Send consumption information about a consumable in-app purchase to the App Store after your server receives a consumption request notification.
    /// </summary>
    /// <param name="transactionId">The transaction identifier for which you're providing consumption information. You receive this identifier in the CONSUMPTION_REQUEST notification the App Store sends to your server.</param>
    /// <param name="consumptionRequest">The request body containing consumption information.</param>
    /// <exception cref="ApiException">Thrown when a response indicates the request could not be processed</exception>
    /// <remarks>
    /// See <see href="https://developer.apple.com/documentation/appstoreserverapi/send_consumption_information">Send Consumption Information</see>
    /// </remarks>
    public Task SendConsumptionData(string transactionId, ConsumptionRequest consumptionRequest)
    {
        string path = $"/inApps/v1/transactions/consumption/{transactionId}";

        return this.MakeRequest<object?>(path, HttpMethod.Put, null, consumptionRequest, false);
    }

    /// <summary>
    /// Get information about a single transaction for your app.
    /// </summary>
    /// <param name="transactionId">The identifier of a transaction that belongs to the customer, and which may be an original transaction identifier.</param>
    /// <exception cref="ApiException">Thrown when a response indicates the request could not be processed</exception>
    /// <remarks>
    /// See <see href="https://developer.apple.com/documentation/appstoreserverapi/get-v1-transactions-_transactionid_">Get Transaction Info</see>
    /// </remarks>
    public Task<TransactionInfoResponse?> GetTransactionInfo(string transactionId)
    {
        string path = $"/inApps/v1/transactions/{transactionId}";

        return this.MakeRequest<TransactionInfoResponse>(path, HttpMethod.Get);
    }

    /// <summary>
    /// Get a customer’s in-app purchases from a receipt using the order ID.
    /// </summary>
    /// <param name="orderId">The order ID for in-app purchases that belong to the customer.</param>
    /// <exception cref="ApiException">Thrown when a response indicates the request could not be processed</exception>
    /// <remarks>
    /// See <see href="https://developer.apple.com/documentation/appstoreserverapi/get-v1-lookup-_orderid_">Look Up Order ID</see>
    /// </remarks>
    public Task<OrderLookupResponse> LookUpOrderId(string orderId)
    {
        string path = $"/inApps/v1/lookup/{orderId}";

        return this.MakeRequest<OrderLookupResponse>(path, HttpMethod.Get)!;
    }

    /// <summary>
    /// Returns a signed JWT token that can be used to make requests to the App Store Server API directly.
    /// </summary>
    public string GetApiToken()
    {
        if (LoggingEnabled)
            _logger?.LogDebug(
                $"{nameof(AppStoreServerApiClient)} {nameof(GetApiToken)}: Importing from PEM with string '{_signingKey}'"
            );
        try
        {
            var prvKey = ECDsa.Create();
            prvKey.ImportFromPem(_signingKey);

            var securityDescriptor = new SecurityTokenDescriptor
            {
                IssuedAt = DateTime.UtcNow,
                Expires = DateTime.UtcNow.AddHours(1),
                Claims = new Dictionary<string, object>
                {
                    { "iss", _issuerId },
                    { "aud", "appstoreconnect-v1" },
                    { "bid", _bundleId },
                },
                TokenType = "JWT",
            };

            var securityKey = new ECDsaSecurityKey(prvKey) { KeyId = _keyId };

            securityDescriptor.SigningCredentials = new SigningCredentials(securityKey, "ES256");

            appleApiToken = new JsonWebTokenHandler().CreateToken(securityDescriptor);
            return appleApiToken;
        }
        catch (Exception ex)
        {
            if (LoggingEnabled)
                _logger?.LogError(
                    ex.GetBaseException(),
                    $"{nameof(AppStoreServerApiClient)} {nameof(GetApiToken)}: Importing failed. If this works locally but not when hosted, try a pre-generated token."
                );
            throw;
        }
    }

    private async Task<TReturn?> MakeRequest<TReturn>(
        string path,
        HttpMethod method,
        Dictionary<string, string>? queryParameters = null,
        object? body = null,
        bool fetchResponse = true
    )
        where TReturn : class
    {
        UriBuilder builder = new(_environment.BaseUrl) { Path = path };

        if (LoggingEnabled)
            _logger?.LogInformation(
                $"{nameof(AppStoreServerApiClient)} {nameof(MakeRequest)}: Will make request: {builder.Uri}"
            );

        if (queryParameters != null && queryParameters.Any())
        {
            NameValueCollection query = HttpUtility.ParseQueryString(builder.Query);

            foreach (KeyValuePair<string, string> param in queryParameters)
            {
                query[param.Key] = param.Value;
            }

            builder.Query = query.ToString();
        }

        var jsonOptions = new JsonSerializerOptions { PropertyNamingPolicy = JsonNamingPolicy.CamelCase };

        try
        {
            HttpResponseMessage httpResponse;

            if (method == HttpMethod.Get)
            {
                var request = new HttpRequestMessage(HttpMethod.Get, builder.Uri);
                request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", appleApiToken);
                if (LoggingEnabled)
                    _logger?.LogInformation(
                        $"{nameof(AppStoreServerApiClient)} {nameof(MakeRequest)}: GET {builder.Uri}"
                    );
                httpResponse = await this.httpClient.SendAsync(request);
            }
            else if (method == HttpMethod.Post)
            {
                var request = new HttpRequestMessage(HttpMethod.Post, builder.Uri);
                request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", appleApiToken);
                request.Content = new StringContent(
                    JsonSerializer.Serialize(body, jsonOptions),
                    Encoding.UTF8,
                    "application/json"
                );
                if (LoggingEnabled)
                    _logger?.LogInformation(
                        $"{nameof(AppStoreServerApiClient)} {nameof(MakeRequest)}: POST {builder.Uri}"
                    );
                httpResponse = await this.httpClient.SendAsync(request);
            }
            else if (method == HttpMethod.Put)
            {
                var request = new HttpRequestMessage(HttpMethod.Put, builder.Uri);
                request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", appleApiToken);
                request.Content = new StringContent(
                    JsonSerializer.Serialize(body, jsonOptions),
                    Encoding.UTF8,
                    "application/json"
                );
                if (LoggingEnabled)
                    _logger?.LogInformation(
                        $"{nameof(AppStoreServerApiClient)} {nameof(MakeRequest)}: PUT {builder.Uri}"
                    );
                httpResponse = await this.httpClient.SendAsync(request);
            }
            else
            {
                throw new NotSupportedException($"Method {method} not supported");
            }

            if (LoggingEnabled)
                _logger?.LogInformation(
                    $"{nameof(AppStoreServerApiClient)} {nameof(MakeRequest)}: Response Code: {httpResponse.StatusCode}"
                );
            string responseContent = await httpResponse.Content.ReadAsStringAsync();

            if (httpResponse.IsSuccessStatusCode)
            {
                return fetchResponse ? JsonSerializer.Deserialize<TReturn>(responseContent, jsonOptions) : null;
            }

            var error = JsonSerializer.Deserialize<ErrorResponse>(responseContent, jsonOptions);

            throw new ApiException(httpResponse.StatusCode, error);
        }
        catch (HttpRequestException ex)
        {
            throw new ApiException(ex.StatusCode, null, ex);
        }
    }

    #endregion

    #region Utility

    /// <summary>
    /// For exporting the API key to a string format that can be used in other environments. Azure Windows app services have problems with the PEM format, so this method is provided to generate a string that can be used directly. Run this from Windows and
    /// then hard-coded in GetApiToken.
    /// </summary>
    /// <returns></returns>
    public string GenerateApiTokenStringForExport(string base64EncodedCertWithoutBeginEndWrappers)
    {
        // Use a more robust approach for parsing PEM keys that works better on Azure Windows
        var prvKey = ECDsa.Create(ECCurve.NamedCurves.nistP256);
        var keyBytes = Convert.FromBase64String(base64EncodedCertWithoutBeginEndWrappers);
        prvKey.ImportPkcs8PrivateKey(keyBytes, out _);

        var securityDescriptor = new SecurityTokenDescriptor
        {
            IssuedAt = DateTime.UtcNow,
            Expires = DateTime.UtcNow.AddHours(1),
            Claims = new Dictionary<string, object>
            {
                { "iss", _issuerId },
                { "aud", "appstoreconnect-v1" },
                { "bid", _bundleId },
            },
            TokenType = "JWT",
        };

        var securityKey = new ECDsaSecurityKey(prvKey) { KeyId = _keyId };

        securityDescriptor.SigningCredentials = new SigningCredentials(securityKey, "ES256");

        return new JsonWebTokenHandler().CreateToken(securityDescriptor);
    }

    /// <summary>
    /// Manually parse a PEM-formatted private key to extract the raw key bytes.
    /// This provides better compatibility with Azure App Service Windows environments.
    /// </summary>
    private byte[] ParsePemPrivateKey(string pemKey)
    {
        const string beginPrivateKey = "-----BEGIN PRIVATE KEY-----";
        const string endPrivateKey = "-----END PRIVATE KEY-----";

        var start = pemKey.IndexOf(beginPrivateKey, StringComparison.Ordinal);
        if (start == -1)
        {
            throw new ArgumentException("Invalid PEM format: BEGIN PRIVATE KEY not found", nameof(pemKey));
        }

        start += beginPrivateKey.Length;
        var end = pemKey.IndexOf(endPrivateKey, start, StringComparison.Ordinal);
        if (end == -1)
        {
            throw new ArgumentException("Invalid PEM format: END PRIVATE KEY not found", nameof(pemKey));
        }

        var base64Key = pemKey.Substring(start, end - start).Replace("\r", "").Replace("\n", "").Replace(" ", "");

        try
        {
            return Convert.FromBase64String(base64Key);
        }
        catch (FormatException ex)
        {
            if (LoggingEnabled)
                _logger?.LogError($"Base64 decoding failed. Error: {ex.GetBaseException().Message}");
            throw new ArgumentException("Invalid PEM format: Base64 decoding failed", nameof(pemKey), ex);
        }
    }

    #endregion
}
