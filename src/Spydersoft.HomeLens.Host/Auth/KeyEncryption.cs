using System.Xml.Linq;
using Microsoft.AspNetCore.DataProtection.XmlEncryption;
using Spydersoft.HomeLens.Host.Secrets;

namespace Spydersoft.HomeLens.Host.Auth;

/// <summary>Encrypts the data protection keys with the master key, so the database alone cannot forge a cookie.</summary>
public sealed class KeyEncryptor(SecretProtector protector) : IXmlEncryptor
{
    internal const string Purpose = "data-protection-key";

    public EncryptedXmlInfo Encrypt(XElement plaintextElement) => new(
        new XElement("protectedKey", protector.Protect(plaintextElement.ToString(), Purpose)),
        typeof(KeyDecryptor));
}

public sealed class KeyDecryptor(IServiceProvider services) : IXmlDecryptor
{
    public XElement Decrypt(XElement encryptedElement) => XElement.Parse(
        services.GetRequiredService<SecretProtector>().Unprotect(encryptedElement.Value, KeyEncryptor.Purpose));
}
