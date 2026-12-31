namespace AiShop.Services;

/// <summary>Bound from the "Smtp" section of appsettings.json / user-secrets. The password never leaves the server.</summary>
public class SmtpOptions
{
    public string Host { get; set; } = "smtp.gmail.com";

    /// <summary>587 = the connection starts in plain text and switches to TLS (STARTTLS) before the password is sent.</summary>
    public int Port { get; set; } = 587;
    public string User { get; set; } = "";
    public string Password { get; set; } = "";

    /// <summary>The address customers see. Empty = the same as <see cref="User"/>.</summary>
    public string From { get; set; } = "";
    public string FromName { get; set; } = "FreeMarket";
    public int TimeoutSeconds { get; set; } = 20;

    /// <summary>Start of the links inside the emails.</summary>
    public string SiteUrl { get; set; } = "https://localhost:7243";

    /// <summary>Emails that are not sent are kept here as .eml files. The folder is outside wwwroot, so the site never serves it.</summary>
    public string OutboxFolder { get; set; } = "App_Data/outbox";

    /// <summary>Without a user and a password the shop works as usual and only saves its emails.</summary>
    public bool IsConfigured => !string.IsNullOrWhiteSpace(Host) && !string.IsNullOrWhiteSpace(User) && !string.IsNullOrWhiteSpace(Password);

    public string FromAddress => !string.IsNullOrWhiteSpace(From) ? From : User.Contains('@') ? User : "shop@example.com";

    /// <summary>A mail server on this computer (used in tests) is the only one that may be used without encryption.</summary>
    public bool UseTls => !(Host is "localhost" or "127.0.0.1" or "::1") || Port == 587;
}
