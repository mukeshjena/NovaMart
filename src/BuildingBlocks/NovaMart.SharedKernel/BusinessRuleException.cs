namespace NovaMart.SharedKernel;

// Base class for "a business rule was broken". Every service maps it to HTTP 400.
public class BusinessRuleException(string message) : Exception(message);
