using FinanceTracker.Api.Platform.Database;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;

namespace FinanceTracker.Api.Platform.Auth;

/// <summary>The reset-password command: sets the password, clears any pause and signs out every device</summary>
public static class PasswordReset
{
    public const string CommandName = "reset-password";

    public static async Task<int> RunCommandAsync(IServiceProvider services)
    {
        var password = ReadPassword("New password: ");
        if (password.Length < SignInRules.MinPasswordLength)
        {
            Console.Error.WriteLine($"Use at least {SignInRules.MinPasswordLength} characters. Nothing changed.");
            return 1;
        }
        if (ReadPassword("Type it again: ") != password)
        {
            Console.Error.WriteLine("The two passwords don't match. Nothing changed.");
            return 1;
        }

        using var scope = services.CreateScope();
        await SetPasswordAsync(
            scope.ServiceProvider.GetRequiredService<AppDbContext>(),
            password,
            scope.ServiceProvider.GetRequiredService<TimeProvider>());

        Console.WriteLine("Password set. Every device has been signed out.");
        return 0;
    }

    public static async Task SetPasswordAsync(AppDbContext db, string password, TimeProvider clock)
    {
        var owner = await db.Owner.SingleOrDefaultAsync();
        if (owner is null)
        {
            owner = new Owner();
            db.Owner.Add(owner);
        }

        owner.PasswordHash = new PasswordHasher<Owner>().HashPassword(owner, password);
        owner.FailedSignIns = 0;
        owner.LockedUntil = null;
        owner.SessionVersion++;
        owner.UpdatedAt = clock.GetUtcNow();
        await db.SaveChangesAsync();
    }

    /// <summary>Reads a line without echoing it, or plainly when input is piped</summary>
    private static string ReadPassword(string prompt)
    {
        Console.Write(prompt);
        if (Console.IsInputRedirected)
        {
            var line = Console.ReadLine() ?? "";
            Console.WriteLine();
            return line;
        }

        var chars = new List<char>();
        while (true)
        {
            var key = Console.ReadKey(intercept: true);
            if (key.Key == ConsoleKey.Enter) break;
            if (key.Key == ConsoleKey.Backspace) { if (chars.Count > 0) chars.RemoveAt(chars.Count - 1); }
            else if (!char.IsControl(key.KeyChar)) chars.Add(key.KeyChar);
        }
        Console.WriteLine();
        return new string([.. chars]);
    }
}
