using InvoiceFlow.Application.Exceptions;

namespace InvoiceFlow.Application.Pagination;

public static class PaginationValidator
{
    public static void Validate(int pageNumber, int pageSize)
    {
        if (pageNumber < 1)
        {
            throw new ValidationException("Page number must be greater than zero.");
        }

        if (pageSize is < 1 or > 100)
        {
            throw new ValidationException("Page size must be between 1 and 100.");
        }
    }
}
