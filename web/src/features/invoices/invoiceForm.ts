import { isLocalDate } from "../../lib/zonedTime";

export type InvoiceFormValues = {
  amount: string;
  dueDate: string;
  notes: string;
};

export type InvoiceFormResult =
  | { ok: true; amount: number; dueDate: string; notes: string | null }
  | { ok: false; field: keyof InvoiceFormValues; message: string };

/** Accepts "4850", "4,850.00" or "$4,850" and rounds to cents. */
export function parseAmount(value: string): number | null {
  const cleaned = value.replace(/[$,\s]/g, "");
  if (!/^\d+(\.\d+)?$/.test(cleaned)) return null;
  return Math.round(Number(cleaned) * 100) / 100;
}

export function toInvoiceRequest(values: InvoiceFormValues): InvoiceFormResult {
  const amount = parseAmount(values.amount);
  if (amount === null) return { ok: false, field: "amount", message: "Enter an amount, like 4850.00." };
  if (!isLocalDate(values.dueDate)) return { ok: false, field: "dueDate", message: "Pick a due date." };
  const notes = values.notes.trim();
  return { ok: true, amount, dueDate: values.dueDate, notes: notes || null };
}

/** Validates a running total paid so far against the invoice amount. */
export function toPartialPayment(
  value: string,
  invoiceAmount: number,
  alreadyPaid: number,
): { ok: true; amountPaid: number } | { ok: false; message: string } {
  const amountPaid = parseAmount(value);
  if (amountPaid === null || amountPaid <= 0) return { ok: false, message: "Enter how much has been paid so far." };
  if (amountPaid >= invoiceAmount) return { ok: false, message: "That covers the full amount. Use Mark paid instead." };
  if (amountPaid < alreadyPaid) return { ok: false, message: "The total paid so far can't go down." };
  return { ok: true, amountPaid };
}
