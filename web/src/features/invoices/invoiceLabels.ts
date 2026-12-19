import type { InvoiceStatus } from "../../api/types";

/** What a badge says. Overdue is computed by the API, not a stored status. */
export type InvoiceBadgeState = InvoiceStatus | "Overdue";

export function invoiceBadgeState(status: InvoiceStatus, isOverdue: boolean): InvoiceBadgeState {
  return isOverdue ? "Overdue" : status;
}

export function invoiceStatusLabel(state: InvoiceBadgeState): string {
  return state === "PartiallyPaid" ? "Partially paid" : state;
}

/**
 * Colours follow invoicing tools (Jobber, QuickBooks): grey draft, blue sent, amber
 * part-paid, green paid, red overdue, muted strike for void.
 */
export function invoiceStatusClass(state: InvoiceBadgeState): string {
  switch (state) {
    case "Draft":
      return "bg-zinc-200 text-zinc-700 dark:bg-zinc-500/20 dark:text-zinc-300";
    case "Sent":
      return "bg-sky-100 text-sky-800 dark:bg-sky-500/15 dark:text-sky-300";
    case "PartiallyPaid":
      return "bg-amber-100 text-amber-900 dark:bg-amber-500/15 dark:text-amber-300";
    case "Paid":
      return "bg-emerald-100 text-emerald-800 dark:bg-emerald-500/15 dark:text-emerald-300";
    case "Overdue":
      return "bg-red-100 text-red-800 dark:bg-red-500/15 dark:text-red-300";
    case "Void":
      return "bg-muted text-muted-foreground line-through";
  }
}

export function invoiceStatusAccent(state: InvoiceBadgeState): string {
  switch (state) {
    case "Sent":
      return "border-l-sky-500";
    case "PartiallyPaid":
      return "border-l-amber-500";
    case "Paid":
      return "border-l-emerald-500";
    case "Overdue":
      return "border-l-red-500";
    default:
      return "border-l-zinc-400";
  }
}

export function formatMoney(value: number): string {
  return value.toLocaleString(undefined, { style: "currency", currency: "USD" });
}

/** A "YYYY-MM-DD" calendar date as "Sep 15, 2026", with no time zone shift. */
export function formatCalendarDate(date: string | null, fallback = "—"): string {
  if (!date) return fallback;
  const [y, m, d] = date.split("-").map(Number);
  return new Date(Date.UTC(y, m - 1, d)).toLocaleDateString(undefined, {
    timeZone: "UTC",
    month: "short",
    day: "numeric",
    year: "numeric",
  });
}

function daysBetween(from: string, to: string): number {
  const [ay, am, ad] = from.split("-").map(Number);
  const [by, bm, bd] = to.split("-").map(Number);
  return Math.round((Date.UTC(by, bm - 1, bd) - Date.UTC(ay, am - 1, ad)) / 86_400_000);
}

/**
 * A short, human due line such as "Due in 5 days" or "12 days overdue". Only money
 * still expected gets a relative line; settled invoices just show the date.
 */
export function dueText(status: InvoiceStatus, dueDate: string, today: string | null): string {
  const date = formatCalendarDate(dueDate);
  if (!today || status === "Paid" || status === "Void") return `Due ${date}`;

  const days = daysBetween(today, dueDate);
  if (days === 0) return "Due today";
  if (days === 1) return "Due tomorrow";
  if (days > 1) return `Due in ${days} days`;
  if (status === "Draft") return `Due ${date}`;
  return days === -1 ? "1 day overdue" : `${-days} days overdue`;
}
