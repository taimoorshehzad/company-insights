# CompanyInsights

A reference implementation of an integration service. It aggregates two unrelated upstream
sources, the Dutch KVK company register and a competitor energy pricing provider, behind a
single contract that a front end can consume without knowing either of them exists.

Each upstream speaks its own shape. The register nests a company's address under the record;
the pricing provider carries no unit field and instead names its price property after the
product's unit. This service flattens the first and interprets the second, so a caller sees one
consistent vocabulary and one consistent set of failure codes.

Both integrations ship with in-process fakes, so the API runs and can be exercised end to end
with no credentials and no network access.

## Endpoints

### `GET /companies/{kvkNumber}`

Looks up a single company. `kvkNumber` is the eight-digit Dutch Chamber of Commerce
registration number.

```json
{
  "kvkNumber": "68142297",
  "companyName": "Zonnestroom Vermeer B.V.",
  "postalCode": "3512 JK",
  "city": "Utrecht",
  "industry": "Generation of electricity from solar cells"
}
```

`postalCode`, `city` and `industry` are nullable. A null means the register holds no value for
that field, which is a different statement from holding a blank one.

### `GET /companies/{kvkNumber}/competitor-prices`

Lists the competitor energy prices held for a company, one entry per product.

```json
{
  "kvkNumber": "68142297",
  "prices": [
    { "product": "Electricity", "price": 0.2847, "unit": "kWh", "currency": "EUR" },
    { "product": "Gas", "price": 1.3562, "unit": "m³", "currency": "EUR" }
  ]
}
```

Every price carries its own `unit` and `currency`, because the number alone is neither
renderable nor comparable: 0.34 per kWh and 0.34 per m³ are different offers.

An entry the service cannot interpret is omitted rather than published with a guessed unit or a
zero price. A company that has a pricing record but nothing quotable in it returns `200` with an
empty `prices` array, which is distinct from `404`.

### Status codes

Both endpoints return the same set. Every non-success response is `application/problem+json`.

| Status | Meaning |
| ------ | ------- |
| `200 OK` | The lookup succeeded. |
| `400 Bad Request` | The KVK number is not exactly eight digits. The body names the field and the rule it broke. No upstream call is made. |
| `404 Not Found` | The upstream has no record for that number. A normal outcome, not a fault. |
| `502 Bad Gateway` | The upstream was reached but failed, or returned a response that could not be used. |
| `504 Gateway Timeout` | The upstream did not answer within the time allowed for it. Retrying may succeed. |

## Running it

Prerequisites: the [.NET 10 SDK](https://dotnet.microsoft.com/download/dotnet/10.0). Verified
against 10.0.400.

```bash
git clone <repository-url> company-insights
cd company-insights
dotnet restore
dotnet run --project src/CompanyInsights.Api
```

The API listens on `http://localhost:5080`.

```bash
curl http://localhost:5080/companies/68142297
```

The OpenAPI document is served at `http://localhost:5080/openapi/v1.json`. It is not
environment-gated and is available in every environment, including Production.

## Configuration

Settings live under the `Integrations` section of `appsettings.json`.

| Setting | Default | Purpose |
| ------- | ------- | ------- |
| `Integrations:UseFakes` | `false` in `appsettings.json`, `true` in `appsettings.Development.json` | Chooses between the in-process fakes and the real HTTP clients. |
| `Integrations:Kvk:BaseUrl` | `https://api.company-register.example/v1/` | Base address of the company register. Must be an absolute URI. |
| `Integrations:Kvk:TimeoutSeconds` | `10` | Per-attempt timeout, 1 to 60. |
| `Integrations:CompetitorPricing:BaseUrl` | `https://api.competitor-pricing.example/v1/` | Base address of the pricing provider. Must be an absolute URI. |
| `Integrations:CompetitorPricing:TimeoutSeconds` | `10` | Per-attempt timeout, 1 to 60. |

`dotnet run` uses the `http` launch profile, which sets the environment to `Development`, so
`UseFakes` resolves to `true`. **In the default configuration the service makes no external
network calls at all**: both integrations are served from in-memory data inside the process, and
the placeholder base addresses above are never contacted.

Setting `UseFakes` to `false` swaps in the real typed `HttpClient`s. Both base addresses are
validated at startup and the process refuses to start if either is missing or not an absolute
URI, so a misconfigured deployment fails immediately rather than on its first request.

The flag is read once while services are registered, which is earlier than
`ConfigureAppConfiguration` runs. Override it through host configuration or an environment
variable rather than through a later configuration source:

```bash
Integrations__UseFakes=false dotnet run --project src/CompanyInsights.Api
```

## Fake data

Every registration number the fakes recognise. Any eight-digit number not listed here returns
`404` from both endpoints.

| KVK number | `/companies/{kvkNumber}` | `/companies/{kvkNumber}/competitor-prices` |
| ---------- | ------------------------ | ------------------------------------------ |
| `68142297` | `200`. Zonnestroom Vermeer B.V., Ravelijnstraat 14, 3512 JK Utrecht, generation of electricity from solar cells. | `200`. Electricity at 0.2847 EUR/kWh and gas at 1.3562 EUR/m³. The provider record also holds a district heating entry with no price field set; the mapping drops it, so two entries are returned from three. |
| `74036518` | `200`. Bakkerij De Gouden Korenaar B.V., Meidoornsingel 8B, 7411 GD Deventer, manufacture of bread, pastry and fresh cakes. | `404`. The company exists in the register but the pricing provider holds no record for it. |
| `00000404` | `404`. | `404`. |
| `00000500` | `502`. The fake raises an upstream failure. | `502`. The fake raises an upstream failure. |
| `00000504` | `504`. The fake stalls briefly, then raises an upstream timeout. | `504`. The fake stalls briefly, then raises an upstream timeout. |

The three reserved numbers make every status the API can return reachable without touching a
real dependency. All of them are valid eight-digit values, so they pass validation and reach the
client rather than stopping at a `400`.

The companies are invented. Their names, streets, postal codes and registration numbers do not
refer to real businesses, and the prices do not reflect any real tariff.

## Testing

```bash
dotnet test
```

The suite is organised in three layers, and each covers something the others structurally
cannot. Service tests substitute `IKvkClient` and `ICompetitorPricingClient` with NSubstitute,
which isolates orchestration and mapping: what a null upstream result becomes, and whether an
upstream exception travels outward untouched. HTTP client tests drive the real clients through
`StubHttpMessageHandler`, which scripts raw wire responses and so reaches the things that live
below the client interface: status codes, malformed JSON, missing load-bearing fields, and the
outgoing request itself. Endpoint tests boot the real host with `WebApplicationFactory` against
the registered fakes, covering the composition no unit test can see: that validation runs before
the handler, that a null service result becomes a `404`, and that each exception type reaches
the global handler and returns as the right status.

Tooling is xUnit v3 with Shouldly for assertions.

## Project structure

```
src/CompanyInsights.Api/
  Endpoints/        Route mapping and thin handlers
  Services/         Orchestration and mapping into the published contract
  Models/           The request and response contract
  Validation/       FluentValidation rules and the endpoint filter that runs them
  Integrations/
    Kvk/                 Company register client, wire contracts and fake
    CompetitorPricing/   Pricing provider client, wire contracts, unit mapping and fake
  Configuration/    Options binding, startup validation and client registration
  ErrorHandling/    Upstream exception types and the global exception handler

tests/CompanyInsights.Api.Tests/   Mirrors the source folders
```
