using System.ComponentModel.DataAnnotations;
using InvoiceFlow.Domain.Validation;

namespace InvoiceFlow.Api.Attributes;

[AttributeUsage(AttributeTargets.Property | AttributeTargets.Field | AttributeTargets.Parameter)]
public sealed class CustomerEmailAddressAttribute : ValidationAttribute
{
    public CustomerEmailAddressAttribute()
        : base(CustomerEmailValidator.ErrorMessage)
    {
    }

    public override bool IsValid(object? value)
    {
        if (value is null)
        {
            return true;
        }

        if (value is not string email)
        {
            return false;
        }

        return string.IsNullOrWhiteSpace(email) || CustomerEmailValidator.IsValid(email);
    }
}
