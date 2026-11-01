namespace HotelRental.Domain.Common;

public class DomainException(string message) : Exception(message);

public sealed class BusinessRuleException(string message) : DomainException(message);

public sealed class NotFoundException(string entityName, object key)
    : DomainException($"{entityName} '{key}' was not found.");

public sealed class ConflictException(string message) : DomainException(message);

public sealed class AuthenticationFailedException(string message) : DomainException(message);

public sealed class ForbiddenOperationException(string message) : DomainException(message);
