using System.Data.Common;
using HotelRental.Application.Abstractions;
using HotelRental.Domain.Billing;
using HotelRental.Domain.Common;
using HotelRental.Domain.Invoices;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;
using Npgsql;

namespace HotelRental.Infrastructure.Persistence;

internal sealed class InvoiceNumberAllocator(HotelRentalDbContext db, TimeProvider timeProvider) : IInvoiceNumberAllocator
{
    private const string Sql = """
        INSERT INTO invoice_sequences (id, hotel_id, invoice_category, prefix, financial_year, next_number, padding_length, separator, is_active, created_at, created_by)
        VALUES (@id, @hotel_id, @category, @prefix, @financial_year, 1, 6, '/', TRUE, @now, 'system')
        ON CONFLICT (hotel_id, invoice_category, financial_year) DO NOTHING;
        UPDATE invoice_sequences
           SET next_number = next_number + 1
         WHERE hotel_id = @hotel_id AND invoice_category = @category AND financial_year = @financial_year AND is_active
        RETURNING prefix, separator, padding_length, next_number - 1;
        """;

    public async Task<string> AllocateAsync(Guid hotelId, InvoiceCategory category, string financialYear, CancellationToken cancellationToken)
    {
        if (db.Database.CurrentTransaction is null)
        {
            throw new InvalidOperationException("Invoice numbers must be allocated inside the invoice transaction.");
        }

        var connection = db.Database.GetDbConnection();
        await using var command = connection.CreateCommand();
        command.Transaction = db.Database.CurrentTransaction.GetDbTransaction();
        command.CommandText = Sql;
        Add(command, "id", Guid.CreateVersion7());
        Add(command, "hotel_id", hotelId);
        Add(command, "category", category.ToString());
        Add(command, "prefix", InvoiceSequence.DefaultPrefix(category));
        Add(command, "financial_year", financialYear);
        Add(command, "now", timeProvider.GetUtcNow());

        await using var reader = await command.ExecuteReaderAsync(cancellationToken);
        if (!await reader.ReadAsync(cancellationToken))
        {
            throw new BusinessRuleException($"Invoice numbering for {category} {financialYear} is disabled.");
        }

        return InvoiceSequence.Format(reader.GetString(0), reader.GetString(1), financialYear, reader.GetInt64(3), reader.GetInt32(2));
    }

    private static void Add(DbCommand command, string name, object value) => command.Parameters.Add(new NpgsqlParameter(name, value));
}

internal sealed class PostgresDatabaseErrors : IDatabaseErrors
{
    public bool IsUniqueViolation(Exception exception) =>
        exception is PostgresException { SqlState: PostgresErrorCodes.UniqueViolation } ||
        exception.InnerException is PostgresException { SqlState: PostgresErrorCodes.UniqueViolation };
}
