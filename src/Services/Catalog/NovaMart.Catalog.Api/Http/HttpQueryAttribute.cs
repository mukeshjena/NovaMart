using Microsoft.AspNetCore.Mvc.Routing;

namespace NovaMart.Catalog.Api.Http;

// QUERY (RFC 10008) is safe and idempotent like GET, but carries its filter in a request body.
// .NET 11 has no built-in [HttpQuery], so we create one by inheriting HttpMethodAttribute.
public sealed class HttpQueryAttribute(string template) : HttpMethodAttribute(["QUERY"], template);
