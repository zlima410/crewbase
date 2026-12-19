# API

## Conventions

- **Style:** REST over JSON.
- **Prefix:** all routes under `/api/v1`.
- **Auth:** every route except health checks requires a valid Supabase JWT in
  the `Authorization: Bearer <token>` header. Invalid/missing token → `401`.
- **Tenancy:** `CompanyId` is always resolved server-side from the
  authenticated user. It is never accepted as a request parameter or body
  field for authorization purposes. A record outside the caller's company
  returns `404`.
- **Authorization:** role checks (Owner / OfficeManager / CrewLead) happen in
  the API layer per the permissions table in `architecture.md`'s source plan.
  Insufficient role on an otherwise-valid request → `403`.
- **DTOs:** EF Core entities are never returned directly. Every endpoint has
  an explicit request/response record. See "DTO Strategy" below.
- **Errors:** standardized error shape (Problem Details). No stack traces,
  connection strings, or internal exception detail in any response.
- **Rate limiting:** requests are budgeted per caller — by authenticated subject
  where available, by remote IP otherwise — so one tenant cannot exhaust
  another's allowance. Identity routes (`/api/v1/me`) get a tighter budget than
  business routes. Exceeding a budget returns `429` with a `Retry-After` header
  and the same Problem Details shape as every other error. Health checks are
  exempt. Limits are configured under `RateLimiting` (see the README).
- **CORS:** allowed origins are configured explicitly under
  `Cors:AllowedOrigins`. Wildcards are rejected, and an empty list means
  same-origin only.
- **Document numbers:** `EST-0001` style numbers are per-company, sequential, and
  gap-free; they are display values, never identifiers. Address resources by
  UUID. See [ADR-013](ADR-013-human-readable-numbering.md).

## DTO Strategy

Explicit request/response models give you a stable public contract that's
decoupled from internal schema changes.

```csharp
public sealed record CreateCustomerRequest(
    string FirstName,
    string LastName,
    string? Email,
    string Phone,
    string? Notes
);

public sealed record CustomerResponse(
    Guid Id,
    string FirstName,
    string LastName,
    string? Email,
    string Phone,
    string? Notes
);
```

## Endpoint Surface

### Current user

```http
GET  /api/v1/me
```
Returns the authenticated user's identity, role, and company, including the
company's IANA `timeZoneId` (e.g. `America/Chicago`, `null` until configured).
Used by both clients to bootstrap session state; clients render every schedule
time in that zone, never the device's (see [ADR-012](ADR-012-scheduling-time-zones.md)).

### Customers

```http
GET    /api/v1/customers
POST   /api/v1/customers
GET    /api/v1/customers/{id}
PUT    /api/v1/customers/{id}
DELETE /api/v1/customers/{id}    # may be omitted entirely for MVP; prefer soft delete if implemented
```

### Properties

```http
POST /api/v1/customers/{customerId}/properties
PUT  /api/v1/properties/{id}
```

### Estimates

```http
GET  /api/v1/estimates
POST /api/v1/estimates
GET  /api/v1/estimates/{id}
PUT  /api/v1/estimates/{id}

POST /api/v1/estimates/{id}/rooms
POST /api/v1/estimates/{id}/send     # Draft → Sent (idempotent if already Sent)
POST /api/v1/estimates/{id}/accept   # transactional: Estimate → Accepted, Job created, rooms copied
```

### Jobs

```http
GET   /api/v1/jobs                    # ?page&pageSize&status&search; assignedToMe later for iOS "My Jobs"
POST  /api/v1/jobs
GET   /api/v1/jobs/{id}
PUT   /api/v1/jobs/{id}               # replaces dates and notes; omitted values clear
PATCH /api/v1/jobs/{id}/schedule      # sets or clears ScheduledStart/ScheduledEnd only

PATCH /api/v1/jobs/{id}/status        # { status }; enforces valid status transitions only
POST  /api/v1/jobs/{id}/assignments   # not built yet

GET   /api/v1/jobs/{id}/notes         # oldest first
POST  /api/v1/jobs/{id}/notes         # { text }; append-only, no PUT or DELETE

GET   /api/v1/jobs/{id}/photos                      # Ready photos with 1-hour signed URLs
POST  /api/v1/jobs/{id}/photos                      # { contentType, byteSize, category, caption } → signed upload URL
POST  /api/v1/jobs/{id}/photos/{photoId}/complete   # verifies the upload, marks it Ready
```

**Status workflow.** `Scheduled → InProgress | Cancelled`,
`InProgress → Waiting | Completed | Cancelled`, `Waiting → InProgress | Cancelled`;
`Completed` and `Cancelled` are final. An invalid move is `409`; re-sending the
current status is a no-op `200`. The first move to `InProgress` sets `ActualStart`;
`Completed` sets `ActualEnd`. `JobResponse.nextStatuses` lists the allowed moves so
clients only offer valid actions.

**Photos** follow [ADR-010](ADR-010-photo-upload-strategy.md): the client `PUT`s
the bytes to the returned `uploadUrl` with the returned `contentType`, then calls
`complete`. Allowed types are JPEG, PNG and WebP up to 10 MB. `complete` returns
`409` if nothing was uploaded yet, or if the stored size or type doesn't match
what was declared (the object and row are then deleted). Categories: `Before`,
`Prep`, `Installation`, `Sanding`, `Staining`, `Finish`, `Damage`, `After`,
`Other`. Photo endpoints return `503` when Storage isn't configured.

### Schedule

```http
GET /api/v1/schedule?from=YYYY-MM-DD&to=YYYY-MM-DD
```

- `from` and `to` are the company's local calendar days, inclusive, at most 42
  days apart. Missing, reversed, or too-long ranges return `400`.
- The server turns them into a UTC range from local midnight to local midnight,
  so DST weeks are 167 or 169 hours, not 168.
- Returns every non-cancelled job whose scheduled window overlaps the range, in
  start order, with UTC `scheduledStart`/`scheduledEnd`, the job's distinct work
  types, and the `timeZoneId` the client should bucket them into days with. The
  end is exclusive: a job ending at local midnight does not appear on the next day.
- A company with no valid `TimeZoneId` gets `500`; this is a setup error that
  must be fixed in the data, not defaulted around.

### Invoices

```http
GET   /api/v1/invoices?page=1&pageSize=25&status=Paid&filter=Overdue&search=johnson
GET   /api/v1/invoices/{id}
GET   /api/v1/jobs/{jobId}/invoice
POST  /api/v1/jobs/{jobId}/invoice
PUT   /api/v1/invoices/{id}
PATCH /api/v1/invoices/{id}/status
```

Status tracking only; nothing here charges anyone (ADR-008). See ADR-015 for
the workflow.

- **List.** `status` is one of `Draft | Sent | PartiallyPaid | Paid | Void`.
  `filter=Outstanding` is Sent or PartiallyPaid; `filter=Overdue` is that and
  past due in the company's zone. `search` matches invoice number, job number
  and customer name. Unsettled invoices come first, by due date. The response
  carries a company-wide `summary` (outstanding and overdue count and balance)
  that ignores the filter.
- **Create** `POST /jobs/{jobId}/invoice` with `{ amount?, dueDate?, notes? }`.
  Amount defaults to the accepted estimate's total; `dueDate` (`YYYY-MM-DD`)
  to 30 days from today in the company's zone. `201` with the invoice; `409` if
  the job is not `Completed` or already has an invoice; `404` for another
  company's job.
- **`GET /jobs/{jobId}/invoice`** returns the job's invoice, or `404` if it has
  none.
- **Edit** `PUT /invoices/{id}` with `{ amount, dueDate, notes }` replaces the
  editable fields. `409` once the invoice is `Paid` or `Void`; `400` if the
  amount would drop to or below what was already paid.
- **Status** `PATCH /invoices/{id}/status` with `{ status, amountPaid?, paidDate? }`.
  - `PartiallyPaid` needs `amountPaid`: the running total received so far,
    above zero, below the amount, and not less than before (`400` otherwise).
    Sending it again on a part-paid invoice records a new total.
  - `Paid` sets `amountPaid` to the amount and `paidDate` to the given date or
    today in the company's zone.
  - A move the workflow doesn't allow is `409`. Re-sending the current status
    is `200` with no change.
- Responses include `balanceDue`, `isOverdue` (computed, never stored) and
  `nextStatuses`, so clients only offer valid actions.

### Health

```http
GET /health
```
```json
{ "status": "healthy" }
```
No auth required. Add a database-connectivity check when useful, but don't
over-invest here for MVP.

## Notable Server-Side Rules (not just validation — business rules)

- **Estimate acceptance is transactional.** `Estimate.Status → Accepted`,
  `Job` created, `EstimateRoom → JobRoom` copy all succeed together or none
  do. Only a `Sent` estimate can be accepted (`409` otherwise). The first
  success returns `201` with the job; a retry returns `200` with the same job
  and must not create a second one. See [ADR-011](ADR-011-estimate-acceptance-transaction.md).
- **Job status transitions are constrained**, not free-form:
  `Scheduled → InProgress → Waiting/Completed`, etc. Invalid transitions are
  rejected, not silently accepted.
- **Job dates are instants.** Clients send `ScheduledStart`/`ScheduledEnd` with
  any offset; the API stores them as UTC. An end before the start is `400`.
- **Job notes are append-only.** No update or delete endpoint.
- **Photo uploads validate file type and size** before touching Storage, and
  always verify the target job belongs to the caller's company. Storage paths
  are server-generated (`company/{companyId}/job/{jobId}/{photoId}.{ext}`).

## Versioning

The `/api/v1` prefix exists so a breaking change can ship as `/api/v2`
alongside it rather than breaking existing clients (particularly the iOS app,
which can't be force-updated the way a web SPA can).

## Related Documents

- `data-model.md` — entity fields these DTOs are built from
- `architecture.md` — where the API sits in the overall system
- `ADR-004-rest-over-graphql.md` — why REST
