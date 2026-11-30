# InvoiceFlow

InvoiceFlow is a REST API for managing customers and invoices. It is built with ASP.NET Core and follows a Clean Architecture-style separation between the API, application, domain, and infrastructure projects.

## Features

- Customer create, read, update, and delete operations
- Customer email validation and case-insensitive uniqueness
- Invoice creation with line items and paginated invoice listing
- Invoice lifecycle management: Draft, Sent, Paid, and Overdue
- SQL Server persistence through Entity Framework Core
- Problem Details responses for API errors
- Development-only Swagger UI and an aggregate health endpoint

## Solution structure

| Project | Responsibility |
| --- | --- |
| `src/InvoiceFlow.Domain` | Customer and invoice entities, invoice status, and customer email validation |
| `src/InvoiceFlow.Application` | Use-case services, DTOs, pagination, and application abstractions |
| `src/InvoiceFlow.Infrastructure` | EF Core `DbContext`, SQL Server configuration, and migrations |
| `src/InvoiceFlow.Api` | HTTP controllers, request DTOs, middleware, Swagger, and health checks |
| `tests/InvoiceFlow.UnitTests` | Domain and application unit tests |
| `tests/InvoiceFlow.ApiTests` | API tests, primarily using EF Core InMemory, plus opt-in SQL Server tests |

## Technology

- .NET 10
- ASP.NET Core Web API
- Entity Framework Core 10 with SQL Server
- Swashbuckle.AspNetCore
- xUnit

## Prerequisites

- .NET 10 SDK
- SQL Server for local API use
- The `dotnet-ef` command-line tool to manage EF Core migrations

Install the EF tool if it is not already available:

```powershell
dotnet tool install --global dotnet-ef
```

## Configuration

The API requires the `ConnectionStrings:InvoiceFlow` setting and a non-empty `Cors:AllowedOrigins` list. The checked-in `appsettings.json` includes localhost origins for common frontend development ports. Override these values as needed for your environment.

Keep database credentials out of source control. For local Development, configure the connection string with User Secrets:

```powershell
dotnet user-secrets set "ConnectionStrings:InvoiceFlow" "Server=<your-sql-server>;Database=InvoiceFlowDb;Trusted_Connection=True;TrustServerCertificate=True" --project src/InvoiceFlow.Api/InvoiceFlow.Api.csproj
```

Replace `<your-sql-server>` with your SQL Server host and instance. The API project already has a User Secrets ID configured. In hosted environments, provide the setting through the platform's secret or environment-variable mechanism, such as `ConnectionStrings__InvoiceFlow`.

## Database setup

The EF Core migrations create the `Customers`, `Invoices`, and `InvoiceItems` tables:

- `20261121122651_InitialCreate`
- `20261130151719_AddCustomerEmailUniqueIndex`

The second migration configures `Customers.Email` with a case-insensitive SQL Server collation and adds the unique index `IX_Customers_Email`. Invoice numbers also have a unique index.

After configuring a connection string for a **development database**, apply migrations from the solution root:

```powershell
$env:ASPNETCORE_ENVIRONMENT = "Development"
dotnet ef database update --project src/InvoiceFlow.Infrastructure/InvoiceFlow.Infrastructure.csproj --startup-project src/InvoiceFlow.Api/InvoiceFlow.Api.csproj
```

Run the EF tooling with the Development environment so the API startup loads its Development configuration, including User Secrets.

Do not point local development or test commands at a production database.

## Run locally

From the solution root:

```powershell
dotnet run --project src/InvoiceFlow.Api/InvoiceFlow.Api.csproj --launch-profile https
```

The HTTPS launch profile uses `https://localhost:7174` and `http://localhost:5137`. The HTTP-only profile uses `http://localhost:5137`. HTTPS redirection is enabled by the API.

## API overview

Customer endpoints:

| Method | Route | Description |
| --- | --- | --- |
| `POST` | `/api/customers` | Create a customer |
| `GET` | `/api/customers` | Get a paginated customer list |
| `GET` | `/api/customers/{id}` | Get one customer |
| `PUT` | `/api/customers/{id}` | Update a customer |
| `DELETE` | `/api/customers/{id}` | Delete a customer without invoices |

Invoice endpoints:

| Method | Route | Description |
| --- | --- | --- |
| `POST` | `/api/invoices` | Create an invoice, optionally with items |
| `GET` | `/api/invoices` | Get a paginated invoice summary list |
| `GET` | `/api/invoices/{id}` | Get an invoice with its items |
| `PUT` | `/api/invoices/{id}` | Update draft invoice dates |
| `DELETE` | `/api/invoices/{id}` | Delete a draft invoice |
| `POST` | `/api/invoices/{id}/items` | Add an item to a draft invoice |
| `POST` | `/api/invoices/{id}/send` | Send a draft invoice |
| `POST` | `/api/invoices/{id}/mark-overdue` | Mark an eligible sent invoice overdue |
| `POST` | `/api/invoices/{id}/mark-paid` | Mark a sent or overdue invoice paid |

List endpoints accept `pageNumber` and `pageSize` query parameters. They default to page 1 and 20 records per page; page size is limited to 100. API validation errors use HTTP 400, missing resources use HTTP 404, and state or uniqueness conflicts use HTTP 409.

## Swagger and health

- Swagger UI (Development only): `https://localhost:7174/swagger`
- OpenAPI JSON (Development only): `https://localhost:7174/swagger/v1/swagger.json`
- Health endpoint: `https://localhost:7174/health`

Outside the `Testing` environment, `/health` checks SQL Server connectivity and returns only aggregate health status, not connection details. In `Testing`, no health checks are registered, so `/health` does not check SQL Server connectivity or other dependencies.

## Tests

Run all unit and API tests from the solution root:

```powershell
dotnet test InvoiceFlow.slnx
```

Run either test project separately:

```powershell
dotnet test tests/InvoiceFlow.UnitTests/InvoiceFlow.UnitTests.csproj
dotnet test tests/InvoiceFlow.ApiTests/InvoiceFlow.ApiTests.csproj
```

Unit tests and the regular API tests use EF Core InMemory. SQL Server integration tests are opt-in and require a separate test database named `InvoiceFlowDb_Test`; they apply EF migrations to that database and clean up records created by the tests.

Set `INVOICEFLOW_TEST_CONNECTION_STRING` in the current shell before running the suite to enable the SQL Server tests:

```powershell
$env:INVOICEFLOW_TEST_CONNECTION_STRING = "Server=<test-sql-server>;Database=InvoiceFlowDb_Test;Trusted_Connection=True;TrustServerCertificate=True"
dotnet test InvoiceFlow.slnx
```

The SQL Server test factory contains a hard-coded SQL Server instance check. The supplied connection string must target that instance and `InvoiceFlowDb_Test`, and the SQL Server identity needs permission to apply migrations to the test database. This machine-specific guard must be updated before running these tests on another SQL Server or in CI. Without the variable, the SQL Server tests are skipped. Never use `InvoiceFlowDb` or other production data for integration tests.

## Authentication and limitations

Authentication and authorization are not currently implemented. Do not expose this API publicly as a production service without adding an appropriate authentication and authorization strategy.

The API currently manages invoice amounts as the sum of item subtotals; tax, discounts, payment processing, and email delivery are not implemented.
