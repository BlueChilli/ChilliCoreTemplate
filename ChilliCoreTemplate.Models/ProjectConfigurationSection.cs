using Amazon;
using ChilliCoreTemplate.Models.Api.OAuth;
using ChilliCoreTemplate.Models.EmailAccount;
using ChilliCoreTemplate.Models.Stripe;
using ChilliSource.Cloud.Core.Email;
using ChilliSource.Cloud.Web;
using ChilliSource.Core.Extensions;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Configuration;
using Newtonsoft.Json;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json.Serialization;
using System.Text.RegularExpressions;
using System.Web;

namespace ChilliCoreTemplate.Models
{
    public static class ConfigurationSectionExtensions
    {
        public static string GetRequiredString(this IConfigurationSection section, string key)
        {
            var value = section?.GetString(key);
            if (String.IsNullOrEmpty(value))
            {
                throw new ApplicationException($"Configuration value not found or empty: {section.Key}:{key}");
            }

            return value;
        }

        public static string GetString(this IConfigurationSection section, string key)
        {
            return section?.GetValue<string>(key);
        }

        public static T GetRequiredValue<T>(this IConfigurationSection section, string key)
        {
            if (typeof(T) == typeof(string))
                return (T)(object)GetRequiredString(section, key);

            if (section == null)
                return default(T);

            var value = section.GetValue<T>(key);
            if (value == null)
            {
                throw new ApplicationException($"Configuration value not found: {section.Key}:{key}");
            }

            return value;
        }
    }

    public class ProjectSettings
    {
        private readonly IConfigurationSection _baseSection;
        private readonly FileStorageSection _fileStorageSection;
        private readonly EmailTemplateSection _emailTemplateSection;
        private readonly MailConfigurationSection _mailConfigurationSection;
        private readonly ApiConfigurationSection _apiConfigurationSection;
        private readonly HostingSection _hostingSection;
        private readonly GoogleApisSection _googleApisSection;

        public ProjectSettings(IConfiguration configuration)
        {
            _baseSection = configuration.GetSection("ProjectSettings:Base");
            AppSettings = new AppConfigurationSection(configuration.GetSection("ProjectSettings:AppSettings"));
            _fileStorageSection = new FileStorageSection(configuration.GetSection("ProjectSettings:FileStorage"));
            _emailTemplateSection = new EmailTemplateSection(configuration.GetSection("ProjectSettings:EmailTemplate"));
            _mailConfigurationSection = new MailConfigurationSection(configuration.GetSection("MailSettings"));
            SmsSettings = new SmsConfigurationSection(configuration.GetSection("SmsSettings"));
            _apiConfigurationSection = new ApiConfigurationSection(configuration.GetSection("ProjectSettings:Api"));
            _hostingSection = new HostingSection(configuration.GetSection("ProjectSettings:Hosting"));
            MobileSettings = new MobileSection(configuration.GetSection("ProjectSettings:Mobile"));
            MfaSettings = new MfaConfigurationSection(configuration.GetSection("ProjectSettings:Mfa"));
            OAuthsSettings = new OAuthsConfigurationSection(configuration.GetSection("ProjectSettings:OAuth"));
            _googleApisSection = new GoogleApisSection(configuration.GetSection("ProjectSettings:GoogleApis"));
            GoogleTagManager = new GoogleTagManagerSection(configuration.GetSection("ProjectSettings:GoogleTagManager"));
            GoogleRecaptcha = new GoogleRecaptchaSection(configuration.GetSection("ProjectSettings:GoogleRecaptcha"));
            StripeSettings = new StripeConfigurationSection(configuration.GetSection("ProjectSettings:Stripe"));
            ErrorLogSettings = new ErrorLogConfigurationSection(configuration.GetSection("ErrorLog"));
            SlackSettings = new SlackConfigurationSection(configuration.GetSection("Slack"));
            AwsSes = new AwsSesSection(configuration.GetSection("AWS:SES"));
        }

        /// <summary>
        /// Build a url using base url to replace "~"
        /// </summary>
        /// <param name="url">url to build. Pass in the format "~/myurl/tobuild"</param>
        /// <param name="parameters">anonymous object whose properties are turned into querystring key value pairs</param>
        /// <returns></returns>
        public string ResolveUrl(string url, object parameters = null)
        {
            return ResolveUrl(this.BaseUrl, url, parameters);
        }

        public string ResolveAppUrl(string url, object parameters = null)
        {
            return ResolveUrl(this.AppUrl, url, parameters);
        }

        public string ResolveApiUrl(string url, object parameters = null)
        {
            return ResolveUrl(this.ApiUrl, url, parameters);
        }

        private static string ResolveUrl(string baseUrl, string url, object parameters = null)
        {
            return new Uri(baseUrl).Append(url.TrimStart('~')).AddRouteQuery(parameters).ToString();
        }

        /// <summary>
        /// Gets a value of base url for the project configuration.
        /// </summary>
        public string BaseUrl => _baseSection.GetRequiredString("BaseUrl");

        public string AppUrl => _baseSection.GetString("AppUrl").DefaultTo(BaseUrl);

        public string ApiUrl => _baseSection.GetString("ApiUrl").DefaultTo(BaseUrl);

        /// <summary>
        /// Gets a value of host name for the project configuration.
        /// </summary>
        /// <returns></returns>
        public string HostName()
        {
            return new Uri(BaseUrl).Host;
        }

        /// <summary>
        /// Public url is used when public site is hosted elsewhere from the application. Eq squarespace. Defaults to BaseUrl if not entered.
        /// </summary>
        public string PublicUrl => _baseSection.GetString("PublicUrl").DefaultTo(BaseUrl);

        /// <summary>
        /// Gets a value of unique project id for this project, which is used as one of the seeds to some encryption and hashing algorithms.
        /// </summary>
        public Guid? ProjectId => _baseSection.GetRequiredValue<Guid?>("ProjectId");

        /// <summary>
        /// Gets a value of project name, which is used in some html and meta helpers as a default value.
        /// </summary>        
        public string ProjectName => _baseSection.GetRequiredString("ProjectName");

        /// <summary>
        /// Gets a value of project display name.
        /// </summary>
        public string ProjectDisplayName => _baseSection.GetString("ProjectDisplayName").DefaultTo(ProjectName);

        /// <summary>
        /// Legal entity of project
        /// </summary>        
        public string LegalName => _baseSection.GetRequiredString("LegalName");

        /// <summary>
        /// Email to send internal emails to
        /// </summary>
        public string AdminEmail => _baseSection.GetRequiredString("AdminEmail");

        /// <summary>
        /// Session length in hours
        /// </summary>
        public int SessionLength => _baseSection.GetValue<int>("SessionLength");

        /// <summary>
        /// Session length in hours for devices if using cookieless flag
        /// </summary>
        public int SessionLengthDevice => _baseSection.GetValue<int>("SessionLengthDevice");

        public bool UnbundledFiles => _baseSection.GetValue<bool?>("UnbundledFiles") ?? false;

        public bool PurgeOldAnonymousAccounts => _baseSection.GetValue<bool?>("PurgeOldAnonymousAccounts") ?? false;

        public bool HasMasterCompany => _baseSection.GetValue<bool?>("HasMasterCompany") ?? false;

        //https://codebeautify.org/shuffle-letters - replace default with this
        public string ShuffledAlphanumeric => _baseSection.GetRequiredString("ShuffledAlphanumeric");

        /// <summary>
        /// Do users use a link (default) or a one time password to confirm their email address?
        /// </summary>
        public UserConfirmationMethod UserConfirmationMethod => _baseSection.GetValue<UserConfirmationMethod?>("UserConfirmationMethod") ?? UserConfirmationMethod.Link;

        public bool DisableTasks => _baseSection.GetValue<bool?>("DisableTasks") ?? false;

        public AppConfigurationSection AppSettings;

        /// <summary>
        /// Gets an instance of the FileStorageSection section.
        /// </summary>        
        public FileStorageSection FileStorage => _fileStorageSection;

        /// <summary>
        /// Gets an instance of the Mail settings section.
        /// </summary>
        public MailConfigurationSection MailSettings => _mailConfigurationSection;

        /// <summary>
        /// Gets an instance of the Sms settings section.
        /// </summary>
        public SmsConfigurationSection SmsSettings;

        /// <summary>
        /// Gets an instance of the Api settings section.
        /// </summary>
        public ApiConfigurationSection ApiSettings => _apiConfigurationSection;

        /// <summary>
        /// Gets an instance of the Email Template settings section.
        /// </summary>
        public EmailTemplateSection EmailTemplate => _emailTemplateSection;

        public HostingSection Hosting => _hostingSection;

        public MobileSection MobileSettings { get; }

        public MfaConfigurationSection MfaSettings { get; }

        public OAuthsConfigurationSection OAuthsSettings { get; }

        public GoogleApisSection GoogleApis => _googleApisSection;

        public GoogleTagManagerSection GoogleTagManager;

        public GoogleRecaptchaSection GoogleRecaptcha;

        public StripeConfigurationSection StripeSettings { get; }

        public ErrorLogConfigurationSection ErrorLogSettings { get; }

        public SlackConfigurationSection SlackSettings { get; }

        public AwsSesSection AwsSes { get; }
    }

    #region Custom elements


    /// <summary>
    /// Represents S3 configuration element within a configuration file.
    /// </summary>
    public class S3Element
    {
        IConfigurationSection _section;

        public S3Element(IConfigurationSection section)
        {
            _section = section;
        }

        /// <summary>
        /// Gets a value of S3 access key Id.
        /// </summary>        
        public string AccessKeyId => _section.GetString("S3:AccessKeyId");

        /// <summary>
        /// Gets a value of S3 secret access key.
        /// </summary>        
        public string SecretAccessKey => _section.GetString("S3:SecretAccessKey");

        /// <summary>
        /// Gets a value of S3 bucket name.
        /// </summary>        
        public string Bucket => _section.GetString("S3:Bucket");

        /// <summary>
        /// Gets a value of S3 region.
        /// </summary>
        public string Region => _section.GetString("S3:Region");

        /// <summary>
        /// Gets a value of S3 host name.
        /// </summary>        
        public string Host => _section.GetString("S3:Host") ?? "s3.amazonaws.com";

        public string ImagePrefix => _section.GetRequiredString("S3:ImagePrefix");
    }

    /// <summary>
    /// Represents local storage configuration element within a configuration file.
    /// </summary>
    public class LocalStorageElement
    {
        IConfigurationSection _section;

        public LocalStorageElement(IConfigurationSection section)
        {
            _section = section;
        }

        public string BasePath => _section.GetString("Local:BasePath");

        public string ImagePrefix => _section.GetRequiredString("Local:ImagePrefix");
    }


    public enum FileStorageProvider : int
    {
        S3 = 1,
        Azure,
        Local
    }

    /// <summary>
    /// Represents azure storage configuration element within a configuration file.
    /// </summary>
    public class FileStorageSection
    {
        IConfigurationSection _section;
        S3Element _s3;
        AzureStorageElement _azure;
        LocalStorageElement _local;


        public FileStorageSection(IConfigurationSection section)
        {
            _section = section;
            _s3 = new S3Element(section);
            _azure = new AzureStorageElement(section);
            _local = new LocalStorageElement(section);
        }

        /// <summary>
        /// Gets the default storage provider: S3 or Azure
        /// </summary>        
        public FileStorageProvider DefaultProvider => _section.GetRequiredValue<FileStorageProvider?>("DefaultProvider").Value;

        /// <summary>
        /// Gets a value representing a S3Element from configuration file.
        /// </summary>        
        public S3Element S3 => _s3;

        /// <summary>
        /// Gets a value representing a AzureStorageElement from configuration file.
        /// </summary>        
        public AzureStorageElement Azure => _azure;

        public LocalStorageElement Local => _local;
    }

    /// <summary>
    /// Represents azure storage configuration element within a configuration file.
    /// </summary>
    public class AzureStorageElement
    {
        IConfigurationSection _section;

        public AzureStorageElement(IConfigurationSection section)
        {
            _section = section;
        }

        /// <summary>
        /// Gets a value of azure storage account name.
        /// </summary>        
        public string AccountName => _section.GetString("Azure:AccountName");

        /// <summary>
        /// Gets a value of azure storage account key.
        /// </summary>
        public string AccountKey => _section.GetString("Azure:AccountKey");

        /// <summary>
        /// Gets a value of azure storage container.
        /// </summary>        
        public string Container => _section.GetString("Azure:Container");

        /// <summary>
        /// Gets a value of azure storage container.
        /// </summary>        
        public string ImagePrefix => _section.GetString("Azure:ImagePrefix");
    }


    #endregion

    public class MailAddressConfiguration
    {
        private readonly IConfigurationSection _configuration;
        private readonly string _address;
        private readonly string _displayName;

        public MailAddressConfiguration(IConfigurationSection configuration)
        {
            _configuration = configuration;
            _address = _configuration.GetString("address");
            _displayName = _configuration.GetString("displayName");
        }

        public EmailData_Address EmailAddress => !String.IsNullOrWhiteSpace(_address) ? new EmailData_Address(_address, _displayName) : null;

        public string Address => _address;
        public string DisplayName => _displayName;
    }

    public class MailConfigurationSection
    {
        private readonly IConfigurationSection _section;
        private readonly MailAddressConfiguration _fromAddressConfiguration;
        private readonly MailAddressConfiguration _redirecToAddressConfigiration;
        private readonly MailAddressConfiguration _bccAddressConfiguration;

        public MailConfigurationSection(IConfigurationSection section)
        {
            _section = section;
            _fromAddressConfiguration = new MailAddressConfiguration(_section.GetSection("from"));
            _redirecToAddressConfigiration = new MailAddressConfiguration(_section.GetSection("redirectTo"));
            _bccAddressConfiguration = new MailAddressConfiguration(_section.GetSection("bcc"));
        }

        /// <summary>
        /// Gets the default storage provider: S3 or Azure
        /// </summary>        
        public EmailData_Address From => _fromAddressConfiguration?.EmailAddress;


        public string Host => _section.GetString("network:host");

        public int Port => _section.GetValue<int>("network:port");

        public string UserName => _section.GetString("network:username");

        public string Password => _section.GetString("network:password");

        public bool EnableSsl => _section.GetValue<bool>("network:enableSsl");

        public MailConfigurationQuarantine Quarantine => MailConfigurationQuarantine.FromSection(_section);

        public EmailData_Address Bcc => _bccAddressConfiguration?.EmailAddress;

        public string OkMatch => Host == "smtp.gmail.com" ? "2.0.0 OK" : Host == "smtp.sendgrid.net" ? "Ok: queued as" : "Ok";
    }

    /// <summary>
    /// When safe domains or safe emails are configured, email to anyone else is quarantined: it is sent to the local
    /// NullSmtpServer, which discards it, instead of the real mail server.
    /// </summary>
    public class MailConfigurationQuarantine
    {
        public bool Enabled => SafeDomains.Any() || SafeEmails.Any();

        /// <summary>
        /// example.com,test.com
        /// </summary>
        public IEnumerable<string> SafeDomains { get; set; }

        /// <summary>
        /// jim@example.com,jane@test.com. Plus addressing is allowed: jim+test@example.com is safe when jim@example.com is.
        /// </summary>
        public IEnumerable<string> SafeEmails { get; set; }

        internal static MailConfigurationQuarantine FromSection(IConfigurationSection section)
        {
            var safeDomains = section.GetString("quarantine:safeDomains");
            var safeEmails = section.GetString("quarantine:safeEmails");
            return new MailConfigurationQuarantine
            {
                SafeDomains = String.IsNullOrEmpty(safeDomains) ? new List<string>() : safeDomains.Split(','),
                SafeEmails = String.IsNullOrEmpty(safeEmails) ? new List<string>() : safeEmails.Split(','),
            };
        }

        /// <summary>
        /// True when any of the ; separated addresses is not safe.
        /// </summary>
        public bool ShouldQuarantine(string email)
        {
            if (!Enabled) return false;
            var emails = email.Split(';', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries);
            return emails.Any(e => ShouldQuarantineSingle(e));
        }

        private bool ShouldQuarantineSingle(string email)
        {
            var domain = email.GetEmailAddressDomain();
            var emailBase = email.IndexOf('+') > 0 ? email.Substring(0, email.IndexOf("+")) + email.Substring(email.IndexOf("@")) : email;
            return !SafeDomains.Any(x => x.Same(domain)) && !SafeEmails.Any(x => x.Same(emailBase));
        }
    }

    public enum SmsProvider
    {
        Email = 1,
        Twilio
    }

    public class SmsConfigurationSection
    {
        private readonly IConfigurationSection _section;

        public SmsConfigurationSection(IConfigurationSection section)
        {
            _section = section;
        }

        public SmsProvider Provider => _section.GetRequiredValue<SmsProvider?>("Provider").Value;

        public string UserName => _section.GetString("Username");

        public string Password => _section.GetString("Password");

        public string SendUrl => _section.GetString("SendUrl");

        public string CallbackUrl => _section.GetString("CallbackUrl");

        public string ServiceId => _section.GetString("ServiceId");

        public string From => _section.GetString("From");

        public Regex SendViaEmailRegex => String.IsNullOrEmpty(_section.GetString("SendViaEmailRegex")) ? null : new Regex(_section.GetString("SendViaEmailRegex"));

    }

    /// <summary>
    /// Place to store one off application setting
    /// </summary>
    public class AppConfigurationSection
    {
        private readonly IConfigurationSection _section;

        public AppConfigurationSection(IConfigurationSection section)
        {
            _section = section;
        }

    }

    public enum PrivateApiKeyType
    {
        Dummy = 1
    }

    public class ApiConfigurationSection
    {
        private readonly IConfigurationSection _section;

        public ApiConfigurationSection(IConfigurationSection section)
        {
            _section = section;
        }

        /// <summary>
        /// Gets the api key value.
        /// </summary>
        public string ApiKey => _section.GetString("ApiKey");

        /// <summary>
        /// List of private keys for private api endpoints (server to server comms). 
        /// Can used with PrivateApiKey attribute.
        /// </summary>
        public Dictionary<PrivateApiKeyType, string> PrivateApiKeys => _section.GetSection("PrivateApiKeys").Get<Dictionary<PrivateApiKeyType, string>>();

        /// <summary>
        /// Log all api calls. Not recommended for production due to leaking confidential information
        /// </summary>
        public bool LogApiCalls => _section.GetValue<bool?>("LogApiCalls") ?? false;

        /// <summary>
        /// Filter out status codes not interested in for saving space / logging burden (eg 200)
        /// </summary>
        public int[] LogApiIgnore => _section.GetSection("LogApiIgnore").Get<int[]>() ?? [];
    }

    public class EmailTemplateSection
    {
        private readonly IConfigurationSection _section;

        public EmailTemplateSection(IConfigurationSection section)
        {
            _section = section;
        }

        /// <summary>
        /// Gets the bucket name
        /// </summary>
        public string Bucket => _section.GetString("Bucket");

        /// <summary>
        /// Gets the bucket name
        /// </summary>
        public string Email => _section.GetString("Email");
    }

    public class HostingSection
    {
        private readonly IConfigurationSection _section;

        public HostingSection(IConfigurationSection section)
        {
            _section = section;
        }

        /// <summary>
        /// Gets the allowed hosts (defaults to *). Comma delimited.
        /// https://learn.microsoft.com/en-us/dotnet/api/microsoft.aspnetcore.builder.forwardedheadersoptions.allowedhosts
        /// </summary>
        public string[] AllowedHosts => (_section.GetString("AllowedHosts") ?? "*").Split(',');

        /// <summary>
        /// Whether to redirect requests to the index.html page (for react projects)
        /// </summary>
        public bool UseIndexHtml => _section.GetValue<bool>("UseIndexHtml");

        /// <summary>
        /// Traffic from this host overrides setting of UseIndexHtml
        /// </summary>
        public string AdminHost => _section.GetString("AdminHost");

        /// <summary>
        /// Gets the bucket name
        /// </summary>
        public bool UnderELB => _section.GetValue<bool>("UnderELB");

        /// <summary>
        /// Gets the bucket name
        /// </summary>
        public bool HttpsOnly => _section.GetValue<bool>("HttpsOnly");

        public int? HttpsPort => _section.GetValue<int?>("HttpsPort");

        /// <summary>
        /// Gets the bucket name
        /// </summary>
        public bool Hsts => _section.GetValue<bool>("Hsts");

        /// <summary>
        /// File extensions (e.g. ".php") whose requests are rejected, to block vulnerability scanners.
        /// </summary>
        public List<string> BannedFileExtensions => _section.GetSection("BannedFileExtensions").Get<List<string>>() ?? [];

        /// <summary>
        /// Request paths (e.g. "/wp-admin") that are rejected, to block vulnerability scanners.
        /// </summary>
        public List<string> BannedPaths => _section.GetSection("BannedPaths").Get<List<string>>() ?? [];
    }

    public class MobileSection
    {
        private readonly IConfigurationSection _section;

        public MobileSection(IConfigurationSection section)
        {
            _section = section;
        }

        public AppleAppSettings Apple => _section.GetSection("Apple").Get<AppleAppSettings>();

        public AndroidAppSettings Android => _section.GetSection("Android").Get<AndroidAppSettings>();

        public string DeepLink => _section.GetString("DeepLink");

        public string ResolveAppLink(HttpRequest request)
        {
            var userAgent = request.Headers.UserAgent.FirstOrDefault() ?? String.Empty;
            return userAgent.Contains("android", StringComparison.InvariantCultureIgnoreCase) ? Android.Store : Apple.Store;
        }

        public string ResolveDeepLink(string link)
        {
            return link.Replace("~", this.DeepLink);
        }
    }

    public class AppleAppSettings
    {
        public string Id { get; set; }

        public string Store { get; set; }
    }

    public class AndroidAppSettings
    {
        public string Id { get; set; }

        public string[] CertIds { get; set; }

        public string Store { get; set; }
    }

    public class MfaConfigurationSection
    {
        private readonly IConfigurationSection _section;

        public MfaConfigurationSection(IConfigurationSection section)
        {
            _section = section;
        }

        public bool Enabled => _section.GetValue<bool>("Enabled");

        public string Secret => _section.GetRequiredString("Secret");

        public int? TrustDeviceInDays => _section.GetValue<int?>("TrustDeviceInDays");

        public List<string> WhitelistedEmails => _section.GetSection("WhitelistedEmails").Get<List<string>>() ?? [];

        public bool IsWhitelisted(UserData userData)
        {
            return userData != null && !String.IsNullOrEmpty(userData.Email) && WhitelistedEmails.Any(x => x.Same(userData.Email));
        }
    }

    public class OAuthsConfigurationSection
    {
        private readonly IConfigurationSection _section;

        public OAuthsConfigurationSection(IConfigurationSection section)
        {
            _section = section;
        }

        public string DefaultUrl => _section.GetString("DefaultUrl");

        public List<OAuthsConfigurationElement> OAuths => _section.GetSection("OAuths").GetChildren().Select(x => new OAuthsConfigurationElement(x)).ToList();

    }

    public class OAuthsConfigurationElement
    {
        private readonly IConfigurationSection _section;

        public OAuthsConfigurationElement(IConfigurationSection section)
        {
            _section = section;
        }

        public OAuthProvider Provider => EnumHelper.Parse<OAuthProvider>(_section.GetString("Provider") ?? "Unknown");

        public string AppBundleId => _section.GetString("AppBundleId");

        public string ClientId => _section.GetString("ClientId");

        public string ClientSecret => _section.GetString("ClientSecret");

        public OAuthJWT ClientJWT => _section.GetSection("ClientJWT").Get<OAuthJWT>();

        public string Scopes => _section.GetString("Scopes");

        public bool AutoLink => _section.GetValue<bool>("AutoLink");

        public bool AutoSignInUp => _section.GetValue<bool>("AutoSignInUp");

    }
    public class GoogleApisSection
    {
        private readonly IConfigurationSection _section;

        public GoogleApisSection(IConfigurationSection section)
        {
            _section = section;
        }

        /// <summary>
        /// Gets the api key value.
        /// </summary>
        public string ApiKey => _section.GetString("ApiKey");

        public string Libraries => _section.GetString("Libraries");

        /// <summary>
        /// Gets the private api key value (server side calls).
        /// </summary>
        public string PrivateApiKey => _section.GetString("PrivateApiKey");

        /// <summary>
        /// Gets the timezone api key value (server side calls).
        /// </summary>
        public string TimezoneApiKey => _section.GetString("TimezoneApiKey");

        public GoogleApisServiceCredential ServiceCredential => _section.GetSection("ServiceCredential").Get<GoogleApisServiceCredential>();
    }

    public class GoogleApisServiceCredential
    {
        [ConfigurationKeyName("type")]
        [JsonProperty("type")]
        public string Type { get; set; }

        [ConfigurationKeyName("project_id")]
        [JsonProperty("project_id")]
        public string ProjectId { get; set; }

        [ConfigurationKeyName("private_key_id")]
        [JsonProperty("private_key_id")]
        public string PrivateKeyId { get; set; }

        [ConfigurationKeyName("private_key")]
        [JsonProperty("private_key")]
        public string PrivateKey { get; set; }

        [ConfigurationKeyName("client_email")]
        [JsonProperty("client_email")]
        public string ClientEmail { get; set; }

        [ConfigurationKeyName("client_id")]
        [JsonProperty("client_id")]
        public string ClientId { get; set; }

        [ConfigurationKeyName("auth_uri")]
        [JsonProperty("auth_uri")]
        public string AuthUri { get; set; }

        [ConfigurationKeyName("token_uri")]
        [JsonProperty("token_uri")]
        public string TokenUri { get; set; }

        [ConfigurationKeyName("auth_provider_x509_cert_url")]
        [JsonProperty("auth_provider_x509_cert_url")]
        public string AuthProviderX509CertUrl { get; set; }

        [ConfigurationKeyName("client_x509_cert_url")]
        [JsonProperty("client_x509_cert_url")]
        public string ClientX509CertUrl { get; set; }

        [ConfigurationKeyName("universe_domain")]
        [JsonProperty("universe_domain")]
        public string UniverseDomain { get; set; }
    }

    public class GoogleTagManagerSection
    {
        private readonly IConfigurationSection _section;

        public GoogleTagManagerSection(IConfigurationSection section)
        {
            _section = section;
        }

        /// <summary>
        /// When enabled component is rendered
        /// </summary>
        public bool Enabled => _section.GetValue<bool>("Enabled");

        /// <summary>
        /// Gets the tag id value.
        /// </summary>
        public string TagId => _section.GetString("TagId");

    }

    public class GoogleRecaptchaSection
    {
        private readonly IConfigurationSection _section;

        public GoogleRecaptchaSection(IConfigurationSection section)
        {
            _section = section;
        }

        public bool Enabled => _section.GetValue<bool>("Enabled");

        public string PublicApiKey => _section.GetString("PublicApiKey");

        public string PrivateApiKey => _section.GetString("PrivateApiKey");

        public double DefaultScore => _section.GetValue<double?>("DefaultScore") ?? 0.5;

        public Guid DebugToken => _section.GetValue<Guid>("DebugToken");
    }

    public class ErrorLogConfigurationSection
    {
        private readonly IConfigurationSection _section;

        public ErrorLogConfigurationSection(IConfigurationSection section)
        {
            _section = section;
        }

        /// <summary>
        /// When enabled error log emails are sent
        /// </summary>
        public bool Enabled => _section.GetValue<bool>("Enabled");

        /// <summary>
        /// Trigger to send error alert email
        /// </summary>
        public int ErrorCount => _section.GetValue<int>("ErrorCount");

        /// <summary>
        /// Csv list of emails to send errors emails to 
        /// </summary>
        public string EmailTo => _section.GetString("EmailTo");

        /// <summary>
        /// Csv list of days to send error summary emails to 
        /// </summary>
        public string ErrorDays => _section.GetString("ErrorDays");

    }

    public class SlackConfigurationSection
    {
        private readonly IConfigurationSection _section;

        public SlackConfigurationSection(IConfigurationSection section)
        {
            _section = section;
        }

        /// <summary>
        /// Message destinations
        /// </summary>
        public List<SlackWebhookConfigurationElement> Webhooks => _section.GetSection("Webhooks").GetChildren().Select(x => new SlackWebhookConfigurationElement(x)).ToList();

        /// <summary>
        /// Only when enabled will slack service attempt to send messages (defaults to false if not specified)
        /// </summary>
        public bool Enabled => _section.GetValue<bool?>("Enabled") ?? false;

    }

    public class SlackWebhookConfigurationElement
    {
        private readonly IConfigurationSection _section;

        public SlackWebhookConfigurationElement(IConfigurationSection section)
        {
            _section = section;
        }

        /// <summary>
        /// Channel type
        /// </summary>
        public SlackChannelType Type => EnumHelper.Parse<SlackChannelType>(_section.GetString("Type"));

        /// <summary>
        /// Message destination
        /// </summary>
        public string Url => _section.GetString("Url");

        /// <summary>
        /// Slack member ids to mention, each with the lowest message importance that mentions them
        /// </summary>
        public Dictionary<string, SlackMessageImportance> Members => _section.GetSection("Members").Get<Dictionary<string, SlackMessageImportance>>();
    }

    public enum SlackChannelType
    {
        Default
    }

    public enum SlackMessageImportance
    {
        Low,
        Normal,
        High
    }

    /// <summary>
    /// AWS SES settings (AWS:SES).
    /// </summary>
    public class AwsSesSection
    {
        private readonly IConfigurationSection _section;

        public AwsSesSection(IConfigurationSection section)
        {
            _section = section;
        }

        public string Key => _section.GetString("Key");
        public string Secret => _section.GetString("Secret");
        public RegionEndpoint Region => String.IsNullOrEmpty(_section.GetString("Region")) ? null : RegionEndpoint.GetBySystemName(_section.GetString("Region"));

        /// <summary>
        /// IAM identity (caller identity) this app sends mail as. When set, SES notifications for mail sent by another identity are ignored.
        /// </summary>
        public string IAM => _section.GetString("IAM");
    }
}