namespace InvoiceFlow.Application.Exceptions;

public sealed class ValidationException(string message) : Exception(message);

public sealed class ConflictException(string message) : Exception(message)
{
    public const string DuplicateUniqueValueMessage = "A record with these unique values already exists.";
}

public sealed class NotFoundException(string message) : Exception(message);
