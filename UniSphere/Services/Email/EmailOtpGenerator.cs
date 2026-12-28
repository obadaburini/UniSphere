using System.Globalization;
using System.Security.Cryptography;

namespace UniSphere.Services.Email;

public interface IEmailOtpGenerator
{
    string Generate();
}

public sealed class EmailOtpGenerator : IEmailOtpGenerator
{
    public string Generate() => RandomNumberGenerator.GetInt32(0, 1_000_000).ToString("D6", CultureInfo.InvariantCulture);
}
