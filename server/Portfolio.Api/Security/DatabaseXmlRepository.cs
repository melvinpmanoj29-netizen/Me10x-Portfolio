using System.Data;
using System.Security.Cryptography;
using System.Text;
using System.Xml.Linq;
using Microsoft.AspNetCore.DataProtection.Repositories;
using Portfolio.Api.Data;

namespace Portfolio.Api.Security;

/// <summary>Stores ASP.NET Data Protection keys in the portfolio database (encrypted at rest when Security:DataProtectionKey is set).</summary>
public sealed class DatabaseXmlRepository : IXmlRepository
{
    private readonly PortfolioDatabase _db;
    private readonly byte[]? _key;

    public DatabaseXmlRepository(PortfolioDatabase db, string? encryptionSecret)
    {
        _db = db;
        if (!string.IsNullOrWhiteSpace(encryptionSecret))
        {
            _key = SHA256.HashData(Encoding.UTF8.GetBytes(encryptionSecret));
        }
    }

    public IReadOnlyCollection<XElement> GetAllElements()
    {
        using var conn = _db.OpenConnectionAsync(CancellationToken.None).GetAwaiter().GetResult();
        using var cmd = PortfolioDatabase.CreateCommand(conn, "SELECT xml FROM dbo.data_protection_keys ORDER BY created_at");
        using var reader = cmd.ExecuteReader();
        var elements = new List<XElement>();
        while (reader.Read())
        {
            var stored = reader.GetString(0);
            var xmlText = UnprotectXml(stored);
            if (!string.IsNullOrWhiteSpace(xmlText))
            {
                elements.Add(XElement.Parse(xmlText));
            }
        }
        return elements;
    }

    public void StoreElement(XElement element, string friendlyName)
    {
        var id = element.Attribute("id")?.Value;
        if (string.IsNullOrWhiteSpace(id)) id = Guid.NewGuid().ToString("D");
        var payload = ProtectXml(element.ToString(SaveOptions.DisableFormatting));

        using var conn = _db.OpenConnectionAsync(CancellationToken.None).GetAwaiter().GetResult();
        using var update = PortfolioDatabase.CreateCommand(conn, "UPDATE dbo.data_protection_keys SET friendly_name=@name,xml=@xml WHERE id=@id");
        PortfolioDatabase.AddParam(update, "@id", DbType.String, id, 200);
        PortfolioDatabase.AddParam(update, "@name", DbType.String, friendlyName);
        PortfolioDatabase.AddParam(update, "@xml", DbType.String, payload);
        if (update.ExecuteNonQuery() > 0) return;

        using var insert = PortfolioDatabase.CreateCommand(conn, "INSERT INTO dbo.data_protection_keys(id,friendly_name,xml) VALUES (@id,@name,@xml)");
        PortfolioDatabase.AddParam(insert, "@id", DbType.String, id, 200);
        PortfolioDatabase.AddParam(insert, "@name", DbType.String, friendlyName);
        PortfolioDatabase.AddParam(insert, "@xml", DbType.String, payload);
        insert.ExecuteNonQuery();
    }

    private string ProtectXml(string xml)
    {
        if (_key is null) return xml;
        var plaintext = Encoding.UTF8.GetBytes(xml);
        var nonce = RandomNumberGenerator.GetBytes(12);
        var tag = new byte[16];
        var ciphertext = new byte[plaintext.Length];
        using var aes = new AesGcm(_key, 16);
        aes.Encrypt(nonce, plaintext, ciphertext, tag);
        return "enc:v1:" + Convert.ToBase64String(nonce) + ":" + Convert.ToBase64String(tag) + ":" + Convert.ToBase64String(ciphertext);
    }

    private string? UnprotectXml(string stored)
    {
        if (!stored.StartsWith("enc:v1:", StringComparison.Ordinal)) return stored;
        if (_key is null) throw new InvalidOperationException("Security:DataProtectionKey is required to decrypt stored Data Protection keys.");
        var parts = stored.Split(':');
        if (parts.Length != 5) return null;
        var nonce = Convert.FromBase64String(parts[2]);
        var tag = Convert.FromBase64String(parts[3]);
        var ciphertext = Convert.FromBase64String(parts[4]);
        var plaintext = new byte[ciphertext.Length];
        using var aes = new AesGcm(_key, 16);
        aes.Decrypt(nonce, ciphertext, tag, plaintext);
        return Encoding.UTF8.GetString(plaintext);
    }
}
