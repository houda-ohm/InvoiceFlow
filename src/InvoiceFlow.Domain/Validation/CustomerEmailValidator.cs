using System.Net.Mail;

namespace InvoiceFlow.Domain.Validation;

public static class CustomerEmailValidator
{
    public const int MaximumLength = 320;
    public const string ErrorMessage = "Customer email must be a valid email address.";

    public static bool IsValid(string? email)
    {
        if (string.IsNullOrWhiteSpace(email))
        {
            return false;
        }

        var normalizedEmail = email.Trim();
        return normalizedEmail.Length <= MaximumLength
            && MailAddress.TryCreate(normalizedEmail, out var address)
            && address is not null
            && string.Equals(address.Address, normalizedEmail, StringComparison.OrdinalIgnoreCase);
    }
}
