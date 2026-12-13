using System.Security.Cryptography;
using Spydersoft.HomeLens.Host.Secrets;

namespace Spydersoft.HomeLens.Host.UnitTests;

public class SecretProtectorTests
{
    private readonly SecretProtector _protector = new(RandomNumberGenerator.GetBytes(SecretProtector.KeySize));

    [Test]
    public void Round_trips_and_differs_each_time()
    {
        var first = _protector.Protect("secret", "a/b");

        Assert.Multiple(() =>
        {
            Assert.That(_protector.Unprotect(first, "a/b"), Is.EqualTo("secret"));
            Assert.That(_protector.Protect("secret", "a/b"), Is.Not.EqualTo(first));
        });
    }

    [Test]
    public void Fails_for_another_setting_or_key()
    {
        var value = _protector.Protect("secret", "a/b");
        var other = new SecretProtector(RandomNumberGenerator.GetBytes(SecretProtector.KeySize));

        Assert.Multiple(() =>
        {
            Assert.That(() => _protector.Unprotect(value, "a/c"), Throws.InstanceOf<CryptographicException>());
            Assert.That(() => other.Unprotect(value, "a/b"), Throws.InstanceOf<CryptographicException>());
        });
    }
}
