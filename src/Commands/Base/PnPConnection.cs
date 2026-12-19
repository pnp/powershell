using Microsoft.Identity.Client;
using Microsoft.Identity.Client.Extensions.Msal;
using Microsoft.SharePoint.Client;
using PnP.Core.Services;
using PnP.Framework;
using PnP.Framework.Diagnostics;
using PnP.Framework.Utilities.Context;
using PnP.PowerShell.Commands.Enums;
using PnP.PowerShell.Commands.Model;
using PnP.PowerShell.Commands.Utilities;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Management.Automation;
using System.Management.Automation.Host;
using System.Net;
using System.Net.Http;
using System.Reflection;
using System.Security.Cryptography;
using System.Security.Cryptography.X509Certificates;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using TextCopy;
using Resources = PnP.PowerShell.Commands.Properties.Resources;

namespace PnP.PowerShell.Commands.Base
{
    public class PnPConnection
    {
        #region Constants

        /// <summary>
        /// ClientId of the application registered in Azure Active Directory which should be used for the device oAuth flow
        /// </summary>
        internal const string PnPManagementShellClientId = "31359c7f-bd7e-475c-86db-fdb8c937548e";
        internal const string AzureManagementShellClientId = "1950a258-227b-4e31-a9cf-717495945fc2";

        #endregion

        #region Properties

        /// <summary>
        /// Returns a reusable HTTPClient that can be used to make HTTP calls on this connection instance
        /// </summary>
        internal HttpClient HttpClient => Framework.Http.PnPHttpClient.Instance.GetHttpClient();

        private PnPContext _pnpContext { get; set; }

        internal PnPContext PnPContext
        {
            get
            {
                if (_pnpContext == null && Context != null)
                {
                    _pnpContext = PnPCoreSdk.Instance.GetPnPContext(Context);
                }
                return _pnpContext;
            }
        }
        /// <summary>
        /// User Agent identifier to use on all connections being made to the APIs
        /// </summary>
        internal string UserAgent { get; set; }

        internal static Framework.AuthenticationManager CachedAuthenticationManager { get; set; }

        /// <summary>
        /// Identifier set on the SharePoint ClientContext as the ClientTag to identify the source of the requests to SharePoint
        /// </summary>
        internal string PnPVersionTag { get; set; }

        internal static List<ClientContext> ContextCache { get; set; }

        /// <summary>
        /// Indicates the method used to establish a connection for the authentication
        /// </summary>
        public ConnectionMethod ConnectionMethod { get; set; }

        /// <summary>
        /// Connection instance which is set by connecting without -ReturnConnection
        /// </summary>
        public static PnPConnection Current { get; internal set; }

        public ConnectionType ConnectionType { get; protected set; }

        /// <summary>
        /// Indication for telemetry through which method a connection has been established
        /// </summary>
        public InitializationType InitializationType { get; protected set; }

        public PSCredential PSCredential { get; protected set; }

        /// <summary>
        /// ClientId under which the connection has been made
        /// </summary>
        public string ClientId { get; protected set; }

        /// <summary>
        /// ClientSecret used to set up the connection
        /// </summary>
        public string ClientSecret { get; protected set; }

        /// <summary>
        /// Static access token used to set up the connection
        /// </summary>
        internal string AccessToken { get; private set; }

        /// <summary>
        /// Url of the SharePoint Online site to connect to
        /// </summary>
        public string Url { get; protected set; }

        /// <summary>
        /// Url of the SharePoint Online Admin center to use. If omitted, it will try to automatically determine this.
        /// </summary>
        public string TenantAdminUrl { get; protected set; }

        /// <summary>
        /// Certificate used to set up the connection
        /// </summary>
        public X509Certificate2 Certificate { get; internal set; }

        /// <summary>
        /// Boolean indicating if when using Disconnect-PnPOnline to destruct this PnPConnection instance, if the certificate file should be deleted from C:\ProgramData\Microsoft\Crypto\RSA\MachineKeys
        /// </summary>
        public bool DeleteCertificateFromCacheOnDisconnect { get; internal set; }

        /// <summary>
        /// ClientContext to use to execute Client Side Object Model (CSOM) requests
        /// </summary>
        public ClientContext Context { get; set; }

        /// <summary>
        /// Tenant name to which the connection exists
        /// </summary>
        public string Tenant { get; set; }

        /// <summary>
        /// If applicable, will return the object/principal ID of the User Assigned Managed Identity that is being used for this connection
        /// </summary>
        public string UserAssignedManagedIdentityObjectId { get; set; }
        /// <summary>
        /// If applicable, will return the client ID of the User Assigned Managed Identity that is being used for this connection
        /// </summary>
        public string UserAssignedManagedIdentityClientId { get; set; }

        /// <summary>
        /// If applicable, will return the Azure Resource ID of the User Assigned Managed Identity that is being used for this connection
        /// </summary>
        public string UserAssignedManagedIdentityAzureResourceId { get; set; }

        /// <summary>
        /// Type of Azure cloud to connect to
        /// </summary>
        public AzureEnvironment AzureEnvironment { get; set; } = AzureEnvironment.Production;

        internal PnP.Framework.AuthenticationManager AuthenticationManager { get; set; }

        internal AppOnlyTokenCache PersistedAppOnlyTokenCache { get; set; }

        private string _graphEndPoint;
        /// <summary>
        private static readonly string[] errorActionSourceArray = ["stop", "ignore", "silentlycontinue"];
        #endregion

        #region Creators
        internal static PnPConnection CreateWithAccessToken(Uri url, string accessToken, string tenantAdminUrl, AzureEnvironment azureEnvironment = AzureEnvironment.Production)
        {
            using (var authManager = new PnP.Framework.AuthenticationManager(new System.Net.NetworkCredential("", accessToken).SecurePassword))
            {
                PnPClientContext context = null;
                ConnectionType connectionType = ConnectionType.O365;
                if (url != null)
                {
                    context = PnPClientContext.ConvertFrom(authManager.GetContext(url.ToString()));
                    context.ApplicationName = Resources.ApplicationName;
                    context.DisableReturnValueCache = true;
                    context.ExecutingWebRequest += (sender, e) =>
                    {
                        e.WebRequestExecutor.WebRequest.UserAgent = $"NONISV|SharePointPnP|PnPPS/{((AssemblyFileVersionAttribute)Assembly.GetExecutingAssembly().GetCustomAttribute(typeof(AssemblyFileVersionAttribute))).Version} ({System.Environment.OSVersion.VersionString})";
                    };
                    if (IsTenantAdminSite(context))
                    {
                        connectionType = ConnectionType.TenantAdmin;
                    }
                }

                var connection = new PnPConnection(context, connectionType, null, url != null ? url.ToString() : null, tenantAdminUrl, PnPPSVersionTag, InitializationType.Token)
                {
                    AccessToken = accessToken,
                    ConnectionMethod = ConnectionMethod.AccessToken,
                    AzureEnvironment = azureEnvironment,
                    // The token only AuthenticationManager backing this context carries no cloud, so its Graph endpoint would otherwise resolve to the commercial one.
                    _graphEndPoint = GetGraphEndPoint(azureEnvironment)
                };
                return connection;
            }
        }

        internal static PnPConnection CreateWithACSAppOnly(Uri url, string realm, string clientId, string clientSecret, string tenantAdminUrl, AzureEnvironment azureEnvironment = AzureEnvironment.Production)
        {
            ConnectionType connectionType;
            PnPClientContext context = null;

            if (url != null)
            {
                PnP.Framework.AuthenticationManager authManager = null;
                if (PnPConnection.CachedAuthenticationManager != null)
                {
                    authManager = PnPConnection.CachedAuthenticationManager;
                    PnPConnection.CachedAuthenticationManager = null;
                }
                else
                {
                    authManager = new PnP.Framework.AuthenticationManager();
                }
                using (authManager)
                {
                    if (realm == null)
                    {
                        realm = GetRealmFromTargetUrl(url);

                        if (realm == null)
                        {
                            throw new Exception($"Could not determine realm for the target site '{url}'. Please validate that a site exists at this URL.");
                        }
                    }

                    if (url.DnsSafeHost.Contains("spoppe.com"))
                    {
                        context = PnPClientContext.ConvertFrom(authManager.GetACSAppOnlyContext(url.ToString(), realm, clientId, clientSecret, acsHostUrl: "windows-ppe.net", globalEndPointPrefix: "login"));
                    }
                    else
                    {
                        context = PnPClientContext.ConvertFrom(authManager.GetACSAppOnlyContext(url.ToString(), realm, clientId, clientSecret, acsHostUrl: Framework.AuthenticationManager.GetACSEndPoint(azureEnvironment), globalEndPointPrefix: Framework.AuthenticationManager.GetACSEndPointPrefix(azureEnvironment)));
                    }
                    context.ApplicationName = Resources.ApplicationName;
                    context.DisableReturnValueCache = true;
                    connectionType = ConnectionType.O365;
                    context.ExecutingWebRequest += (sender, e) =>
                    {
                        e.WebRequestExecutor.WebRequest.UserAgent = $"NONISV|SharePointPnP|PnPPS/{((AssemblyFileVersionAttribute)Assembly.GetExecutingAssembly().GetCustomAttribute(typeof(AssemblyFileVersionAttribute))).Version} ({System.Environment.OSVersion.VersionString})";
                    };
                    if (IsTenantAdminSite(context))
                    {
                        connectionType = ConnectionType.TenantAdmin;
                    }
                }
            }
            else
            {
                connectionType = ConnectionType.O365;
            }

            var spoConnection = new PnPConnection(context, connectionType, null, clientId, clientSecret, url?.ToString(), tenantAdminUrl, PnPPSVersionTag, InitializationType.ClientIDSecret)
            {
                Tenant = realm,
                AzureEnvironment = azureEnvironment
            };

            return spoConnection;
        }

        internal static PnPConnection CreateWithDeviceLogin(Cmdlet cmdlet, string clientId, string url, string tenantId, CmdletMessageWriter messageWriter, AzureEnvironment azureEnvironment, CancellationTokenSource cancellationTokenSource, bool persistLogin, System.Management.Automation.Host.PSHost host, string ErrorActionSetting = null)
        {
            var cacheUrl = !string.IsNullOrEmpty(url) ? url : GetDefaultTokenCacheUrl(azureEnvironment);
            if (persistLogin)
            {
                EnableCaching(cacheUrl, clientId);
            }
            if (CacheEnabled(cacheUrl, clientId))
            {
                if (!errorActionSourceArray.Contains(ErrorActionSetting.ToLowerInvariant()))
                {
                    messageWriter.LogDebug("Connecting using token cache. See https://pnp.github.io/powershell/articles/persistedlogin.html for more information.");
                }
            }

            Framework.AuthenticationManager authManager = null;
            if (CachedAuthenticationManager != null)
            {
                authManager = CachedAuthenticationManager;
                CachedAuthenticationManager = null;
            }
            else
            {
                authManager = Framework.AuthenticationManager.CreateWithDeviceLogin(clientId, tenantId, (deviceCodeResult) =>
                {
                    if (PSUtility.IsAzureCloudShell())
                    {
                        messageWriter.LogWarning($"\n\nTo sign in, use a web browser to open the page {deviceCodeResult.VerificationUrl} and enter the code {deviceCodeResult.UserCode} to authenticate.\n\n");
                    }
                    else
                    {
                        var copiedToClipboard = true;
                        try
                        {
                            ClipboardService.SetText(deviceCodeResult.UserCode);
                        }
                        catch
                        {
                            copiedToClipboard = false;
                        }

                        var browserOpened = true;
                        try
                        {
                            BrowserHelper.OpenBrowserForInteractiveLogin(deviceCodeResult.VerificationUrl, BrowserHelper.FindFreeLocalhostRedirectUri(), cancellationTokenSource);
                        }
                        catch
                        {
                            browserOpened = false;
                        }

                        if (copiedToClipboard && browserOpened)
                        {
                            messageWriter.LogWarning($"\n\nCode {deviceCodeResult.UserCode} has been copied to your clipboard and a new tab in the browser has been opened. Please paste this code in there and proceed.\n\n");
                        }
                        else
                        {
                            messageWriter.LogWarning($"\n\nOpen a browser, navigate to {deviceCodeResult.VerificationUrl} and authenticate using code {deviceCodeResult.UserCode} to proceed.\n\n");
                        }
                    }

                    return Task.FromResult(0);
                }, azureEnvironment, tokenCacheCallback: async (tokenCache) =>
                {
                    await MSALCacheHelper(tokenCache, cacheUrl, clientId);
                });
            }

            if (string.IsNullOrEmpty(url))
            {
                authManager.GetAccessTokenAsync([$"https://{GetGraphEndPoint(azureEnvironment)}/.default"], cancellationTokenSource.Token).GetAwaiter().GetResult();
                return new PnPConnection(null, ConnectionType.O365, null, null, null, PnPPSVersionTag, InitializationType.DeviceLogin)
                {
                    ConnectionMethod = ConnectionMethod.DeviceLogin,
                    AuthenticationManager = authManager,
                    ClientId = clientId,
                    Tenant = tenantId,
                    AzureEnvironment = azureEnvironment,
                    _graphEndPoint = GetGraphEndPoint(azureEnvironment)
                };
            }

            using (authManager)
            {
                try
                {
                    var clientContext = authManager.GetContext(url.ToString(), cancellationTokenSource.Token);
                    var context = PnPClientContext.ConvertFrom(clientContext);
                    context.ExecutingWebRequest += (sender, e) =>
                    {
                        e.WebRequestExecutor.WebRequest.UserAgent = $"NONISV|SharePointPnP|PnPPS/{((AssemblyFileVersionAttribute)Assembly.GetExecutingAssembly().GetCustomAttribute(typeof(AssemblyFileVersionAttribute))).Version} ({System.Environment.OSVersion.VersionString})";
                    };
                    var connectionType = ConnectionType.O365;

                    var spoConnection = new PnPConnection(context, connectionType, null, clientId, null, url.ToString(), null, PnPPSVersionTag, InitializationType.DeviceLogin)
                    {
                        ConnectionMethod = ConnectionMethod.DeviceLogin,
                        AzureEnvironment = azureEnvironment
                    };
                    spoConnection.AuthenticationManager = authManager;
                    return spoConnection;
                }
                catch (Microsoft.Identity.Client.MsalServiceException msalServiceException)
                {
                    if (msalServiceException.Message.StartsWith("AADSTS50059:"))
                    {
                        cancellationTokenSource.Cancel();
                        throw new Exception("Default authentication request failed. Please specify the -Tenant parameter with either the tenant id or hostname to authenticate.");
                    }
                    else
                    {
                        throw;
                    }
                }
            }
        }

        internal static PnPConnection CreateWithCert(Cmdlet cmdlet, Uri url, string clientId, string tenant, string tenantAdminUrl, AzureEnvironment azureEnvironment, X509Certificate2 certificate, bool persistLogin, bool certificateFromFile = false, string ErrorActionSetting = null)
        {
            var cacheUrl = url?.ToString() ?? GetDefaultTokenCacheUrl(azureEnvironment);
            var cacheEnabled = ResolveAppOnlyCacheUsage(cmdlet, url, persistLogin, () => CacheEnabled(cacheUrl, clientId, true));
            if (cacheEnabled && !errorActionSourceArray.Contains(ErrorActionSetting.ToLowerInvariant()))
            {
                WriteCacheEnabledMessage(cmdlet);
            }

            AppOnlyTokenCache cacheHelper = null;
            Action<ITokenCache> tokenCacheCallback = null;
            if (cacheEnabled)
            {
                tokenCacheCallback = tokenCache =>
                {
                    try
                    {
                        var appOnlyCache = new AppOnlyTokenCache(GetTokenCacheStorageProperties(cacheUrl, clientId, appOnly: true));
                        appOnlyCache.VerifyPersistence();
                        appOnlyCache.RegisterCache(tokenCache);
                        cacheHelper = appOnlyCache;
                    }
                    catch (MsalCachePersistenceException ex)
                    {
                        if (persistLogin)
                        {
                            cmdlet.ThrowTerminatingError(new ErrorRecord(new InvalidOperationException(Resources.PersistedLoginSecureStorageUnavailable, ex), "PersistedLoginSecureStorageUnavailable", ErrorCategory.ResourceUnavailable, url));
                        }
                        cmdlet.WriteWarning(Resources.PersistedLoginSecureStorageWarning);
                    }
                };
            }

            Framework.AuthenticationManager authManager = null;
            if (CachedAuthenticationManager != null && !cacheEnabled)
            {
                authManager = CachedAuthenticationManager;
                CachedAuthenticationManager = null;
            }
            else
            {
                CachedAuthenticationManager = null;
                authManager = Framework.AuthenticationManager.CreateWithCertificate(clientId, certificate, tenant, azureEnvironment: azureEnvironment, tokenCacheCallback: tokenCacheCallback);
            }
            if (url == null)
            {
                authManager.GetAccessToken($"https://{GetGraphEndPoint(azureEnvironment)}/.default");
                if (persistLogin)
                {
                    EnableAppOnlyCaching(cmdlet, cacheUrl, clientId, cacheHelper);
                }
                return new PnPConnection(null, ConnectionType.O365, null, clientId, null, null, tenantAdminUrl, PnPPSVersionTag, InitializationType.ClientIDCertificate)
                {
                    ConnectionMethod = ConnectionMethod.AzureADAppOnly,
                    AuthenticationManager = authManager,
                    Certificate = certificate,
                    Tenant = tenant,
                    DeleteCertificateFromCacheOnDisconnect = certificateFromFile,
                    AzureEnvironment = azureEnvironment,
                    _graphEndPoint = GetGraphEndPoint(azureEnvironment),
                    PersistedAppOnlyTokenCache = cacheHelper
                };
            }

            using (authManager)
            {
                var clientContext = authManager.GetContext(url.ToString());
                if (persistLogin)
                {
                    EnableAppOnlyCaching(cmdlet, cacheUrl, clientId, cacheHelper);
                }
                var context = PnPClientContext.ConvertFrom(clientContext);
                context.ExecutingWebRequest += (sender, e) =>
                {
                    e.WebRequestExecutor.WebRequest.UserAgent = $"NONISV|SharePointPnP|PnPPS/{((AssemblyFileVersionAttribute)Assembly.GetExecutingAssembly().GetCustomAttribute(typeof(AssemblyFileVersionAttribute))).Version} ({System.Environment.OSVersion.VersionString})";
                };

                var connectionType = ConnectionType.O365;

                if (IsTenantAdminSite(context))
                {
                    connectionType = ConnectionType.TenantAdmin;
                }

                var spoConnection = new PnPConnection(context, connectionType, null, clientId, null, url.ToString(), tenantAdminUrl, PnPPSVersionTag, InitializationType.ClientIDCertificate)
                {
                    ConnectionMethod = ConnectionMethod.AzureADAppOnly,
                    Certificate = certificate,
                    Tenant = tenant,
                    DeleteCertificateFromCacheOnDisconnect = certificateFromFile,
                    AzureEnvironment = azureEnvironment,
                    AuthenticationManager = authManager,
                    PersistedAppOnlyTokenCache = cacheHelper
                };
                return spoConnection;
            }
        }

        /// <summary>
        /// Creates a PnPConnection using a Managed Identity
        /// </summary>
        /// <param name="cmdlet">PowerShell instance hosting this execution</param>
        /// <param name="url">Url to the SharePoint Online site to connect to</param>
        /// <param name="tenantAdminUrl">Url to the SharePoint Online Admin Center site to connect to</param>
        /// <param name="userAssignedManagedIdentityObjectId">The Object/Principal ID of the User Assigned Managed Identity to use (optional)</param>
        /// <param name="userAssignedManagedIdentityClientId">The Client ID of the User Assigned Managed Identity to use (optional)</param>
        /// <param name="userAssignedManagedIdentityAzureResourceId">The Azure Resource ID of the User Assigned Managed Identity to use (optional)</param>
        /// <param name="azureEnvironment">Type of Azure cloud to connect to</param>
        /// <returns>Instantiated PnPConnection</returns>
        internal static PnPConnection CreateWithManagedIdentity(string url, string tenantAdminUrl, string userAssignedManagedIdentityObjectId = null, string userAssignedManagedIdentityClientId = null, string userAssignedManagedIdentityAzureResourceId = null, AzureEnvironment azureEnvironment = AzureEnvironment.Production)
        {
            // Define the type of Managed Identity that will be used
            ManagedIdentityType managedIdentityType = ManagedIdentityType.SystemAssigned;
            string managedIdentityUserAssignedIdentifier = null;

            if (!string.IsNullOrEmpty(userAssignedManagedIdentityObjectId))
            {
                managedIdentityType = ManagedIdentityType.UserAssignedByObjectId;
                managedIdentityUserAssignedIdentifier = userAssignedManagedIdentityObjectId;
            }
            if (!string.IsNullOrEmpty(userAssignedManagedIdentityClientId))
            {
                managedIdentityType = ManagedIdentityType.UserAssignedByClientId;
                managedIdentityUserAssignedIdentifier = userAssignedManagedIdentityClientId;
            }
            if (!string.IsNullOrEmpty(userAssignedManagedIdentityAzureResourceId))
            {
                managedIdentityType = ManagedIdentityType.UserAssignedByResourceId;
                managedIdentityUserAssignedIdentifier = userAssignedManagedIdentityAzureResourceId;
            }

            // Ensure if its not a System Assigned Managed Identity, that we an identifier pointing to the user assigned Managed Identity
            if (managedIdentityType != ManagedIdentityType.SystemAssigned && string.IsNullOrEmpty(managedIdentityUserAssignedIdentifier))
            {
                throw new InvalidOperationException("Unable to use a User Assigned Managed Identity without passing in an identifier for the User Assigned Managed Identity.");
            }

            // Set up the AuthenticationManager in PnP Framework to use a Managed Identity context
            var authManager = Framework.AuthenticationManager.CreateWithManagedIdentity(null, null, managedIdentityType, managedIdentityUserAssignedIdentifier, azureEnvironment: azureEnvironment);

            if (url == null)
            {
                // Authentication-only connection: there is no ClientContext to hold on to the AuthenticationManager,
                // so keep it on the connection for TokenHandler to acquire tokens with.
                return new PnPConnection(null, ConnectionType.O365, null, null, tenantAdminUrl, PnPPSVersionTag, InitializationType.ManagedIdentity)
                {
                    UserAssignedManagedIdentityObjectId = userAssignedManagedIdentityObjectId,
                    UserAssignedManagedIdentityClientId = userAssignedManagedIdentityClientId,
                    UserAssignedManagedIdentityAzureResourceId = userAssignedManagedIdentityAzureResourceId,
                    ConnectionMethod = ConnectionMethod.ManagedIdentity,
                    AuthenticationManager = authManager,
                    AzureEnvironment = azureEnvironment,
                    _graphEndPoint = GetGraphEndPoint(azureEnvironment),
                };
            }

            using (authManager)
            {
                PnPClientContext context = null;
                ConnectionType connectionType = ConnectionType.O365;
                if (url != null)
                {
                    context = PnPClientContext.ConvertFrom(authManager.GetContext(url.ToString()));
                    context.ApplicationName = Resources.ApplicationName;
                    context.DisableReturnValueCache = true;
                    context.ExecutingWebRequest += (sender, e) =>
                    {
                        e.WebRequestExecutor.WebRequest.UserAgent = $"NONISV|SharePointPnP|PnPPS/{((AssemblyFileVersionAttribute)Assembly.GetExecutingAssembly().GetCustomAttribute(typeof(AssemblyFileVersionAttribute))).Version} ({System.Environment.OSVersion.VersionString})";
                    };
                    if (IsTenantAdminSite(context))
                    {
                        connectionType = ConnectionType.TenantAdmin;
                    }
                }

                // Set up PnP PowerShell to use a Managed Identity
                var connection = new PnPConnection(context, connectionType, null, url?.ToString(), tenantAdminUrl, PnPPSVersionTag, InitializationType.ManagedIdentity)
                {
                    UserAssignedManagedIdentityObjectId = userAssignedManagedIdentityObjectId,
                    UserAssignedManagedIdentityClientId = userAssignedManagedIdentityClientId,
                    UserAssignedManagedIdentityAzureResourceId = userAssignedManagedIdentityAzureResourceId,
                    ConnectionMethod = ConnectionMethod.ManagedIdentity,
                    AzureEnvironment = azureEnvironment,
                    // Without a url there is no context to derive the Graph endpoint from, so it would otherwise resolve to the commercial one.
                    _graphEndPoint = GetGraphEndPoint(azureEnvironment),
                };
                return connection;
            }
        }

        internal static PnPConnection CreateWithCredentials(Cmdlet cmdlet, Uri url, PSCredential credentials, bool currentCredentials, string tenantAdminUrl, bool persistLogin, AzureEnvironment azureEnvironment = AzureEnvironment.Production, string clientId = null, string redirectUrl = null, bool onPrem = false, InitializationType initializationType = InitializationType.Credentials, string ErrorActionSetting = null)
        {
            var cacheUrl = url?.ToString() ?? GetDefaultTokenCacheUrl(azureEnvironment);
            if (persistLogin)
            {
                EnableCaching(cacheUrl, clientId);
            }
            if (CacheEnabled(cacheUrl, clientId))
            {
                if (!errorActionSourceArray.Contains(ErrorActionSetting.ToLowerInvariant()))
                {
                    WriteCacheEnabledMessage(cmdlet);
                }
            }
            var context = url != null ? new PnPClientContext(url.AbsoluteUri)
            {
                ApplicationName = Resources.ApplicationName,
                DisableReturnValueCache = true,
            } : null;
            PnPConnection spoConnection = null;
            if (!onPrem)
            {
                var tenantId = string.Empty;
                try
                {
                    PnP.Framework.AuthenticationManager authManager = null;
                    if (CachedAuthenticationManager != null)
                    {
                        authManager = CachedAuthenticationManager;
                        CachedAuthenticationManager = null;
                    }
                    else
                    {
                        authManager = PnP.Framework.AuthenticationManager.CreateWithCredentials(clientId, credentials.UserName, credentials.Password, redirectUrl, azureEnvironment, tokenCacheCallback: (tokenCache) =>
                        {
                            MSALCacheHelper(tokenCache, cacheUrl, clientId).GetAwaiter().GetResult();
                        });
                    }
                    if (url == null)
                    {
                        Log.Debug("PnPConnection", "Acquiring token");
                        var accessToken = authManager.GetAccessToken($"https://{GetGraphEndPoint(azureEnvironment)}/.default");
                        Log.Debug("PnPConnection", "Token acquired");
                        var parsedToken = new Microsoft.IdentityModel.JsonWebTokens.JsonWebToken(accessToken);
                        tenantId = parsedToken.Claims.FirstOrDefault(c => c.Type == "tid")?.Value;

                        return new PnPConnection(null, ConnectionType.O365, credentials, null, tenantAdminUrl, PnPPSVersionTag, initializationType)
                        {
                            ConnectionMethod = ConnectionMethod.Credentials,
                            AuthenticationManager = authManager,
                            AzureEnvironment = azureEnvironment,
                            Tenant = tenantId,
                            ClientId = clientId,
                            _graphEndPoint = GetGraphEndPoint(azureEnvironment)
                        };
                    }

                    using (authManager)
                    {
                        var clientContext = authManager.GetContext(url.ToString());
                        context = PnPClientContext.ConvertFrom(clientContext);

                        context.ExecutingWebRequest += (sender, e) =>
                        {
                            e.WebRequestExecutor.WebRequest.UserAgent = $"NONISV|SharePointPnP|PnPPS/{((AssemblyFileVersionAttribute)Assembly.GetExecutingAssembly().GetCustomAttribute(typeof(AssemblyFileVersionAttribute))).Version} ({System.Environment.OSVersion.VersionString})";
                        };
                        context.ExecuteQueryRetry();
                        Log.Debug("PnPConnection", "Acquiring token");
                        var accesstoken = authManager.GetAccessTokenAsync(url.ToString()).GetAwaiter().GetResult();
                        Log.Debug("PnPConnection", "Token acquired");
                        var parsedToken = new Microsoft.IdentityModel.JsonWebTokens.JsonWebToken(accesstoken);
                        tenantId = parsedToken.Claims.FirstOrDefault(c => c.Type == "tid").Value;

                        spoConnection = new PnPConnection(context, ConnectionType.O365, credentials, url.ToString(), tenantAdminUrl, PnPPSVersionTag, initializationType);

                        spoConnection.ConnectionMethod = ConnectionMethod.Credentials;
                        spoConnection.AzureEnvironment = azureEnvironment;
                        spoConnection.Tenant = tenantId;
                        spoConnection.ClientId = clientId;

                        spoConnection.AuthenticationManager = authManager;
                    }

                }
                catch (ClientRequestException)
                {
                    context.Credentials = new NetworkCredential(credentials.UserName, credentials.Password);
                }
                catch (ServerException)
                {
                    context.Credentials = new NetworkCredential(credentials.UserName, credentials.Password);
                }
                var connectionType = ConnectionType.O365;
                if (url.Host.ToLowerInvariant().EndsWith($"sharepoint.{PnP.Framework.AuthenticationManager.GetSharePointDomainSuffix(azureEnvironment)}"))
                {
                    connectionType = ConnectionType.O365;
                }

                if (IsTenantAdminSite(context))
                {
                    connectionType = ConnectionType.TenantAdmin;
                }
                spoConnection.ConnectionType = connectionType;
                return spoConnection;
            }
            else
            {
                PnP.Framework.AuthenticationManager authManager = null;
                if (PnPConnection.CachedAuthenticationManager != null)
                {
                    authManager = PnPConnection.CachedAuthenticationManager;
                }
                else
                {
                    authManager = new PnP.Framework.AuthenticationManager();
                }
                using (authManager)
                {
                    if (currentCredentials)
                    {
                        context = PnPClientContext.ConvertFrom(authManager.GetOnPremisesContext(url.ToString()));
                    }
                    else
                    {
                        context = PnPClientContext.ConvertFrom(authManager.GetOnPremisesContext(url.ToString(), credentials.UserName, credentials.Password));
                    }
                    context.ExecutingWebRequest += (sender, e) =>
                    {
                        e.WebRequestExecutor.WebRequest.UserAgent = $"NONISV|SharePointPnP|PnPPS/{((AssemblyFileVersionAttribute)Assembly.GetExecutingAssembly().GetCustomAttribute(typeof(AssemblyFileVersionAttribute))).Version} ({System.Environment.OSVersion.VersionString})";
                    };
                }

                spoConnection = new PnPConnection(context, ConnectionType.O365, credentials, url.ToString(), tenantAdminUrl, PnPPSVersionTag, initializationType)
                {
                    ConnectionMethod = Model.ConnectionMethod.Credentials,
                    AzureEnvironment = azureEnvironment,
                    ClientId = clientId
                };
            }

            return spoConnection;
        }

        internal static PnPConnection CreateWithInteractiveLogin(Cmdlet cmdlet, Uri uri, string clientId, string tenantAdminUrl, AzureEnvironment azureEnvironment, CancellationTokenSource cancellationTokenSource, bool forceAuthentication, string tenant, bool enableLoginWithWAM, bool persistLogin, System.Management.Automation.Host.PSHost host, string ErrorActionSetting)
        {
            var cacheUrl = uri?.ToString() ?? GetDefaultTokenCacheUrl(azureEnvironment);
            if (persistLogin)
            {
                EnableCaching(cacheUrl, clientId);
            }
            if (CacheEnabled(cacheUrl, clientId))
            {
                if (!errorActionSourceArray.Contains(ErrorActionSetting.ToLowerInvariant()))
                {
                    WriteCacheEnabledMessage(cmdlet);
                }
            }

            var htmlMessageSuccess = "<html lang=en><meta charset=utf-8><title>PnP PowerShell - Sign In</title><meta content=\"width=device-width,initial-scale=1\"name=viewport><style>html{height:100%}.message-container{flex-grow:1;display:flex;align-items:center;justify-content:center;margin:0 30px}body{box-sizing:border-box;min-height:100%;display:flex;flex-direction:column;color:#fff;font-family:\"Segoe UI\",\"Helvetica Neue\",Helvetica,Arial,sans-serif;background-color:#2c2c32;margin:0;padding:15px 30px}.message{font-weight:300;font-size:1.4rem}.branding{background-image:url(data:image/png;base64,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);background-repeat:no-repeat;padding-left:26px;font-size:20px;letter-spacing:-.04rem;font-weight:400;height:26px;color:#fff;background-position:left center;text-decoration:none}</style><a class=branding href=https://pnp.github.io/powershell>PnP PowerShell</a><div class=message-container><div class=message>You are signed in now and can close this page.</div></div>";
            var htmlMessageFailure = "<html lang=en><meta charset=utf-8><title>PnP PowerShell - Sign In</title><meta content=\"width=device-width,initial-scale=1\"name=viewport><style>html{{height:100%}}.error-text{{color:red;font-size:1rem}}.message-container{{flex-grow:1;display:flex;align-items:center;justify-content:center;margin:0 30px}}body{{box-sizing:border-box;min-height:100%;display:flex;flex-direction:column;color:#fff;font-family:\"Segoe UI\",\"Helvetica Neue\",Helvetica,Arial,sans-serif;background-color:#2c2c32;margin:0;padding:15px 30px}}.message{{font-weight:300;font-size:1.4rem}}.branding{{background-image:url(data:image/png;base64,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);background-repeat:no-repeat;height:26px;padding-left:26px;font-size:20px;letter-spacing:-.04rem;font-weight:400;color:#fff;background-position:left center;text-decoration:none}}</style><a class=branding href=https://pnp.github.io/powershell>PnP PowerShell</a><div class=message-container><div class=message>An error occured while signing in: {0}</div></div>";

            PnP.Framework.AuthenticationManager authManager = null;
            if (PnPConnection.CachedAuthenticationManager != null && !forceAuthentication)
            {
                authManager = PnPConnection.CachedAuthenticationManager;
                PnPConnection.CachedAuthenticationManager = null;
            }
            else
            {
                authManager = PnP.Framework.AuthenticationManager.CreateWithInteractiveWebBrowserLogin(clientId, (url, port) =>
                {
                    BrowserHelper.OpenBrowserForInteractiveLogin(url, port, cancellationTokenSource);
                },
                tenant,
                htmlMessageSuccess,
                htmlMessageFailure,
                azureEnvironment: azureEnvironment, tokenCacheCallback: async (tokenCache) =>
                {
                    await MSALCacheHelper(tokenCache, cacheUrl, clientId);
                }, useWAM: enableLoginWithWAM);
            }
            if (uri == null)
            {
                authManager.GetAccessTokenAsync([$"https://{GetGraphEndPoint(azureEnvironment)}/.default"], cancellationTokenSource.Token).GetAwaiter().GetResult();
                return new PnPConnection(null, ConnectionType.O365, null, clientId, null, null, tenantAdminUrl, PnPPSVersionTag, InitializationType.ClientIDCertificate)
                {
                    ConnectionMethod = ConnectionMethod.Credentials,
                    AuthenticationManager = authManager,
                    Tenant = tenant,
                    AzureEnvironment = azureEnvironment,
                    _graphEndPoint = GetGraphEndPoint(azureEnvironment)
                };
            }

            using (authManager)
            {
                var clientContext = authManager.GetContext(uri.ToString(), cancellationTokenSource.Token);
                var context = PnPClientContext.ConvertFrom(clientContext);
                context.ExecutingWebRequest += (sender, e) =>
                {
                    e.WebRequestExecutor.WebRequest.UserAgent = $"NONISV|SharePointPnP|PnPPS/{((AssemblyFileVersionAttribute)Assembly.GetExecutingAssembly().GetCustomAttribute(typeof(AssemblyFileVersionAttribute))).Version} ({System.Environment.OSVersion.VersionString})";
                };
                var connectionType = ConnectionType.O365;

                if (IsTenantAdminSite(context))
                {
                    connectionType = ConnectionType.TenantAdmin;
                }

                var spoConnection = new PnPConnection(context, connectionType, null, clientId, null, uri.ToString(), tenantAdminUrl, PnPPSVersionTag, InitializationType.ClientIDCertificate)
                {
                    ConnectionMethod = ConnectionMethod.Credentials,
                    AzureEnvironment = azureEnvironment
                };
                spoConnection.AuthenticationManager = authManager;
                return spoConnection;
            }
        }

        /// <summary>
        /// Creates a PnPConnection using a Azure AD Workload Identity
        /// </summary>
        /// <param name="cmdlet">PowerShell instance hosting this execution</param>
        /// <param name="url">Url to the SharePoint Online site to connect to</param>
        /// <param name="tenantAdminUrl">Url to the SharePoint Online Admin Center site to connect to</param>
        /// <param name="azureEnvironment">The cloud to connect to, which selects the Microsoft Graph endpoint</param>
        /// <returns>Instantiated PnPConnection</returns>
        internal static PnPConnection CreateWithAzureADWorkloadIdentity(string url, string tenantAdminUrl, AzureEnvironment azureEnvironment = AzureEnvironment.Production)
        {
            var graphEndPoint = GetGraphEndPoint(azureEnvironment);
            string defaultResource = $"https://{graphEndPoint}/.default";
            if (url != null)
            {
                var resourceUri = new Uri(url);
                defaultResource = $"{resourceUri.Scheme}://{resourceUri.Authority}/.default";
            }

            PnP.Framework.Diagnostics.Log.Debug("PnPConnection", "Acquiring token for resource " + defaultResource);
            // Acquire an initial token to validate the workload identity configuration and to use for
            // the initial connection test (IsTenantAdminSite). The token is cached by MSAL so this
            // does not cause an extra round-trip on the first CSOM request.
            var accessToken = TokenHandler.GetAzureADWorkloadIdentityTokenAsync(defaultResource).GetAwaiter().GetResult();

            using (var authManager = new PnP.Framework.AuthenticationManager(new System.Net.NetworkCredential("", accessToken).SecurePassword))
            {
                PnPClientContext context = null;
                ConnectionType connectionType = ConnectionType.O365;
                if (url != null)
                {
                    context = PnPClientContext.ConvertFrom(authManager.GetContext(url.ToString()));
                    context.ApplicationName = Resources.ApplicationName;
                    context.DisableReturnValueCache = true;

                    // PnP.Framework's GetContext() registers an ExecutingWebRequest handler that injects
                    // the static access token acquired above. That token expires after its Azure AD
                    // lifetime (typically 1-2 hours). The handler below runs after PnP.Framework's and
                    // overrides the Authorization header with a fresh token obtained from MSAL on every
                    // CSOM request. MSAL caches the token and only contacts Azure AD when it is about to
                    // expire, so this does not add a network round-trip on every call.
                    var capturedDefaultResource = defaultResource;
                    context.ExecutingWebRequest += (sender, e) =>
                    {
                        e.WebRequestExecutor.WebRequest.UserAgent = $"NONISV|SharePointPnP|PnPPS/{((AssemblyFileVersionAttribute)Assembly.GetExecutingAssembly().GetCustomAttribute(typeof(AssemblyFileVersionAttribute))).Version} ({System.Environment.OSVersion.VersionString})";
                        var freshToken = TokenHandler.GetAzureADWorkloadIdentityTokenAsync(capturedDefaultResource).GetAwaiter().GetResult();
                        e.WebRequestExecutor.RequestHeaders["Authorization"] = $"Bearer {freshToken}";
                    };
                    if (IsTenantAdminSite(context))
                    {
                        connectionType = ConnectionType.TenantAdmin;
                    }
                }

                var connection = new PnPConnection(context, connectionType, null, url != null ? url.ToString() : null, tenantAdminUrl, PnPPSVersionTag, InitializationType.AzureADWorkloadIdentity);
                connection.AzureEnvironment = azureEnvironment;
                // The token only AuthenticationManager backing this context carries no cloud, so its Graph endpoint would otherwise resolve to the commercial one.
                connection._graphEndPoint = graphEndPoint;
                return connection;
            }
        }

        /// <summary>
        /// Creates a PnPConnection using a Federated Identity
        /// </summary>
        /// <param name="url">Url to the SharePoint Online site to connect to</param>
        /// <param name="tenantAdminUrl">Url to the SharePoint Online Admin Center site to connect to</param>
        /// <param name="appClientId">The Client ID of the Federated Identity application</param>
        /// <param name="tenantId">The Tenant ID of the Federated Identity application</param>
        /// <param name="azureEnvironment">The cloud to connect to, which selects the Entra ID login endpoint, the Microsoft Graph endpoint and the audience requested for the CI/CD id token</param>
        /// <returns>Instantiated PnPConnection</returns>
        /// <remarks>
        /// This method is used to create a PnPConnection using a Federated Identity, which allows for authentication without the need for a client secret.
        /// </remarks>
        internal static PnPConnection CreateWithFederatedIdentity(string url, string tenantAdminUrl, string appClientId, string tenantId, AzureEnvironment azureEnvironment)
        {
            var graphEndPoint = GetGraphEndPoint(azureEnvironment);
            string defaultResource = $"https://{graphEndPoint}/.default";
            if (url != null)
            {
                var resourceUri = new Uri(url);
                defaultResource = $"{resourceUri.Scheme}://{resourceUri.Authority}/.default";
            }

            Log.Debug("PnPConnection", "Acquiring token for resource " + defaultResource);
            var accessToken = TokenHandler.GetFederatedIdentityTokenAsync(appClientId, tenantId, defaultResource, azureEnvironment).GetAwaiter().GetResult();

            // Set up the AuthenticationManager in PnP Framework to use a Federated Identity context
            using (var authManager = new Framework.AuthenticationManager(new System.Net.NetworkCredential("", accessToken).SecurePassword))
            {
                PnPClientContext context = null;
                ConnectionType connectionType = ConnectionType.O365;
                if (url != null)
                {
                    context = PnPClientContext.ConvertFrom(authManager.GetContext(url.ToString()));
                    context.ApplicationName = Resources.ApplicationName;
                    context.DisableReturnValueCache = true;

                    // PnP.Framework's handler injects the token acquired above, which expires, so this one overrides it with a fresh MSAL-cached token per request.
                    var capturedDefaultResource = defaultResource;
                    context.ExecutingWebRequest += (sender, e) =>
                    {
                        e.WebRequestExecutor.WebRequest.UserAgent = $"NONISV|SharePointPnP|PnPPS/{((AssemblyFileVersionAttribute)Assembly.GetExecutingAssembly().GetCustomAttribute(typeof(AssemblyFileVersionAttribute))).Version} ({System.Environment.OSVersion.VersionString})";
                        var freshToken = TokenHandler.GetFederatedIdentityTokenAsync(appClientId, tenantId, capturedDefaultResource, azureEnvironment).GetAwaiter().GetResult();
                        e.WebRequestExecutor.RequestHeaders["Authorization"] = $"Bearer {freshToken}";
                    };
                    if (IsTenantAdminSite(context))
                    {
                        connectionType = ConnectionType.TenantAdmin;
                    }
                }

                var connection = new PnPConnection(context, connectionType, null, url != null ? url.ToString() : null, tenantAdminUrl, PnPPSVersionTag, InitializationType.FederatedIdentity);
                connection.ClientId = appClientId ?? Environment.GetEnvironmentVariable("AZURESUBSCRIPTION_CLIENT_ID");
                connection.Tenant = tenantId ?? Environment.GetEnvironmentVariable("AZURESUBSCRIPTION_TENANT_ID");
                connection.AzureEnvironment = azureEnvironment;
                // The token only AuthenticationManager backing this context carries no cloud, so its Graph endpoint would otherwise resolve to the commercial one.
                connection._graphEndPoint = graphEndPoint;
                return connection;
            }
        }

        /// <summary>
        /// Returns the Microsoft Graph endpoint without protocol of the provided cloud
        /// </summary>
        private static string GetGraphEndPoint(AzureEnvironment azureEnvironment)
        {
            if (azureEnvironment != AzureEnvironment.Custom)
            {
                return Framework.AuthenticationManager.GetGraphEndPoint(azureEnvironment);
            }

            // Custom clouds carry their endpoint in configuration, which Connect-PnPOnline -MicrosoftGraphEndPoint writes.
            using var authManager = new Framework.AuthenticationManager();
            return authManager.GetGraphEndPointForCustomAzureEnvironmentConfiguration();
        }

        internal static string GetDefaultTokenCacheUrl(AzureEnvironment azureEnvironment)
        {
            return $"https://{GetGraphEndPoint(azureEnvironment)}";
        }
        #endregion

        #region Constructors

        private PnPConnection(ClientContext context, ConnectionType connectionType, PSCredential credential, string clientId, string clientSecret, string url, string tenantAdminUrl, string pnpVersionTag, InitializationType initializationType)
        : this(context, connectionType, credential, url, tenantAdminUrl, pnpVersionTag, initializationType)
        {
            ClientId = clientId;
            ClientSecret = clientSecret;
        }

        private PnPConnection(ClientContext context,
                              ConnectionType connectionType,
                              PSCredential credential,
                              string url,
                              string tenantAdminUrl,
                              string pnpVersionTag,
                              InitializationType initializationType)
        {
            var connectionMethod = ConnectionMethod.Credentials;
            if (initializationType == InitializationType.AzureADWorkloadIdentity)
            {
                connectionMethod = ConnectionMethod.AzureADWorkloadIdentity;
            }
            else if (initializationType == InitializationType.ManagedIdentity)
            {
                connectionMethod = ConnectionMethod.ManagedIdentity;
            }
            else if (initializationType == InitializationType.FederatedIdentity)
            {
                connectionMethod = ConnectionMethod.FederatedIdentity;
            }

            if (context != null)
            {
                Context = context;
            }
            ConnectionType = connectionType;
            TenantAdminUrl = tenantAdminUrl;

            PSCredential = credential;
            PnPVersionTag = pnpVersionTag;
            ContextCache = context != null ? new List<ClientContext> { context } : new List<ClientContext>();
            if (!string.IsNullOrEmpty(url))
            {
                Url = new Uri(url).AbsoluteUri;
            }
            ConnectionMethod = connectionMethod;
            ClientId = PnPManagementShellClientId;
        }

        #endregion

        #region Methods
        internal void RestoreCachedContext(string url)
        {
            Context = ContextCache.FirstOrDefault(c => c != null && new Uri(c.Url).AbsoluteUri == new Uri(url).AbsoluteUri);
            _pnpContext = null;
        }

        internal void CacheContext()
        {
            if (Context == null) return;

            ContextCache ??= new List<ClientContext>();
            var c = ContextCache.FirstOrDefault(cc => cc != null && new Uri(cc.Url).AbsoluteUri == new Uri(Context.Url).AbsoluteUri);
            if (c == null)
            {
                ContextCache.Add(Context);
            }
        }

        internal bool RefreshContextIfHasPendingRequest()
        {
            if (Context?.HasPendingRequest != true)
            {
                return false;
            }

            RefreshContext();
            return true;
        }

        internal void RefreshContext()
        {
            if (Context == null)
            {
                return;
            }

            var context = Context.Clone(Context.Url);
            ReplaceCachedContext(context);

            Context = context;
            _pnpContext = null;
        }

        private static void ReplaceCachedContext(ClientContext context)
        {
            ContextCache ??= new List<ClientContext>();

            var contextIndex = ContextCache.FindIndex(c => c != null && new Uri(c.Url).AbsoluteUri == new Uri(context.Url).AbsoluteUri);
            if (contextIndex >= 0)
            {
                ContextCache[contextIndex] = context;
            }
            else
            {
                ContextCache.Add(context);
            }
        }

        internal ClientContext CloneContext(string url)
        {
            var context = ContextCache.FirstOrDefault(c => c != null && new Uri(c.Url).AbsoluteUri == new Uri(url).AbsoluteUri);
            if (context == null)
            {
                context = Context.Clone(url);
                context.ExecuteQueryRetry();
                ContextCache.Add(context);
            }
            else if (context.HasPendingRequest)
            {
                context = context.Clone(context.Url);
                ReplaceCachedContext(context);
            }
            _pnpContext = null;
            return context;
        }

        internal string GraphEndPoint
        {
            get
            {
                if (string.IsNullOrEmpty(_graphEndPoint))
                {
                    if (Context != null)
                    {
                        var settings = Context.GetContextSettings();
                        if (settings.AuthenticationManager != null)
                        {
                            _graphEndPoint = settings.AuthenticationManager.GetGraphEndPoint();
                        }
                    }
                    else
                    {
                        _graphEndPoint = "graph.microsoft.com";
                    }
                }
                return _graphEndPoint;
            }
        }

        public static bool IsTenantAdminSite(ClientRuntimeContext clientContext)
        {
            if (clientContext.Url.ToLower().Contains(".sharepoint."))
            {
                return clientContext.Url.ToLower().Contains("-admin.sharepoint.");
            }
            else
            {
                // fall back to old code in case of vanity domains
                try
                {
                    var tenant = new Microsoft.Online.SharePoint.TenantAdministration.Tenant(clientContext);
                    clientContext.ExecuteQueryRetry();
                    return true;
                }
                catch (ServerException)
                {
                    return false;
                }
            }
        }

        private static string PnPPSVersionTag => (PnPPSVersionTagLazy.Value);

        private static readonly Lazy<string> PnPPSVersionTagLazy = new(
            () =>
            {
                var coreAssembly = Assembly.GetExecutingAssembly();
                var version = ((AssemblyFileVersionAttribute)coreAssembly.GetCustomAttribute(typeof(AssemblyFileVersionAttribute))).Version.Split('.');

                var result = $"PnPPS:{version[0]}.{version[1]}";
                return (result);
            },
            true);

        internal static string GetRealmFromTargetUrl(Uri targetApplicationUri)
        {
            var client = Framework.Http.PnPHttpClient.Instance.GetHttpClient();
            client.DefaultRequestHeaders.Accept.Clear();
            client.DefaultRequestHeaders.Accept.Add(new System.Net.Http.Headers.MediaTypeWithQualityHeaderValue("application/json"));
            client.DefaultRequestHeaders.Authorization = new System.Net.Http.Headers.AuthenticationHeaderValue("Bearer", "");

            var response = client.GetAsync(targetApplicationUri + "/_vti_bin/client.svc").GetAwaiter().GetResult();
            if (response == null || response.StatusCode == System.Net.HttpStatusCode.NotFound)
            {
                return null;
            }
            var bearerResponseHeaderValues = response.Headers.GetValues("WWW-Authenticate");
            string bearerResponseHeader = string.Join("", bearerResponseHeaderValues);

            if (string.IsNullOrEmpty(bearerResponseHeader))
            {
                return null;
            }

            const string bearer = "Bearer realm=\"";
            int bearerIndex = bearerResponseHeader.IndexOf(bearer, StringComparison.Ordinal);
            if (bearerIndex < 0)
            {
                return null;
            }

            int realmIndex = bearerIndex + bearer.Length;
            if (bearerResponseHeader.Length >= realmIndex + 36)
            {
                string targetRealm = bearerResponseHeader.Substring(realmIndex, 36);
                if (Guid.TryParse(targetRealm, out _))
                {
                    return targetRealm;
                }
            }
            return null;
        }

        internal static void CleanupCryptoMachineKey(X509Certificate2 certificate)
        {
            if (!certificate.HasPrivateKey)
            {
                // If somehow a public key certificate was passed in, we can't clean it up, thus we have nothing to do here
                return;
            }

            if (Utilities.OperatingSystem.IsWindows())
            {
                // The private key is asked for once and then offered to both providers. Returning early when it is not a Cryptography Next Generation
                // key would make the legacy cryptographic service provider branch below unreachable, which is what used to leave the key containers
                // of such a certificate behind. It is a caller owned object, so it is disposed again right away rather than being left to the garbage
                // collector, as the handle it holds on the key would otherwise still be open while the file behind it is deleted further down.
                string uniqueKeyContainerName;
                using (var rsaPrivateKey = certificate.GetRSAPrivateKey())
                {
#pragma warning disable CA1416 // Validate platform compatibility, this whole block only runs on Windows
                    // Both of these are the name of the file the key lives in. For the legacy providers that is UniqueKeyContainerName, where
                    // KeyContainerName is only the logical name of the container and never matches anything on disk.
                    uniqueKeyContainerName = (rsaPrivateKey as RSACng)?.Key?.UniqueName
                        ?? (rsaPrivateKey as RSACryptoServiceProvider)?.CspKeyContainerInfo?.UniqueKeyContainerName;
#pragma warning restore CA1416 // Validate platform compatibility
                }

                if (string.IsNullOrEmpty(uniqueKeyContainerName))
                {
                    Log.Debug("PnPConnection", "Unable to remove the private key of the certificate because its key container name could not be determined.");
                    return;
                }

                certificate.Reset();

                // Certificates are loaded using X509KeyStorageFlags.UserKeySet, which puts the key container in the profile of the current user
                // rather than in the machine wide store. Only the machine wide store used to be looked at here, so nothing was ever removed. The
                // machine wide path is still checked last for a certificate which was loaded with MachineKeySet instead.
                var candidatePaths = new List<string>();

                var appDataPath = Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData);
                if (!string.IsNullOrEmpty(appDataPath))
                {
                    // Where a key created through Cryptography Next Generation ends up, which is what a modern certificate uses
                    candidatePaths.Add(Path.Combine(appDataPath, "Microsoft", "Crypto", "Keys", uniqueKeyContainerName));

                    // Where a key created through the legacy cryptographic service providers ends up
#pragma warning disable CA1416 // Validate platform compatibility, this whole block only runs on Windows
                    var currentUserSid = System.Security.Principal.WindowsIdentity.GetCurrent()?.User?.Value;
#pragma warning restore CA1416 // Validate platform compatibility
                    if (!string.IsNullOrEmpty(currentUserSid))
                    {
                        candidatePaths.Add(Path.Combine(appDataPath, "Microsoft", "Crypto", "RSA", currentUserSid, uniqueKeyContainerName));
                    }
                }

                // A certificate loaded with X509KeyStorageFlags.MachineKeySet, which -X509KeyStorageFlags accepts and the documentation of
                // Connect-PnPOnline shows, ends up machine wide instead of in the profile of the user
                var programDataPath = Environment.GetEnvironmentVariable("ProgramData");
                if (string.IsNullOrEmpty(programDataPath))
                {
                    programDataPath = @"C:\ProgramData";
                }

                // Where a machine wide key created through Cryptography Next Generation ends up
                candidatePaths.Add(Path.Combine(programDataPath, "Microsoft", "Crypto", "Keys", uniqueKeyContainerName));

                // Where a machine wide key created through the legacy cryptographic service providers ends up
                candidatePaths.Add(Path.Combine(programDataPath, "Microsoft", "Crypto", "RSA", "MachineKeys", uniqueKeyContainerName));

                foreach (var candidatePath in candidatePaths)
                {
                    try
                    {
                        if (System.IO.File.Exists(candidatePath))
                        {
                            System.IO.File.Delete(candidatePath);
                            Log.Debug("PnPConnection", $"Removed the private key container of the certificate at '{candidatePath}'.");
                            return;
                        }
                    }
                    catch (Exception e)
                    {
                        // Best effort cleanup, but no longer silent so that a failure to remove the key can be diagnosed
                        Log.Debug("PnPConnection", $"Unable to remove the private key container of the certificate at '{candidatePath}': {e.Message}");
                    }
                }

                Log.Debug("PnPConnection", $"The private key container '{uniqueKeyContainerName}' of the certificate was not found in any of the known locations, so nothing was removed.");
            }
        }

        private static bool ResolveAppOnlyCacheUsage(Cmdlet cmdlet, Uri url, bool persistLogin, Func<bool> readRegistration)
        {
            try
            {
                // Validate settings even for an explicit request, before any token is acquired or written.
                return readRegistration() || persistLogin;
            }
            catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException || ex is JsonException)
            {
                if (persistLogin)
                {
                    cmdlet.ThrowTerminatingError(new ErrorRecord(new InvalidOperationException(Resources.PersistedLoginSettingsUnavailable, ex), "PersistedLoginSettingsUnavailable", ErrorCategory.ReadError, url));
                }
                cmdlet.WriteWarning(string.Format(System.Globalization.CultureInfo.CurrentCulture, Resources.PersistedLoginSettingsWarning, ex.Message));
                return false;
            }
        }

        private static StorageCreationProperties GetTokenCacheStorageProperties(string url, string clientid, bool appOnly)
        {
            const string CacheSchemaName = "pnp.powershell.tokencache";
            string cacheDir = Path.Combine(MsalCacheHelper.UserRootDirectory, @".m365pnppowershell");

            var cacheKey = appOnly ? GetAppOnlyCacheKey(url, clientid) : null;
            var cacheFileName = appOnly ? $"pnp.msal.app.{cacheKey}.cache" : "pnp.msal.cache";
            var accountName = appOnly ? $"{CacheSchemaName}.app.{cacheKey}" : $"{CacheSchemaName}.account";
            var version = appOnly ? $"app-{cacheKey}" : "1";

            return new StorageCreationPropertiesBuilder(cacheFileName, cacheDir)
                     .WithMacKeyChain(
                        serviceName: $"{CacheSchemaName}.service",
                        accountName: accountName)
                    .WithLinuxKeyring(
                        schemaName: CacheSchemaName,
                        collection: MsalCacheHelper.LinuxKeyRingDefaultCollection,
                        secretLabel: "MSAL token cache for PnP PowerShell.",
                        attribute1: new KeyValuePair<string, string>("Version", version),
                        attribute2: new KeyValuePair<string, string>("Product", "PnPPowerShell"))
                    .Build();
        }

        private static async Task<MsalCacheHelper> MSALCacheHelper(ITokenCache tokenCache, string url, string clientid)
        {
            if (!CacheEnabled(url, clientid))
            {
                return null;
            }

            var storage = GetTokenCacheStorageProperties(url, clientid, appOnly: false);
            try
            {
                var cacheHelper = await MsalCacheHelper.CreateAsync(storage).ConfigureAwait(false);
                cacheHelper.VerifyPersistence();

                cacheHelper.RegisterCache(tokenCache);
                return cacheHelper;
            }
            catch (MsalCachePersistenceException)
            {
                PnP.Framework.Diagnostics.Log.Debug("PnPConnection", "Cache persistence failed. Retrying with an unprotected Linux fallback for delegated logins.");
                var fallbackStorage =
                 new StorageCreationPropertiesBuilder(storage.CacheFileName, storage.CacheDirectory)
                 .WithMacKeyChain(
                    serviceName: storage.MacKeyChainServiceName,
                    accountName: storage.MacKeyChainAccountName)
                 .WithLinuxUnprotectedFile()
                .Build();
                var cacheHelper = await MsalCacheHelper.CreateAsync(fallbackStorage).ConfigureAwait(false);

                cacheHelper.RegisterCache(tokenCache);
                return cacheHelper;
            }
        }

        private static string GetAppOnlyCacheKey(string url, string clientid)
        {
            var canonicalUrl = GetCheckUrls(url)[0];
            var value = $"{canonicalUrl}|{clientid}".ToLowerInvariant();
            return Convert.ToHexString(SHA256.HashData(System.Text.Encoding.UTF8.GetBytes(value))).ToLowerInvariant();
        }

        internal static bool CacheEnabled(string url, string clientid, bool appOnly = false)
        {
            if (string.IsNullOrEmpty(url))
            {
                return false;
            }

            var urls = GetCheckUrls(url);
            var entry = Settings.Current.Cache?.FirstOrDefault(c => urls.Contains(c.Url, StringComparer.OrdinalIgnoreCase) && string.Equals(c.ClientId, clientid, StringComparison.OrdinalIgnoreCase) && IsAppOnlyCacheEntry(c) == appOnly);
            return entry?.Enabled == true;
        }

        internal static string GetCacheClientId(string url)
        {
            if (string.IsNullOrEmpty(url))
            {
                return null;
            }

            var urls = GetCheckUrls(url);
            var entry = Settings.Current.Cache?.FirstOrDefault(c => urls.Contains(c.Url, StringComparer.OrdinalIgnoreCase) && c.Enabled && !IsAppOnlyCacheEntry(c));
            return entry?.ClientId;
        }

        internal static List<TokenCacheConfiguration> GetPersistedLoginEntries()
        {
            return Settings.Current.Cache
                .Where(entry => entry.Enabled)
                .OrderBy(entry => entry.Url, StringComparer.OrdinalIgnoreCase)
                .ThenBy(entry => entry.ClientId, StringComparer.OrdinalIgnoreCase)
                .ThenBy(entry => entry.AuthenticationType, StringComparer.OrdinalIgnoreCase)
                .Select(entry => new TokenCacheConfiguration
                {
                    Url = entry.Url,
                    ClientId = entry.ClientId,
                    AuthenticationType = IsAppOnlyCacheEntry(entry) ? "AppOnly" : "Delegated",
                    Enabled = entry.Enabled
                })
                .ToList();
        }

        private static bool IsAppOnlyCacheEntry(TokenCacheConfiguration entry)
        {
            return string.Equals(entry.AuthenticationType, "AppOnly", StringComparison.OrdinalIgnoreCase);
        }

        private static List<string> GetCheckUrls(string url)
        {
            var uri = new Uri(url);
            var baseAuthority = uri.Authority;
            // SharePoint hosts are <tenant>[-admin|-my].sharepoint.<tld>, or .sharepoint-mil.us for USGovDoD.
            // Anything else (e.g. the Graph endpoint used for authentication-only connections) is kept as is.
            if (!baseAuthority.Contains(".sharepoint.", StringComparison.OrdinalIgnoreCase) &&
                !baseAuthority.Contains(".sharepoint-mil.", StringComparison.OrdinalIgnoreCase))
            {
                return [uri.GetLeftPart(UriPartial.Authority).TrimEnd('/')];
            }

            var tenantLabel = baseAuthority.Split('.')[0];
            var suffix = baseAuthority[tenantLabel.Length..];
            var host = tenantLabel;
            if (host.EndsWith("-admin", StringComparison.OrdinalIgnoreCase))
            {
                host = host[..^6];
            }
            else if (host.EndsWith("-my", StringComparison.OrdinalIgnoreCase))
            {
                host = host[..^3];
            }
            return [$"https://{host}{suffix}", $"https://{host}-my{suffix}", $"https://{host}-admin{suffix}"];
        }

        private static void EnableCaching(string url, string clientid, bool appOnly = false)
        {
            var urls = GetCheckUrls(url);
            var authenticationType = appOnly ? "AppOnly" : "Delegated";
            var entry = Settings.Current.Cache?.FirstOrDefault(c => urls.Contains(c.Url, StringComparer.OrdinalIgnoreCase) && string.Equals(c.ClientId, clientid, StringComparison.OrdinalIgnoreCase) && IsAppOnlyCacheEntry(c) == appOnly);
            if (entry?.Enabled == true)
            {
                return;
            }

            var addedEntry = entry == null;
            if (addedEntry)
            {
                entry = new TokenCacheConfiguration() { ClientId = clientid, Url = urls[0], AuthenticationType = authenticationType, Enabled = true };
                Settings.Current.Cache.Add(entry);
            }
            else
            {
                entry.Enabled = true;
            }

            try
            {
                Settings.Current.Save();
            }
            catch
            {
                if (addedEntry)
                {
                    Settings.Current.Cache.Remove(entry);
                }
                else
                {
                    entry.Enabled = false;
                }
                throw;
            }
        }

        private static void EnableAppOnlyCaching(Cmdlet cmdlet, string url, string clientid, AppOnlyTokenCache cacheHelper)
        {
            try
            {
                EnableCaching(url, clientid, true);
            }
            catch
            {
                try
                {
                    cacheHelper?.Clear();
                }
                catch (Exception ex)
                {
                    cmdlet.WriteWarning(string.Format(System.Globalization.CultureInfo.CurrentCulture, Resources.PersistedLoginRollbackFailed, ex.Message));
                }
                throw;
            }
        }

        private static void WriteCacheEnabledMessage(Cmdlet cmdlet)
        {
            cmdlet.WriteVerbose("Connecting using token cache. See https://pnp.github.io/powershell/articles/persistedlogin.html for more information.");
        }

        internal static void ClearCache(PnPConnection connection, Cmdlet cmdlet = null)
        {
            var appOnly = connection.ConnectionMethod == ConnectionMethod.AzureADAppOnly;
            var cacheUrl = !string.IsNullOrEmpty(connection.Url) ? connection.Url : GetDefaultTokenCacheUrl(connection.AzureEnvironment);
            var urls = GetCheckUrls(cacheUrl);
            var entry = Settings.Current.Cache?.FirstOrDefault(c => urls.Contains(c.Url, StringComparer.OrdinalIgnoreCase) && string.Equals(c.ClientId, connection.ClientId, StringComparison.OrdinalIgnoreCase) && IsAppOnlyCacheEntry(c) == appOnly);

            if (entry == null && connection.PersistedAppOnlyTokenCache == null)
            {
                cmdlet?.WriteWarning(string.Format(System.Globalization.CultureInfo.CurrentCulture, Resources.PersistedLoginNotFound, cacheUrl, connection.ClientId));
            }

            if (appOnly)
            {
                if (entry == null && connection.PersistedAppOnlyTokenCache == null)
                {
                    return;
                }

                var cacheHelper = connection.PersistedAppOnlyTokenCache
                    ?? new AppOnlyTokenCache(GetTokenCacheStorageProperties(cacheUrl, connection.ClientId, appOnly: true));
                cacheHelper.Clear();

                if (entry != null)
                {
                    var index = Settings.Current.Cache.IndexOf(entry);
                    Settings.Current.Cache.Remove(entry);
                    try
                    {
                        Settings.Current.Save();
                    }
                    catch
                    {
                        Settings.Current.Cache.Insert(index, entry);
                        throw;
                    }
                }
                return;
            }

            if (entry != null)
            {
                Settings.Current.Cache.Remove(entry);
                Settings.Current.Save();
            }

            if (connection.AuthenticationManager != null)
            {
                // Clearing the MSAL token cache can hang when the connection uses the WAM broker: the underlying
                // GetAccountsAsync/RemoveAsync calls go into the native broker, which can block waiting for a window
                // handle or message pump (most visibly when debugging in Visual Studio with F5). Run it off the
                // pipeline thread and bound the wait so Disconnect-PnPOnline -ClearPersistedLogin always returns.
                // The PnP-level persisted cache entry has already been removed above, so the persisted login is
                // cleared regardless of whether the broker account purge completes in time.
                try
                {
                    var clearCacheTask = Task.Run(() => connection.AuthenticationManager.ClearTokenCache());
                    if (!clearCacheTask.Wait(TimeSpan.FromSeconds(15)))
                    {
                        PnP.Framework.Diagnostics.Log.Debug("PnPConnection", "Clearing the MSAL token cache timed out (the authentication broker may be unavailable). Continuing disconnect.");
                    }
                }
                catch (Exception ex)
                {
                    PnP.Framework.Diagnostics.Log.Debug("PnPConnection", $"Clearing the MSAL token cache failed: {ex.Message}");
                }
            }
        }
        #endregion
    }
}