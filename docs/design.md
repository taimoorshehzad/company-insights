# Design

## System architecture

The service is a single project with layered folders. Two upstreams are reached through typed
`HttpClient`s behind role-named interfaces, `IKvkClient` and `ICompetitorPricingClient`. A service
layer turns their answers into the published contract, minimal API endpoints choose a status code,
and a global `IExceptionHandler` translates failures into ProblemDetails. Each interface has two
implementations, a real HTTP client and an in-process fake, and `Integrations:UseFakes` selects
between them once while services are being registered, so neither carries a branch for the other.

```
Endpoint -> validation filter -> handler -> service -> client interface
                                                             |
                     UseFakes=false                          |  UseFakes=true
                     KvkHttpClient                           |  FakeKvkClient
                     CompetitorPricingHttpClient             |  FakeCompetitorPricingClient

UpstreamException -> UpstreamExceptionHandler -> ProblemDetails
```

## API design and data flow

Two endpoints are exposed, one for a company and one for its competitor prices, both addressed by
the same eight-digit registration number and sharing one request record and validator. Validation
runs first, so a malformed number is answered without an outbound call. The handler then delegates
to a service, which returns either a value or null; null becomes `404`, anything else `200`.

Mapping is placed so that the real client and the fake both run it. The register's clients hand
back its wire record, so `CompanyService` maps above the interface and both paths share it. The
pricing interface hands back the published contract instead, so `CompetitorPriceMapper` sits
below it, giving the HTTP client, the fake and the endpoint tests one code path. Deriving `unit`
is a decision the mapper makes rather than a field it copies.

The outward contract is front-end-facing rather than a passthrough of either wire shape, and the
next section follows from that.

## Trade-offs

### Caching

No caching is implemented, and the interesting part is that the two integrations do not present
the same case. Registry data is near-static: a company's name, address and classification change
rarely, and the register is a metered dependency, so a cache there would cut real cost and
latency while risking very little staleness. That is a strong candidate. Competitor pricing is
the opposite. Its value is that it is current, so any time-to-live is a statement about how stale
a price may be before it misleads someone comparing offers, which is a commercial judgement
rather than a technical one. Choosing that number is not a decision this service can make on its
own. There is also a practical point: in the default configuration both integrations are served
by in-process fakes, so a cache would front a stub and protect nothing real, hiding rather than
demonstrating its own value.

### Contract deviations

The published contract deviates from both upstream shapes in two places, and both follow from it
being front-end-facing. First, each price carries its own `unit` and `currency`. The provider
supplies neither as a field, naming its price property after the product's unit instead, so a
faithful passthrough would hand a consumer a bare decimal. A bare decimal cannot be rendered or
compared: 0.34 per kWh and 0.34 per m³ are different offers, and an amount with no currency
cannot be formatted at all. Second, `PostalCode`, `City` and `Industry` are `required string?`
rather than `string`. The register genuinely omits these for some registrations, and a nullable
field lets the response say so. Blank upstream values are normalised to null on the way through,
because otherwise a whitespace city would satisfy the type while breaking the promise the type
makes. Empty string was rejected as the alternative: it asserts that the register holds a blank
value, which is a different and false statement about the world.

### Timeout classification

Classifying a timeout happens in the HTTP clients, which convert both cancellation-shaped
timeouts and the resilience library's own timeout exception into `UpstreamTimeoutException`. The
exception handler therefore matches only types this project defines, and error handling stays
uncoupled from the resilience library.

### Null company name

A register record with no name makes `CompanyService` throw rather than reach for a
null-forgiving operator and write null into a non-nullable field. It is a contract assertion at
the service seam: the field is declared as always present, so publishing a null there would break
the promise silently instead of loudly.

## Excluded scope

Several capabilities are left out as decisions rather than omissions. Authentication and rate
limiting are properties of a deployment's edge, and inventing a scheme here would encode
assumptions about a gateway that does not exist yet. Persistence is absent because the service
holds no state of its own: it reads two upstreams and composes their answers. OpenTelemetry is
absent because structured logging at the integration boundary already records the facts worth
collecting, and wiring an exporter without a collector to receive it adds configuration surface
and no signal. WireMock.NET is unnecessary given the fakes and a stub message handler already
cover both the interface and the wire.

One consequence is worth naming plainly. The standard resilience handler is registered on both
typed clients, but with fakes selected the clients are not in the request path, so its retry,
circuit breaker and rate limiter behaviour is unexercised in that configuration.

## Suggested extensions

The obvious next endpoint returns a company and its prices together, sparing a front end two
round trips. It is deferred rather than built because its interesting question is not the
aggregation but the failure policy. The two upstreams fail independently, so a combined response
has to decide what happens when one succeeds and the other returns `502`: answer partially and
represent the gap in the contract, or fail the whole call and discard a good result. That choice
depends on what a consumer would rather receive, and the two endpoints compose into either
behaviour without prejudging it.
