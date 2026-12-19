# ADR-015: Invoice status workflow, with Overdue computed rather than stored

**Status:** Accepted
**Relates to:** [ADR-008](ADR-008-no-payment-processing.md) (no payment
processing), [ADR-012](ADR-012-scheduling-time-zones.md) (company time zones),
[ADR-013](ADR-013-human-readable-numbering.md) (document numbers).
**Revisit when:** a company needs more than one invoice per job (deposits,
progress billing), or itemized payments with dates and methods.

## Context

Phase 8 adds invoices as a status ledger: the office records what happened in
the real world (sent, part-paid, paid) without the app moving money (ADR-008).
The original data model listed `Overdue` as one of the statuses next to `Sent`
and `Paid`.

Overdue is not like the others. `Sent` and `Paid` are things a person does.
Overdue is something the calendar does: an unpaid invoice becomes overdue at
midnight on its due date with nobody touching it. Storing it would need a
scheduled job to flip rows at midnight in each company's zone, and an invoice
could be both "overdue" and "partially paid" at once, which one status column
can't say.

## Decision

1. **Statuses are `Draft`, `Sent`, `PartiallyPaid`, `Paid`, `Void`.** The
   workflow:

   ```text
   Draft         → Sent | PartiallyPaid | Paid | Void
   Sent          → PartiallyPaid | Paid | Void
   PartiallyPaid → PartiallyPaid (another payment) | Paid | Void
   Paid, Void: final
   ```

   A draft may go straight to paid because crews are often paid on the spot.
   Nothing moves back; a mistake is voided. Re-sending the current status is
   a harmless retry (`200`), except that `PartiallyPaid → PartiallyPaid`
   records a new running total paid.

2. **Overdue is computed on read.** `IsOverdue` is true when the status is
   `Sent` or `PartiallyPaid` and `DueDate` is before today in the company's
   time zone. The list endpoint filters on it (`filter=Overdue`) and the
   summary totals it, both computed the same way.

3. **Due and paid dates are calendar dates (`date`), not instants.** "Due
   Jan 15" means Jan 15 where the company works, per ADR-012. If a company has
   not set its time zone, invoices use UTC for "today" instead of failing; a
   few hours of drift on an overdue flag is better than an invoice screen that
   won't load. (Scheduling, which depends on the zone completely, still fails.)

4. **One invoice per job, only once the job is `Completed`.** A unique index
   on `JobId` backs this up against two tabs racing. The amount defaults to the
   accepted estimate's total, and the due date to 30 days from today. Numbers
   come from the `INV` counter (ADR-013).

5. **Payments are a running total, not a list.** `AmountPaid` is "received so
   far". It can only go up, must stay below the amount while part-paid, and is
   set to the full amount on `Paid`. Amount, due date and notes stay editable
   until the invoice is `Paid` or `Void`.

## Consequences

- No background job and no midnight race: an invoice is overdue the moment a
  client next asks.
- `Overdue` can't be stored or filtered with `status=`; clients use
  `filter=Overdue` and the `isOverdue` flag.
- No record of who paid what when, beyond the final `PaidDate`. When an office
  needs that, add an `InvoicePayment` table; `AmountPaid` becomes its sum.
- One invoice per job doesn't cover deposits. That is the first thing to
  revisit.
