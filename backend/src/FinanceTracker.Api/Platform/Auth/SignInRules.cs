namespace FinanceTracker.Api.Platform.Auth;

/// <summary>Sign-in limits and session lengths</summary>
public static class SignInRules
{
    public const int MaxWrongPasswords = 5;
    public static readonly TimeSpan PauseAfterTooManyTries = TimeSpan.FromMinutes(15);

    /// <summary>"Keep me signed in" lasts 90 days, renewed while the app is used</summary>
    public static readonly TimeSpan KeepSignedIn = TimeSpan.FromDays(90);

    public const int MinPasswordLength = 8;

    public const string SessionVersionClaim = "session_version";
}
