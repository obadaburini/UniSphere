using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.Localization;

namespace UniSphere.Services;

public sealed class LocalizedIdentityErrorDescriber(IStringLocalizer<SharedResource> text) : IdentityErrorDescriber
{
    public override IdentityError DefaultError() => Error(nameof(DefaultError), "Something went wrong. Please try again.");
    public override IdentityError ConcurrencyFailure() => Error(nameof(ConcurrencyFailure), "The account was changed by another request. Reload the page and try again.");
    public override IdentityError PasswordMismatch() => Error(nameof(PasswordMismatch), "Incorrect password.");
    public override IdentityError InvalidToken() => Error(nameof(InvalidToken), "This confirmation link is invalid, expired, or already used.");
    public override IdentityError InvalidEmail(string? email) => Error(nameof(InvalidEmail), "Enter a valid email address.");
    public override IdentityError InvalidUserName(string? userName) => Error(nameof(InvalidUserName), "Enter a valid username.");
    public override IdentityError DuplicateEmail(string email) => Error(nameof(DuplicateEmail), "An account with this email already exists.");
    public override IdentityError DuplicateUserName(string userName) => Error(nameof(DuplicateUserName), "An account with this username already exists.");
    public override IdentityError PasswordTooShort(int length) => Error(nameof(PasswordTooShort), "The password must contain at least {0} characters.", length);
    public override IdentityError PasswordRequiresUniqueChars(int uniqueChars) => Error(nameof(PasswordRequiresUniqueChars), "The password must contain at least {0} different characters.", uniqueChars);
    public override IdentityError PasswordRequiresNonAlphanumeric() => Error(nameof(PasswordRequiresNonAlphanumeric), "The password must contain a non-alphanumeric character.");
    public override IdentityError PasswordRequiresDigit() => Error(nameof(PasswordRequiresDigit), "The password must contain a digit.");
    public override IdentityError PasswordRequiresLower() => Error(nameof(PasswordRequiresLower), "The password must contain a lowercase letter.");
    public override IdentityError PasswordRequiresUpper() => Error(nameof(PasswordRequiresUpper), "The password must contain an uppercase letter.");

    private IdentityError Error(string code, string key, params object[] arguments) => new()
    {
        Code = code,
        Description = text[key, arguments].Value
    };
}
