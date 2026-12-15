using System.Security.Cryptography;

namespace FinanceTracker.Api.Platform.Backups;

/// <summary>
/// AES-256-GCM with a key derived from the passphrase (PBKDF2-SHA256)
/// File layout: "FTBACKUP1" | salt (16) | nonce (12) | tag (16) | encrypted dump, with the tag also covering the header
/// </summary>
public static class BackupEncryption
{
    private static readonly byte[] Magic = "FTBACKUP1"u8.ToArray();
    private const int SaltSize = 16;
    private const int NonceSize = 12;
    private const int TagSize = 16;
    private const int KeySize = 32;
    private const int Iterations = 600_000;
    private static readonly int HeaderSize = Magic.Length + SaltSize + NonceSize;

    public static byte[] Encrypt(byte[] plain, string passphrase)
    {
        var salt = RandomNumberGenerator.GetBytes(SaltSize);
        var nonce = RandomNumberGenerator.GetBytes(NonceSize);
        var file = new byte[HeaderSize + TagSize + plain.Length];
        Magic.CopyTo(file, 0);
        salt.CopyTo(file, Magic.Length);
        nonce.CopyTo(file, Magic.Length + SaltSize);

        using var aes = new AesGcm(DeriveKey(passphrase, salt), TagSize);
        aes.Encrypt(nonce, plain,
            ciphertext: file.AsSpan(HeaderSize + TagSize),
            tag: file.AsSpan(HeaderSize, TagSize),
            associatedData: file.AsSpan(0, HeaderSize));
        return file;
    }

    public static byte[] Decrypt(byte[] file, string passphrase)
    {
        if (file.Length < HeaderSize + TagSize || !file.AsSpan(0, Magic.Length).SequenceEqual(Magic))
            throw new BackupException("This is not a FinanceTracker backup file.");

        var salt = file.AsSpan(Magic.Length, SaltSize);
        var nonce = file.AsSpan(Magic.Length + SaltSize, NonceSize);
        var plain = new byte[file.Length - HeaderSize - TagSize];

        using var aes = new AesGcm(DeriveKey(passphrase, salt), TagSize);
        try
        {
            aes.Decrypt(nonce,
                ciphertext: file.AsSpan(HeaderSize + TagSize),
                tag: file.AsSpan(HeaderSize, TagSize),
                plaintext: plain,
                associatedData: file.AsSpan(0, HeaderSize));
        }
        catch (CryptographicException)
        {
            throw new BackupException("The backup can't be opened: wrong passphrase, or the file is damaged.");
        }
        return plain;
    }

    private static byte[] DeriveKey(string passphrase, ReadOnlySpan<byte> salt) =>
        Rfc2898DeriveBytes.Pbkdf2(passphrase, salt, Iterations, HashAlgorithmName.SHA256, KeySize);
}
